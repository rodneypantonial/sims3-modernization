// docs/321 §10 [LaneA] (lanea.cpp): CP-3/CP-4 native consumers. Included by selftest.cpp after TestLotHub.
// Checks: off = no subscriber; drop keeps every other row findable (same probe as the slot finders); world reset leaves 0 rows;
// 50 load / quit cycles with lot add / remove churn keep every table flat (no leak, door slots reused with their buffers).
static void TestLaneA() {
    Ts3nCounters& k = ts3native_counters;
    LaRow* r = ts3native_lanea.r;
    // saved: other tests own these tables
    static AsTierEnt sTier[1024];
    static AsLotTier sLotTier[512];
    static AsLite sLite[1024];
    static SpDoorLot sDoor[kSpDoorLots];
    memcpy(sDoor, g_spDoorLots, sizeof(sDoor));
    memcpy(sTier, g_asTierTab, sizeof(sTier)), memcpy(sLotTier, g_asLotTier, sizeof(sLotTier)), memcpy(sLite, g_asLite, sizeof(sLite));
    const LONG tierN0 = g_asTierN, lotTierN0 = g_asLotTierN, spN0 = g_spDoorN, lhReady0 = k.lhReady, subN0 = g_lhSubN;
    const bool hadAs = g_as != NULL;
    assert(AsAlloc());
    static AsSet sSim;
    memcpy(&sSim, &g_as->simIds, sizeof(sSim));
    memset(g_asTierTab, 0, sizeof(g_asTierTab)), memset(g_asLotTier, 0, sizeof(g_asLotTier)), memset(g_asLite, 0, sizeof(g_asLite));
    g_asTierN = g_asLotTierN = 0;
    AsSetClear(g_as->simIds);
    memset(r, 0, sizeof(ts3native_lanea.r));

    // install: all keys 0 = no subscriber; a key on without the hub = SKIP; with the hub = one row, again = still one
    wchar_t tmp[MAX_PATH], ini[MAX_PATH];
    GetTempPathW(MAX_PATH, tmp);
    swprintf_s(ini, L"%sts3n-selftest-lanea-%lu.ini", tmp, GetCurrentProcessId());
    DeleteFileW(ini);
    ApplyLaneA(ini);
    assert(g_lhSubN == subN0 && !r[LA_SPDOOR].on);
    WritePrivateProfileStringW(L"LaneA", L"SpDoor", L"1", ini);
    WritePrivateProfileStringW(L"LaneA", L"EarlyOut", L"1", ini);
    k.lhReady = 0;
    ApplyLaneA(ini);
    assert(g_lhSubN == subN0 && r[LA_SPDOOR].on && !r[LA_EO].on && !g_laEo);  // EarlyOut needs [RouteEarlyOut]: refused
    k.lhReady = 3;
    ApplyLaneA(ini), ApplyLaneA(ini);
    assert(g_lhSubN == subN0 + 1 && g_lhSubs[subN0].fn == LaHub);
    g_lhSubN = subN0;
    DeleteFileW(ini);
    for (int t = 0; t < LA_N; t++) r[t].on = t != LA_EO;  // EarlyOut: g_eoCs only with [RouteEarlyOut]

    // lot rows: 300 lot tiers and lites, drop lot 7: every other row is still found by the slot finders, lot 7 is gone
    for (u64 l = 1; l <= 300; l++) AsLotTierSlot(l * 0x10001ull)->refCut = (LONG)l, AsLiteSlot(l * 0x10001ull, true)->cut[0] = (LONG)l;
    for (int i = 0; i < 20; i++) AsTierSlot(0x5000ull + i), AsSetAdd(g_as->simIds, 0x5000ull + i);
    assert(g_asLotTierN == 300 && LaLiteCount() == 300 && g_asTierN == 20 && g_as->simIds.n == 20);
    static u8 lot[0x60];
    *(u64*)(lot + 0x48) = 7 * 0x10001ull;
    LaHub(LH_REMOVE, lot, 1, NULL);
    assert(g_laAsGoneN == 1 && g_asLotTierN == 300);  // applied at the cut, not in the callback
    LaAsApply();
    assert(g_asLotTierN == 299 && LaLiteCount() == 299 && r[LA_ASLOTTIER].drops == 1 && r[LA_ASLITE].drops == 1 && g_laAsGoneN == 0);
    for (u64 l = 1; l <= 300; l++) {
        if (l == 7) continue;
        assert(AsLotTierSlot(l * 0x10001ull)->refCut == (LONG)l && AsLiteSlot(l * 0x10001ull, false)->cut[0] == (LONG)l);
    }
    assert(g_asLotTierN == 299 && !AsLiteSlot(7 * 0x10001ull, false) && g_asTierN == 20);  // Sim tiers stay on a lot remove
    // 65 removes before a cut: overflow clears the lot-keyed tables instead
    for (int i = 0; i < 65; i++) *(u64*)(lot + 0x48) = 0x900000ull + i, LaHub(LH_REMOVE, lot, 1, NULL);
    assert(g_laAsGoneOver);
    LaAsApply();
    assert(g_asLotTierN == 0 && LaLiteCount() == 0 && g_asTierN == 20 && g_as->simIds.n == 20);

    // door lots: a remove empties that slot, a world event empties all; slots and buffers are reused (g_spDoorN flat)
    g_spDoorN = 0;
    for (u64 l = 1; l <= 10; l++) {
        SpDoorLot* d = SpDoorLotFor(l, true);
        assert(d && SpGrow((void**)&d->d, &d->cap, 4, sizeof(SpDoor)));
        d->n = 2, d->valid = 1, d->epoch = g_spEpoch;
    }
    *(u64*)(lot + 0x48) = 4;
    LaHub(LH_REMOVE, lot, 1, NULL);
    assert(!SpDoorLotFor(4, false) && r[LA_SPDOOR].drops == 1 && LaSpDoorLive() == 9);
    SpDoorLot* reuse = SpDoorLotFor(11, true);
    assert(reuse == &g_spDoorLots[3] && reuse->d && reuse->cap >= 4 && !reuse->valid && !reuse->n && g_spDoorN == 10);
    void* buf0 = g_spDoorLots[0].d;

    // 50 world load / quit cycles with add / remove churn: every reset table reads 0 after the cut, door slots stay at 10
    LONG lotTierHw = 0;
    for (int c = 0; c < 50; c++) {
        LaHub(c & 1 ? LH_WORLD_LOAD : LH_WORLD_QUIT, NULL, 1, NULL);
        assert(LaSpDoorLive() == 0 && g_spDoorN == 10);
        LaAsApply();
        assert(g_as->simIds.n == 0 && g_asTierN == 0 && g_asLotTierN == 0 && LaLiteCount() == 0 && g_laAsWorld == 0);
        for (u64 l = 1; l <= 10; l++) {
            SpDoorLot* d = SpDoorLotFor(1000 * (c + 1) + l, true);
            assert(d && d->key == 1000 * (c + 1) + l);
            AsLotTierSlot(1000 * (c + 1) + l), AsTierSlot(0x7000ull + l), AsSetAdd(g_as->simIds, 0x7000ull + l);
        }
        *(u64*)(lot + 0x48) = 1000 * (c + 1) + 5;
        LaHub(LH_REMOVE, lot, 1, NULL);
        LaAsApply();
        assert(g_asLotTierN == 9 && LaSpDoorLive() == 9 && g_spDoorN == 10);
        if (g_asLotTierN > lotTierHw) lotTierHw = g_asLotTierN;
    }
    assert(g_spDoorN == 10 && g_spDoorLots[0].d == buf0 && lotTierHw == 9);  // flat: no slot, buffer or row grew with the cycles
    assert(r[LA_SPDOOR].hw == 9 && r[LA_ASLOTTIER].hw <= 300 && r[LA_ASTIER].clears == 50 && r[LA_ASSIMIDS].clears == 50);

    // DoorGen holds: cleared on world quit only (a load waits for DoorGen.cs's arm), with a generation bump
    g_dmxHold[0] = 0x11, g_dmxHold[5] = 0x22;
    LaHub(LH_WORLD_LOAD, NULL, 1, NULL);
    assert(LaDoorHeld() == 2);
    const LONG dgGen = ts3native_doorgen.gen;
    LaHub(LH_WORLD_QUIT, NULL, 1, NULL);
    assert(LaDoorHeld() == 0 && !g_dmxHoldAll && ts3native_doorgen.gen == dgGen + 1);
    *(u64*)(lot + 0x48) = 0x11;
    g_dmxHold[1] = 0x11;
    LaHub(LH_REMOVE, lot, 1, NULL);
    assert(g_dmxHold[1] == 0x11);  // a hold outlives streaming (the script lot keeps its handler)
    g_dmxHold[1] = 0;

    // ReplanDedupe rows: emptied on a world event
    g_rdTab[3].ms = 5, g_rdTab[9].ms = 6;
    assert(LaRdLive() == 2);
    LaHub(LH_WORLD_LOAD, NULL, 1, NULL);
    assert(LaRdLive() == 0 && r[LA_RD].hw >= 0);

    // switch off: nothing changes
    LaAsApply();  // the world events above, still on
    assert(g_asLotTierN == 0 && g_asTierN == 0 && LaSpDoorLive() == 0);
    for (int t = 0; t < LA_N; t++) r[t].on = 0;
    AsLotTierSlot(0x4242), AsTierSlot(0x4243);
    g_dmxHold[2] = 0x33;
    LaHub(LH_WORLD_QUIT, NULL, 1, NULL);
    LaAsApply();
    assert(g_asLotTierN == 1 && g_asTierN == 1 && LaDoorHeld() == 1 && LaSpDoorLive() == 0);
    g_dmxHold[2] = 0;

    // restore
    for (int i = 0; i < g_spDoorN; i++) HeapFree(g_spHeap, 0, g_spDoorLots[i].d), HeapFree(g_spHeap, 0, g_spDoorLots[i].ids);
    memcpy(g_spDoorLots, sDoor, sizeof(sDoor));
    g_spDoorN = spN0;
    memcpy(g_asTierTab, sTier, sizeof(sTier)), memcpy(g_asLotTier, sLotTier, sizeof(sLotTier)), memcpy(g_asLite, sLite, sizeof(sLite));
    g_asTierN = tierN0, g_asLotTierN = lotTierN0, k.lhReady = lhReady0;
    memcpy(&g_as->simIds, &sSim, sizeof(sSim));
    if (!hadAs) VirtualFree(g_as->ol, 0, MEM_RELEASE), VirtualFree(g_as, 0, MEM_RELEASE), g_as = NULL;  // later tests read "autshadow off" from it
    memset(r, 0, sizeof(ts3native_lanea.r));
    g_laAsWorld = 0, g_laAsGoneN = 0, g_laAsGoneOver = false;
    memset(g_rdTab, 0, sizeof(g_rdTab));
    printf("lane a consumers: ok\n");
}
