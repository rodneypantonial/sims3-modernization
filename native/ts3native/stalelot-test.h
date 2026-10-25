// --- [RouteSnap] StaleLot (stalelot.cpp, docs/189 phase 2): the write ring, the per-lot verdict, the read-set note, the
// classifier, and the two arms on the P5 fake world (TestPcMode2's clone life). Included by selftest.cpp after TestP6Early.

static const u64 kStlLotA = 0x7777000011112222ull, kStlLotB = 0x7777000033334444ull;
static void StlTW(int kind, u64 key) { SpLockD(); SpWrite(kind, key); SpUnlockD(); }
static void StlTWLotA() { StlTW(SLW_LOT, kStlLotA); }       // a lot-keyed write on a lot no fake run reads
static void StlTWWorld() { StlTW(SLW_FP, 0); }             // a footprint-object write: world-level
static void StlTWRaw() { InterlockedIncrement(&g_spWrites); }  // an increment outside the ring (replay lock-key cover, ...)

static void TestStaleLotUnit() {
    static_assert(offsetof(Ts3nCounters, stlMode) == 0x4F3C && offsetof(Ts3nCounters, stlMat) == 0x4F48 &&
                  offsetof(Ts3nCounters, stlWhy) == 0x4F68 && offsetof(Ts3nCounters, stlWorld) == 0x4F80 &&
                  offsetof(Ts3nCounters, stlWrites) == 0x4FB0 && offsetof(Ts3nCounters, stlReadHist) == 0x4FB8 &&
                  offsetof(Ts3nCounters, stlVer) == 0x4FD8 && offsetof(Ts3nCounters, stlActOff) == 0x4FF4 &&
                  offsetof(Ts3nCounters, stlSpare) == 0x4FF8 && sizeof(Ts3nCounters) == 5119 * 4,
                  "counters v125 layout after reserved v123 / v124 (docs/registry.md)");
    const LONG on0 = g_stlOn;
    g_stlOn = 1;
    int why, wk;
    const u64 rdB[1] = {kStlLotB}, rdA[1] = {kStlLotA};
    // (u1) a write on an unread lot: clean; on a read lot: stale (why 0); no write: clean under both
    LONG w0 = g_spWrites;
    assert(!StlStaleOf(w0, g_spWrites, rdB, 1, false, true, 0, &why, &wk) && why == -1);
    StlTWLotA();
    assert(!StlStaleOf(w0, g_spWrites, rdB, 1, false, true, 0, &why, &wk));
    assert(StlStaleOf(w0, g_spWrites, rdA, 1, false, true, 0, &why, &wk) && why == 0);
    // (u2) the active lot is always read
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, false, true, kStlLotA, &why, &wk) && why == 0);
    // (u3) window cases: writes at or before the cut do not count; the first one after it does
    w0 = g_spWrites;
    assert(!StlStaleOf(w0, g_spWrites, rdA, 1, false, true, 0, &why, &wk));
    StlTW(SLW_LOT, kStlLotB);
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, false, true, 0, &why, &wk) && why == 0);
    assert(!StlStaleOf(w0, g_spWrites, rdA, 1, false, true, 0, &why, &wk));
    // (u4) world-level writes (and lot 0) are stale whatever the read set, with their kind
    w0 = g_spWrites;
    StlTWLotA();
    StlTW(SLW_R, 0);
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, false, true, 0, &why, &wk) && why == 1 && wk == SLW_R);
    w0 = g_spWrites;
    StlTW(SLW_LOT, 0);
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, false, true, 0, &why, &wk) && why == 1 && wk == SLW_LOT0);
    // (u5) an increment outside the ring, and a slot still being written: unknown (why 2)
    w0 = g_spWrites;
    StlTWRaw();
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, false, true, 0, &why, &wk) && why == 2);
    w0 = g_spWrites;
    StlTWLotA();
    StlEnt& e = g_stlRing[g_spWrites & (kStlRing - 1)];
    const LONG sv = e.seq;
    e.seq = 0;
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, false, true, 0, &why, &wk) && why == 2);
    e.seq = sv;
    // (u6) a window wider than the ring (why 3); a read set over its cap (why 4); no read set (why 5); counts that went back
    w0 = g_spWrites;
    for (int i = 0; i <= kStlRing; i++) StlTWLotA();
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, false, true, 0, &why, &wk) && why == 3);
    w0 = g_spWrites;
    StlTWLotA();
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, true, true, 0, &why, &wk) && why == 4);
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, false, false, 0, &why, &wk) && why == 5);
    assert(StlStaleOf(g_spWrites, w0, rdB, 1, false, true, 0, &why, &wk) && why == 3);
    // (u7) ring off: nothing stored, so a later reader of that window sees "unknown"
    g_stlOn = 0;
    w0 = g_spWrites;
    StlTWLotA();
    g_stlOn = 1;
    assert(StlStaleOf(w0, g_spWrites, rdB, 1, false, true, 0, &why, &wk) && why == 2);
    // (u8) the classifier: lot keys from the Q (+0x18/+0x1C), W3's arguments, W4's lot graph; world kinds for the rest
    {
        DWORD q[16] = {}, gr[4] = {0x33334444, 0x77770000};
        q[6] = 0x11112222, q[7] = 0x77770000;
        DWORD slot[8] = {(DWORD)(uintptr_t)q, 0, 0, 0x11112222, 0x77770000, 0, 0, 0};  // slot = &slot[2]: [-2] = Q, [1..2] args
        int leafRow[SL_N];
        for (int i = 0; i < SL_N; i++) leafRow[i] = -1;
        for (int i = 0; i < SN_N; i++) if (kSn[i].leaf < SL_N && leafRow[kSn[i].leaf] < 0) leafRow[kSn[i].leaf] = i;
        u64 key;
        assert(StlClassify(kSn[leafRow[SL_W1]], slot + 2, &key) == SLW_LOT && key == kStlLotA);
        assert(StlClassify(kSn[leafRow[SL_W2]], slot + 2, &key) == SLW_LOT && key == kStlLotA);
        slot[3] = 0x11112222, slot[4] = 0x77770000;
        assert(StlClassify(kSn[leafRow[SL_W3]], slot + 2, &key) == SLW_LOT && key == kStlLotA);
        slot[3] = (DWORD)(uintptr_t)gr;
        assert(StlClassify(kSn[leafRow[SL_W4]], slot + 2, &key) == SLW_LOT && key == kStlLotB);
        assert(StlClassify(kSn[leafRow[SL_W5]], slot + 2, &key) == SLW_TABLE);
        assert(StlClassify(kSn[leafRow[SL_REMOVELOT]], slot + 2, &key) == SLW_TABLE);
        assert(StlClassify(kSn[leafRow[SL_W6]], slot + 2, &key) == SLW_W6);
        assert(StlClassify(kSn[leafRow[SL_FPCORE]], slot + 2, &key) == SLW_FP && StlClassify(kSn[leafRow[SL_FPREMOVE]], slot + 2, &key) == SLW_FP);
        assert(StlClassify(kSn[leafRow[SL_APPLYLOT]], slot + 2, &key) == SLW_R);
        assert(StlClassify(kSn[leafRow[SL_GRIDADD]], slot + 2, &key) == SLW_GRID);
        assert(StlClassify(kSn[leafRow[SL_HIGHCOST]], slot + 2, &key) == SLW_TILES);
        assert(StlClassify(kSn[leafRow[SL_GBUILD]], slot + 2, &key) == SLW_GBUILD);
        slot[0] = 0x10;  // an unreadable Q: lot 0 (world-level once stored), no fault out
        assert(StlClassify(kSn[leafRow[SL_W1]], slot + 2, &key) == SLW_NOKEY || key == 0);
        // SpNote wiring: a W3 hit stores the lot in the ring at its own seq
        const LONG spOn0 = g_spOn;
        const SpLotStrategy* lot0 = g_spLot;
        g_spOn = 1, g_spLot = &kSpLotNone;
        slot[3] = 0x33334444, slot[4] = 0x77770000;
        SpNote(leafRow[SL_W3], slot + 2);
        const StlEnt& f = g_stlRing[g_spWrites & (kStlRing - 1)];
        assert(f.seq == g_spWrites && f.kind == SLW_LOT && f.lo == 0x33334444 && f.hi == 0x77770000);
        g_spOn = spOn0, g_spLot = lot0;
    }
    // (u9) the read-set note: only inside a run, de-duplicated, over the cap = over
    {
        u64 kk = kStlLotA;
        DWORD slot[3] = {0, 0, (DWORD)(uintptr_t)&kk};
        StlRunEnd();
        StlFindEnter(slot);
        StlRunBegin(2);
        assert(t_stlN == 0);
        StlFindEnter(slot), StlFindEnter(slot);
        assert(t_stlN == 1 && t_stlKeys[0] == kStlLotA && !t_stlOver);
        for (int i = 0; i < kStlKeys + 1; i++) { kk = 0x100 + i; StlFindEnter(slot); }
        assert(t_stlN == kStlKeys && t_stlOver);
        StlRunEnd();
        StlRunBegin(0);
        assert(!t_stlRun);
    }
    g_stlOn = on0;
}

