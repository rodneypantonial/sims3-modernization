// [RouteSnap] Count=1 (docs/94 §5 phase P1, 0.25.0, counters v46), observe only: change counters for the routing snapshot.
// Nothing is changed or skipped: every hook counts, then runs the game's own code with the same registers, flags and stack.
// Included by ts3native.cpp after values.cpp; installed after [ProbeValues] and before [ProbeSnap]/[Verify].
//
// Writer layer (docs/94 §2.1, §8.2): 19 leaf rows on 31 sites. W1-W6 (docs/83 §6), the new leaves 0x8321F0, 0x831BA0,
// 0x82A0C0, 0x635700, 0x829D50, the R blocked-bit writers 0x82B590 / 0x82A190, the footprint grid 0x636BF0 / 0x62D9F0,
// the high-cost writers 0x6733C0 / 0x670510 (docs/94 §9.2), the five G-build call sites and the blend layer 0 reload job
// 0xC62AC0 (docs/94 §9.4). Each hit is counted by thread class (sim / route worker / other); on the sim it is attributed
// to the innermost open source (below), and leaves that carry their lot in an argument add it to the dirty-lot set that
// each route START reads and clears (G1: dirty lots per START).
// Event layer (attribution): 39 IC binding-table slot swaps (the 16 portal / lock-key / ocean writers of E8-E11 and E24,
// 19 other routing writers and epochs, the four route ICs = START), an entry detour on World_FireEvent 0x78F2B0 (counts by
// event id; id 7 also registers the object-event nodes) and one on Footprint_SetEnabled 0x947590 (E4, no event of its own).
// Object events (docs/76 §3.3): a head node (priority INT_MAX) and a tail node (INT_MIN) per id 4, 6, 9, 0x0A, 0x0B, 0x0E,
// 0x18, 0x21, registered through the game's ObjectEvents_Register on the sim thread; between them a write counts as
// object-event caused. A chain stopped early by a handler that returned 0 leaves the depth up until the next IC entry
// (snObjOpenAtIc counts those).
// One owner per address (docs/68 rule 3): a site whose bytes another of our stubs owns ([SteerRO] W stubs, [RouteGate]
// sites, [ProbeValues] entries and call sites) is counted from inside that stub (g_snQl, g_snRg, g_snPv); else we own it.
// shortcut: the lot is known only for leaves that take it as an argument (snStartUnknown counts STARTs with other writes);
// resolving footprint -> lot belongs to P3, where the cut needs it anyway.

enum { SL_W1, SL_W2, SL_W3, SL_W4, SL_W5, SL_W6, SL_FPCORE, SL_PRIVATE, SL_FPREMOVE, SL_LOTREMOVEFP, SL_REMOVELOT,
       SL_APPLYLOT, SL_RESTORE, SL_GRIDADD, SL_GRIDREMOVE, SL_HIGHCOST, SL_MARKREMOVE, SL_GBUILD, SL_BLEND, SL_N, SL_SRC = 0xFF };
