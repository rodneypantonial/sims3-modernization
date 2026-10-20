// monohost: M1.1 go/no-go for the Mono offline host (docs/119 §4, §8).
// Loads a COPY of the Steam 1.67 TS3W.exe at 0x400000 as an image (LoadLibraryExW, no WinMain, no CRT init of the exe),
// redirects eglib's allocator thunks to our CRT, serves assemblies from a folder through a detour of EA's image loader
// 0xD6FCB0, calls mono_interp_init("MonoEngine"), checks corlib, loads ScriptCore and invokes one pure static method.
// Usage: monohost.exe <path to TS3W.exe copy> <folder with mscorlib.dll, ScriptCore.dll, ...> [probe]
// "probe" adds the pre-M1.2 checks P1-P5 of docs/119 §9 (other assemblies, IC stubs, service object + Sleep, one GC).
// Never point it at the installed game: the exe is only mapped, but keep EA files out of git (copy under game-copy/).
#include <windows.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

typedef unsigned char u8;
static const DWORD IMG_LO = 0x00400000, IMG_HI = 0x0125A000;  // SizeOfImage 0xE5A000 (Steam 1.67)
static const DWORD EXE_STAMP = 0x52DEC247;                     // TimeDateStamp of Steam 1.67 TS3W.exe
static FILE* g_log;
static char g_asmDir[MAX_PATH];
static bool g_probe;                // argv[3] == "probe": the pre-M1.2 checks of docs/119 §9
static char g_served[16][64];       // assembly files the image detour has served (references load them on demand)
static void* g_servedImg[16];
static int g_nServed;

static void Log(const char* fmt, ...) {
    va_list a;
    va_start(a, fmt);
    vprintf(fmt, a);
    va_end(a);
    if (g_log) { va_start(a, fmt); vfprintf(g_log, fmt, a); va_end(a); fflush(g_log); }
    fflush(stdout);
}

// Windows maps small regions at the lowest free addresses during process start, often at 0x400000, so the parent starts
// this program suspended and reserves the image range first (same trick as native/ts3native/steerro-test.cpp).
static int RunChild() {
    STARTUPINFOA si = {sizeof(si)};
    PROCESS_INFORMATION pi;
    SetEnvironmentVariableA("MONOHOST_CHILD", "1");
    if (!CreateProcessA(NULL, GetCommandLineA(), NULL, NULL, FALSE, CREATE_SUSPENDED, NULL, NULL, &si, &pi)) return 2;
    if (VirtualAllocEx(pi.hProcess, (void*)(uintptr_t)IMG_LO, IMG_HI - IMG_LO, MEM_RESERVE, PAGE_NOACCESS) != (void*)(uintptr_t)IMG_LO) {
        printf("cannot reserve 0x%08lX-0x%08lX in the child (err %lu)\n", IMG_LO, IMG_HI, GetLastError());
        TerminateProcess(pi.hProcess, 2);
        return 2;
    }
    ResumeThread(pi.hThread);
    DWORD rc = 2;
    if (WaitForSingleObject(pi.hProcess, 120000) == WAIT_TIMEOUT) {  // fail fast: init takes seconds
        printf("child timed out after 120 s\n");
        TerminateProcess(pi.hProcess, 4);
    }
    GetExitCodeProcess(pi.hProcess, &rc);
    return (int)rc;
}

// ---- crash reporting: exception code, EIP, registers and return addresses into the exe ----
static LONG CALLBACK Veh(EXCEPTION_POINTERS* e) {
    DWORD code = e->ExceptionRecord->ExceptionCode;
    if (code == 0x406D1388 || code == DBG_PRINTEXCEPTION_C || code == 0x4001000A) return EXCEPTION_CONTINUE_SEARCH;  // thread names, OutputDebugString
    static int seen;
    if (++seen > 20) return EXCEPTION_CONTINUE_SEARCH;
    CONTEXT* c = e->ContextRecord;
    Log("EXCEPTION 0x%08lX at EIP 0x%08lX", code, c->Eip);
    if (code == EXCEPTION_ACCESS_VIOLATION) Log(" (%s 0x%08lX)", e->ExceptionRecord->ExceptionInformation[0] ? "write" : "read", (DWORD)e->ExceptionRecord->ExceptionInformation[1]);
    Log("\n  eax=%08lX ebx=%08lX ecx=%08lX edx=%08lX esi=%08lX edi=%08lX ebp=%08lX esp=%08lX\n  exe return addresses on stack:", c->Eax, c->Ebx, c->Ecx, c->Edx, c->Esi, c->Edi, c->Ebp, c->Esp);
    DWORD* sp = (DWORD*)(uintptr_t)c->Esp;
    int n = 0;
    for (int i = 0; i < 2048 && n < 24; i++) {
        MEMORY_BASIC_INFORMATION m;
        if (!VirtualQuery(sp + i, &m, sizeof(m)) || m.State != MEM_COMMIT) break;
        DWORD v = sp[i];
        if (v > IMG_LO + 0x1000 && v < 0x00F95000) { Log(" %08lX", v); n++; }  // .text range of the exe
    }
    Log("\n");
    return EXCEPTION_CONTINUE_SEARCH;  // first chance: Mono or the exe may handle it; the unhandled filter ends the run
}

