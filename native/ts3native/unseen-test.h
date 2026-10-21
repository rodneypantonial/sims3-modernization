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
static u8* t_unSeenAgent;
static float t_unSeenPos0;
static void __fastcall UnFakeAgent(void*, void*, float) {
    t_unSeenCls = t_unCls, t_unCalls++, t_unSeenAgent = t_unAgent, t_unSeenPos0 = t_unPos[0];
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
    static_assert(offsetof(Ts3nCounters, unReady) == 0x32B4 && offsetof(Ts3nCounters, unAgents) == 0x32C8 &&
                  offsetof(Ts3nCounters, unAgentMaxUs) == 0x32E8 && offsetof(Ts3nCounters, unAcq) == 0x32F0 &&
                  offsetof(Ts3nCounters, unWaitN) == 0x3314 && offsetof(Ts3nCounters, unWaitUs) == 0x3344 &&
                  offsetof(Ts3nCounters, unFp) == 0x3374 && offsetof(Ts3nCounters, unPlan) == 0x338C &&
                  offsetof(Ts3nCounters, unPlanUs) == 0x33A4 && offsetof(Ts3nCounters, unReachX10) == 0x33BC &&
                  offsetof(Ts3nCounters, unEaOff) == 0x33C0 &&
                  offsetof(Ts3nCounters, utMode) == 0x33C8 && offsetof(Ts3nCounters, utWhy) == 0x33E0 &&
                  offsetof(Ts3nCounters, utPathUs) == 0x3414 && offsetof(Ts3nCounters, utViewerBad) == 0x3420 &&
                  sizeof(Ts3nCounters) == 3337 * 4, "counters v79 layout after v78 (docs/registry.md)");
    assert(k.version == 79);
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
    assert(t_unSeenAgent == agentA && t_unSeenPos0 == 2 && t_unAgent == NULL);  // [UnseenThrottle] context, cleared after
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
    // with design U on 0x833560 the probe sits behind design U's stub: design U's way to the body reaches the probe first
    const UsfFn duSave = g_usfOrig;
    g_usfOrig = (UsfFn)UnFakeUsf;  // stands for design U's trampoline
    g_unUsfOrig = g_usfOrig, g_usfOrig = UnUsfHook;  // as ApplyUnseenProbe with usfReady
    t_unUsfCls = -1;
    g_usfOrig(NULL, NULL, &car, 0, 1, 0);  // a deferred record applied at a drain: classed by the object
    assert(t_unUsfCls == 2 && k.unFp[1] == before.unFp[1] + 2);
    g_usfOrig = duSave, g_unUsfOrig = UnFakeUsf;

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
           "footprint updates (own detour and behind design U) and car-only plans: ok\n");
}

// ---- TestUnseenThrottle ([UnseenThrottle] phase 1, docs/143 §6): stagger, snap-back rules, empty-result semantics ----
static float g_utFRest = 100, g_utFLen = 50, g_utFProg = 20;
static bool g_utFFault;
static int g_utFListCalls;
static unsigned __int64 __fastcall UtFakeCur(void*, void*) { return 0x0000000500000007ull; }
static float __cdecl UtFakeRemain(void* path, DWORD lo, DWORD hi) {
    if (g_utFFault) return *(volatile float*)(uintptr_t)8;  // access violation: the caught path fault
    assert(path && lo == 7 && hi == 5);
    InterlockedDecrement((volatile LONG*)((u8*)path + 4));  // the game's 0x8469F0 releases its by-value path ref
    return g_utFRest;
}
static float __fastcall UtFakeLen(void*, void*) { return g_utFLen; }
static float __fastcall UtFakeProg(void*, void*, DWORD lo, DWORD hi) { assert(lo == 7 && hi == 5); return g_utFProg; }
static void __cdecl UtFakeList(void* part, void* path, void* vec, DWORD a3, DWORD a4) {
    assert(part && path && vec && a3 == 0 && a4 == 0);
    g_utFListCalls++;
    ((DWORD*)vec)[0] = 0x100, ((DWORD*)vec)[1] = 0x108;  // one obstacle id
}
static void __cdecl UtFakeListAny(void*, void*, void*, DWORD, DWORD) { g_utFListCalls++; }
static u8 UtMsg(DWORD code, DWORD v) { return UtViewerMsg(v, 0x82000000 | code << 16); }
static u8 UtMsgF(DWORD code, float f) { DWORD v; memcpy(&v, &f, 4); return UtMsg(code, v); }
static void UtPush(const float (*p)[3], int n, int endCount) {
    assert(UtMsg(1, n));
    for (int i = 0; i < n; i++) assert(UtMsgF(2, p[i][0]) && UtMsgF(3, p[i][1]) && UtMsgF(4, p[i][2]));
    UtMsg(5, endCount);
}