enum { SRC_NONE, SRC_IC, SRC_WEV, SRC_OBJ, SRC_FPEN, SRC_N };
static const int SN_N = 32, SN_G0 = 24, SN_WEV = 30, SN_FPEN = 31;
static const int SN_IC_N = 39, SN_IC_START = 35, SN_OBJ_N = 8;
// lot: 1 = lot pointer in argument `arg` (key at +0x48/+0x4C, NULL = lot 0), 2 = lot id in arguments arg, arg + 1
struct SnSite { DWORD at; u8 len; u8 pro[10]; DWORD target; u8 leaf; u8 lot; u8 arg; const char* name; };
// Prologues: whole instructions, no relative operand, no branch into the stolen bytes (capstone + raw branch scan on the
// Steam 1.67 exe, 2026-10-18; rows shared with kQlSites / kPv / kRgSites carry the same bytes). steerro-test re-checks
// every row on the image.
static const SnSite kSn[SN_N] = {
    {0x00665C50, 6, {0x81, 0xEC, 0x80, 0x00, 0x00, 0x00}, 0, SL_W1, 0, 0, "LotQuadTree_ApplyInsert (W1)"},
    {0x00666750, 5, {0x83, 0xEC, 0x60, 0x53, 0x55}, 0, SL_W2, 0, 0, "LotQuadTree_ApplyRemove (W2)"},
    {0x0062F8A0, 7, {0x8B, 0x44, 0x24, 0x08, 0x83, 0xEC, 0x14}, 0, SL_W3, 0, 0, "LotRouting_QuadTreeBuild (W3)"},
    {0x0062E680, 8, {0x83, 0xEC, 0x08, 0x53, 0x8B, 0x5C, 0x24, 0x14}, 0, SL_W5, 0, 0, "LotTable_Insert (W5)"},
    {0x0080E5B0, 5, {0x53, 0x8B, 0x5C, 0x24, 0x08}, 0, SL_W6, 0, 0, "Footprint_EnsureLevelPolygons (W6a)"},
    {0x0080E610, 8, {0x51, 0x57, 0x8B, 0xF9, 0x83, 0x7F, 0x38, 0x00}, 0, SL_W6, 0, 0, "Footprint_EnsureAllPolygons (W6b)"},
    {0x0080E980, 8, {0x83, 0xEC, 0x2C, 0x53, 0x8B, 0x5C, 0x24, 0x34}, 0, SL_W6, 0, 0, "footprint +0x78 rebuild (W6c)"},
    {0x0080EC30, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, SL_W6, 0, 0, "footprint +0xF0 transform (W6d)"},
    {0x0080E0B0, 7, {0x56, 0x8B, 0xF1, 0x83, 0x7E, 0x38, 0x00}, 0, SL_W6, 0, 0, "Footprint_InvalidatePolygons (W6e)"},
    {0x0080F6A0, 5, {0x8B, 0x54, 0x24, 0x08, 0x53}, 0, SL_W6, 0, 0, "Footprint_SetLevelPolygons (W6f)"},
    {0x0080CB40, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, SL_W6, 0, 0, "footprint +0x100 class 0xFEB848 (W6g)"},
    {0x00806770, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, SL_W6, 0, 0, "footprint +0x100 class 0xFEB970 (W6g)"},
    {0x0063CB90, 8, {0x83, 0xEC, 0x5C, 0x53, 0x8B, 0x5C, 0x24, 0x64}, 0, SL_W4, 0, 0, "LotGraph_Build (W4)"},
    {0x008321F0, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, SL_FPCORE, 0, 0, "RoutingWorld_UpdateObjectFootprintCore"},
    {0x00831BA0, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, SL_PRIVATE, 0, 0, "RoutingWorld_AddPrivateFootprint"},
    {0x0082A0C0, 5, {0x83, 0xEC, 0x08, 0x56, 0x57}, 0, SL_FPREMOVE, 0, 0, "RoutingWorld footprint remove 0x82A0C0"},
    {0x00635700, 7, {0x83, 0xEC, 0x34, 0x8B, 0x44, 0x24, 0x38}, 0, SL_LOTREMOVEFP, 2, 1, "LotRouting_RemoveObjectFootprints"},
    {0x00829D50, 10, {0x55, 0x56, 0x8B, 0xF1, 0x8D, 0xAE, 0x18, 0x09, 0x00, 0x00}, 0, SL_REMOVELOT, 2, 1, "RoutingWorld_RemoveLot"},
    {0x0082B590, 5, {0x83, 0xEC, 0x2C, 0x56, 0x57}, 0, SL_APPLYLOT, 1, 1, "RoutingWorld_ApplyLotUpdate"},
    {0x0082A190, 7, {0x8B, 0x44, 0x24, 0x04, 0x85, 0xC0, 0x56}, 0, SL_RESTORE, 1, 1, "RoutingWorld_RestoreLotBlockedBits"},
    {0x00636BF0, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, SL_GRIDADD, 1, 2, "PathPlanner_AddHangingFootprint"},
    {0x0062D9F0, 5, {0x83, 0xEC, 0x4C, 0x53, 0x55}, 0, SL_GRIDREMOVE, 2, 1, "footprint grid remove 0x62D9F0"},
    {0x006733C0, 7, {0x83, 0xEC, 0x14, 0x8B, 0x44, 0x24, 0x30}, 0, SL_HIGHCOST, 0, 0, "WaterGrid_MarkFootprintPolygon"},
    {0x00670510, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, SL_MARKREMOVE, 0, 0, "water grid mark 0x670510"},
    {0x0082A098, 5, {}, 0x006734A0, SL_GBUILD, 0, 0, "G build (message path)"},
    {0x00834A82, 5, {}, 0x006734A0, SL_GBUILD, 0, 0, "G build (BuildWorldRoutingData)"},
    {0x008352F1, 5, {}, 0x0082A030, SL_GBUILD, 0, 0, "WaterGrid_BuildFromWorld from 0x8352F1"},
    {0x00835390, 5, {}, 0x0082A030, SL_GBUILD, 0, 0, "WaterGrid_BuildFromWorld from 0x835390"},
    {0x008358B5, 5, {}, 0x0082A030, SL_GBUILD, 0, 0, "WaterGrid_BuildFromWorld from 0x8358B5"},
    {0x00C62AC0, 8, {0x83, 0xEC, 0x18, 0x83, 0x7C, 0x24, 0x24, 0x04}, 0, SL_BLEND, 0, 0, "TerrainData_ReloadJob"},
    {0x0078F2B0, 7, {0x83, 0xEC, 0x44, 0x8B, 0x44, 0x24, 0x4C}, 0, SL_SRC, 0, 0, "World_FireEvent"},
    {0x00947590, 5, {0x53, 0x8A, 0x5C, 0x24, 0x08}, 0, SL_SRC, 0, 0, "Footprint_SetEnabled"},
};