static LONG WINAPI Unhandled(EXCEPTION_POINTERS* e) {
    Log("UNHANDLED 0x%08lX at EIP 0x%08lX\n", e->ExceptionRecord->ExceptionCode, e->ContextRecord->Eip);
    TerminateProcess(GetCurrentProcess(), 3);
    return EXCEPTION_EXECUTE_HANDLER;
}

// ---- allocator: eglib thunks and EA GeneralAllocator entry points to our CRT heap ----
static void* __cdecl GMalloc(size_t n) { return malloc(n ? n : 1); }
static void* __cdecl GMalloc0(size_t n, size_t m) { return calloc(n ? n : 1, m ? m : 1); }  // EA thunk takes (n, m) and multiplies
static void __cdecl GFree(void* p) { free(p); }
static char* __cdecl GStrdup(const char* s) { return s ? _strdup(s) : NULL; }
static void* __cdecl GRealloc(void* p, size_t n) { return realloc(p, n); }
// GeneralAllocator methods are thiscall; fastcall with an unused edx matches (callee pops the stack args).
static void* __fastcall EaAlloc(void*, void*, size_t n, int flags) {
    static bool warned;
    if (flags && !warned) { warned = true; Log("note: EA alloc with flags 0x%X (size %u)\n", flags, (unsigned)n); }
    return malloc(n ? n : 1);
}
static void __fastcall EaFree(void*, void*, void* p) { free(p); }
static void* __fastcall EaRealloc(void*, void*, void* p, size_t n, int) { return realloc(p, n); }

static bool Jmp(DWORD at, const void* to) {
    DWORD old;
    if (!VirtualProtect((void*)(uintptr_t)at, 5, PAGE_EXECUTE_READWRITE, &old)) return false;
    u8* p = (u8*)(uintptr_t)at;
    p[0] = 0xE9;
    *(DWORD*)(p + 1) = (DWORD)(uintptr_t)to - (at + 5);
    VirtualProtect(p, 5, old, &old);
    FlushInstructionCache(GetCurrentProcess(), p, 5);
    return true;
}

// ---- image loader detour: EA 0xD6FCB0 (cdecl, path) -> MonoImage* via mono_image_open_from_data 0xE84860 ----
typedef void* (__cdecl* OpenFromData)(void* data, DWORD len, int needCopy, int* status);
static void* __cdecl LoadImageByName(const char* path) {
    const char* base = path;
    for (const char* q = path; *q; q++) if (*q == '\\' || *q == '/') base = q + 1;
    char full[MAX_PATH * 2];
    _snprintf_s(full, sizeof(full), _TRUNCATE, "%s\\%s", g_asmDir, base);
    FILE* f = NULL;
    if (fopen_s(&f, full, "rb") || !f) { Log("image request '%s' -> no file %s\n", path, full); return NULL; }
    fseek(f, 0, SEEK_END);
    long len = ftell(f);
    fseek(f, 0, SEEK_SET);
    void* data = malloc(len);
    size_t got = fread(data, 1, len, f);
    fclose(f);
    int status = -1;
    void* img = got == (size_t)len ? ((OpenFromData)0xE84860)(data, (DWORD)len, 1, &status) : NULL;
    free(data);  // need_copy = 1: Mono keeps its own copy
    Log("image request '%s' -> %s (%ld bytes) image %p status %d\n", path, base, len, img, status);
    if (img && g_nServed < 16) { g_servedImg[g_nServed] = img; strcpy_s(g_served[g_nServed++], base); }
    return img;
}

