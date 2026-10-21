// TestUnseen ([UnseenProbe], unseen.cpp, docs/143). Included by selftest.cpp. Fakes for every game call; no game code runs.
struct UnFakeObj { float pos[4]; bool sim; };
static const DWORD kUnBitT = 1, kUnBitS = 0x80;
static int t_unSeenCls, t_unCalls;
static void* __fastcall UnFakeComp(void* obj, void*, DWORD bit) {
    UnFakeObj* o = (UnFakeObj*)obj;
    return bit == kUnBitT ? obj : bit == kUnBitS && o->sim ? obj : NULL;
}
static float* __fastcall UnFakePos(void* tc, void*, float* out) { memcpy(out, ((UnFakeObj*)tc)->pos, 16); return out; }
static int g_unFakeFrustum;
static void* __cdecl UnFakeFrustum() { return &g_unFakeFrustum; }
static u8 __fastcall UnFakeIn(const void*, void*, const float* s) { return s[0] > -10 && s[0] < 10; }  // on screen: |x| < 10
static float g_unFakeCam[2][3];
static float* __cdecl UnFakeCamPos(float* out) { memcpy(out, g_unFakeCam[0], 12); return out; }
static float* __cdecl UnFakeCamTgt(float* out) { memcpy(out, g_unFakeCam[1], 12); return out; }
static void __fastcall UnFakeAgent(void*, void*, float) {
    t_unSeenCls = t_unCls, t_unCalls++;
    UnAcq(0x0085FE10);        // steering acquire inside the update
    UnWait(0x00846D21, 700);  // avoidance wait inside the update
}
static int t_unUsfCls;
static void __fastcall UnFakeUsf(void*, void*, void*, DWORD, DWORD, DWORD) { t_unUsfCls = t_unCls; UnWait(0x00833593, 40); }
static u8 g_unFakeRoute[0x200];
static const u8* __fastcall UnFakeRouteLookup(const void*, void*, DWORD handle) { return handle == 7 ? g_unFakeRoute : NULL; }
static UnFakeObj* g_unFakeFound;
static void* __fastcall UnFakeFind(void*, void*, DWORD lo, DWORD hi) { return lo == 0x1234 && hi == 5 ? g_unFakeFound : NULL; }