// IC binding table {fn, name} slots (tools/internal-calls-map.ts layout; slot = address of fn), expected fn checked first
struct SnIc { DWORD slot; DWORD fn; const char* name; };
static const SnIc kSnIcDef[SN_IC_N] = {
    {0x01160C98, 0x0074B540, "RouteManager_FootprintSetLockKeys"},        // E8
    {0x01160CA0, 0x0074B5C0, "RouteManager_FootprintAddLockKey"},
    {0x01160CA8, 0x0074B600, "RouteManager_FootprintRemoveLockKey"},
    {0x01160CB8, 0x0074B680, "RouteManager_FootprintClearLockKeys"},
    {0x01160CC8, 0x00757E10, "RouteManager_AddPortal"},                   // E9
    {0x01160CD8, 0x0074D3F0, "RouteManager_AddPortalLocationVariation"},
    {0x01160CE0, 0x0074B3B0, "RouteManager_AddDivingBoardPortals"},
    {0x01160CE8, 0x0074B3E0, "RouteManager_AddWaterSlidePortals"},
    {0x01160CF0, 0x0074B410, "RouteManager_AddPoolPortals"},
    {0x01160CF8, 0x0074B410, "RouteManager_AddPlatformPortals"},
    {0x01160D00, 0x0074B440, "RouteManager_AddStairPortals"},
    {0x01160D10, 0x0074D6B0, "RouteManager_RemovePortals"},
    {0x01160D18, 0x00758110, "RouteManager_SetPortalCost"},               // E10
    {0x01160D20, 0x00758220, "RouteManager_SetPortalAgeGenderFlags"},
    {0x01160D28, 0x0074B490, "RouteManager_SetPortalLockStatus"},         // E11
    {0x01160D08, 0x0074B470, "RouteManager_SetOceanPortalOwner"},         // E24
    {0x01160CD0, 0x0074B380, "RouteManager_DestroyPortalHandle"},         // other routing writers and epochs
    {0x01160D30, 0x0074B4D0, "RouteManager_MarkRoomForUpdate"},
    {0x01160C78, 0x0075DB50, "RouteManager_AddDiscourageFootprint"},      // E6
    {0x01160C80, 0x00754580, "RouteManager_RemoveDiscourageFootprint"},
    {0x01160C88, 0x0075DCF0, "RouteManager_AddPrivateFootprint"},         // E7
    {0x01160C90, 0x00754610, "RouteManager_RemovePrivateFootprint"},
    {0x01160DA8, 0x0074B6B0, "RouteManager_OnExitBuildBuy"},              // E13
    {0x011623B0, 0x007868A0, "World_LotClusterTreesImpl"},
    {0x01162BF0, 0x00788310, "World_DoorLockStateChangedImpl"},           // docs/105 door mirror refresh
    {0x01162670, 0x0078D360, "World_ObjectSetHiddenFlags"},               // E5
    {0x01162678, 0x0078D3E0, "World_ObjectSetHiddenFlagsWithWorldFootprint"},
    {0x011626A0, 0x0078D520, "World_ObjectEnableFootprint"},
    {0x011626B0, 0x0078D5B0, "World_ObjectResetFootprintState"},
    {0x01162C28, 0x0078AE40, "World_BuildRoutingDataImpl"},               // E19
    {0x011623B8, 0x007868E0, "World_BulldozeLotImpl"},                    // E15
    {0x01162D60, 0x00792CA0, "World_CreateHouseboatLotImpl"},
    {0x01162D68, 0x00788800, "World_DeleteHouseboatLotImpl"},
    {0x01162258, 0x007897D0, "World_LotSetTerrainHeightImpl"},            // E21
    {0x01162C88, 0x007883C0, "World_LotSetEntranceByTargetPointImpl"},    // docs/94 §8.4 (2)
    {0x011608F0, 0x00765160, "Route_Plan"},                               // START (SN_IC_START..)
    {0x011608E0, 0x00765490, "Route_Replan"},
    {0x011608F8, 0x00765240, "Route_PlanFromPoint"},
    {0x011608E8, 0x00765550, "Route_ReplanFromPosition"},
};
static SnIc g_snIc[SN_IC_N];  // kSnIcDef; selftest points slots at its own table