// 0xD6FC40 (cdecl, char* out): machine.config path; point Mono at a file that does not exist
static void __cdecl ConfigPath(char* out) { strcpy_s(out, MAX_PATH, "C:\\monohost-no-such-dir\\machine.config"); }

static bool CheckImage(HMODULE h) {
    MEMORY_BASIC_INFORMATION m = {};
    VirtualQuery((void*)(uintptr_t)IMG_LO, &m, sizeof(m));
    IMAGE_NT_HEADERS* nt = (IMAGE_NT_HEADERS*)((u8*)h + ((IMAGE_DOS_HEADER*)h)->e_lfanew);
    Log("TS3W.exe mapped at %p, region type 0x%lX (MEM_IMAGE = 0x1000000), stamp 0x%08lX, SizeOfImage 0x%lX\n", h, m.Type, nt->FileHeader.TimeDateStamp, nt->OptionalHeader.SizeOfImage);
    if ((DWORD)(uintptr_t)h != IMG_LO || m.Type != MEM_IMAGE) { Log("FAIL: not an image at 0x400000\n"); return false; }
    if (nt->FileHeader.TimeDateStamp != EXE_STAMP || nt->OptionalHeader.SizeOfImage != IMG_HI - IMG_LO) { Log("FAIL: not the Steam 1.67 exe\n"); return false; }
    return true;
}

// The Windows loader maps an EXE loaded with LoadLibraryExW but does not snap its imports or set up its static TLS
// (verified 2026-10-20: IAT slot 0xF95140 still held the hint/name RVA). Do both here, for the calling thread only.
static bool ResolveImports(HMODULE h) {
    u8* b = (u8*)h;
    IMAGE_NT_HEADERS* nt = (IMAGE_NT_HEADERS*)(b + ((IMAGE_DOS_HEADER*)h)->e_lfanew);
    IMAGE_DATA_DIRECTORY& d = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_IMPORT];
    int dlls = 0, funcs = 0;
    for (IMAGE_IMPORT_DESCRIPTOR* id = (IMAGE_IMPORT_DESCRIPTOR*)(b + d.VirtualAddress); id->Name; id++, dlls++) {
        const char* name = (const char*)(b + id->Name);
        HMODULE m = LoadLibraryA(name);
        if (!m) { Log("import DLL %s: LoadLibrary err %lu\n", name, GetLastError()); return false; }
        DWORD* names = (DWORD*)(b + (id->OriginalFirstThunk ? id->OriginalFirstThunk : id->FirstThunk));
        DWORD* iat = (DWORD*)(b + id->FirstThunk);
        for (int i = 0; names[i]; i++, funcs++) {
            const char* fn = (names[i] & IMAGE_ORDINAL_FLAG32) ? (const char*)(uintptr_t)(names[i] & 0xFFFF) : (const char*)(b + names[i] + 2);
            FARPROC p = GetProcAddress(m, fn);
            if (!p) { Log("import %s!%s missing\n", name, (names[i] & IMAGE_ORDINAL_FLAG32) ? "(ordinal)" : fn); return false; }
            DWORD old;
            VirtualProtect(&iat[i], 4, PAGE_READWRITE, &old);
            iat[i] = (DWORD)(uintptr_t)p;
            VirtualProtect(&iat[i], 4, old, &old);
        }
    }
    Log("imports: %d DLLs, %d functions resolved by the host\n", dlls, funcs);
    IMAGE_DATA_DIRECTORY& t = nt->OptionalHeader.DataDirectory[IMAGE_DIRECTORY_ENTRY_TLS];
    if (t.Size) {
        IMAGE_TLS_DIRECTORY32* td = (IMAGE_TLS_DIRECTORY32*)(b + t.VirtualAddress);
        DWORD raw = td->EndAddressOfRawData - td->StartAddressOfRawData, size = raw + td->SizeOfZeroFill;
        u8* block = (u8*)calloc(1, size + 16);
        memcpy(block, (void*)(uintptr_t)td->StartAddressOfRawData, raw);
        // shortcut: the host's own static TLS is index 0; the exe gets index 1 in a new 2-entry array for this thread only
        void** oldArr = (void**)(uintptr_t)__readfsdword(0x2C);
        void** arr = (void**)calloc(2, sizeof(void*));
        arr[0] = oldArr ? oldArr[0] : NULL;
        arr[1] = block;
        __writefsdword(0x2C, (DWORD)(uintptr_t)arr);
        DWORD old;
        VirtualProtect((void*)(uintptr_t)td->AddressOfIndex, 4, PAGE_READWRITE, &old);
        *(DWORD*)(uintptr_t)td->AddressOfIndex = 1;
        DWORD* cb = (DWORD*)(uintptr_t)td->AddressOfCallBacks;
        int ncb = 0;
        while (cb && cb[ncb]) ncb++;
        Log("static TLS: %lu bytes at index 1, %d TLS callbacks (not run)\n", size, ncb);
    }
    return true;
}

