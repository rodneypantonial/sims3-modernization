// H6 S2b (docs/60 §2.3): count-only stubs on the docs/60 §2.2 closure sites, so the S3b closures are sized before they
// exist. Included by ts3native.cpp after routegate.cpp (shares its frame stack, leave thunk, job and thread tests).
// Measurement only: every stub counts and then runs the game's code; nothing waits, nothing is skipped.
//
// Per site (docs/60 §2.2 row): #1 the worker's quadtree readers 0x6583E0 / 0x83B3A0 push a reader frame (worker only), so
// a worker entry into the quadtree leaves 0x681820 / 0x681E00 outside a reader is a third consumer (vfRtQtBare, must be 0);
// the mutators 0x6823E0 / 0x682080 / 0x6819B0 count while a job runs. #4 ObjectService_DestroyById 0x939420: in a job, off
// the sim thread. #5 worker lot lookups 0xC688A0, worker ApplyPendingUpdates 0x82C420 with P+0x10E set, lot index
// rebuilds 0xC68680 during a job by thread. #6 save, BuildRoutingData and lot save entries during a job. #9 the routing
// debug frame during a job. #10 world init / teardown during a job. On the sim thread the destroy and mutator entries also
// close the G11 window (routegate.cpp). Mode 1 (sync): the sim thread waits in RunPlan, so its in-job counts must be 0 and
// the worker's give per-job frequencies (divide by workerCalls).
// Prologues verified on the Steam 1.67 exe (docs/60 §2.2, capstone re-read 2026-10-16): whole instructions, no relative
// operand (0x78AE40 has an absolute one, copied as is). Each site installs on its own; a differing prologue skips that site.

enum { RT_QREAD, RT_QWRITE, RT_QLEAF, RT_DESTROY, RT_LOTGRID, RT_PENDING, RT_IDXREBUILD, RT_SAVE, RT_BRD, RT_LOTSAVE, RT_DEBUG,
       RT_TEARDOWN };
struct RtSite { DWORD addr; u8 len; u8 pro[10]; u8 kind; const char* name; };
static const int RT_N = 18;
static const RtSite kRtSites[RT_N] = {
    {0x006583E0, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, RT_QREAD, "Routing_PhysicsRayVertical"},
    {0x0083B3A0, 5, {0x83, 0xEC, 0x10, 0x53, 0x55}, RT_QREAD, "Routing_PhysicsRangeQuery"},
    {0x006823E0, 7, {0x53, 0x56, 0x57, 0x8B, 0x7C, 0x24, 0x14}, RT_QWRITE, "Realm_AddShape"},
    {0x00682080, 6, {0x56, 0x8B, 0xF1, 0x8B, 0x4E, 0x0C}, RT_QWRITE, "Realm_RemoveShape"},
    {0x006819B0, 6, {0x56, 0x57, 0x8B, 0x7C, 0x24, 0x0C}, RT_QWRITE, "LooseQuadTree_Reinsert"},
    {0x00681820, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, RT_QLEAF, "quadtree ray leaf"},
    {0x00681E00, 7, {0x8B, 0x41, 0x08, 0xD9, 0x44, 0x24, 0x08}, RT_QLEAF, "quadtree range leaf"},
    {0x00939420, 5, {0x83, 0xEC, 0x08, 0x53, 0x56}, RT_DESTROY, "ObjectService_DestroyById"},
    {0x00C688A0, 6, {0x83, 0xEC, 0x08, 0x56, 0x8B, 0xF1}, RT_LOTGRID, "WorldManager_LotGridLookup"},
    {0x0082C420, 9, {0x57, 0x8B, 0xF9, 0x8B, 0x87, 0x5C, 0x09, 0x00, 0x00}, RT_PENDING, "RoutingWorld_ApplyPendingUpdates"},
    {0x00C68680, 6, {0x83, 0xEC, 0x1C, 0x53, 0x55, 0x56}, RT_IDXREBUILD, "WorldManager_RebuildLotIndex"},
    {0x00AAC110, 6, {0x81, 0xEC, 0x30, 0x04, 0x00, 0x00}, RT_SAVE, "Save_WritePackage"},
    {0x0078AE40, 7, {0x56, 0x8B, 0x35, 0xC4, 0xCB, 0x1E, 0x01}, RT_BRD, "IC_World_BuildRoutingDataImpl"},  // absolute operand
    {0x008361B0, 6, {0x56, 0x57, 0x8B, 0x7C, 0x24, 0x0C}, RT_LOTSAVE, "RoutingSystem_SaveLot"},
    {0x00818EA0, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, RT_DEBUG, "RoutingDebug_FrameUpdate"},
    {0x00829410, 5, {0x53, 0x56, 0x8B, 0xF1, 0x57}, RT_TEARDOWN, "RoutingWorld_LockedOp_WorldInit"},
    {0x0082D140, 5, {0x83, 0xEC, 0x0C, 0x53, 0x55}, RT_TEARDOWN, "RoutingWorld_Clear"},
    {0x008299E0, 10, {0x53, 0x56, 0x8B, 0xF1, 0x8D, 0x9E, 0x18, 0x09, 0x00, 0x00}, RT_TEARDOWN, "RoutingWorld_DestroyPlanners"},
};
static void* g_rtTramp[RT_N];
static volatile LONG g_rtVf[RT_N];  // Verify probe index + 1 counted from inside the stub, 0 = none

