// docs/321 §10, docs/332 CP-3 / CP-4 (native part): lane A consumers of the CP-1 lot hub (lotstream.cpp). Included by
// ts3native.cpp after hostcalls.cpp (it reaches autshadow.cpp, snap.cpp, replandedupe.cpp, earlyout.cpp and hostcalls.cpp
// statics). [LaneA], one key per consumer, every key default 0: off = no subscriber, every table as today.
//
// Each consumer only clears rows or drops the rows of an unloaded lot; no answer changes, so household Sims see what they
// see today (docs/332 H column). Every table here is a cache that refills on use: a dropped row costs one recompute.
//   AsSimIds  (M1)  autshadow simIds, Sim ids: cleared on world load / quit (re-added at the next AddRow; unknown = plain typed mark, exact)
//   AsTier    (M3)  autshadow g_asTierTab, Sim tiers: cleared on world change (missing = tier 1, refreshed every cut, exact)
//   AsLotTier (M4)  autshadow g_asLotTier, lot tiers: cleared on world change, the lot's row dropped on lot remove (missing = tier 1)
//   AsLite    (L1)  autshadow g_asLite, lot print baselines: cleared on world change, the lot's row dropped on lot remove (missing =
//                   no baseline: the lot is marked whenever prints run, as at an epoch)
//   SpDoor    (M9)  snap g_spDoorLots, door mirror lots: emptied on world change, the lot's slot emptied on lot remove; an emptied
//                   slot keeps its heap buffers and is reused by the next lot (SpDoorLotFor), so slots never pass the most lots one
//                   world held. An empty lot is invalid: ts3fixes re-pushes it before use (SDM_Q), as after SDM_INV_HI.
//   DoorHold  (M11) hostcalls g_dmxHold, DoorGen held lots: cleared on world quit with a generation bump (DoorGen.cs re-sends every
//                   held lot at its next arm). Not on lot remove: a hold is the script lot's handler list, which outlives streaming.
//   ReplanDedupe (M8) replandedupe g_rdTab: emptied on world change (rows are 1 s old at most; nothing of the old world is served)
//   EarlyOut  (O12) earlyout labels: rebuilt when lhLotGen moved (earlyout.cpp), freed on world quit
// Not built: L3 GhostSweep per lot (the footprint map is world-wide, not keyed by lot; a sweep during play needs a per-tick node
// budget, the routing-world lock and no job running: a design of its own, docs/321 §10.3).
//
// Thread rules (docs/321 §8.2): the hub calls LaHub on the sim thread. Autshadow tables are changed only at the next cut
// (LaAsApply, called from the cut in autshadow.cpp, the place that already owns them); the others change in the callback under
// their own lock (g_rdLock, g_eoCs) or on the sim thread that already owns them (snap door lots, DoorGen holds).
//
// No leak (Rodney 2026-11-23): every table is fixed-size or reuses its slots; rows hold ids (lot / Sim ids), never a pointer the
// game frees. Export `ts3native_lanea` (docs/registry.md): per table rows now, high water, world clears, lot drops; a
// "lane a:" line at each world event and each autshadow apply. After a world reset every reset table reads 0 ("reset ok").

enum { LA_ASSIMIDS, LA_ASTIER, LA_ASLOTTIER, LA_ASLITE, LA_SPDOOR, LA_DOORHOLD, LA_RD, LA_EO, LA_N };
static const char* const kLaName[LA_N] = {"asSimIds", "asTier", "asLotTier", "asLite", "spDoor", "doorHold", "rd", "eo"};
static const wchar_t* const kLaKey[LA_N] = {L"AsSimIds", L"AsTier", L"AsLotTier", L"AsLite", L"SpDoor", L"DoorHold", L"ReplanDedupe", L"EarlyOut"};
struct LaRow { volatile LONG on, cur, hw, clears, drops; };
struct Ts3nLaneA { LONG version, n; LaRow r[LA_N]; };
extern "C" __declspec(dllexport) Ts3nLaneA ts3native_lanea = {1, LA_N, {}};

static void LaSee(int t, LONG cur) {
    LaRow& r = ts3native_lanea.r[t];
    r.cur = cur;
    if (cur > r.hw) r.hw = cur;
}

// pending autshadow work (sim thread writes, the cut applies; both sim thread)
static volatile LONG g_laAsWorld;     // a world event since the last cut
static u64 g_laAsGone[64];            // lots removed since the last cut
static int g_laAsGoneN;
static bool g_laAsGoneOver;           // more than 64: the lot-keyed tables are cleared instead