static void TestUnseenThrottle() {
    Ts3nCounters& k = ts3native_counters;
    const UtListFn origSave = g_utOrig;
    const UtRemainFn remSave = g_utRemain;
    const LONG modeSave = k.utMode, everySave = k.utEvery, passSave = k.unPasses;
    const bool onSave = g_utOn, needSave = g_utNeedViewers;
    g_utOrig = UtFakeList, g_utRemain = UtFakeRemain;
    k.utEvery = 4, g_utNeedViewers = true;
    static void* pathVt[0x130 / 4];
    static void* partVt[8];
    pathVt[0x12C / 4] = (void*)UtFakeLen, pathVt[0xA4 / 4] = (void*)UtFakeProg, partVt[0x10 / 4] = (void*)UtFakeCur;
    static void* path[2] = {pathVt, (void*)1};  // +4 = intrusive refcount, one ref held by the caller
    static u8 agent[0x110], agent2[0x110], owner[0x10], owner2[0x10];
    *(void***)(agent + 8) = partVt, *(void***)(agent2 + 8) = partVt;
    *(u8**)(agent + 4) = owner, *(u8**)(agent2 + 4) = owner2;
    *(DWORD*)(owner + 8) = 1, *(DWORD*)(owner2 + 8) = 2;  // owner ids: the stagger key
    *(DWORD*)(agent + 0x94) = 1, *(DWORD*)(agent2 + 0x94) = 1;
    memset(g_utPrev, 0, sizeof(g_utPrev));
    static Ts3nCounters b;
    memcpy(&b, &k, sizeof(k));
    // one locomotion call as the game makes it inside agent `a`'s update; returns 1 = ran (vector filled), 0 = skipped
    auto call = [&](u8* a, int cls, void* part) -> int {
        t_unAgent = a, t_unCls = cls;
        DWORD vec[4] = {0, 0, 0, 0x1004310};  // as zeroed at 0x957388..0x957396
        const int before = g_utFListCalls;
        UtListThunk(part, path, vec, 0, 0);
        t_unAgent = NULL, t_unCls = 0;
        assert(path[1] == (void*)1);  // path refcount unchanged (0.36.13 dropped one per path test: the bp-ut-play hang)
        const bool ran = g_utFListCalls != before;
        assert(ran ? vec[0] == 0x100 : vec[0] == 0 && vec[1] == 0 && vec[2] == 0 && vec[3] == 0x1004310);  // skipped = empty
        return ran ? 1 : 0;
    };
    const float far1[1][3] = {{1000, 0, 1000}}, near1[1][3] = {{10, 0, 0}};
    memset(t_unPos, 0, sizeof(t_unPos));

    // 1. viewer channel: refused while not installed; sequence and count checked; a good table goes live
    g_utOn = false;
    assert(UtMsg(1, 1) == 0);
    g_utOn = true;
    g_utView.at = 0;
    UtPush(far1, 1, 2);  // count mismatch: refused, table stays stale
    assert(k.utViewerBad == b.utViewerBad + 1 && !g_utView.at);
    assert(UtMsgF(4, 1.0f) == 0 && k.utViewerBad == b.utViewerBad + 2);  // z outside BEGIN .. END
    // 2. no fresh table: every call runs (NeedViewers=1)
    k.utMode = 1, k.unPasses = 0;
    assert(call(agent, 2, agent + 8) == 1 && k.utWhy[UTW_NOVIEW] == b.utWhy[UTW_NOVIEW] + 1);
    UtPush(far1, 1, 1);
    assert(k.utViewers == 1 && k.utViewerPushes == b.utViewerPushes + 1 && (k.utReady & 2) && g_utView.at);

    // 3. stagger: after the first tick following a hold, agent 1 (id 1) runs at passes 3, 7; agent 2 (id 2) at 2, 6
    assert(call(agent, 2, agent + 8) == 1 && k.utWhy[UTW_AFTER] == b.utWhy[UTW_AFTER] + 1);  // NOVIEW held last time
    assert(call(agent2, 2, agent2 + 8) == 1 && k.utWhy[UTW_AFTER] == b.utWhy[UTW_AFTER] + 2);  // not seen before
    int runs1 = 0, runs2 = 0, mask1 = 0, mask2 = 0;
    for (int pass = 1; pass <= 8; pass++) {
        k.unPasses = pass;
        const int r1 = call(agent, 2, agent + 8), r2 = call(agent2, 2, agent2 + 8);
        runs1 += r1, runs2 += r2, mask1 |= r1 << pass, mask2 |= r2 << pass;
    }
    assert(runs1 == 2 && runs2 == 2 && mask1 == ((1 << 3) | (1 << 7)) && mask2 == ((1 << 2) | (1 << 6)));
    assert(k.utSkipped == b.utSkipped + 12 && k.utWhy[UTW_TURN] == b.utWhy[UTW_TURN] + 4);

    // 4. snap-back rules on a would-skip pass (pass 1: neither agent's turn); each held reason makes the next call run too
    k.unPasses = 1;
    auto expect = [&](int why) {
        const LONG n = k.utWhy[why];
        assert(call(agent, 2, agent + 8) == 1 && k.utWhy[why] == n + 1);
    };
    auto settle = [&]() {  // the tick after: runs once more (AFTER), then skips again
        const LONG n = k.utWhy[UTW_AFTER];
        assert(call(agent, 2, agent + 8) == 1 && k.utWhy[UTW_AFTER] == n + 1);
        assert(call(agent, 2, agent + 8) == 0);
    };
    g_utFRest = 10, expect(UTW_NEAR), g_utFRest = 100, settle();       // near goal (<= 15 m)
    g_utFRest = NAN, expect(UTW_NEAR), g_utFRest = 100, settle();      // NaN never skips
    g_utFProg = 2, expect(UTW_PORTAL), g_utFProg = 20, settle();       // a portal just crossed
    g_utFProg = 48, expect(UTW_PORTAL), g_utFProg = 20, settle();      // a portal ahead (50 - 48 <= 3 m)
    {  // a fault in the path tests runs the call; the ref added before the faulting call is leaked, never released twice
        g_utFFault = true;
        t_unAgent = agent, t_unCls = 2;
        DWORD vec[4] = {};
        const LONG n = k.utWhy[UTW_PATH];
        UtListThunk(agent + 8, path, vec, 0, 0);
        t_unAgent = NULL, t_unCls = 0;
        assert(k.utWhy[UTW_PATH] == n + 1 && path[1] == (void*)2);
        path[1] = (void*)1, g_utFFault = false, settle();
    }
    {
        t_unAgent = agent, t_unCls = 2;
        DWORD vec[4] = {};
        const LONG n = k.utWhy[UTW_PATH];
        g_utOrig = UtFakeListAny;
        UtListThunk(agent + 8, NULL, vec, 0, 0);  // no path: runs
        g_utOrig = UtFakeList;
        t_unAgent = NULL, t_unCls = 0;
        assert(k.utWhy[UTW_PATH] == n + 1);
        settle();
    }
    { const LONG n = k.utWhy[UTW_VISIBLE]; assert(call(agent, 1, agent + 8) == 1 && k.utWhy[UTW_VISIBLE] == n + 1); settle(); }
    agent[0xC8] = 1, expect(UTW_EAON), agent[0xC8] = 0, settle();
    *(DWORD*)(agent + 0x94) = 4, expect(UTW_STATE), *(DWORD*)(agent + 0x94) = 1, settle();  // paddleboat: not throttled
    { const LONG n = k.utWhy[UTW_LINKED]; assert(call(agent, 2, agent2 + 8) == 1 && k.utWhy[UTW_LINKED] == n + 1); settle(); }
    UtPush(near1, 1, 1), expect(UTW_VIEWER), UtPush(far1, 1, 1), settle();  // a household Sim within 80 m
    g_utView.at = GetTickCount() - 5000, expect(UTW_NOVIEW), UtPush(far1, 1, 1), settle();  // stale table
    g_utNeedViewers = false, g_utView.at = 0;
    assert(call(agent, 2, agent + 8) == 0);  // NeedViewers=0: a stale table is no reason
    g_utNeedViewers = true, UtPush(far1, 1, 1);
    // no agent context (update not classified) and the runtime switch off: every call runs
    { const LONG n = k.utWhy[UTW_NOAGENT]; assert(call(NULL, 0, agent + 8) == 1 && k.utWhy[UTW_NOAGENT] == n + 1); }
    k.utMode = 0;
    { const LONG n = k.utWhy[UTW_OFF]; assert(call(agent, 2, agent + 8) == 1 && k.utWhy[UTW_OFF] == n + 1); }
    k.utMode = 1;
    assert(k.utCalls - b.utCalls == k.utRun - b.utRun + k.utSkipped - b.utSkipped);

    g_utOrig = origSave, g_utRemain = remSave;
    k.utMode = modeSave, k.utEvery = everySave, k.unPasses = passSave;
    g_utOn = onSave, g_utNeedViewers = needSave;
    g_utView.at = 0, g_utView.n = 0, g_utInOpen = false;
    memset(g_utPrev, 0, sizeof(g_utPrev));
    printf("UnseenThrottle: viewer channel, stagger (each agent 1 call in 4, spread by id), snap-back rules (visible, EA byte, "
           "state, linked, viewer, stale table, near goal, portal, path fault, first tick after), skipped call = empty vector: ok\n");
}