typedef void* (__cdecl* InterpInit)(const char*);
typedef void* (__cdecl* AsmLoadFromFull)(void* image, const char* fname, int* status, int refonly);
typedef void* (__cdecl* ClassFromName)(void* image, const char* ns, const char* name);
typedef void* (__cdecl* MethodFromNameFlags)(void* klass, const char* name, int params, int flags);
typedef void* (__cdecl* RuntimeInvoke)(void* method, void* obj, void** params, void** exc);
typedef void(__cdecl* AddInternalCall)(const char* name, const void* fn);
typedef void* (__cdecl* ObjectNew)(void* domain, void* klass);

// ---- probe (docs/119 §9): other assemblies, unregistered vs stubbed ICs, service objects and yields, one GC ----
static const char* g_icNames[2048];
static int g_icCount, g_icHits;
static void __cdecl IcStubLog(int idx) {
    if (++g_icHits <= 40) Log("  IC-STUB called: %s\n", g_icNames[idx]);
}
// thunk: push idx; jmp IcStubEntry. Entry: [esp] = idx, [esp+4] = return into the mint trampoline (cdecl, caller cleans)
static __declspec(naked) void IcStubEntry() {
    __asm {
        call IcStubLog
        add esp, 4
        xor eax, eax
        xor edx, edx
        ret
    }
}