static const DWORD kSnObjIds[SN_OBJ_N] = {4, 6, 9, 0x0A, 0x0B, 0x0E, 0x18, 0x21};
typedef char(__cdecl* SnObjRegFn)(DWORD id, void* fn, LONG priority);   // ObjectEvents_Register 0x936BC0 (al = registered)
static SnObjRegFn g_snObjReg = (SnObjRegFn)(uintptr_t)0x00936BC0;
static DWORD* g_snObjHeads = (DWORD*)(uintptr_t)0x011DC2A8;              // 42 list heads, node {priority, fn, next}

static void* g_snJmp[SN_N];                 // trampoline (entry) or original callee (call site); NULL = shared or skipped
static void* volatile g_snIcOrig[SN_IC_N];  // the IC's own fn, our shims jump there
static volatile LONG g_snOn;

// --- per-thread source frames (sim thread) ---
struct SnFrame { DWORD* slot; DWORD ret; u8 src; u8 idx; };
struct SnThread { int n; SnFrame f[16]; LONG objDepth; };
static __declspec(thread) SnThread t_sn;
static void __cdecl SnLeaveThunk();

static void SnDrop(SnThread& t, DWORD* slot) { while (t.n && t.f[t.n - 1].slot <= slot) t.n--; }  // unwound frames

static void SnPush(SnThread& t, DWORD* slot, int src, int idx) {
    if (t.n == 16) { InterlockedIncrement(&ts3native_counters.snFrameFull); return; }
    SnFrame& f = t.f[t.n++];
    f.slot = slot;
    f.ret = *slot;
    f.src = (u8)src;
    f.idx = (u8)idx;
    *slot = (DWORD)(uintptr_t)SnLeaveThunk;
}

// same rule as PvLeave: the leaving frame is the one with the highest slot at or below `at`
static DWORD __cdecl SnLeave(DWORD* at) {
    SnThread& t = t_sn;
    int i = 0;
    while (i < t.n - 1 && t.f[i].slot > at) i++;
    const DWORD ret = t.f[i].ret;
    t.n = i;
    return ret;
}

static __declspec(naked) void __cdecl SnLeaveThunk() {
    __asm {
        push eax  // becomes the return address
        pushad
        pushfd
        lea eax, [esp + 36]
        push eax
        call SnLeave
        add esp, 4
        mov [esp + 36], eax
        popfd
        popad
        ret
    }
}

