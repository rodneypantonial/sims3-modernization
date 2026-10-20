// monohost: M1.1 go/no-go for the Mono offline host (docs/119 §4, §8).
// Loads a COPY of the Steam 1.67 TS3W.exe at 0x400000 as an image (LoadLibraryExW, no WinMain, no CRT init of the exe),
// redirects eglib's allocator thunks to our CRT, serves assemblies from a folder through a detour of EA's image loader
// 0xD6FCB0, calls mono_interp_init("MonoEngine"), checks corlib, loads ScriptCore and invokes one pure static method.
// Usage: monohost.exe <path to TS3W.exe copy> <folder with mscorlib.dll, ScriptCore.dll, ...> [probe | m13 <hostdata> [lenient]]
// "probe" adds the pre-M1.2 checks P1-P5 of docs/119 §9 (other assemblies, IC stubs, service object + Sleep, one GC).
// "m13" runs M1.2 + M1.3 (docs/119 §10): all 10 assemblies, typed fail-loud IC stubs, the SetData service objects and a
// .cctor sweep (CSV next to the exe); <hostdata> = `node tools/managed-callgraph.ts hostdata` output; "lenient" makes
// every non-struct stub return a typed zero instead of throwing.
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
static char g_served[16][64];       // assembly files the image detour has served (references load them on demand)
static void* g_servedImg[16];
static int g_nServed, g_cacheHits;
static int g_mode;                  // 0 = M1.1, 1 = probe (docs/119 §9), 2 = m13 (M1.2 + M1.3, docs/119 §10)
static char g_hostdata[MAX_PATH];   // m13: tools/managed-callgraph.ts hostdata output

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
    // name -> image cache, like the game's image map check in 0xD79C60: GAC-path reference loads reuse the loaded image
    for (int j = 0; j < g_nServed; j++)
        if (!_stricmp(g_served[j], base)) {  // no addref, like 0xD79C60; first word = MonoImage.ref_count (stock 1.2.3 layout)
            g_cacheHits++;
            Log("image request '%s' -> cached %s image %p (first word %d)\n", path, base, g_servedImg[j], *(int*)g_servedImg[j]);
            return g_servedImg[j];
        }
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

// ---- IC stubs (docs/119 §9.1, §10): one per exe name string, fail loud by default ----
typedef void* (__cdecl* ExcNotImpl)(const char* msg);  // mono_get_exception_not_implemented 0xE77360 (exception.c order)
typedef void(__cdecl* RaiseExc)(void* exc);            // mono_raise_exception 0xEA18F0 -> ex_handler [0x1195B64] (interp longjmp)
static const char* g_icNames[2048];
static char g_icKind[2048];       // return kind from hostdata: v void, i 32-bit, l 64-bit, f float, d double, s struct, 0 unknown
static char g_icAllow[2048];      // allow-list: 1 = typed zero, 2 = host tick
static int g_icCalls[2048];
static int g_icCount, g_icHits;
static bool g_lenient;            // sweep mode: every non-struct stub returns a typed zero instead of throwing
static long long g_tick, g_ret64; // host tick for Simulator_GetTickCountImpl; 64-bit return slot for the entry
static int g_step[16], g_nStep;   // stubs hit during the current step (attribution for services and the .cctor sweep)
static const char* g_rets[4096]; static char g_retKinds[4096]; static int g_nRets;  // hostdata "R" lines

static int __cdecl IcStub(int idx) {
    g_icHits++;
    if (g_icCalls[idx]++ == 0) Log("  IC-STUB first call: %s [%c]\n", g_icNames[idx], g_icKind[idx] ? g_icKind[idx] : '?');
    bool dup = false;
    for (int i = 0; i < g_nStep; i++) dup |= g_step[i] == idx;
    if (!dup && g_nStep < 16) g_step[g_nStep++] = idx;
    char k = g_icKind[idx];
    if (g_icAllow[idx] == 2) { g_ret64 = g_tick; return 3; }
    if (g_icAllow[idx] == 1 || (g_lenient && k && k != 's')) return k == 'f' || k == 'd' ? 2 : 1;
    char msg[256];
    _snprintf_s(msg, sizeof(msg), _TRUNCATE, "monohost stub: %s", g_icNames[idx]);
    ((RaiseExc)0xEA18F0)(((ExcNotImpl)0xE77360)(msg));  // longjmps back into the interpreter; does not return
    return 1;
}
// thunk: push idx; jmp IcStubEntry. Entry: [esp] = idx, [esp+4] = return into the mint trampoline (cdecl, caller cleans).
// IcStub's answer: 1 = zero in edx:eax, 2 = 0.0 on the x87 stack (float/double ICs), 3 = g_ret64 in edx:eax.
static __declspec(naked) void IcStubEntry() {
    __asm {
        call IcStub
        add esp, 4
        cmp eax, 2
        jne notfp
        fldz
        xor eax, eax
        xor edx, edx
        ret
    notfp:
        cmp eax, 3
        jne zero
        mov eax, dword ptr [g_ret64]
        mov edx, dword ptr [g_ret64 + 4]
        ret
    zero:
        xor eax, eax
        xor edx, edx
        ret
    }
}

