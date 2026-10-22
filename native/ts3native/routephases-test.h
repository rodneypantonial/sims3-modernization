// --- [RouteJobPhases] (routephases.cpp, docs/150 §7): layout, worker-only stubs, owner interposition, self time without double
// counting, unwound frames. Included by selftest.cpp.
static void TestRouteJobPhases() {
    static_assert(offsetof(Ts3nCounters, rjpReady) == 0x36AC && offsetof(Ts3nCounters, rjpJobs) == 0x36BC &&
                  offsetof(Ts3nCounters, rjpN) == 0x36D4 && offsetof(Ts3nCounters, rjpUs) == 0x3788 &&
                  offsetof(Ts3nCounters, rjpMaxUs) == 0x383C && sizeof(Ts3nCounters) == 3666 * 4,
                  "counters v87 layout after v86 (docs/registry.md)");
    static_assert(sizeof(kRjpStubs) / sizeof(kRjpStubs[0]) == RJS_N && sizeof(kRjpSites) / sizeof(kRjpSites[0]) == RJS_N, "a stub per site");
    Ts3nCounters& k = ts3native_counters;
    memset(&k.rjpReady, 0, offsetof(Ts3nCounters, rjpMaxUs) + sizeof(k.rjpMaxUs) - offsetof(Ts3nCounters, rjpReady));
    if (!g_qpf.QuadPart) QueryPerformanceFrequency(&g_qpf);
    u8* code = (u8*)VirtualAlloc(NULL, 4096, MEM_COMMIT | MEM_RESERVE, PAGE_EXECUTE_READWRITE);
    assert(code);
    // inner: Lock_Acquire's prologue (push ebx; push ebp; push esi; mov esi,ecx), pops, mov eax,7; ret
    static const u8 kIn[] = {0x53, 0x55, 0x56, 0x8B, 0xF1, 0x5E, 0x5D, 0x5B, 0xB8, 0x07, 0x00, 0x00, 0x00, 0xC3};
    memcpy(code, kIn, sizeof(kIn));
    // outer: PathNodes_Insert's prologue (sub esp,8; push ebx; push ebp), call inner, pop ebp; pop ebx; add esp,8; ret
    u8* o = code + 64;
    static const u8 kOut[] = {0x83, 0xEC, 0x08, 0x53, 0x55, 0xE8, 0, 0, 0, 0, 0x5D, 0x5B, 0x83, 0xC4, 0x08, 0xC3};
    memcpy(o, kOut, sizeof(kOut));
    *(LONG*)(o + 6) = (LONG)(code - (o + 10));
    // owned: mov eax,9; ret (an owner's trampoline); the site's bytes are not World A*'s
    u8* w = code + 128;
    static const u8 kOwned[] = {0xB8, 0x09, 0x00, 0x00, 0x00, 0xC3};
    memcpy(w, kOwned, sizeof(kOwned));
    void* owner = w;
    assert(RjpInstallAt(RJS_LOCK, (DWORD)(uintptr_t)code, NULL));
    assert(RjpInstallAt(RJS_INSERT, (DWORD)(uintptr_t)o, NULL));
    assert(RjpInstallAt(RJS_WORLD, (DWORD)(uintptr_t)(code + 200), &owner) && owner == (void*)kRjpStubs[RJS_WORLD]);
    assert(!RjpInstallAt(RJS_CELL, (DWORD)(uintptr_t)(code + 200), NULL));  // other bytes, no owner: skipped
    typedef int(__cdecl * Fn)();
    const Fn outer = (Fn)o, owned = (Fn)owner;
    // no job: straight through, nothing counted
    assert(outer() == 7 && owned() == 9 && k.rjpN[0][RJP_INSERT] == 0 && k.rjpN[0][RJP_LOCK] == 0);
    // switch off (rjpReady 0): a job does not arm the stubs
    RjpJobBegin(0);
    assert(!g_rjpTid && outer() == 7 && k.rjpN[0][RJP_INSERT] == 0);
    RjpJobEnd(5);
    assert(k.rjpJobs[0] == 0);
    k.rjpReady = 1;
    // a job of kind 1: stubs, a nested pair of manual frames (outer 0 ms self, inner 20 ms), a host frame
    const LONGLONG t0 = RjpNow();
    RjpJobBegin(1);
    assert(g_rjpTid == GetCurrentThreadId());
    assert(outer() == 7 && owned() == 9 && t_rjp.n == 0);
    DWORD stk[4] = {};
    assert(RjpPush(RJP_PLAN, &stk[3], false) && RjpPush(RJP_CELL, &stk[1], false));
    Sleep(20);
    RjpPop(&stk[1]);
    RjpPop(&stk[3]);
    assert(RjpHostBegin(&stk[2]));
    Sleep(2);
    RjpHostEnd(&stk[2]);
    // unwound frame: a frame left at a deeper slot is dropped when a shallower one is pushed
    assert(RjpPush(RJP_POST, &stk[0], false) && RjpPush(RJP_WATER, &stk[2], false) && k.rjpDropped == 1 && t_rjp.n == 1);
    RjpPop(&stk[2]);
    const LONG us = RjpUs(RjpNow() - t0);
    RjpJobEnd(us);
    assert(!g_rjpTid && k.rjpJobs[1] == 1 && k.rjpJobUs[1] == us);
    assert(k.rjpN[1][RJP_INSERT] == 1 && k.rjpN[1][RJP_LOCK] == 1 && k.rjpN[1][RJP_WORLD] == 1 && k.rjpN[1][RJP_HOST] == 1 &&
           k.rjpN[1][RJP_PLAN] == 1 && k.rjpN[1][RJP_CELL] == 1 && k.rjpN[1][RJP_WATER] == 1 && k.rjpN[1][RJP_POST] == 0 &&
           k.rjpN[1][RJP_OTHER] == 1);
    assert(k.rjpUs[1][RJP_CELL] >= 15000 && k.rjpUs[1][RJP_PLAN] < k.rjpUs[1][RJP_CELL] && k.rjpUs[1][RJP_HOST] >= 1000);
    LONG sum = 0;
    for (int p = 0; p < RJP_N; p++) sum += k.rjpUs[1][p];
    assert(sum >= us - RJP_N && sum <= us);  // phases + other = the job; the nested 20 ms counted once (rounding per frame)
    for (int p = 0; p < RJP_N; p++) assert(k.rjpN[0][p] == 0 && k.rjpN[2][p] == 0);
    // after the job: straight through again
    assert(outer() == 7 && k.rjpN[1][RJP_INSERT] == 1);
    VirtualFree(code, 0, MEM_RELEASE);
    memset(&k.rjpReady, 0, offsetof(Ts3nCounters, rjpMaxUs) + sizeof(k.rjpMaxUs) - offsetof(Ts3nCounters, rjpReady));
    printf("route job phases: layout, worker-only stubs, owner interposition, self time and drops ok\n");
}