// --- dirty-lot set between route STARTs (any thread; tiny spin lock) ---
static volatile LONG g_snLotLock;
static unsigned __int64 g_snLots[16];
static LONG g_snLotN, g_snWrites;
static bool g_snLotFull, g_snUnknown;

static void SnLotLock() { while (InterlockedExchange(&g_snLotLock, 1)) YieldProcessor(); }
static void SnLotUnlock() { InterlockedExchange(&g_snLotLock, 0); }

static void SnMark(bool known, unsigned __int64 key) {
    SnLotLock();
    g_snWrites++;
    if (!known) g_snUnknown = true;
    else {
        int i = 0;
        while (i < g_snLotN && g_snLots[i] != key) i++;
        if (i == g_snLotN) { if (g_snLotN < 16) g_snLots[g_snLotN++] = key; else g_snLotFull = true; }
    }
    SnLotUnlock();
}

static int SnBin(LONG v, const LONG* top, int n) { int b = 0; while (b < n - 1 && v > top[b]) b++; return b; }

static void SnStart() {  // sim, at a route IC entry: close the window since the previous START
    Ts3nCounters& k = ts3native_counters;
    SnLotLock();
    const LONG n = g_snLotN, w = g_snWrites;
    const bool full = g_snLotFull, unk = g_snUnknown;
    g_snLotN = g_snWrites = 0;
    g_snLotFull = g_snUnknown = false;
    SnLotUnlock();
    static const LONG kLots[8] = {0, 1, 2, 3, 4, 5, 10, 0x7FFFFFFF}, kWrites[8] = {0, 2, 5, 10, 20, 50, 100, 0x7FFFFFFF};
    k.snStarts++;
    k.snStartLots[full ? 7 : SnBin(n, kLots, 8)]++;
    k.snStartWrites[SnBin(w, kWrites, 8)]++;
    if (unk) k.snStartUnknown++;
    if (full) k.snSetFull++;
}

static int SnSource(const SnThread& t, int* idx) {
    if (t.n) { *idx = t.f[t.n - 1].idx; return t.f[t.n - 1].src; }
    *idx = 0;
    return t.objDepth > 0 ? SRC_OBJ : SRC_NONE;
}

static bool SnLot(const SnSite& s, const DWORD* slot, unsigned __int64* key) {
    DWORD lo = 0, hi = 0;
    if (s.lot == 2) { lo = slot[s.arg]; hi = slot[s.arg + 1]; }
    else if (s.lot == 1) {
        const u8* lot = (const u8*)(uintptr_t)slot[s.arg];
        if (lot && (!PvRead(lot + 0x48, &lo) || !PvRead(lot + 0x4C, &hi))) return false;
    } else return false;
    *key = ((unsigned __int64)hi << 32) | lo;
    return true;
}

static void SnSeqNote(LONG* last, const char* what, DWORD at, DWORD tid) {
    const LONG seq = InterlockedIncrement(&ts3native_counters.snSeq);
    *last = seq;
    Log("routesnap %s #%ld at 0x%08lX (thread %lu, sim/worker/other %d)", what, seq, at, tid, PvSwClass(tid));
}

// object events: head nodes per id, one tail node (docs/76 §3.3)
static void SnObjHit(int i) {
    const DWORD tid = GetCurrentThreadId();
    const int cls = PvSwClass(tid);
    InterlockedIncrement(&ts3native_counters.snObj[i][cls]);
    if (cls == 0) t_sn.objDepth++;
}
template <int I> static char __cdecl SnObjHead(void*, void*) { SnObjHit(I); return 1; }
static char __cdecl SnObjTail(void*, void*) {
    if (t_sn.objDepth > 0) t_sn.objDepth--;
    return 1;
}
static void* const kSnObjHeads[SN_OBJ_N] = {(void*)SnObjHead<0>, (void*)SnObjHead<1>, (void*)SnObjHead<2>, (void*)SnObjHead<3>,
                                             (void*)SnObjHead<4>, (void*)SnObjHead<5>, (void*)SnObjHead<6>, (void*)SnObjHead<7>};

