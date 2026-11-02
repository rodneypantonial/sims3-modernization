// TestUnseenRootMotion ([UnseenRootMotion], unseenrm.cpp, docs/228). Included by selftest.cpp after unseenanim-test.h.
// Fakes only; no game code runs (the naked jump stub RmSubStub is not exercised). Fake actor list in EA's layout (next link at
// entry +0x18, entry = link - 0x18, cursor at list +0x10, sentinel = list - 0x18), fake root-motion test (entry +0x2C bit 15),
// fake rig (+0x24, +0xB0 set), fake owner (refcount +4, vtable +0 release). Checks: EA's step count for k ticks; the Mode 1
// shortlist walks call the pose in exactly EA's order with EA's dts (reference loop below); off / full shortlist / list changed
// since walk 1 hand everything to EA; a list change inside a walk hands the remaining steps to EA with the right dt, and EA's
// steps from there give the same calls as EA alone; refcount pair and release as EA; rmLateRm; flips.
struct RmFakeOwner { void** vt; LONG ref; };
static LONG g_rmFakeRel;
static void __fastcall RmFakeRelease(void*, void*, int) { g_rmFakeRel++; }
static void* g_rmFakeVt[1] = {(void*)RmFakeRelease};
static bool __fastcall RmFakeTest(void* e) { return (*(const DWORD*)((const u8*)e + 0x2C) & 0x8000) != 0; }
static void __fastcall RmFakeTs(void*, void*, float) {}
static struct { void* a; float dt; } g_rmFakeLog[64];
static int g_rmFakeN;
static u8 *g_rmFakeTrigger, *g_rmFakeVictim, *g_rmFakeList;  // pose of trigger unlinks victim (once)
static void RmFakeUnlink(u8* list, u8* v) {
    for (u8* link = list;; ) {  // link = some entry's +0x18 (or the list head)
        u8* nx = *(u8**)link;
        if (nx == v + 0x18) {
            *(u8**)link = *(u8**)(v + 0x18);
            if (*(u8**)(list + 0x10) == v) *(u8**)(list + 0x10) = *(u8**)(v + 0x18) - 0x18;  // EA keeps the cursor valid
            return;
        }
        if (nx == list) return;
        link = nx;
    }
}
static void __fastcall RmFakePose(void* a, void*, float dt) {
    if (g_rmFakeN < 64) g_rmFakeLog[g_rmFakeN].a = a, g_rmFakeLog[g_rmFakeN].dt = dt;
    g_rmFakeN++;
    if (a == g_rmFakeTrigger) RmFakeUnlink(g_rmFakeList, g_rmFakeVictim), g_rmFakeTrigger = NULL;
}
// EA's sub-step section (0x571C8E..0x571E08) on the fake list
static void RmRefWalk(u8* list, float s) {
    u8* const sent = list - 0x18;
    u8* const head = *(u8**)list;
    *(u8**)(list + 0x10) = head ? head - 0x18 : NULL;
    while (*(u8**)(list + 0x10) != sent) {
        u8* e = *(u8**)(list + 0x10);
        u8* nx = *(u8**)(e + 0x18);
        *(u8**)(list + 0x10) = nx ? nx - 0x18 : NULL;
        const u8* rig = *(const u8* const*)(e + 0x24);
        if (RmFakeTest(e) && rig && *(void* const*)(rig + 0xB0)) RmFakePose(e, NULL, s);
    }
}
static void RmRefSub(u8* list, float d) {
    const float c = *g_rmStepC;
    while (d >= c) d -= c, RmRefWalk(list, c);
    if (d >= *g_rmRemC) RmRefWalk(list, d);
}