static inline int RtRole(DWORD tid) {  // 0 main, 1 sim, 2 worker, 3 other
    return tid == g_mainTid ? 0 : RgIsSim(tid) ? 1 : RgIsWorker(tid) ? 2 : 3;
}

static void __cdecl RtEnter(int i, DWORD* slot) {
    if (g_rtVf[i]) VfEnter(g_rtVf[i] - 1, slot);
    Ts3nCounters& k = ts3native_counters;
    if (!k.rtReady) return;
    const RtSite& s = kRtSites[i];
    const DWORD tid = GetCurrentThreadId();
    const bool worker = RgIsWorker(tid), job = RgJobLive();
    RgThread& t = t_rg;
    RgDrop(t, slot);
    const char* note = NULL;
    switch (s.kind) {
        case RT_QREAD:
            if (!worker) break;
            if (!t.readers) InterlockedIncrement(&k.vfRtQtReads);
            RgPush(t, slot, 1);
            break;
        case RT_QLEAF:
            if (worker && !t.readers) { InterlockedIncrement(&k.vfRtQtBare); note = "quadtree read outside a reader"; }
            break;
        case RT_QWRITE:
            if (job) { InterlockedIncrement(&k.vfRtQtWriteInJob); if (worker) note = "quadtree write on the worker"; }
            G11Touch(G11_QTWRITE);
            break;
        case RT_DESTROY:
            if (job) InterlockedIncrement(&k.vfRtDestroyInJob);
            if (!RgIsSim(tid)) { InterlockedIncrement(&k.vfRtDestroyOffSim); note = "destroy off the sim thread"; }
            G11Touch(G11_DESTROY);
            break;
        case RT_LOTGRID:
            if (worker) InterlockedIncrement(&k.vfRtLotGridWorker);
            break;
        case RT_PENDING: {  // thiscall, ecx = routing world (pushad slot -2); P = [world+0x95C], pending flag P+0x10E
            const u8* world = (const u8*)(uintptr_t)slot[-2];
            const u8* p = worker && world ? *(const u8* const*)(world + 0x95C) : NULL;
            if (p && p[0x10E]) { InterlockedIncrement(&k.vfRtPendingInJob); note = "pending lot updates applied by the worker"; }
            break;
        }
        case RT_IDXREBUILD:
            if (job) { InterlockedIncrement(&k.vfRtLotIdxRebuildInJob[RtRole(tid)]); note = "lot index rebuild during a job"; }
            break;
        case RT_SAVE: if (job) { InterlockedIncrement(&k.vfRtDrainSave); note = "save during a job"; } break;
        case RT_BRD: if (job) { InterlockedIncrement(&k.vfRtDrainBrd); note = "BuildRoutingData during a job"; } break;
        case RT_LOTSAVE: if (job) { InterlockedIncrement(&k.vfRtDrainLotSave); note = "lot save during a job"; } break;
        case RT_DEBUG: if (job) InterlockedIncrement(&k.vfRtDebugSkip); break;
        case RT_TEARDOWN: if (job) { InterlockedIncrement(&k.vfRtTeardownInJob); note = "world init/teardown during a job"; } break;
    }
    if (note) RgNoteAs(32 + i, s.name, s.addr, note, VfRealRet(slot), (LONG)tid);
}

#define RT_STUB(i) static __declspec(naked) void RtStub##i() { __asm pushad __asm pushfd __asm lea eax, [esp + 36] \
    __asm push eax __asm push i __asm call RtEnter __asm add esp, 8 __asm popfd __asm popad __asm jmp dword ptr [g_rtTramp + i * 4] }
RT_STUB(0) RT_STUB(1) RT_STUB(2) RT_STUB(3) RT_STUB(4) RT_STUB(5) RT_STUB(6) RT_STUB(7) RT_STUB(8) RT_STUB(9) RT_STUB(10)
RT_STUB(11) RT_STUB(12) RT_STUB(13) RT_STUB(14) RT_STUB(15) RT_STUB(16) RT_STUB(17)
static void (*const kRtStubs[RT_N])() = {RtStub0, RtStub1, RtStub2, RtStub3, RtStub4, RtStub5, RtStub6, RtStub7, RtStub8, RtStub9,
                                         RtStub10, RtStub11, RtStub12, RtStub13, RtStub14, RtStub15, RtStub16, RtStub17};

// [RouteGate] Sites=1 (needs the gate installed: job and thread tests, G11): one detour per docs/60 §2.2 site.
static void InstallRtSites(const wchar_t* ini, bool gate) {
    if (!GetPrivateProfileIntW(L"RouteGate", L"Sites", 0, ini)) { Log("route gate sites off (Sites=0)"); return; }
    if (!gate) { Log("SKIP route gate sites: the gate itself is not installed"); return; }
    LONG ready = 0;
    int n = 0;
    for (int i = 0; i < RT_N; i++) {
        char name[64];
        sprintf_s(name, "%s (route gate site)", kRtSites[i].name);
        if ((g_rtTramp[i] = InstallDetour(name, kRtSites[i].addr, kRtSites[i].pro, kRtSites[i].len, (void*)kRtStubs[i])) != NULL) {
            ready |= 1 << i;
            n++;
        }
    }
    ts3native_counters.rtReady = ready;
    Log("%s route gate sites: %d of %d docs/60 2.2 sites (count only), ready 0x%lX", n == RT_N ? "OK  " : "PART", n, RT_N, ready);
}