// Every "ScriptCore.<Class>::<Method>" string in the mapped exe's .rdata/.data is an IC name the providers register in
// the game (docs/62); register a logging stub that returns 0 for each. shortcut: returns 0 for every signature
// (float/double returns read an empty x87 stack); M1.3 replaces it with fail-loud stubs and hand-written ones.
static int RegisterStubs() {
    static const char pre[] = "ScriptCore.";
    u8* lo = (u8*)(uintptr_t)0x00F95000; u8* hi = (u8*)(uintptr_t)0x01234000;  // .rdata + .data
    u8* code = (u8*)VirtualAlloc(NULL, 2048 * 10, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    for (u8* p = lo; p < hi - 16 && g_icCount < 2048; p++) {
        if (memcmp(p, pre, 11) || (p > lo && p[-1] >= 0x20 && p[-1] < 0x7F)) continue;  // must start a string
        const char* s = (const char*)p;
        const char* sep = strstr(s, "::");
        size_t n = strnlen(s, 200);
        if (!sep || sep > s + n || n >= 200) continue;
        bool ok = true;
        for (size_t i = 0; i < n && ok; i++) ok = isalnum(p[i]) || p[i] == '.' || p[i] == '_' || p[i] == ':';
        if (!ok) continue;
        u8* t = code + g_icCount * 10;
        t[0] = 0x68; *(int*)(t + 1) = g_icCount;                                      // push idx
        t[5] = 0xE9; *(DWORD*)(t + 6) = (DWORD)(uintptr_t)IcStubEntry - (DWORD)(uintptr_t)(t + 10);  // jmp
        g_icNames[g_icCount] = s;
        ((AddInternalCall)0xE82550)(s, t);
        g_icCount++;
        p += n;
    }
    return g_icCount;
}

static void* Cls(void* img, const char* ns, const char* name) { return img ? ((ClassFromName)0xE6FA90)(img, ns, name) : NULL; }
static void* Meth(void* k, const char* name, int n) { return k ? ((MethodFromNameFlags)0xE70330)(k, name, n, 0) : NULL; }

// Invoke and name the exception class (MonoObject: vtable at +0, MonoVTable: klass at +0).
static void* Call(const char* what, void* m, void* obj, void** args) {
    if (!m) { Log("%s: method not found\n", what); return NULL; }
    void* exc = NULL;
    void* r = ((RuntimeInvoke)0xEA1090)(m, obj, args, &exc);
    const char* en = "none";
    if (exc) {
        void* corlib = *(void**)(uintptr_t)0x1220E40;
        static const char* names[] = {"EntryPointNotFoundException", "MissingMethodException", "NotSupportedException", "NullReferenceException",
                                      "TypeInitializationException", "InvalidCastException", "Exception", "ArgumentException"};
        void* k = **(void***)exc;
        en = "other";
        for (const char* n : names) if (Cls(corlib, "System", n) == k) { en = n; break; }
    }
    Log("%s -> ret %p, exception %p (%s)\n", what, r, exc, en);
    return exc ? NULL : (r ? r : (void*)1);
}

static void* g_rootObj;  // in the host image's .data: MEM_IMAGE + writable, so Boehm scans it (docs/120 §1.2)

static void* Served(const char* name) {
    for (int j = 0; j < g_nServed; j++) if (!_stricmp(g_served[j], name)) return g_servedImg[j];
    return NULL;
}

static int Probe(void* domain, void* scImg) {
    void* corlib = *(void**)(uintptr_t)0x1220E40;
    // P1: the other assemblies, dependency order; references already loaded on demand through the detour are skipped
    static const char* order[] = {"SimIFace.dll", "System.Xml.dll", "System.dll", "Sims3Metadata.dll", "UI.dll", "Sims3GameplaySystems.dll",
                                  "Sims3GameplayObjects.dll", "Sims3StoreObjects.dll"};
    void* imgs[8] = {};
    for (int i = 0; i < 8; i++) {
        bool served = false;
        for (int j = 0; j < g_nServed; j++) served |= !_stricmp(g_served[j], order[i]);
        if (served) { Log("P1 %s: already loaded through a reference\n", order[i]); continue; }
        int st = -1;
        DWORD t0 = GetTickCount();
        imgs[i] = LoadImageByName(order[i]);
        void* a = imgs[i] ? ((AsmLoadFromFull)0xE68290)(imgs[i], order[i], &st, 0) : NULL;
        Log("P1 %s: assembly %p status %d (%lu ms)\n", order[i], a, st, GetTickCount() - t0);
        if (!a) return 70;
    }
    void* sys = imgs[5] ? imgs[5] : Served("Sims3GameplaySystems.dll");
    void* autonomy = Cls(sys, "Sims3.Gameplay.Autonomy", "Autonomy");
    Log("P1 class Sims3.Gameplay.Autonomy.Autonomy %p\n", autonomy);

    // P2: an EA IC with no registration (ScriptCore.Random has no .cctor): expect a managed exception, not a fault
    void* rnd = Cls(scImg, "ScriptCore", "Random");
    Call("P2 unregistered ScriptCore.Random::Random_NextDoubleImpl", Meth(rnd, "Random_NextDoubleImpl", 0), NULL, NULL);

    // P3: logging stubs for every IC name in the exe, then one stubbed IC (runs ScriptCore.Simulator's .cctor first)
    Log("P3 registered %d IC stubs from the exe's name strings\n", RegisterStubs());
    Call("P3 stubbed ScriptCore.Simulator::Simulator_GetTickCountImpl", Meth(Cls(scImg, "ScriptCore", "Simulator"), "Simulator_GetTickCountImpl", 0), NULL, NULL);

    // P4: yields. Sims3.SimIFace.Simulator.Sleep without the ScriptCore service objects, then with ScriptCore.Simulator built
    void* sifImg = Served("SimIFace.dll");
    void* sif = Cls(sifImg, "Sims3.SimIFace", "Simulator");
    unsigned ticks = 1;
    void* a2[1] = {&ticks};
    void* scSim = Cls(scImg, "ScriptCore", "Simulator");
    void* obj = scSim ? ((ObjectNew)0xEA36F0)(domain, scSim) : NULL;
    Call("P4 new ScriptCore.Simulator()", Meth(scSim, ".ctor", 0), obj, NULL);
    Call("P4 Sims3.SimIFace.Simulator.Sleep(1) outside a task", Meth(sif, "Sleep", 1), NULL, a2);

    // P5: one full collection. Object A is referenced only from host .data, object B only from CRT heap (hidden)
    void* objClass = *(void**)(uintptr_t)(0x1220E40 + 4);
    g_rootObj = ((ObjectNew)0xEA36F0)(domain, objClass);
    DWORD* heapCell = (DWORD*)malloc(4);
    *heapCell = (DWORD)(uintptr_t)((ObjectNew)0xEA36F0)(domain, objClass) ^ 0x5A5A5A5A;
    DWORD vtA = *(DWORD*)g_rootObj, vtB = *(DWORD*)(uintptr_t)(*heapCell ^ 0x5A5A5A5A);
    void* gc = Cls(corlib, "System", "GC");
    bool f = false;
    void* a3[1] = {&f};
    void* m0 = Call("P5 GC.GetTotalMemory(false) before", Meth(gc, "GetTotalMemory", 1), NULL, a3);
    if (m0 && m0 != (void*)1) Log("  heap in use %lld bytes\n", *(long long*)((u8*)m0 + 4));
    for (int i = 0; i < 20000; i++) ((ObjectNew)0xEA36F0)(domain, objClass);  // garbage
    DWORD t0 = GetTickCount();
    Call("P5 GC.Collect()", Meth(gc, "Collect", 0), NULL, NULL);
    Log("  collect took %lu ms\n", GetTickCount() - t0);
    void* m1 = Call("P5 GC.GetTotalMemory(false) after", Meth(gc, "GetTotalMemory", 1), NULL, a3);
    if (m1 && m1 != (void*)1) Log("  heap in use %lld bytes\n", *(long long*)((u8*)m1 + 4));
    DWORD* b = (DWORD*)(uintptr_t)(*heapCell ^ 0x5A5A5A5A);
    Log("P5 object A (host .data root) first word %08lX -> %08lX; object B (CRT heap only) %08lX -> %08lX\n", vtA, *(DWORD*)g_rootObj, vtB, *b);
    Log("P5 %s; %s\n", *(DWORD*)g_rootObj == vtA ? "A kept" : "A LOST", *b == vtB ? "B still intact (not reclaimed or not reused)" : "B reclaimed");
    Log("IC stub calls: %d\n", g_icHits);
    return 0;
}

static int Run(const wchar_t* exe) {
    // MSVCR80/MSVCP80 are side-by-side assemblies: activate the exe's own manifest (resource 1) for the import resolution
    ACTCTXW ac = {sizeof(ac)};
    ac.dwFlags = ACTCTX_FLAG_RESOURCE_NAME_VALID;
    ac.lpSource = exe;
    ac.lpResourceName = MAKEINTRESOURCEW(1);
    HANDLE actx = CreateActCtxW(&ac);
    ULONG_PTR cookie = 0;
    if (actx == INVALID_HANDLE_VALUE || !ActivateActCtx(actx, &cookie)) Log("warning: activation context failed (err %lu)\n", GetLastError());
    if (!VirtualFree((void*)(uintptr_t)IMG_LO, 0, MEM_RELEASE)) Log("warning: no reservation to release (err %lu)\n", GetLastError());
    HMODULE h = LoadLibraryExW(exe, NULL, LOAD_WITH_ALTERED_SEARCH_PATH);
    if (!h) { Log("STEP 1 FAIL: LoadLibraryExW err %lu\n", GetLastError()); return 10; }
    if (!CheckImage(h)) return 11;
    Log("IAT [0xF95140] after LoadLibraryExW = %08lX (GetModuleFileNameW)\n", *(DWORD*)(uintptr_t)0xF95140);
    if (!ResolveImports(h)) { Log("STEP 1 FAIL: imports\n"); return 12; }
    Log("STEP 1 OK: exe mapped as image, imports resolved, entry point not run\n");

    static const struct { DWORD at; const void* to; } patches[] = {
        {0xD70A10, (const void*)GMalloc}, {0xD70A30, (const void*)GMalloc0}, {0xD70A60, (const void*)GFree},
        {0xD70A80, (const void*)GStrdup}, {0xD71860, (const void*)GRealloc},
        {0x4E69D0, (const void*)EaAlloc}, {0x4E5920, (const void*)EaFree}, {0x4E6A70, (const void*)EaRealloc},
        {0xD6FCB0, (const void*)LoadImageByName}, {0xD6FC40, (const void*)ConfigPath},
    };
    for (auto& p : patches)
        if (!Jmp(p.at, p.to)) { Log("STEP 2 FAIL: patch 0x%08lX\n", p.at); return 20; }
    Log("STEP 2 OK: eglib g_malloc/g_malloc0/g_free/g_strdup/g_realloc and GeneralAllocator alloc/free/realloc -> host CRT\n");
    Log("STEP 3 OK: image loader 0xD6FCB0 and config path 0xD6FC40 detoured (assemblies from %s)\n", g_asmDir);

    void* domain = ((InterpInit)0xE5A680)("MonoEngine");
    void* corlib = *(void**)(uintptr_t)0x1220E40;          // mono_defaults.corlib
    void* objClass = *(void**)(uintptr_t)(0x1220E40 + 4);  // mono_defaults.object_class
    Log("mono_interp_init -> domain %p, corlib image %p, object_class %p\n", domain, corlib, objClass);
    if (!domain || !corlib || !objClass) { Log("STEP 4 FAIL\n"); return 40; }
    Log("STEP 4 OK: root domain with corlib\n");

    int status = -1;
    void* img = LoadImageByName("ScriptCore.dll");
    void* asmb = img ? ((AsmLoadFromFull)0xE68290)(img, "ScriptCore.dll", &status, 0) : NULL;
    Log("ScriptCore image %p assembly %p status %d\n", img, asmb, status);
    if (!asmb) { Log("STEP 5 FAIL: ScriptCore assembly\n"); return 50; }
    void* klass = ((ClassFromName)0xE6FA90)(img, "ScriptCore", "Route");
    void* method = klass ? ((MethodFromNameFlags)0xE70330)(klass, "GetNumPointsForZeroToDiameterApprox", 2, 0) : NULL;
    Log("class ScriptCore.Route %p, method GetNumPointsForZeroToDiameterApprox %p\n", klass, method);
    if (!method) { Log("STEP 5 FAIL: method lookup\n"); return 51; }
    Log("STEP 5 OK: ScriptCore loaded, static method resolved\n");
    // (diameter, spacing) -> uint: (100, 1) = 7920 (10000 / 1.262586), (1, 0) = 1; checks that the body really ran
    static const float cases[2][3] = {{100.0f, 1.0f, 7920.0f}, {1.0f, 0.0f, 1.0f}};
    for (auto& t : cases) {
        float a = t[0], b = t[1];
        void* args[2] = {&a, &b};
        void* exc = NULL;
        void* ret = ((RuntimeInvoke)0xEA1090)(method, NULL, args, &exc);
        DWORD* o = (DWORD*)ret;
        Log("invoke(%g, %g) -> boxed %p, exception %p", a, b, ret, exc);
        if (o) Log(", object words %08lX %08lX %08lX %08lX", o[0], o[1], o[2], o[3]);
        Log("\n");
        // the boxed value sits at +4: this build's MonoObject header is the vtable pointer only (no sync word)
        if (!ret || exc || o[1] != (DWORD)t[2]) { Log("STEP 6 FAIL: expected %u\n", (unsigned)t[2]); return 60; }
    }
    Log("STEP 6 OK: managed static method ran in the offline host with the expected results\n");
    return g_probe ? Probe(domain, img) : 0;
}

int wmain(int argc, wchar_t** argv) {
    if (argc < 3) { printf("usage: monohost <TS3W.exe copy> <assembly folder>\n"); return 1; }
    if (!GetEnvironmentVariableA("MONOHOST_CHILD", NULL, 0)) return RunChild();
    WideCharToMultiByte(CP_ACP, 0, argv[2], -1, g_asmDir, MAX_PATH, NULL, NULL);
    g_probe = argc > 3 && !wcscmp(argv[3], L"probe");
    char logPath[MAX_PATH];
    GetModuleFileNameA(NULL, logPath, MAX_PATH);
    strcat_s(logPath, ".log");
    fopen_s(&g_log, logPath, "w");
    AddVectoredExceptionHandler(1, Veh);
    SetUnhandledExceptionFilter(Unhandled);
    int rc = Run(argv[1]);
    Log("exit %d\n", rc);
    if (g_log) fclose(g_log);
    TerminateProcess(GetCurrentProcess(), rc);  // no teardown of the mapped game
    return rc;
}