static bool SnObjListed(DWORD id, void* fn) {
    DWORD node = 0, f = 0;
    if (!PvRead(&g_snObjHeads[id], &node)) return false;
    for (int n = 0; node && n < 4096; n++) {
        if (!PvRead((const u8*)(uintptr_t)node + 4, &f)) return false;
        if (f == (DWORD)(uintptr_t)fn) return true;
        if (!PvRead((const u8*)(uintptr_t)node + 8, &node)) return false;
    }
    return false;
}

// sim, inside World_FireEvent id 7 (no object chain open there): register what is missing (the lists are freed with the
// object service, so a later world may need them again)
static void SnObjRegister() {
    Ts3nCounters& k = ts3native_counters;
    for (int i = 0; i < SN_OBJ_N; i++) {
        const DWORD id = kSnObjIds[i];
        if (!SnObjListed(id, kSnObjHeads[i])) {
            if (g_snObjReg(id, kSnObjHeads[i], 0x7FFFFFFF)) k.snObjNodes++; else k.snObjRegFails++;
        }
        if (!SnObjListed(id, (void*)SnObjTail)) {
            if (g_snObjReg(id, (void*)SnObjTail, (LONG)0x80000000)) k.snObjNodes++; else k.snObjRegFails++;
        }
    }
    if (k.snObjNodes) k.snReady |= 8;
}

static void SpNote(int i, const DWORD* slot);  // snap.cpp (P3 dirty marks)
static void SpIcNote(int i);
static void SpStart();
// slot = the return-address slot at the hooked instruction (a function entry or a call)
static void __cdecl SnEnter(int i, DWORD* slot) {
    Ts3nCounters& k = ts3native_counters;
    const SnSite& s = kSn[i];
    const DWORD tid = GetCurrentThreadId();
    const int cls = PvSwClass(tid);
    SnThread& t = t_sn;
    SnDrop(t, slot);
    SpNote(i, slot);
    if (i == SN_WEV) {  // World_FireEvent(arg 1, id): id read at 0x78F2B3 from [esp+0x4C] after sub esp,0x44
        const DWORD id = slot[2];
        InterlockedIncrement(&k.snWev[id < 95 ? id : 95]);
        if (cls != 0) { InterlockedIncrement(&k.snWevOffSim); return; }
        if (id == 7) { SnSeqNote(&k.snSeqEv7, "world event 7", s.at, tid); SnObjRegister(); }
        SnPush(t, slot, SRC_WEV, id < 255 ? id : 255);
        return;
    }
    if (i == SN_FPEN) {
        InterlockedIncrement(&k.snFpEn[cls]);
        if (cls == 0) SnPush(t, slot, SRC_FPEN, 0);
        return;
    }
    const int leaf = s.leaf;
    if (leaf == SL_BLEND && slot[3] != 4) return;  // the job's other phases (cmp [esp+0x24],4 at 0xC62AC3)
    InterlockedIncrement(&k.snLeaf[leaf][cls]);
    if (leaf == SL_GBUILD) {
        InterlockedIncrement(&k.snGSite[i - SN_G0]);
        SnSeqNote(&k.snSeqGBuild, "G build", s.at, tid);
        return;
    }
    if (leaf == SL_BLEND) return;  // main-thread render job (docs/94 §9.5 exception 1): counted, not a writer-layer mark
    unsigned __int64 key = 0;
    const bool known = SnLot(s, slot, &key);
    SnMark(known, key);
    if (cls != 0) return;
    int idx;
    const int src = SnSource(t, &idx);
    InterlockedIncrement(&k.snSrc[leaf][src]);
    if (src == SRC_IC) InterlockedIncrement(&k.snIcWrites[idx]);
    if (src != SRC_NONE) return;
    InterlockedIncrement(&k.snUnattributed);
    const LONG ret = (LONG)slot[0];  // the leaf's caller; only the sim gets here, so the table needs no interlocked insert
    int j = 0;
    while (j < 16 && k.snUaKey[j] && k.snUaKey[j] != ret) j++;
    if (j == 16) { InterlockedIncrement(&k.snUaOther); return; }
    k.snUaKey[j] = ret;
    InterlockedIncrement(&k.snUaN[j]);
}

