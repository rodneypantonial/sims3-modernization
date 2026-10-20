// Sim loop iteration hook (docs/51 §188, I-188-2). Included by ts3native.cpp before monothread.cpp (one translation unit).
//
// MonoScriptHost_Simulate 0xD81840 is not one frame. It is entered once through the vtable slot 0x108B6B0 and loops until
// the host's run flag host+0xC08 drops: the loop-back is `mov ecx,[esi+0xC08]; cmp ecx,1; je 0xD818C0` at 0xD81FF6
// [verified: bytes of the Steam 1.67 exe; the only backward jump to the loop head in 0xD81840-0xD82110; ledger lgTicks
// stayed 1 for a 10 min window on 2026-10-20]. So a hook on the slot (top of Simulate, return of Simulate) runs once per
// session, not per frame. This section retargets that je's rel32 to SlpThunk: the registered callbacks run on the sim
// thread at the end of every iteration that loops, then the jump goes on to the loop head. A run that leaves the loop
// (host stopping) returns through the normal epilogue, where the slot owners' return hooks still fire once.
// The written bytes 0xD82001-0xD82004 are outside the S3SS window 0xD81FC3-0xD81FE0 (docs/68 §4 #2; 30 bytes after it)
// and outside every other known plugin site in Simulate (docs/68 §1, #9). Installed at load, before the sim thread runs.
static const DWORD SLP_SITE = 0x00D81FF6, SLP_LOOP_TOP = 0x00D818C0;
static const u8 kSlpSite[11] = {0x8B, 0x8E, 0x08, 0x0C, 0x00, 0x00, 0x83, 0xF9, 0x01, 0x0F, 0x84};  // mov ecx,[esi+0xC08]; cmp ecx,1; je
typedef void(__cdecl* SlpFn)();
static SlpFn g_slpFns[4];
static volatile LONG g_slpN;
static DWORD g_slpBack;  // the je's original target (the loop head)
static LONG g_slpState;  // 0 not tried, 1 installed, -1 refused

static void __cdecl SlpRun() {
    for (LONG i = 0; i < g_slpN; i++) g_slpFns[i]();
}

// reached only when the je is taken (ZF set); every register and flag is kept for the loop head
static __declspec(naked) void SlpThunk() {
    __asm {
        pushad
        pushfd
        call SlpRun
        popfd
        popad
        jmp dword ptr [g_slpBack]
    }
}

// site = the 11 checked bytes, then the je's rel32 (game: SLP_SITE; selftest: a copy whose je points at its own loop head)
static bool SlpInstall(u8* site, DWORD wantTarget) {
    if (!Matches(site, kSlpSite, sizeof(kSlpSite))) return false;
    u8* rel = site + sizeof(kSlpSite);
    const DWORD target = (DWORD)(uintptr_t)(rel + 4) + (DWORD)*(const LONG*)rel;
    if (target != wantTarget) return false;
    g_slpBack = target;
    const LONG nrel = (LONG)((DWORD)(uintptr_t)SlpThunk - (DWORD)(uintptr_t)(rel + 4));
    return Write(rel, &nrel, 4);
}

// An end-of-iteration callback (sim thread). The first call patches the site; false = not hooked (the log says why).
static bool SimLoopAdd(SlpFn fn, const char* who, u8* site = (u8*)(uintptr_t)SLP_SITE, DWORD wantTarget = SLP_LOOP_TOP) {
    if (!g_slpState) {
        g_slpState = SlpInstall(site, wantTarget) ? 1 : -1;
        if (g_slpState > 0) Log("OK   sim loop: je at 0x%08X -> SlpThunk, then 0x%08X (every Simulate iteration)", (DWORD)(uintptr_t)(site + 9), wantTarget);
        else Log("SKIP sim loop: bytes at 0x%08X differ (not the Steam 1.67 Simulate loop-back), nothing written", (DWORD)(uintptr_t)site);
    }
    if (g_slpState < 0 || g_slpN >= 4) { Log("SKIP sim loop: %s not added", who); return false; }
    g_slpFns[g_slpN] = fn;
    InterlockedIncrement(&g_slpN);
    Log("OK   sim loop: %s runs at the end of every Simulate iteration", who);
    return true;
}