// the arms on the P5 fake world (P5c on, Route.Plan taken). The fake clone run calls no LotTable_Find: its read set is empty
// (plus the fake active lot, never kStlLotA)
static void TestStaleLot(int* list, int* s, int* g, u8* opts, DWORD& seq) {
    TestStaleLotUnit();
    Ts3nCounters& k = ts3native_counters;
    void* const tr0 = g_stlFindTramp;
    const LONG on0 = g_stlOn, rd0 = k.stlReady, m0 = k.stlMode, pl0 = k.p6Plan;
    g_stlOn = 1, k.stlReady = 3, g_stlFindTramp = (void*)1, k.p6Plan = 1, k.p6Early = 0;
    // (a1) acting: a write on an unread lot after the cut: the early refusal is deferred, the run's verdict takes it
    {
        k.stlMode = 1;
        const LONG tk = k.m2Taken, at = k.stlActTaken, mat = k.stlMat[1][1], st = k.p5cStale[0] + k.p5cStale[1];
        AsyncJob a = PcArmM2(seq++, 0);
        PcPlanM2(a, list, s, g, opts, StlTWLotA);
        assert(k.m2Taken == tk + 1 && k.stlActTaken == at + 1 && k.stlMat[1][1] == mat + 1 && !g_rpHoldAt);
        (void)st;
        P6eUseFree();
    }
    // (a2) acting: a world-level write after the cut: refused before the acquire as today
    {
        const LONG tk = k.m2Taken, ep = k.m2Fb[P4_AB_EPOCH], st = k.p5cStale[0];
        AsyncJob a = PcArmM2(seq++, 0);
        PcPlanM2(a, list, s, g, opts, StlTWWorld);
        assert(k.m2Taken == tk && k.m2Fb[P4_AB_EPOCH] == ep + 1 && k.p5cStale[0] == st + 1 && !g_rpHoldAt);
        P6eUseFree();
    }
    // (a3) acting: an increment outside the ring: refused
    {
        const LONG tk = k.m2Taken, ep = k.m2Fb[P4_AB_EPOCH];
        AsyncJob a = PcArmM2(seq++, 0);
        PcPlanM2(a, list, s, g, opts, StlTWRaw);
        assert(k.m2Taken == tk && k.m2Fb[P4_AB_EPOCH] == ep + 1 && !g_rpHoldAt);
        P6eUseFree();
    }
    // (a4) acting, no read set (the detour missing): a lot write still refuses (why 5) at the early step's place
    {
        g_stlFindTramp = NULL;
        const LONG tk = k.m2Taken;
        AsyncJob a = PcArmM2(seq++, 0);
        PcPlanM2(a, list, s, g, opts, StlTWLotA);
        assert(k.m2Taken == tk && !g_rpHoldAt);
        g_stlFindTramp = (void*)1;
        P6eUseFree();
    }
    // (s1) shadow: the same unread-lot write is refused (the global rule acts), counted per-lot-only in arm 0
    {
        k.stlMode = 2;
        const LONG tk = k.m2Taken, at = k.stlActTaken, nr = k.stlNoRun, mat = k.stlMat[0][1];
        AsyncJob a = PcArmM2(seq++, 0);
        PcPlanM2(a, list, s, g, opts, StlTWLotA);
        // the early refusal skips the run, so shadow has no verdict for it (slNoRun); acting is what runs it
        assert(k.m2Taken == tk && k.stlActTaken == at && k.stlNoRun == nr + 1 && k.stlMat[0][1] == mat && !g_rpHoldAt);
        P6eUseFree();
        PcRunM2(seq++, list, s, g, opts, false, 0);  // no write: taken, both clean
        assert(k.m2Taken == tk + 1 && k.stlMat[0][0] > 0);
    }
    // (v1) verify job under shadow with an unread-lot write: per-lot-only, the fake answers are equal (slVer 0)
    {
        const LONG ver0 = k.stlVer[0], v = g_p5Verify, vl = g_p5VerLend;
        g_p5Verify = 1, g_p5VerLend = 1;
        AsyncJob a = PcArmM2(seq++, 0);
        assert(a.p4 == 3);
        PcPlanM2(a, list, s, g, opts, StlTWLotA);
        g_p5Verify = v, g_p5VerLend = vl;
        assert(k.stlVer[0] == ver0 + 1 && !k.stlActOff && !g_rpHoldAt);
        P6eUseFree();
    }
    // (v2) tripwire: a per-lot-only verify that differs turns acting into shadow for the session
    {
        k.stlMode = 1;
        const LONG w0 = g_spWrites, d0 = k.stlVer[1];
        StlTWLotA();
        StlVerify(1, w0, 1);
        assert(k.stlVer[1] == d0 + 1 && k.stlActOff == 1 && StlModeNow() == 2);
        const LONG tk = k.m2Taken;
        AsyncJob a = PcArmM2(seq++, 0);
        PcPlanM2(a, list, s, g, opts, StlTWLotA);  // acting is off: refused as the global rule
        assert(k.m2Taken == tk && !g_rpHoldAt);
        P6eUseFree();
        k.stlActOff = 0;
    }
    // (o1) off: no verdicts
    {
        k.stlMode = 0;
        const LONG j0 = k.stlJobs;
        PcRunM2(seq++, list, s, g, opts, false, 0);
        assert(k.stlJobs == j0 && StlModeNow() == 0);
    }
    g_stlOn = on0, k.stlReady = rd0, k.stlMode = m0, g_stlFindTramp = tr0, k.p6Plan = pl0;
    printf("StaleLot (docs/189 phase 2): ring + per-lot verdict (unread lot clean, read / active lot, world kinds, lot 0, unknown, "
           "in-flight, ring overflow, set cap, no set); classifier; read-set note; acting takes an unread-lot write, refuses world / "
           "unknown / no set; shadow acts as the global rule; verify per-lot-only equal; tripwire to shadow; off = no verdicts\n");
}