static char KindOf(const char* name) {
    for (int i = 0; i < g_nRets; i++) if (!strcmp(g_rets[i], name)) return g_retKinds[i];
    return 0;
}

// Every "ScriptCore.<Class>::<Method>" string in the mapped exe's .rdata/.data is an IC name the providers register in
// the game (docs/62); register a stub for each, typed by the managed return type (hostdata). The 164 game externs
// without an exe name stay unregistered, as in the game (EntryPointNotFoundException at the call).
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
        g_icKind[g_icCount] = KindOf(s);
        if (strstr(s, "::Simulator_GetCurrentTaskImpl")) g_icAllow[g_icCount] = 1;  // no running task
        if (strstr(s, "::Simulator_GetTickCountImpl")) g_icAllow[g_icCount] = 2;
        ((AddInternalCall)0xE82550)(s, t);
        g_icCount++;
        p += n;
    }
    return g_icCount;
}

static void* Cls(void* img, const char* ns, const char* name) { return img ? ((ClassFromName)0xE6FA90)(img, ns, name) : NULL; }
static void* Meth(void* k, const char* name, int n) { return k ? ((MethodFromNameFlags)0xE70330)(k, name, n, 0) : NULL; }

static void Describe(void* exc, char* type, char* msg, void** inner);
// Invoke and name the exception (type and message through managed calls).
static void* Call(const char* what, void* m, void* obj, void** args) {
    if (!m) { Log("%s: method not found\n", what); return NULL; }
    void* exc = NULL;
    void* r = ((RuntimeInvoke)0xEA1090)(m, obj, args, &exc);
    char t[128] = "none", msg[256] = "";
    void* in = NULL;
    if (exc) Describe(exc, t, msg, &in);
    Log("%s -> ret %p, exception %p (%s%s%s)\n", what, r, exc, t, exc ? ": " : "", msg);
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

// ---- M1.2 + M1.3 (docs/119 §10): all assemblies, service objects, typed fail-loud stubs, .cctor sweep ----
typedef void* (__cdecl* ClassGetFull)(void* image, DWORD token, void* ctx);  // mono_class_get_full 0xE6F840 (tail of 0xE6FA90)
static void* g_services[64];  // host .data, so Boehm keeps them (docs/120); the AppDomain holds them too
static const char* g_cAsm[12000]; static int g_cRow[12000]; static const char* g_cName[12000]; static int g_nC;

static void* SafeInvoke(void* m, void* obj, void** args, void** exc, DWORD* code) {
    __try { return ((RuntimeInvoke)0xEA1090)(m, obj, args, exc); }
    __except (*code = GetExceptionCode(), EXCEPTION_EXECUTE_HANDLER) { return NULL; }
}

// MonoString in this build: vtable +0, length +4, UTF-16 +8 (no sync word, §8 step 6)
static void Narrow(void* s, char* out, int n) {
    out[0] = 0;
    if (!s) return;
    int len = *(int*)((u8*)s + 4), i = 0;
    const wchar_t* w = (const wchar_t*)((u8*)s + 8);
    for (; i < len && i < n - 1; i++) out[i] = w[i] < 0x80 && w[i] >= 0x20 ? (char)w[i] : ' ';
    out[i] = 0;
}
static void* Inv0(void* m, void* obj) {
    void* exc = NULL; DWORD code = 0;
    void* r = m ? SafeInvoke(m, obj, NULL, &exc, &code) : NULL;
    return exc || code ? NULL : r;
}
// "<type>" and "<message>" of a managed exception (GetType().FullName, Exception.Message, InnerException)
static void Describe(void* exc, char* type, char* msg, void** inner) {
    void* corlib = *(void**)(uintptr_t)0x1220E40;
    void* objClass = *(void**)(uintptr_t)(0x1220E40 + 4);
    static void *getType, *fullName, *getMsg, *getInner;
    if (!getType) {
        getType = Meth(objClass, "GetType", 0);
        fullName = Meth(Cls(corlib, "System", "MonoType"), "get_FullName", 0);
        void* ex = Cls(corlib, "System", "Exception");
        getMsg = Meth(ex, "get_Message", 0);
        getInner = Meth(ex, "get_InnerException", 0);
    }
    Narrow(Inv0(fullName, Inv0(getType, exc)), type, 120);
    Narrow(Inv0(getMsg, exc), msg, 200);
    for (char* c = msg; *c; c++) if (*c == ',' || *c == '"') *c = ' ';
    *inner = Inv0(getInner, exc);
}

static bool LoadHostdata() {
    FILE* f = NULL;
    if (fopen_s(&f, g_hostdata, "rb") || !f) { Log("cannot open hostdata %s\n", g_hostdata); return false; }
    char line[512];
    while (fgets(line, sizeof(line), f)) {
        line[strcspn(line, "\r\n")] = 0;
        char a[8], b[256], c[384];
        if (line[0] == 'R' && sscanf_s(line, "R %7s %255s %383s", a, 8, b, 256, c, 384) == 3 && g_nRets < 4096) { g_retKinds[g_nRets] = a[0]; g_rets[g_nRets++] = _strdup(c); }
        int row;
        if (line[0] == 'C' && sscanf_s(line, "C %255s %d %383s", b, 256, &row, c, 384) == 3 && g_nC < 12000) { g_cAsm[g_nC] = _strdup(b); g_cRow[g_nC] = row; g_cName[g_nC++] = _strdup(c); }
    }
    fclose(f);
    Log("hostdata: %d extern return types, %d .cctor types\n", g_nRets, g_nC);
    return g_nRets && g_nC;
}

static int M13(void* domain) {
    void* corlib = *(void**)(uintptr_t)0x1220E40;
    if (!LoadHostdata()) return 100;
    int n = RegisterStubs(), kinds[128] = {}, unknown = 0;
    for (int i = 0; i < n; i++) { kinds[(u8)g_icKind[i]]++; if (!g_icKind[i]) { unknown++; Log("  stub without a managed extern: %s\n", g_icNames[i]); } }
    Log("M1.3 stubs: %d registered (void %d, int/ref %d, int64 %d, float %d, double %d, struct %d, unknown %d); mode %s\n", n, kinds['v'], kinds['i'], kinds['l'], kinds['f'],
        kinds['d'], kinds['s'], unknown, g_lenient ? "lenient (non-struct stubs return typed zeros)" : "strict (fail loud)");

    // M1.2 a: the 10 assemblies; references already served on demand are not opened again (image cache)
    static const char* files[] = {"mscorlib.dll", "ScriptCore.dll", "SimIFace.dll", "System.Xml.dll", "System.dll", "Sims3Metadata.dll", "UI.dll",
                                  "Sims3GameplaySystems.dll", "Sims3GameplayObjects.dll", "Sims3StoreObjects.dll"};
    for (const char* fn : files) {
        if (Served(fn)) { Log("M1.2 %s: already loaded\n", fn); continue; }
        int st = -1;
        void* img = LoadImageByName(fn);
        void* a = img ? ((AsmLoadFromFull)0xE68290)(img, fn, &st, 0) : NULL;
        Log("M1.2 %s: image %p assembly %p status %d\n", fn, img, a, st);
        if (!a) return 101;
    }
    int firstC[10] = {};
    for (int i = g_nC - 1; i >= 0; i--) for (int j = 0; j < 10; j++) if (!_stricmp(g_cAsm[i], files[j])) firstC[j] = i + 1;
    for (int j = 0; j < 10; j++) {
        void* k = firstC[j] ? ((ClassGetFull)0xE6F840)(Served(files[j]), 0x02000000 | g_cRow[firstC[j] - 1], NULL) : NULL;
        if (firstC[j]) Log("M1.2 %s: token 0x%08X -> class %p (%s)\n", files[j], 0x02000000 | g_cRow[firstC[j] - 1], k, g_cName[firstC[j] - 1]);
    }
    Log("M1.2 images: %d distinct served, %d cache hits (GAC-path and repeat requests)\n", g_nServed, g_cacheHits);

    // M1.3 a: stub behaviour on one double IC: strict -> NotImplementedException with the name; lenient -> 0.0 from x87
    void* scImg = Served("ScriptCore.dll");
    void* nd = Meth(Cls(scImg, "ScriptCore", "Random"), "Random_NextDoubleImpl", 0);
    bool keep = g_lenient;
    for (int pass = 0; pass < 2; pass++) {
        g_lenient = pass == 1;
        void* exc = NULL; DWORD code = 0;
        void* r = SafeInvoke(nd, NULL, NULL, &exc, &code);
        char t[128] = "", m[256] = ""; void* in = NULL;
        if (exc) Describe(exc, t, m, &in);
        Log("M1.3 Random_NextDoubleImpl %s: ret %p, exception %s '%s', fault 0x%lX\n", pass ? "lenient" : "strict", r, t, m, code);
        if (r) Log("  boxed double %g\n", *(double*)((u8*)r + 4));
    }
    g_lenient = keep;

    // M1.2 b: the ScriptCore service objects that register themselves with AppDomain.SetData in their .ctor (§9.4).
    // UTFConnector* twins skipped (no exe class names, unnamed ICs); .cctor-registered ones (EventQueueInitializer, StopWatch,
    // RouteManager, Swarm) run in the sweep.
    static const char* svc[] = {"Simulator", "Queries", "SocialFeatures", "EATrace", "Animation", "World", "UIManager", "CacheManager", "ProfilerUtils",
                                "DeviceConfig", "CommandSystem", "NameGuidMapService", "LookAtMgr", "Slots", "CTProductModularObject",
                                "LocalizedStringService", "CASUtils", "ThumbnailManager", "GameUtils", "DownloadContent", "Audio", "Reflection",
                                "EAText", "UserToolUtils", "Random", "LoadSaveManager", "SACS", "Objects", "DebugDraw", "CameraController",
                                "WeatherControl", "VideoRecorder", "DataFactory", "AutomationUtils", "OnlineFeatures", "Sims3.SimIFace.Automation"};
    int ok = 0, i = 0;
    for (const char* s : svc) {
        bool sif = !strncmp(s, "Sims3.", 6);
        void* k = sif ? Cls(Served("SimIFace.dll"), "Sims3.SimIFace", "Automation") : Cls(scImg, "ScriptCore", s);
        void* obj = k ? ((ObjectNew)0xEA36F0)(domain, k) : NULL;
        g_services[i++] = obj;
        g_nStep = 0;
        void* exc = NULL; DWORD code = 0;
        void* ctor = Meth(k, ".ctor", 0);
        if (ctor) SafeInvoke(ctor, obj, NULL, &exc, &code);
        char t[128] = "", m[256] = "", ics[512] = ""; void* in = NULL;
        if (exc) Describe(exc, t, m, &in);
        for (int j = 0; j < g_nStep; j++) { strcat_s(ics, " "); strcat_s(ics, g_icNames[g_step[j]] + 11); }
        bool good = obj && ctor && !exc && !code;
        ok += good;
        Log("M1.2 service %-24s %s%s%s%s\n", s, good ? "ok" : !ctor ? "NO .ctor()" : "FAILED ", t, exc ? ": " : "", m);
        if (g_nStep) Log("    stubs:%s\n", ics);
    }
    Log("M1.2 services: %d of %d constructed without an exception\n", ok, i);

    // M1.2 c: SimIFace wrappers now reach the stubs instead of a null service
    void* sif = Cls(Served("SimIFace.dll"), "Sims3.SimIFace", "Simulator");
    g_tick = 0x100000000LL + 1234;  // int64 allow-list stub: both halves must arrive
    void* r = Call("M1.3 ScriptCore.Simulator::Simulator_GetTickCountImpl (tick stub = 0x1_000004D2)", Meth(Cls(scImg, "ScriptCore", "Simulator"), "Simulator_GetTickCountImpl", 0), NULL, NULL);
    if (r && r != (void*)1) Log("  boxed long 0x%llX\n", *(long long*)((u8*)r + 4));
    unsigned ticks = 1;
    void* a1[1] = {&ticks};
    Call("M1.2 Sims3.SimIFace.Simulator.Sleep(1) outside a task", Meth(sif, "Sleep", 1), NULL, a1);
    Call("M1.2 Sims3.SimIFace.Simulator.GetUsedBytes()", Meth(sif, "GetUsedBytes", 0), NULL, NULL);

    // M1.3 b: .cctor sweep through RuntimeHelpers.RunClassConstructor (runs mono_runtime_class_init inside an IC, so a
    // throwing .cctor comes back as a managed TypeInitializationException, and a class already initialised is not re-run)
    void* rcc = Meth(Cls(corlib, "System.Runtime.CompilerServices", "RuntimeHelpers"), "RunClassConstructor", 1);
    void* probeK = Cls(scImg, "ScriptCore", "Simulator");
    int off = 0;
    for (int o = 4; o < 0x200 && !off; o += 4) if (*(void**)((u8*)probeK + o) == probeK && ((u8*)probeK)[o + 6] == 0x12) off = o;
    void* vk = Cls(Served("SimIFace.dll"), "Sims3.SimIFace", "Vector3");
    Log("M1.3 MonoClass.byval_arg at +0x%X (class type byte 0x%02X, Vector3 0x%02X, Vector3 self %d)\n", off, off ? ((u8*)probeK)[off + 6] : 0,
        vk && off ? ((u8*)vk)[off + 6] : 0, vk && off ? *(void**)((u8*)vk + off) == vk : 0);
    if (!rcc || !off) return 102;
    char csvPath[MAX_PATH];
    GetModuleFileNameA(NULL, csvPath, MAX_PATH);
    strcat_s(csvPath, g_lenient ? ".sweep-lenient.csv" : ".sweep-strict.csv");
    FILE* csv = NULL;
    fopen_s(&csv, csvPath, "w");
    if (!csv) return 103;
    fprintf(csv, "type,assembly,result,exception,inner,inner_message,ics\n");
    int nOk = 0, nExc = 0, nFault = 0, nGeneric = 0, nIc = 0, hitsBefore = g_icHits;
    DWORD t0 = GetTickCount();
    for (int c = 0; c < g_nC; c++) {
        if (strchr(g_cName[c], '`')) { nGeneric++; continue; }  // open generic definitions: no class init
        void* k = ((ClassGetFull)0xE6F840)(Served(g_cAsm[c]), 0x02000000 | g_cRow[c], NULL);
        if (!k) { fprintf(csv, "%s,%s,noclass,,,,\n", g_cName[c], g_cAsm[c]); continue; }
        void* handle = (u8*)k + off;
        void* args[1] = {&handle};
        g_nStep = 0;
        void* exc = NULL; DWORD code = 0;
        SafeInvoke(rcc, NULL, args, &exc, &code);
        char t[128] = "", m[256] = "", it[128] = "", im[256] = "", ics[1024] = ""; void* in = NULL;
        if (exc) { Describe(exc, t, m, &in); if (in) { void* in2; Describe(in, it, im, &in2); } }
        for (int j = 0; j < g_nStep; j++) { if (j) strcat_s(ics, ";"); strcat_s(ics, g_icNames[g_step[j]]); }
        const char* res = code ? "fault" : exc ? "exception" : g_nStep ? "ok-stubs" : "ok";
        nOk += !code && !exc; nExc += exc != NULL; nFault += code != 0; nIc += g_nStep > 0;
        if (code) Log("M1.3 sweep FAULT 0x%08lX in %s\n", code, g_cName[c]);
        fprintf(csv, "%s,%s,%s,%s,%s,%s,%s\n", g_cName[c], g_cAsm[c], res, t, it, exc ? (in ? im : m) : "", ics);
        if (nFault > 20) { Log("M1.3 sweep: too many faults, stopped at %d\n", c); break; }
    }
    fclose(csv);
    Log("M1.3 sweep (%s): %d types, %d generic skipped, ok %d, exception %d, fault %d, reached a stub %d, stub calls %d, %lu ms -> %s\n",
        g_lenient ? "lenient" : "strict", g_nC, nGeneric, nOk, nExc, nFault, nIc, g_icHits - hitsBefore, GetTickCount() - t0, csvPath);
    int distinct = 0;
    for (int j = 0; j < g_icCount; j++) distinct += g_icCalls[j] > 0;
    Log("IC stubs called: %d distinct, %d calls in total\n", distinct, g_icHits);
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
    return g_mode == 1 ? Probe(domain, img) : g_mode == 2 ? M13(domain) : 0;
}

int wmain(int argc, wchar_t** argv) {
    if (argc < 3) { printf("usage: monohost <TS3W.exe copy> <assembly folder>\n"); return 1; }
    if (!GetEnvironmentVariableA("MONOHOST_CHILD", NULL, 0)) return RunChild();
    WideCharToMultiByte(CP_ACP, 0, argv[2], -1, g_asmDir, MAX_PATH, NULL, NULL);
    g_mode = argc > 3 && !wcscmp(argv[3], L"probe") ? 1 : argc > 4 && !wcscmp(argv[3], L"m13") ? 2 : 0;
    if (g_mode == 2) {
        WideCharToMultiByte(CP_ACP, 0, argv[4], -1, g_hostdata, MAX_PATH, NULL, NULL);
        g_lenient = argc > 5 && !wcscmp(argv[5], L"lenient");
    }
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