static void TestUnseen() {
    Ts3nCounters& k = ts3native_counters;
    static_assert(offsetof(Ts3nCounters, unReady) == 0x3174 && offsetof(Ts3nCounters, unAgents) == 0x3188 &&
                  offsetof(Ts3nCounters, unAgentMaxUs) == 0x31A8 && offsetof(Ts3nCounters, unAcq) == 0x31B0 &&
                  offsetof(Ts3nCounters, unWaitN) == 0x31D4 && offsetof(Ts3nCounters, unWaitUs) == 0x3204 &&
                  offsetof(Ts3nCounters, unFp) == 0x3234 && offsetof(Ts3nCounters, unPlan) == 0x324C &&
                  offsetof(Ts3nCounters, unPlanUs) == 0x3264 && offsetof(Ts3nCounters, unReachX10) == 0x327C &&
                  offsetof(Ts3nCounters, unEaOff) == 0x3280 &&
                  sizeof(Ts3nCounters) == 3234 * 4, "counters v78 layout after v73 (docs/registry.md)");
    assert(k.version == 78);
    if (!g_qpf.QuadPart) QueryPerformanceFrequency(&g_qpf);
    // swap every game pointer for a fake
    const UnAgentFn agentSave = g_unAgentOrig;
    const UnUsfFn usfSave = g_unUsfOrig;
    const UnCompFn compSave = g_unComp;
    const UnPosFn posSave = g_unPos;
    const UnFrustumFn frSave = g_unFrustum;
    const UnInFrustumFn inSave = g_unInFrustum;
    const UnCamFn cpSave = g_unCamPos, ctSave = g_unCamTgt;
    const UnFindFn findSave = g_unFind;
    const AsRouteFn routeSave = g_unRoute;
    const DWORD *btSave = g_unBitTransform, *bsSave = g_unBitSim;
    u8* const* sysSave = g_unLocoSys;
    void* const* mgrSave = g_unObjMgr;
    const u8* const* rmSave = g_unRmSlot;
    const DWORD tidSave = g_unSimTid;
    g_unAgentOrig = UnFakeAgent, g_unUsfOrig = UnFakeUsf, g_unComp = UnFakeComp, g_unPos = UnFakePos, g_unFrustum = UnFakeFrustum;
    g_unInFrustum = UnFakeIn, g_unCamPos = UnFakeCamPos, g_unCamTgt = UnFakeCamTgt, g_unFind = UnFakeFind, g_unRoute = UnFakeRouteLookup;
    g_unBitTransform = &kUnBitT, g_unBitSim = &kUnBitS;

    // 1. the rule: reach = max(80, 2 |cam y - target y|) around target or camera; on screen always visible
    g_unFakeCam[0][0] = 0, g_unFakeCam[0][1] = 30, g_unFakeCam[0][2] = 0;  // camera 30 m above the target: reach 80
    memset(g_unFakeCam[1], 0, 12);
    UnRefreshCamera();
    assert(g_unCam.ok && g_unCam.reach == 80.0f && k.unReachX10 == 800);
    const float pNear[3] = {50, 0, 0}, pFar[3] = {100, 0, 0}, pFarCam[3] = {0, 100, 0};
    assert(UnClassify(pNear, false) == 0 && UnClassify(pFar, false) == 1 && UnClassify(pFar, true) == 0);
    assert(UnClassify(pFarCam, false) == 0);  // 100 m from the target, 70 m from the camera
    g_unFakeCam[0][1] = 60;                  // zoomed out: reach 120
    UnRefreshCamera();
    assert(g_unCam.reach == 120.0f && UnClassify(pFar, false) == 0);
    g_unFakeCam[0][1] = 30;
    UnRefreshCamera();

    // 2. agent updates: a visible Sim (list head) and an unseen car; the waits / acquires inside land in their class
    __declspec(align(16)) static UnFakeObj sim = {{2, 0, 0, 1}, true}, car = {{300, 0, 0, 1}, false};
    static u8 agentA[0x110], agentB[0x110], sys[0x50];
    *(void**)(agentA + 4) = &sim, *(void**)(agentB + 4) = &car;
    agentA[0xC8] = 1, agentB[0xC8] = 0;  // EA's own byte: A on screen, B off
    *(u8**)(sys + 0x40) = agentA + 0x40;
    static u8* sysPtr = sys;
    g_unLocoSys = &sysPtr;
    static Ts3nCounters before;
    memcpy(&before, &k, sizeof(k));
    UnAgentThunk(agentA, NULL, 0.033f);
    assert(t_unSeenCls == 1 && t_unCls == 0 && g_unSimTid == GetCurrentThreadId());
    UnAgentThunk(agentB, NULL, 0.033f);
    assert(t_unSeenCls == 2 && t_unCalls == 2);
    assert(k.unPasses == before.unPasses + 1);  // only the head started a pass
    assert(k.unEaOff[0] == before.unEaOff[0] && k.unEaOff[1] == before.unEaOff[1] + 1);
    assert(k.unAgents[0][0] == before.unAgents[0][0] + 1 && k.unAgents[1][1] == before.unAgents[1][1] + 1);
    assert(k.unAgents[0][1] == before.unAgents[0][1] && k.unAgents[1][0] == before.unAgents[1][0]);
    assert(k.unAcq[0][0] == before.unAcq[0][0] + 1 && k.unAcq[1][0] == before.unAcq[1][0] + 1);
    assert(k.unWaitN[0][1] == before.unWaitN[0][1] + 1 && k.unWaitUs[1][1] == before.unWaitUs[1][1] + 700);
    // outside an update: class 2; a non-steering key is "other"
    UnAcq(0x004E1234);
    UnWait(0x0062EF7A, 50);
    assert(k.unAcq[2][2] == before.unAcq[2][2] + 1 && k.unWaitN[2][3] == before.unWaitN[2][3] + 1);
    // the car comes into view: one flip
    car.pos[0] = 3;
    UnAgentThunk(agentB, NULL, 0.033f);
    assert(t_unSeenCls == 1 && k.unFlips == before.unFlips + 1 && k.unAgents[0][1] == before.unAgents[0][1] + 1);
    // no owner: run as is, not split
    *(void**)(agentB + 4) = NULL;
    UnAgentThunk(agentB, NULL, 0.033f);
    assert(t_unCalls == 4 && t_unSeenCls == 0 && k.unSkipped == before.unSkipped + 1);
    *(void**)(agentB + 4) = &car, car.pos[0] = 300;
    // no camera: every agent counts as visible (never unseen by error)
    g_unCam.ok = false;
    assert(UnClassify(pFar, false) == 0);
    UnRefreshCamera();

    // 3. footprint updates: classed by the object, the update's own wait inside the same class
    t_unUsfCls = -1;
    UnUsfHook(NULL, NULL, &car, 1, 0, 0);
    assert(t_unUsfCls == 2 && t_unCls == 0 && k.unFp[1] == before.unFp[1] + 1 && k.unWaitN[1][2] == before.unWaitN[1][2] + 1);
    UnUsfHook(NULL, NULL, NULL, 1, 0, 0);  // no object: class 2 (unknown), no class while it runs
    assert(t_unUsfCls == 0 && k.unFp[2] == before.unFp[2] + 1 && k.unWaitN[2][2] == before.unWaitN[2][2] + 1);

    // 4. plans: car-only route option (0x20 at route+0x158+0x28), follower id at route+0x40/+0x44
    static const u8 rmDummy = 0;
    static const u8* rmPtr = &rmDummy;
    static void* mgrPtr = (void*)&rmDummy;
    g_unRmSlot = &rmPtr, g_unObjMgr = &mgrPtr, g_unFakeFound = &car;
    memset(g_unFakeRoute, 0, sizeof(g_unFakeRoute));
    *(DWORD*)(g_unFakeRoute + 0x158 + 0x28) = 0x20 | 0x40 | 0x80;
    *(DWORD*)(g_unFakeRoute + 0x40) = 0x1234, *(DWORD*)(g_unFakeRoute + 0x44) = 5;
    int kind = -1, cls = -1;
    UnPlanClass(7, &kind, &cls);
    assert(kind == 1 && cls == 1);
    *(DWORD*)(g_unFakeRoute + 0x158 + 0x28) = 0x10;  // a Sim that may drive: not car-only
    g_unFakeFound = &sim;
    UnPlanClass(7, &kind, &cls);
    assert(kind == 0 && cls == 0);
    UnPlanClass(8, &kind, &cls);  // unknown handle
    assert(kind == 0 && cls == 2);

    g_unAgentOrig = agentSave, g_unUsfOrig = usfSave, g_unComp = compSave, g_unPos = posSave, g_unFrustum = frSave;
    g_unInFrustum = inSave, g_unCamPos = cpSave, g_unCamTgt = ctSave, g_unFind = findSave, g_unRoute = routeSave;
    g_unBitTransform = btSave, g_unBitSim = bsSave, g_unLocoSys = sysSave, g_unObjMgr = mgrSave, g_unRmSlot = rmSave;
    g_unSimTid = tidSave;
    g_unCam.ok = false, g_unCam.at.QuadPart = 0;
    memset(g_unLast, 0, sizeof(g_unLast));
    printf("UnseenProbe: visible / unseen classifier (ts3fixes reach rule), per-class agent updates, keyed acquires and waits, "
           "footprint updates and car-only plans: ok\n");
}