static void __cdecl SnIcEnter(int i, DWORD* slot) {
    Ts3nCounters& k = ts3native_counters;
    InterlockedIncrement(&k.snIc[i]);
    const DWORD tid = GetCurrentThreadId();
    if (!RgIsSim(tid)) { InterlockedIncrement(&k.snIcOffSim); return; }
    SnThread& t = t_sn;
    SnDrop(t, slot);
    if (t.objDepth) { k.snObjOpenAtIc++; t.objDepth = 0; }  // a chain that stopped before our tail node
    SpIcNote(i);
    if (i >= SN_IC_START) { SnStart(); SpStart(); }
    SnPush(t, slot, SRC_IC, i);
}

#define SN_STUB(i) static __declspec(naked) void SnStub##i() { __asm pushad __asm pushfd __asm lea eax, [esp + 36] \
    __asm push eax __asm push i __asm call SnEnter __asm add esp, 8 __asm popfd __asm popad __asm jmp dword ptr [g_snJmp + i * 4] }
SN_STUB(0) SN_STUB(1) SN_STUB(2) SN_STUB(3) SN_STUB(4) SN_STUB(5) SN_STUB(6) SN_STUB(7) SN_STUB(8) SN_STUB(9) SN_STUB(10)
SN_STUB(11) SN_STUB(12) SN_STUB(13) SN_STUB(14) SN_STUB(15) SN_STUB(16) SN_STUB(17) SN_STUB(18) SN_STUB(19) SN_STUB(20)
SN_STUB(21) SN_STUB(22) SN_STUB(23) SN_STUB(24) SN_STUB(25) SN_STUB(26) SN_STUB(27) SN_STUB(28) SN_STUB(29) SN_STUB(30)
SN_STUB(31)
static void (*const kSnStubs[SN_N])() = {
    SnStub0, SnStub1, SnStub2, SnStub3, SnStub4, SnStub5, SnStub6, SnStub7, SnStub8, SnStub9, SnStub10, SnStub11, SnStub12,
    SnStub13, SnStub14, SnStub15, SnStub16, SnStub17, SnStub18, SnStub19, SnStub20, SnStub21, SnStub22, SnStub23, SnStub24,
    SnStub25, SnStub26, SnStub27, SnStub28, SnStub29, SnStub30, SnStub31};

#define SN_IC(i) static __declspec(naked) void SnIc##i() { __asm pushad __asm pushfd __asm lea eax, [esp + 36] \
    __asm push eax __asm push i __asm call SnIcEnter __asm add esp, 8 __asm popfd __asm popad __asm jmp dword ptr [g_snIcOrig + i * 4] }
SN_IC(0) SN_IC(1) SN_IC(2) SN_IC(3) SN_IC(4) SN_IC(5) SN_IC(6) SN_IC(7) SN_IC(8) SN_IC(9) SN_IC(10) SN_IC(11) SN_IC(12)
SN_IC(13) SN_IC(14) SN_IC(15) SN_IC(16) SN_IC(17) SN_IC(18) SN_IC(19) SN_IC(20) SN_IC(21) SN_IC(22) SN_IC(23) SN_IC(24)
SN_IC(25) SN_IC(26) SN_IC(27) SN_IC(28) SN_IC(29) SN_IC(30) SN_IC(31) SN_IC(32) SN_IC(33) SN_IC(34) SN_IC(35) SN_IC(36)
SN_IC(37) SN_IC(38)
static void (*const kSnIcShims[SN_IC_N])() = {
    SnIc0, SnIc1, SnIc2, SnIc3, SnIc4, SnIc5, SnIc6, SnIc7, SnIc8, SnIc9, SnIc10, SnIc11, SnIc12, SnIc13, SnIc14, SnIc15,
    SnIc16, SnIc17, SnIc18, SnIc19, SnIc20, SnIc21, SnIc22, SnIc23, SnIc24, SnIc25, SnIc26, SnIc27, SnIc28, SnIc29, SnIc30,
    SnIc31, SnIc32, SnIc33, SnIc34, SnIc35, SnIc36, SnIc37, SnIc38};

