// [CrashForensics] (docs/157 §11.7, default off): guarded sites and the crash dump. The ring core is crashfx.h. Included by
// ts3native.cpp after watchpt.cpp (reads replay.cpp / p4.cpp state for the dump).
//
// Guarded sites (probe-only detours: they read, count and log, then run the game's code unchanged):
//   0x5EE1E0 hash-map erase by iterator (thiscall, ret 0xC; [esp+8] = the node, its +0x10 object is released through vtable
//            slot 1 at 0x5EE23A): the audio thread's crash site of 2026-10-24 (0x5EE23C, object vtable 0). The guard reads the
//            node's object and its vtable and flags 0, unreadable or outside TS3W.exe .rdata. Prologue `mov edx,[esp+0Ch]` +
//            `push ebx` (5 bytes, no relative operand).
//   0x7B0A00 clears byte +0x48 of each 0x60-byte element of [ecx+0x30] (count [ecx+0x2C]): the main thread's crash site
//            (0x7B0A13 wrote to a gone array). The guard reads the first and last element byte. Its prologue `cmp [ecx+30h],0`
//            + `je 0x7B0A24` holds a rel8, so the trampoline is built by hand: cmp, `je 0x7B0A24` (rel32), `jmp 0x7B0A06`.
// A bad pointer is logged (first 16 per site) with the owner, the thread, the caller and the ring entry that holds the address,
// before the game uses it; then the game's code runs and faults as it would have.
//
// Crash dump: XcptLog (ts3native.cpp, [Crash] Log=1, the default) calls CfOnFault for an access violation outside ts3native
// (eip in TS3W.exe .text, first four only): fault and register addresses checked against the ring, the P5 state, the last 64 ring entries.

static const DWORD kCfEraseAt = 0x005EE1E0, kCfClrAt = 0x007B0A00;
static const u8 kCfErasePro[] = {0x8B, 0x54, 0x24, 0x0C, 0x53};        // mov edx,[esp+0Ch] ; push ebx
static const u8 kCfClrPro[] = {0x83, 0x79, 0x30, 0x00, 0x74, 0x1E};    // cmp dword ptr [ecx+30h],0 ; je 0x7B0A24
static DWORD g_cfVtLo, g_cfVtHi;     // TS3W.exe .rdata
static volatile LONG g_cfBadLogs[2], g_cfDumpN;

typedef DWORD*(__fastcall* CfEraseFn)(void* map, void*, DWORD* it, u8* node, DWORD* bucket);
typedef void(__fastcall* CfClrFn)(u8* self, void*);
static CfEraseFn g_cfEraseOrig;
static CfClrFn g_cfClrOrig;

static bool CfVtOk(DWORD vt) { return vt >= g_cfVtLo && vt < g_cfVtHi && !(vt & 3); }

// one guarded-site finding: count, ring lookup, first 16 logged
static void CfBad(int site, DWORD owner, DWORD holder, DWORD obj, DWORD vt, DWORD ret, const char* what) {
    Ts3nCounters& k = ts3native_counters;
    InterlockedIncrement(&k.cfBad[site]);
    char d1[200], d2[200];
    CfEnt e;
    const bool hit = CfFind(obj, &e) || CfFind(holder, &e);
    if (hit) InterlockedIncrement(&k.cfRingHit);
    if (InterlockedIncrement(&g_cfBadLogs[site]) > 16) return;
    CfDescribe(obj, d1, sizeof(d1));
    CfDescribe(holder, d2, sizeof(d2));
    Log("crash forensics: BAD %s at %s: owner 0x%08lX, holder 0x%08lX, pointer 0x%08lX (word 0x%08lX), thread %lu, caller 0x%08lX, "
        "g_rpUse holder %lu; pointer: %s; holder: %s",
        what, site ? "array clear 0x7B0A00" : "map erase 0x5EE1E0", owner, holder, obj, vt, GetCurrentThreadId(), ret, g_cfUseTid, d1, d2);
}

static DWORD* __fastcall CfEraseHook(void* map, void* edx, DWORD* it, u8* node, DWORD* bucket) {
    ts3native_counters.cfCalls[0]++;  // approximate: no lock prefix on the hot path
    DWORD obj = 0, vt = 0;
    bool bad = false;
    __try {
        obj = *(const DWORD*)(node + 0x10);
        if (obj) vt = *(const DWORD*)(uintptr_t)obj, bad = !CfVtOk(vt);
    } __except (EXCEPTION_EXECUTE_HANDLER) { bad = true; }
    if (bad) CfBad(0, (DWORD)(uintptr_t)map, (DWORD)(uintptr_t)node, obj, vt, (DWORD)(uintptr_t)_ReturnAddress(), "node object vtable");
    return g_cfEraseOrig(map, edx, it, node, bucket);
}

