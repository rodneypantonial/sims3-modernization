// TestClSliced (docs/384 §13 sliced page-in core, clouded-sliced.inl; docs/370 §113 stubs, clouded-stubs.inl). Included by
// selftest.cpp, called from TestClouded. Real fibers on the selftest thread with a fake "EA" body that calls the proxied kinds.
#ifndef TS3A_TABLE
static int g_tslOrder[64], g_tslN;
static int g_tslBody;  // 0 normal, 1 fault
static DWORD g_tslSpinUs;
static DWORD g_tslGot[16];
static int g_tslGotN;
static void TslSpin(DWORD us) {
    const LONGLONG t = ClQpc();
    while (ClUs(ClQpc() - t) < us) YieldProcessor();
}
static DWORD TslServe(int kind, const DWORD* a) {
    if (g_tslN < 64) g_tslOrder[g_tslN++] = kind;
    assert(!ClSlOnFiber() && GetCurrentFiber() == g_clSlc.main);  // served on the main fiber, never on ours
    if (kind == CL_SL_CREATE || kind == CL_SL_BEGIN || kind == CL_SL_END) TslSpin(g_tslSpinUs);
    return kind == CL_SL_CREATE ? a[3] + 100 : kind * 10;  // create: id lo + 100
}
static const int kTslCreates = 4, kTslDestroys = 2;
static void TslBody() {  // as EA's 0xC70320: begin, (create, progress) x N, drain, tail destroys
    assert(ClSlOnFiber());
    if (g_tslBody == 1) *(volatile int*)0 = 1;  // a hardware fault in this module: ClFault handles it
    DWORD v[12] = {};
    g_tslGot[g_tslGotN++] = ClSlCall(CL_SL_BEGIN, v, 3);
    for (int i = 0; i < kTslCreates; i++) {
        v[3] = (DWORD)i;
        g_tslGot[g_tslGotN++] = ClSlCall(CL_SL_CREATE, v, 12);
        ClSlCall(CL_SL_PROGRESS, NULL, 0);
    }
    g_tslGot[g_tslGotN++] = ClSlCall(CL_SL_END, v, 3);
    for (int i = 0; i < kTslDestroys; i++) ClSlCall(CL_SL_DESTROY, v, 3);
}
static int TslRunAll(DWORD budgetUs) {  // slices until done
    int slices = 0;
    while (!ClSlRun(budgetUs)) assert(++slices < 100);
    ClSlEnd();
    return slices + 1;
}
static DWORD g_tslVtCalls;
static DWORD __fastcall TslSlot30(DWORD self, DWORD, DWORD a) { return g_tslVtCalls++, self + a; }
static void TestClSliced() {
    // pure: a begin or drain cuts before itself only after work in this slice; budget 0 (flush) never cuts
    assert(ClSlCutBefore(CL_SL_BEGIN, true, 8000) == 1 && ClSlCutBefore(CL_SL_END, true, 8000) == 1 && ClSlCutBefore(CL_SL_BEGIN, false, 8000) == 0);
    assert(ClSlCutBefore(CL_SL_CREATE, true, 8000) == 0 && ClSlCutBefore(CL_SL_END, true, 0) == 0);
    assert(ClSlCutAfter(CL_SL_CREATE, 8000, 8000) == 1 && ClSlCutAfter(CL_SL_CREATE, 7999, 8000) == 0 && ClSlCutAfter(CL_SL_CREATE, 99999, 0) == 0);
    assert(ClSlCutAfter(CL_SL_PROGRESS, 99999, 1) == 0 && ClSlCutAfter(CL_SL_DESTROY, 99999, 1) == 0 && ClSlCutAfter(CL_SL_LOT30, 99999, 1) == 0);
    assert(ClSlCutAfter(CL_SL_BEGIN, 9000, 8000) == 1 && ClSlCutAfter(CL_SL_END, 9000, 8000) == 1);
    // lot+0xD0 between slices: the recursion count on this thread is left whole and entered again
    {
        CRITICAL_SECTION cs;
        InitializeCriticalSection(&cs);
        assert(ClSlCsLeaveAll(&cs) == 0);  // not ours: nothing left
        EnterCriticalSection(&cs), EnterCriticalSection(&cs), EnterCriticalSection(&cs);
        const LONG n = ClSlCsLeaveAll(&cs);
        assert(n == 3 && cs.RecursionCount == 0 && cs.OwningThread == NULL);
        ClSlCsEnterN(&cs, n);
        assert(cs.RecursionCount == 3 && (DWORD)(uintptr_t)cs.OwningThread == GetCurrentThreadId());
        assert(ClSlCsLeaveAll(&cs) == 3);
        DeleteCriticalSection(&cs);
    }
    assert(!ClSlOnFiber());  // no fiber yet: every proxy passes through
    // one call (budget 0 = flush): one slice, order begin, (create, progress) x N, drain, destroys
    const int kAll = 1 + 2 * kTslCreates + 1 + kTslDestroys;
    for (int pass = 0; pass < 2; pass++) {  // the second pass reuses the converted main fiber
        g_tslN = g_tslGotN = 0, g_tslBody = 0, g_tslSpinUs = 0;
        assert(ClSlStart(TslBody, TslServe) == NULL && ClSlStart(TslBody, TslServe) != NULL);  // one in flight
        assert(TslRunAll(0) == 1 && g_clSlc.done && !g_clSlc.faulted && g_tslN == kAll && g_clSlc.fiber == NULL);
        assert(g_tslOrder[0] == CL_SL_BEGIN && g_tslOrder[1] == CL_SL_CREATE && g_tslOrder[2] == CL_SL_PROGRESS && g_tslOrder[kAll - kTslDestroys - 1] == CL_SL_END && g_tslOrder[kAll - 1] == CL_SL_DESTROY);
        assert(g_tslGotN == kTslCreates + 2 && g_tslGot[0] == CL_SL_BEGIN * 10 && g_tslGot[1] == 100 && g_tslGot[kTslCreates] == 100 + kTslCreates - 1 && g_tslGot[kTslCreates + 1] == CL_SL_END * 10);
    }
    // a small budget with every served call over it: begin; one create per slice; the drain in a slice of its own; then the tail
    g_tslN = g_tslGotN = 0, g_tslSpinUs = 300;
    assert(ClSlStart(TslBody, TslServe) == NULL);
    assert(!ClSlRun(100) && g_tslN == 1 && g_tslOrder[0] == CL_SL_BEGIN);
    assert(!ClSlRun(100) && g_tslN == 2 && g_tslOrder[1] == CL_SL_CREATE && g_clSlc.slices == 2);
    const int rest = TslRunAll(100);
    assert(2 + rest == kTslCreates + 4 && g_tslN == kAll && g_tslGotN == kTslCreates + 2 && g_tslGot[2] == 101);  // slices = N creates + begin + drain + tail + start
    assert(g_clSlc.slices == (DWORD)(kTslCreates + 4) && g_clSlc.maxUs >= 300);
    // a flush in the middle finishes it in one more slice
    g_tslN = g_tslGotN = 0;
    assert(ClSlStart(TslBody, TslServe) == NULL && !ClSlRun(100) && !ClSlRun(100));
    assert(ClSlRun(0) && g_tslN == kAll);
    ClSlEnd();
    // a fault on the fiber ends it (handled by ClFault), the state resets for the next one
    const LONG faults = ts3native_clouded.faults;
    g_tslN = g_tslGotN = 0, g_tslBody = 1;
    assert(ClSlStart(TslBody, TslServe) == NULL && ClSlRun(0) && g_clSlc.faulted && g_tslN == 0 && ts3native_clouded.faults == faults + 1);
    ClSlEnd();
    assert(g_clSlc.fiber == NULL && !g_clSlc.inSlice && !ClSlOnFiber());
    g_tslBody = 0, g_tslSpinUs = 0;
    assert(ClSlStart(TslBody, TslServe) == NULL && TslRunAll(0) == 1 && !g_clSlc.faulted && g_tslN == kAll);
    // the lot vtable copy: RTTI word and every slot EA's, +0x30 a proxy that passes straight through off our fiber; removal restores
    {
        static DWORD vt[1 + CL_SL_VT_SLOTS];
        for (int i = 0; i <= CL_SL_VT_SLOTS; i++) vt[i] = 0x1000 + (DWORD)i;
        vt[1 + 0x30 / 4] = (DWORD)(uintptr_t)TslSlot30;
        DWORD obj[4] = {(DWORD)(uintptr_t)&vt[1], 0, 0, 0};
        const DWORD o = (DWORD)(uintptr_t)obj;
        assert(!ClIsLotVt(obj[0]) && ClSlVtInstall(o, CL_SL_VT_SLOTS) && !ClSlVtInstall(o, CL_SL_VT_SLOTS));  // one at a time
        assert(obj[0] == (DWORD)(uintptr_t)&g_clSlVt[1] && g_clSlVt[0] == 0x1000 && g_clSlVt[1 + 0x24 / 4] == vt[1 + 0x24 / 4] && ClIsLotVt(obj[0]));
        assert(g_clSlVt[1 + 0x30 / 4] == (DWORD)(uintptr_t)ClSlLot30 && g_clSlVt30Ea == (DWORD)(uintptr_t)TslSlot30);
        g_tslVtCalls = 0;
        assert(((DWORD(__fastcall*)(DWORD, DWORD, DWORD))(uintptr_t)CL_RD(obj[0] + 0x30))(o, 0, 5) == o + 5 && g_tslVtCalls == 1);
        ClSlVtRemove();
        assert(obj[0] == (DWORD)(uintptr_t)&vt[1] && !ClIsLotVt(obj[0]) && g_clSlVtObj == 0);
        assert(!ClSlVtInstall(o, 0x30 / 4));  // too few slots to hold +0x30
    }
    // docs/370 §113 stubs: every CloudedNative icall of the live table has exactly one stub row, every row a live icall, and
    // each value has a stub function returning it (64-bit, so int / uint / ulong callers all read it)
    {
        const int nLive = (int)(sizeof kClIcs / sizeof kClIcs[0]), nStub = (int)(sizeof kClStubs / sizeof kClStubs[0]);
        int live = 0;
        for (int i = 0; i < nLive; i++) {
            if (strncmp(kClIcs[i].name, "Ts3Fixes.CloudedNative::", 24)) continue;
            live++;
            int hits = 0;
            for (int j = 0; j < nStub; j++) hits += !strcmp(kClIcs[i].name, kClStubs[j].name);
            assert(hits == 1);
        }
        assert(live == nStub);
        for (int j = 0; j < nStub; j++) {
            const void* f = ClStubFn(kClStubs[j].value);
            assert(f && ((unsigned __int64(__cdecl*)())f)() == (unsigned __int64)(__int64)kClStubs[j].value);
        }
        assert(ClStubFn(7) == NULL);
    }
}
#else
static void TestClSliced() {}
#endif