// one site at `at` (calling `target`, 0 = an entry): 1 hooked, 2 counted inside another stub of ours, 0 skipped
static int SnInstallAt(int i, DWORD at, DWORD target) {
    const SnSite& s = kSn[i];
    for (int q = 0; q < QL_N; q++)
        if (!target && g_qlTramp[q] && kQlSites[q].addr == at) { g_snQl[q] = i + 1; return 2; }
    for (int r = 0; r < RG_SITES; r++)
        if (!target && g_rgTramp[r] && kRgSites[r].addr == at) { g_snRg[r] = i + 1; return 2; }
    for (int p = 0; p < PV_N; p++)
        if (g_pvJmp[p] && kPv[p].at == at && kPv[p].target == target) { g_snPv[p] = i + 1; return 2; }
    u8 want[10];
    if (target) {
        want[0] = 0xE8;
        const LONG rel = (LONG)(target - (at + 5));
        memcpy(want + 1, &rel, 4);
    } else memcpy(want, s.pro, s.len);
    const u8* p = (const u8*)(uintptr_t)at;
    if (!Matches(p, want, s.len)) {
        char hex[64];
        if (Readable(p, s.len)) Hex(p, s.len, hex, sizeof(hex)); else strcpy_s(hex, "<unreadable>");
        Log("SKIP routesnap %s: bytes at 0x%08lX differ (found %s)", s.name, at, hex);
        return 0;
    }
    if (!target) {
        char name[64];
        sprintf_s(name, "%s (routesnap)", s.name);
        return (g_snJmp[i] = InstallDetour(name, at, s.pro, s.len, (void*)kSnStubs[i])) != NULL;
    }
    g_snJmp[i] = (void*)(uintptr_t)target;
    const LONG rel = (LONG)((DWORD)(uintptr_t)kSnStubs[i] - (at + 5));
    return Write((void*)(p + 1), &rel, 4) ? 1 : 0;
}

// one IC slot: the expected fn, else another owner (or a different exe) and the slot stays
static bool SnSwapIc(int i) {
    DWORD* slot = (DWORD*)(uintptr_t)g_snIc[i].slot;
    DWORD cur = 0;
    if (!PvRead(slot, &cur) || cur != g_snIc[i].fn) {
        Log("SKIP routesnap IC slot %s at 0x%08lX: holds 0x%08lX, expected 0x%08lX", g_snIc[i].name, g_snIc[i].slot, cur, g_snIc[i].fn);
        return false;
    }
    g_snIcOrig[i] = (void*)(uintptr_t)cur;
    const DWORD shim = (DWORD)(uintptr_t)kSnIcShims[i];
    return Write(slot, &shim, 4);
}

// [RouteSnap] Count=1: every site checked and hooked or shared now (DllMain, after [ProbeValues]); nodes at world event 7
static bool ApplyRouteSnap(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"RouteSnap", L"Count", 0, ini) && !GetPrivateProfileIntW(L"RouteSnap", L"Enabled", 0, ini)) { Log("route snapshot counters off (Count=0)"); return false; }
    Ts3nCounters& k = ts3native_counters;
    memcpy(g_snIc, kSnIcDef, sizeof(g_snIc));
    for (int i = 0; i < SN_N; i++) {
        const int r = SnInstallAt(i, kSn[i].at, kSn[i].target);
        if (r == 1) k.snHooks++; else if (r == 2) k.snShared++; else k.snSkipped++;
    }
    for (int i = 0; i < SN_IC_N; i++) if (SnSwapIc(i)) k.snIcSlots++;
    g_snOn = 1;
    k.snReady = (k.snHooks + k.snShared ? 1 : 0) | (g_snJmp[SN_WEV] ? 2 : 0) | (k.snIcSlots ? 4 : 0);
    Log("%s route snapshot counters: %ld sites hooked, %ld counted inside another stub, %ld skipped; %ld of %d IC slots",
        k.snSkipped || k.snIcSlots != SN_IC_N ? "PART" : "OK  ", k.snHooks, k.snShared, k.snSkipped, k.snIcSlots, SN_IC_N);
    return true;
}