// open-addressing table (linear probe, same hash as autshadow's slot finders) rebuilt without `lot`; n <= 1024, rare (one
// lot remove). Returns the rows left; *dropped += rows that were the lot's.
template <class T> static LONG LaRehashDrop(T* tab, int n, u64 lot, LONG* dropped) {
    static T tmp[1024];
    memcpy(tmp, tab, sizeof(T) * n);
    memset(tab, 0, sizeof(T) * n);
    LONG live = 0;
    for (int i = 0; i < n; i++) {
        const u64 k = tmp[i].lot;
        if (!k) continue;
        if (k == lot) { (*dropped)++; continue; }
        for (DWORD h = (DWORD)(k ^ k >> 29) * 0x9E3779B1u, j = 0; j < (DWORD)n; j++) {
            T& s = tab[(h + j) & (n - 1)];
            if (!s.lot) { s = tmp[i]; live++; break; }
        }
    }
    return live;
}
static LONG LaLiteCount() {
    LONG n = 0;
    for (int i = 0; i < 1024; i++) n += g_asLite[i].lot != 0;
    return n;
}

// autshadow.cpp's cut (sim thread, first thing after the learn ring): world events and lot removes since the last cut
static void LaAsApply() {
    LaRow* r = ts3native_lanea.r;
    const bool world = g_laAsWorld != 0, over = g_laAsGoneOver;
    if (!world && !g_laAsGoneN && !over) return;
    InterlockedExchange(&g_laAsWorld, 0);
    if (!r[LA_ASSIMIDS].on && !r[LA_ASTIER].on && !r[LA_ASLOTTIER].on && !r[LA_ASLITE].on) return;
    LONG before[4] = {g_as ? g_as->simIds.n : 0, g_asTierN, g_asLotTierN, LaLiteCount()};
    while (InterlockedExchange(&g_asDirtyLock, 1)) YieldProcessor();  // as the epoch path takes it for g_asLite
    if (world) {
        if (r[LA_ASSIMIDS].on && g_as) AsSetClear(g_as->simIds), r[LA_ASSIMIDS].clears++;
        if (r[LA_ASTIER].on) memset(g_asTierTab, 0, sizeof(g_asTierTab)), g_asTierN = 0, r[LA_ASTIER].clears++;
    }
    if (world || over) {
        if (r[LA_ASLOTTIER].on) memset(g_asLotTier, 0, sizeof(g_asLotTier)), g_asLotTierN = 0, r[LA_ASLOTTIER].clears++;
        if (r[LA_ASLITE].on) memset(g_asLite, 0, sizeof(g_asLite)), r[LA_ASLITE].clears++;
    } else {
        for (int i = 0; i < g_laAsGoneN; i++) {
            if (r[LA_ASLOTTIER].on) g_asLotTierN = LaRehashDrop(g_asLotTier, 512, g_laAsGone[i], (LONG*)&r[LA_ASLOTTIER].drops);
            if (r[LA_ASLITE].on) LaRehashDrop(g_asLite, 1024, g_laAsGone[i], (LONG*)&r[LA_ASLITE].drops);
        }
    }
    InterlockedExchange(&g_asDirtyLock, 0);
    g_laAsGoneN = 0, g_laAsGoneOver = false;
    const LONG after[4] = {g_as ? g_as->simIds.n : 0, g_asTierN, g_asLotTierN, LaLiteCount()};
    for (int t = 0; t < 4; t++) if (r[t].on) LaSee(t, after[t]);
    if (world)  // reset tables read 0 now: the no-leak read-back (a row of a switch that is off stays as today)
        Log("lane a: autshadow reset at cut, simIds %ld->%ld, tier %ld->%ld, lotTier %ld->%ld, lite %ld->%ld, %s", before[0], after[0],
            before[1], after[1], before[2], after[2], before[3], after[3],
            (!r[LA_ASSIMIDS].on || !after[0]) && (!r[LA_ASTIER].on || !after[1]) && (!r[LA_ASLOTTIER].on || !after[2]) &&
                    (!r[LA_ASLITE].on || !after[3]) ? "reset ok" : "FAIL rows left");
}

static LONG LaSpDoorLive() {
    LONG n = 0;
    for (int i = 0; i < g_spDoorN; i++) n += g_spDoorLots[i].key != 0;
    return n;
}
static void LaSpDoorEmpty(SpDoorLot& l) {  // buffers stay with the slot (reused by SpDoorLotFor); invalid until pushed again
    if (l.valid) ts3native_counters.spDoor[3]++;
    l.key = 0, l.valid = 0, l.n = 0, l.nIds = 0;
    if (g_spDm.open == &l) g_spDm.open = NULL, g_spDm.haveDoor = false;  // a push in flight for that lot errs (SpDoorErr), never lands elsewhere
}
static LONG LaDoorHeld() {
    LONG n = 0;
    for (int i = 0; i < 32; i++) n += g_dmxHold[i] != 0;
    return n;
}
static LONG LaRdLive() {
    LONG n = 0;
    for (int i = 0; i < RD_N; i++) n += g_rdTab[i].ms != 0;
    return n;
}