static void __fastcall CfClrHook(u8* self, void* edx) {
    ts3native_counters.cfCalls[1]++;
    DWORD arr = 0;
    LONG n = 0;
    bool bad = false;
    __try {
        arr = *(const DWORD*)(self + 0x30), n = *(const LONG*)(self + 0x2C);
        if (arr && n > 0) {
            const volatile u8* a = (const volatile u8*)(uintptr_t)arr;
            (void)a[0x48];
            (void)a[(DWORD)(n - 1) * 0x60 + 0x48];
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) { bad = true; }
    if (bad) CfBad(1, (DWORD)(uintptr_t)self, (DWORD)(uintptr_t)self, arr, (DWORD)n, (DWORD)(uintptr_t)_ReturnAddress(), "element array (word = count)");
    g_cfClrOrig(self, edx);
}

// the dump: one line of P5 state, the fault and register addresses against the ring, then the ring tail
static void CfOnFault(const EXCEPTION_POINTERS* x) {
    // TS3W.exe .text only: every run has 3 handled first-chance AVs at start-up in other modules (queue logs 2026-10-24)
    const DWORD eip = x->ContextRecord->Eip;
    if (!g_cfOn || eip < 0x00401000 || eip >= 0x00F95000 || InterlockedIncrement(&g_cfDumpN) > 4) return;
    Ts3nCounters& k = ts3native_counters;
    InterlockedIncrement(&k.cfDumps);
    const EXCEPTION_RECORD* r = x->ExceptionRecord;
    const CONTEXT* c = x->ContextRecord;
    const DWORD at = r->NumberParameters > 1 ? (DWORD)r->ExceptionInformation[1] : 0;
    char d[200];
    CfDescribe(at, d, sizeof(d));
    Log("crash forensics: DUMP access violation (%s 0x%08lX) at eip 0x%08lX thread %lu; P5 state: route job %s, g_rpPhase 0x%lX, "
        "g_rpUse holder %lu, RecsUnlocked %ld, held lot %08lX%08lX, replay head %lu tail %lu, P4 job armed %ld kind %d mode %d; "
        "heap check %s, bad frees %ld, guard hits %ld/%ld",
        r->NumberParameters > 0 && r->ExceptionInformation[0] ? "write" : "read", at, c->Eip, GetCurrentThreadId(),
        g_async.state == A_RUNNING ? "running" : "idle", g_rpPhase, g_cfUseTid, g_rpRecsUnlocked, (DWORD)(g_rpHoldKey >> 32),
        (DWORD)g_rpHoldKey, g_rpHead, g_rpTail, g_p4Job.armed, g_p4Job.kind, g_p4Job.mode, g_cfHeap ? "on" : "off", k.cfHeapBad,
        k.cfBad[0], k.cfBad[1]);
    Log("crash forensics: fault address 0x%08lX: %s", at, d);
    const struct { const char* n; DWORD v; } regs[] = {{"eax", c->Eax}, {"ebx", c->Ebx}, {"ecx", c->Ecx}, {"edx", c->Edx},
                                                       {"esi", c->Esi}, {"edi", c->Edi}, {"ebp", c->Ebp}};
    CfEnt e;
    for (const auto& g : regs)
        if (g.v >= 0x10000 && CfFind(g.v, &e)) {
            InterlockedIncrement(&k.cfRingHit);
            CfDescribe(g.v, d, sizeof(d));
            Log("crash forensics: %s 0x%08lX: %s", g.n, g.v, d);
        }
    if (at >= 0x10000 && CfFind(at, &e)) InterlockedIncrement(&k.cfRingHit);
    LARGE_INTEGER q;
    QueryPerformanceCounter(&q);
    const LONG top = g_cfSeq;
    Log("crash forensics: ring tail (last 64 of %ld events, newest first: seq tag addr size thread phase job age-ms)", top);
    for (LONG s = top; s > 0 && top - s < 64; s--) {
        const CfEnt& t = g_cfRing[(DWORD)(s - 1) & (kCfRing - 1)];
        if (t.seq != s) continue;
        Log("  %ld %s %08lX %lu %lu %lX %d %.1f", s, t.tag < CF_NTAGS ? kCfTag[t.tag] : "?", t.addr, t.size, t.tid, t.phase, t.job,
            g_cfQpf ? (double)(q.QuadPart - t.qpc) * 1000.0 / (double)g_cfQpf : -1.0);
    }
}

// TS3W.exe .rdata bounds from the loaded image (the vtables of its classes)
static void CfRdata() {
    const u8* base = (const u8*)GetModuleHandleW(NULL);
    const IMAGE_NT_HEADERS* nt = (const IMAGE_NT_HEADERS*)(base + ((const IMAGE_DOS_HEADER*)base)->e_lfanew);
    const IMAGE_SECTION_HEADER* s = IMAGE_FIRST_SECTION(nt);
    for (int i = 0; i < nt->FileHeader.NumberOfSections; i++, s++)
        if (!memcmp(s->Name, ".rdata", 6)) g_cfVtLo = (DWORD)(uintptr_t)(base + s->VirtualAddress), g_cfVtHi = g_cfVtLo + s->Misc.VirtualSize;
}

// 0x7B0A00: the stolen `je` is rel8, so InstallDetour cannot copy it; this trampoline re-encodes it
static CfClrFn CfClrTramp() {
    u8* t = (u8*)VirtualAlloc(NULL, 32, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    if (!t) return NULL;
    memcpy(t, kCfClrPro, 4);                                                  // cmp dword ptr [ecx+30h],0
    t[4] = 0x0F, t[5] = 0x84, *(LONG*)(t + 6) = (LONG)(0x007B0A24 - ((DWORD)(uintptr_t)t + 10));  // je 0x7B0A24
    t[10] = 0xE9, *(LONG*)(t + 11) = (LONG)(0x007B0A06 - ((DWORD)(uintptr_t)t + 15));            // jmp 0x7B0A06
    return (CfClrFn)t;
}
static bool CfJmp(DWORD at, const u8* pro, size_t len, void* hook) {
    if (!Matches((const void*)(uintptr_t)at, pro, len)) { Log("SKIP crash forensics guard at 0x%08lX: prologue differs", at); return false; }
    u8 j[8];
    memset(j, 0x90, sizeof(j));
    j[0] = 0xE9, *(LONG*)(j + 1) = (LONG)((DWORD)(uintptr_t)hook - (at + 5));
    return Write((void*)(uintptr_t)at, j, len);
}

static bool ApplyCrashForensics(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"CrashForensics", L"Enabled", 0, ini)) return false;
    Ts3nCounters& k = ts3native_counters;
    LARGE_INTEGER f;
    QueryPerformanceFrequency(&f);
    g_cfQpf = f.QuadPart;
    CfRdata();
    // heap layout: the game's Free entry or our [Alloc] detour in front of it (alloc.cpp); anything else owns the chunks
    if (GetPrivateProfileIntW(L"CrashForensics", L"HeapCheck", 1, ini))
        g_cfHeap = Matches((const void*)(uintptr_t)EA_FREE, kEaLockedPrologue, sizeof(kEaLockedPrologue)) || g_eaFreeOrig != NULL;
    g_cfOn = 1;
    k.cfReady = 1 | (g_cfHeap ? 8 : 0);
    if (GetPrivateProfileIntW(L"CrashForensics", L"Guards", 1, ini)) {
        g_cfEraseOrig = (CfEraseFn)InstallDetour("crash forensics map erase 0x5EE1E0 (check only)", kCfEraseAt, kCfErasePro, sizeof(kCfErasePro), (void*)CfEraseHook);
        if (g_cfEraseOrig) k.cfReady |= 2;
        CfClrFn t = Matches((const void*)(uintptr_t)kCfClrAt, kCfClrPro, sizeof(kCfClrPro)) ? CfClrTramp() : NULL;
        if (t) {
            g_cfClrOrig = t;
            if (CfJmp(kCfClrAt, kCfClrPro, sizeof(kCfClrPro), (void*)CfClrHook)) k.cfReady |= 4, Log("OK   detour crash forensics array clear 0x7B0A00 (check only)");
        } else Log("SKIP crash forensics guard at 0x7B0A00: prologue differs");
    }
    Log("crash forensics: on (docs/157 §11.7): ring %lu P5 heap events + g_rpUse holds, heap check %s, guards %s%s, .rdata 0x%08lX-0x%08lX",
        kCfRing, g_cfHeap ? "on" : "off (EA Free entry not the game's or ours)", k.cfReady & 2 ? "erase " : "", k.cfReady & 4 ? "clear" : "",
        g_cfVtLo, g_cfVtHi);
    return true;
}