static void TestUnseenRootMotion() {
    Ts3nCounters& k = ts3native_counters;
    static Ts3nCounters saved;
    memcpy(&saved, &k, sizeof k);
    const RmStepFn tsSave = g_rmTsOrig, poseSave = g_rmPoseOrig;
    const RmTestFn testSave = g_rmTest;
    const float *cSave = g_rmStepC, *rSave = g_rmRemC;
    const DWORD tidSave = g_aaTid;
    static const float c30 = 1.0f / 30, c60 = 1.0f / 60;
    g_rmTsOrig = RmFakeTs, g_rmPoseOrig = RmFakePose, g_rmTest = RmFakeTest, g_rmStepC = &c30, g_rmRemC = &c60;
    g_aaTid = GetCurrentThreadId();
    if (!g_qpf.QuadPart) QueryPerformanceFrequency(&g_qpf);

    // EA's step count: dt = k x 1/30 gives k walks (k steps, or k-1 plus the remainder walk on float noise)
    for (int n = 0; n <= 10; n++) {
        bool rem;
        const int s = RmStepsFor((float)n * c30, &rem);
        assert((s == n && !rem) || (n > 0 && s == n - 1 && rem));
    }
    assert(RmKBucket(0) == 0 && RmKBucket(3) == 3 && RmKBucket(5) == 4 && RmKBucket(7) == 5 && RmKBucket(9) == 6 && RmKBucket(10) == 7);

    // list: 6 actors; 1 and 4 root motion with rig (flagged in walk 1), 5 root motion without rig, others none
    enum { N = 7 };
    static u8 ent[N][0x30], rig[0xB4], list0[0x30];
    static RmFakeOwner own[N];
    u8* const list = list0 + 0x18;  // sentinel entry = list0, so list - 0x18 stays inside the buffer
    g_rmFakeList = list;
    *(void**)(rig + 0xB0) = rig;
    auto build = [&](int n) {
        memset(ent, 0, sizeof ent), memset(list0, 0, sizeof list0);
        for (int i = 0; i < n; i++) {
            own[i].vt = g_rmFakeVt, own[i].ref = 1;
            *(void**)(ent[i] + 4) = &own[i];
            *(u8**)(ent[i] + 0x18) = i + 1 < n ? ent[i + 1] + 0x18 : list;
            if (i == 1 || i == 4) *(DWORD*)(ent[i] + 0x2C) = 0x8000, *(void**)(ent[i] + 0x24) = rig;
            if (i == 5) *(DWORD*)(ent[i] + 0x2C) = 0x8000;
        }
        *(u8**)list = ent[0] + 0x18;
    };
    auto walk1 = [&](float dt) {  // pass start + EA's walk 1 through our thunks
        g_rmPassN = 0;  // never a sampled pass here (classification needs the game)
        RmPassBegin(dt);
        LARGE_INTEGER t;
        QueryPerformanceCounter(&t);
        RmPassClock(t);
        for (u8* e = *(u8**)list - 0x18; e != list - 0x18; e = *(u8**)(e + 0x18) - 0x18) {
            RmTsThunk(e, NULL, dt);
            if (RmFakeTest(e) && *(void**)(e + 0x24)) RmFlagThunk(e);
        }
    };
    struct Log { void* a; float dt; } want[64];
    auto snap = [&](Log* out) { const int n = g_rmFakeN; memcpy(out, g_rmFakeLog, sizeof(Log) * (n < 64 ? n : 64)); return n; };
    const float dt3 = 3.0f * c30;

    // unchanged list: Mode 1 = EA's calls exactly, refcounts back, no release
    build(6), g_rmFakeN = 0, RmRefSub(list, dt3);
    const int nw = snap(want);
    assert(nw == 6);  // 2 actors x 3 steps
    build(6), k.rmMode = 1, memset(k.rmSlFallback, 0, sizeof k.rmSlFallback), k.rmSlPasses = 0, g_rmFakeN = g_rmFakeRel = 0;
    walk1(dt3);
    assert(g_rmSlN == 2 && g_rmNodes == 6);
    float d = dt3;
    assert(RmSubSteps(list, &d) == 1 && g_rmFakeN == nw && k.rmSlPasses == 1);
    for (int i = 0; i < nw; i++) assert(g_rmFakeLog[i].a == want[i].a && g_rmFakeLog[i].dt == want[i].dt);
    for (int i = 0; i < 6; i++) assert(own[i].ref == 1);
    assert(g_rmFakeRel == 0);
    RmPassEnd();
    assert(k.rmPassesRm > 0);

    // refcount 0 at the start: EA's +1 / -1 then xchg 1 and release
    build(6), own[1].ref = 0, g_rmFakeN = g_rmFakeRel = 0;
    walk1(dt3);
    d = dt3;
    assert(RmSubSteps(list, &d) == 1 && g_rmFakeRel == 1 && own[1].ref == 1);
    RmPassEnd();

    // off, shortlist full, list changed since walk 1: nothing run here, dt untouched
    build(6), k.rmMode = 0, g_rmFakeN = 0;
    walk1(dt3);
    d = dt3;
    assert(RmSubSteps(list, &d) == 0 && d == dt3 && g_rmFakeN == 0);
    RmPassEnd();
    k.rmMode = 1;
    walk1(dt3);
    g_rmSlFull = true, d = dt3;
    assert(RmSubSteps(list, &d) == 0 && d == dt3 && g_rmFakeN == 0 && k.rmSlFallback[1] == 1);
    RmPassEnd();
    build(6);
    walk1(dt3);
    *(u8**)(ent[5] + 0x18) = ent[6] + 0x18, *(u8**)(ent[6] + 0x18) = list;  // linked after walk 1
    d = dt3;
    assert(RmSubSteps(list, &d) == 0 && d == dt3 && g_rmFakeN == 0 && k.rmSlFallback[2] == 1);
    RmPassEnd();

    // a pose call unlinks actor 3 in step 1: step 1 finishes here, EA runs steps 2-3 from the handed-back dt; same calls as EA
    build(6), g_rmFakeTrigger = ent[1], g_rmFakeVictim = ent[3], g_rmFakeN = 0;
    RmRefSub(list, dt3);
    const int nm = snap(want);
    build(6), g_rmFakeTrigger = ent[1], g_rmFakeVictim = ent[3], g_rmFakeN = 0;
    walk1(dt3);
    d = dt3;
    assert(RmSubSteps(list, &d) == 0 && k.rmSlFallback[0] == 1 && g_rmFakeN == 2);
    assert(d < dt3 && d >= 2 * c30 - 1e-6f);
    RmRefSub(list, d);
    assert(g_rmFakeN == nm);
    for (int i = 0; i < nm; i++) assert(g_rmFakeLog[i].a == want[i].a && g_rmFakeLog[i].dt == want[i].dt);
    RmPassEnd();

    // Mode 0 probe: a pose call for an actor not flagged in walk 1 counts as late root motion; calls pass through
    build(6), k.rmMode = 0, g_rmFakeN = 0;
    walk1(c30);
    const LONG late = k.rmLateRm, all = k.rmCallsAll;
    RmStepThunk(ent[1], NULL, c30), RmStepThunk(ent[5], NULL, c30);
    assert(k.rmLateRm == late + 1 && k.rmCallsAll == all + 2 && g_rmFakeN == 2);
    RmPassEnd();

    // flips: {1, 4} then {4, 2} = 1 ended + 1 started
    build(6);
    walk1(c30);
    RmPassEnd();
    const LONG flips = k.rmFlips;
    walk1(c30);
    memset(g_rmSet[g_rmCur], 0, sizeof g_rmSet[0]), g_rmSlN = 0;  // this pass's set rebuilt as {4, 2}
    RmFlagThunk(ent[4]), RmFlagThunk(ent[2]);
    RmPassEnd();
    assert(k.rmFlips == flips + 2);

    // a sampled pass with owner-less actors (class 2, no game reads): timed, counted, k histogram
    build(6);
    for (int i = 0; i < 6; i++) *(void**)(ent[i] + 4) = NULL;
    k.rmMode = 1;
    const LONG sampled = k.rmSampled, n2 = k.rmN[2];
    g_rmPassN = 15;
    RmPassBegin(dt3);
    LARGE_INTEGER t;
    QueryPerformanceCounter(&t);
    RmPassClock(t);
    for (u8* e = *(u8**)list - 0x18; e != list - 0x18; e = *(u8**)(e + 0x18) - 0x18) {
        RmTsThunk(e, NULL, dt3);
        if (RmFakeTest(e) && *(void**)(e + 0x24)) RmFlagThunk(e);
    }
    d = dt3;
    assert(RmSubSteps(list, &d) == 1);
    RmPassEnd();
    assert(k.rmSampled == sampled + 1 && k.rmN[2] == n2 + 6 && k.rmTsN > 0 && k.rmFloorN > 0 && k.rmTailN[1] > 0);

    g_rmTsOrig = tsSave, g_rmPoseOrig = poseSave, g_rmTest = testSave, g_rmStepC = cSave, g_rmRemC = rSave, g_aaTid = tidSave;
    g_rmFakeTrigger = NULL, g_rmIn = false;
    memset(g_rmSet, 0, sizeof g_rmSet), memset(g_rmCarry, 0, sizeof g_rmCarry);
    memcpy(&k, &saved, sizeof k);
    printf("unseen root motion: step count, shortlist = EA's calls, fallbacks (off, full, changed, mid-walk), refcount, late, flips, sample ok\n");
}