static void LaHub(int kind, const u8* lot, LONG gen, void*) {
    LaRow* r = ts3native_lanea.r;
    (void)gen;
    if (kind == LH_REMOVE) {
        u64 id = 0;
        __try { id = *(const u64*)(lot + 0x48); } __except (EXCEPTION_EXECUTE_HANDLER) { id = 0; }  // the id [LotStream] logs (docs/51 I-593-1)
        if (!id) return;
        if (r[LA_ASLOTTIER].on || r[LA_ASLITE].on) {
            if (g_laAsGoneN < 64) g_laAsGone[g_laAsGoneN++] = id; else g_laAsGoneOver = true;
        }
        if (r[LA_SPDOOR].on) {
            for (int i = 0; i < g_spDoorN; i++)
                if (g_spDoorLots[i].key == id) { LaSpDoorEmpty(g_spDoorLots[i]); r[LA_SPDOOR].drops++; }
            LaSee(LA_SPDOOR, LaSpDoorLive());
        }
        return;
    }
    if (kind != LH_WORLD_LOAD && kind != LH_WORLD_QUIT) return;  // adds: nothing to drop (ts3fixes DoorGen re-sends per lot)
    InterlockedExchange(&g_laAsWorld, 1);
    const LONG doorBefore = LaSpDoorLive(), holdBefore = LaDoorHeld();
    LONG rdBefore = 0, eoBefore = 0;
    if (r[LA_SPDOOR].on) {
        for (int i = 0; i < g_spDoorN; i++) if (g_spDoorLots[i].key) LaSpDoorEmpty(g_spDoorLots[i]);
        r[LA_SPDOOR].clears++, LaSee(LA_SPDOOR, LaSpDoorLive());
    }
    if (r[LA_DOORHOLD].on && kind == LH_WORLD_QUIT) {
        for (int i = 0; i < 32; i++) g_dmxHold[i] = 0;
        InterlockedExchange(&g_dmxHoldAll, 0);
        InterlockedIncrement(&ts3native_doorgen.gen);  // memo rows kept before are another generation (dead)
        r[LA_DOORHOLD].clears++, LaSee(LA_DOORHOLD, LaDoorHeld());
    }
    if (r[LA_RD].on) {
        AcquireSRWLockExclusive(&g_rdLock);
        rdBefore = LaRdLive();
        memset(g_rdTab, 0, sizeof(g_rdTab));
        ReleaseSRWLockExclusive(&g_rdLock);
        r[LA_RD].clears++, LaSee(LA_RD, 0);
    }
    if (r[LA_EO].on && kind == LH_WORLD_QUIT) {  // g_eoCs exists: [LaneA] EarlyOut subscribes only with [RouteEarlyOut] on
        EnterCriticalSection(&g_eoCs);
        eoBefore = (LONG)g_eoCar.n;
        HeapFree(GetProcessHeap(), 0, g_eoCar.base);
        HeapFree(GetProcessHeap(), 0, g_eoCar.lab);
        g_eoCar = EoCar();  // rec NULL: the next ask rebuilds
        LeaveCriticalSection(&g_eoCs);
        r[LA_EO].clears++, LaSee(LA_EO, 0);
    }
    const bool ok = (!r[LA_SPDOOR].on || !LaSpDoorLive()) && (!r[LA_DOORHOLD].on || kind != LH_WORLD_QUIT || !LaDoorHeld());
    Log("lane a: world %s, spDoor %ld->%ld (slots %d), doorHold %ld->%ld, rd %ld->0, eo %ld->0, %s; autshadow at the next cut",
        kind == LH_WORLD_LOAD ? "load" : "quit", doorBefore, LaSpDoorLive(), g_spDoorN, holdBefore, LaDoorHeld(), rdBefore, eoBefore,
        ok ? "reset ok" : "FAIL rows left");
}

// [LaneA] (docs/321 §10): one key per consumer, all default 0. Loader thread, before the game runs.
static void ApplyLaneA(const wchar_t* ini) {
    const bool earlyOutOn = GetPrivateProfileIntW(L"RouteEarlyOut", L"Enabled", 0, ini) != 0;  // ReadEarlyOut made g_eoCs
    int any = 0;
    char on[160];
    int n = 0;
    on[0] = 0;
    for (int t = 0; t < LA_N; t++) {
        LONG v = GetPrivateProfileIntW(L"LaneA", kLaKey[t], 0, ini) != 0;
        if (t == LA_EO && v && !earlyOutOn) v = 0;  // no labels without [RouteEarlyOut] (and no g_eoCs)
        ts3native_lanea.r[t].on = v;
        any += v;
        if (v) n += _snprintf_s(on + n, sizeof(on) - n, _TRUNCATE, "%s%s", n ? " " : "", kLaName[t]);
    }
    g_laEo = ts3native_lanea.r[LA_EO].on;
    if (!any) { Log("lane a consumers: off ([LaneA] all 0)"); return; }
    if (!ts3native_counters.lhReady) { Log("SKIP lane a consumers: lot hub not installed (lhReady 0), tables as today"); return; }
    if (!LotHubSubscribe(LaHub, NULL)) { Log("FAIL lane a consumers: lot hub subscriber table full"); return; }
    Log("OK   lane a consumers: %s (docs/321 §10; rows cleared on world change, dropped on lot remove)", on);
}
