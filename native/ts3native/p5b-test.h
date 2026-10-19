// P5b ([RouteSnap] ReleaseLock=1, p5b.cpp; docs/94 §22.9): selftest. Included by selftest.cpp after TestP5 (uses its fakes:
// P4AddPath, P4FakeListFree, kP4Fake, P5AnsStr). Threaded: the test thread is the sim (the jobs' owner), a second thread the
// route worker running each ReplanFromPosition job as ServeAsync does (its +0x918 hold for the whole job, A_RUNNING, the job's
// Route_PlanLocked through PlanLockedHook -> P4LivePlan -> P5Plan, the IC's tail after it), and +0x918 is a real
// CRITICAL_SECTION in a fake routing world with the game's own count at +0x20, behind the game's Lock_Acquire / Lock_Release
// conventions. While each job runs, the sim does what it does in the game during a job:
//   - steering calls (t_steerRet set, as rtsites.cpp's RT_STEER frame sets it): +0x918 through LockAcquireHook, a recursive
//     acquire inside, then writes the job would race with (a plain +1 / -1 counter, a cache freed and allocated again);
//   - gate-like waits and tries (no steering frame) through LockAcquireHook;
//   - a destroy of the object the job's IC frame holds (a page the worker reads after Route_PlanLocked): RtWaitJob, then
//     VirtualFree (a use after free faults the selftest).
// Every 8th job's clone run also takes the live lock (the livelock tripwire: retaken, the game's plan answers).
static const DWORD kP5bInf = 0xFFFFFFFF, kP5bTry = 0;
static u8* g_p5bW;                         // fake routing world: +0x918 CRITICAL_SECTION, +0x938 the game's count
static volatile LONG g_p5bBody;            // the worker is inside a job body (between its acquire and its release)
static volatile LONG g_p5bTStop, g_p5bBad, g_p5bAsks, g_p5bLivePlans;
static HANDLE g_p5bGo;
static LONG g_p5bSpinUs = 3000;            // clone-run work before and after its door ask
static int* g_p5bArgs[4];
static int g_p5bVariant;                   // 1: the clone run takes the live lock (livelock tripwire)
static DWORD* volatile g_p5bFrame;         // the object the IC frame holds (one page; [0] = canary)
static volatile LONG g_p5bLive;            // a live routing word the sim's steering writes (+1 ... -1 inside its hold)
static int* volatile g_p5bPoly;            // a cache the steering rebuilds (old one freed)
static LONGLONG g_p5bBodyUs;
static u8 g_p5bR;
static int g_p5bO2;

static LONG __fastcall P5bAcq(void* lock, void*, const DWORD* d) {  // Lock_Acquire 0x4E16F0: the count, or -2
    CRITICAL_SECTION* cs = (CRITICAL_SECTION*)lock;
    if (*d == 0xFFFFFFFF) EnterCriticalSection(cs);
    else
        while (!TryEnterCriticalSection(cs)) {
            if (*d == 0 || (LONG)(GetTickCount() - *d) >= 0) return -2;
            Sleep(0);
        }
    return ++*(LONG*)((u8*)lock + 0x20);
}
static LONG __fastcall P5bRel(void* lock, void*) {  // Lock_Release 0x4E17B0: count down, then leave
    const LONG n = --*(LONG*)((u8*)lock + 0x20);
    LeaveCriticalSection((CRITICAL_SECTION*)lock);
    return n;
}
static void P5bSpin(LONG us) {
    LARGE_INTEGER t0;
    QueryPerformanceCounter(&t0);
    while (UsSince(t0) < us) YieldProcessor();
}
static bool P5bMine() { return P5bOwner(g_p5bW + 0x918) == (LONG)GetCurrentThreadId(); }

static DWORD __cdecl P5bFakeDoor(DWORD a1, DWORD, DWORD, DWORD, DWORD, DWORD, DWORD, DWORD, DWORD a9) {
    if (!P5bMine() || t_snapRun || g_p5bWin) InterlockedIncrement(&g_p5bBad);  // the ask runs under the job's hold, disarmed
    InterlockedIncrement(&g_p5bAsks);
    return a1 * 10 + (a9 & 0xFF);
}
static u8 __fastcall P5bFakePlan(void* world, void*, int* outList, int*, int*, DWORD agent, DWORD, u8* opts, int* out1, int* out2,
                                 DWORD, DWORD) {
    assert(agent == 0xA6E && *(const DWORD*)(opts + 0x78) == 0x7777);
    if (!t_snapRun) {  // the game's own plan (a fallback): on the worker, under the job's hold
        if (!P5bMine() || g_p5bWin || world != g_p5bW) InterlockedIncrement(&g_p5bBad);
        InterlockedIncrement(&g_p5bLivePlans);
    } else {
        assert(world == g_p4CloneWorld);
        if (g_p5bWin && P5bMine()) InterlockedIncrement(&g_p5bBad);  // lent out: the clone run runs without it
        P5bSpin(g_p5bSpinUs);
        if (g_p5bVariant == 1) {  // clone-run code reaching the live lock: tripwire, retaken first, then nested
            void* lock = g_p5bW + 0x918;
            LockAcquireHook(lock, NULL, &kP5bInf);
            if (!P5bMine() || g_p5bWin) InterlockedIncrement(&g_p5bBad);
            LockReleaseHook(lock, NULL);
        }
        const DWORD door = ((P4DoorFn)P4DoorStub)(3, 0, 0, 0, 0, 0, 0, 0, 2);
        assert(door == 32 && t_snapRun);
        P5bSpin(g_p5bSpinUs);
    }
    P4AddPath(outList, 2, 3, -100.0f);
    *out1 = 0;
    *out2 = 1;
    return 1;
}

static DWORD WINAPI P5bWorker(LPVOID) {
    for (;;) {
        WaitForSingleObject(g_p5bGo, INFINITE);
        if (g_p5bTStop) return 0;
        AsyncJob& j = g_jobs[0];
        InterlockedExchange(&j.state, J_RUNNING);
        void* lock = g_p5bW + 0x918;
        LockAcquireHook(lock, NULL, &kP5bInf);  // ServeAsync: the job's hold
        g_async.handle = j.handle;
        g_async.lock = lock;
        InterlockedExchange(&g_async.state, A_RUNNING);
        InterlockedExchange(&g_p5bBody, 1);
        LARGE_INTEGER t0;
        QueryPerformanceCounter(&t0);
        DWORD* fo = g_p5bFrame;  // the IC frame holds the object across Route_PlanLocked
        P4LiveBegin(&j);
        int* list = g_p5bArgs[0];
        list[0] = list[1] = (int)(uintptr_t)list;
        int o1 = -1;
        g_p5bO2 = -1;
        g_p5bR = PlanLockedHook(g_p5bW, NULL, list, g_p5bArgs[1], g_p5bArgs[2], 0xA6E, 1, (u8*)g_p5bArgs[3], &o1, &g_p5bO2, 5, 0);
        P4LiveEnd(&j);
        // the IC's tail, under the job's hold again: the frame's object alive (a freed page faults here), no steering hold open
        if (fo[0] != 0x0B1EC7 || g_p5bLive != 0 || !P5bMine() || g_p5bWin) InterlockedIncrement(&g_p5bBad);
        g_p5bBodyUs += UsSince(t0);
        InterlockedExchange(&g_p5bBody, 0);
        LockReleaseHook(lock, NULL);
        InterlockedExchange(&g_async.state, A_IDLE);
        InterlockedExchange(&j.state, J_DONE);
        SetEvent(g_asyncDone);
    }
}

static void TestP5b() {
    Ts3nCounters& k = ts3native_counters;
    static_assert(offsetof(Ts3nCounters, p5bReady) == 0x3028 && offsetof(Ts3nCounters, p5bRelease) == 0x302C &&
                  offsetof(Ts3nCounters, p5bRefused) == 0x3034 && offsetof(Ts3nCounters, p5bWinUs) == 0x3044 &&
                  offsetof(Ts3nCounters, p5bSimAcq) == 0x3058 && offsetof(Ts3nCounters, p5bRecMax) == 0x3064 &&
                  sizeof(Ts3nCounters) == 3098 * 4, "counters v62 layout (docs/registry.md)");
    assert(k.version == 62);
    // the fake world and its lock (the game's lock object: CRITICAL_SECTION at +0, its own count at +0x20)
    g_p5bW = (u8*)VirtualAlloc(NULL, 0x1000, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    void* lock = g_p5bW + 0x918;
    InitializeCriticalSection((CRITICAL_SECTION*)lock);
    const LockAcquireFn savedAcq = g_lockOrig;
    const LockReleaseFn savedRel = g_rgRelOrig;
    void* const savedRgLock = g_rgLock;
    const AsyncSlot savedAsync = g_async;
    const DWORD* savedSim = g_rtSimTidSlot;
    const PlanLockedFn planSave = g_planOrig;
    CacheEntry* tab = g_tab;
    const LONG workerMode = k.workerMode, budgetMode = k.budgetMode;
    void* const doorSave = g_p4DoorJmp;
    const DWORD guardsSave[4] = {g_p4Guards[0], g_p4Guards[1], g_p4Guards[2], g_p4Guards[3]};
    static DWORD simTid;
    simTid = GetCurrentThreadId();
    g_rtSimTidSlot = &simTid;
    g_lockOrig = P5bAcq, g_rgRelOrig = P5bRel;
    g_rgLock = lock;
    g_async.owner = simTid, g_async.lock = NULL, g_async.state = A_IDLE;
    g_tab = NULL;
    k.workerMode = 0, k.budgetMode = 0;
    g_planOrig = P5bFakePlan;
    g_p4ListFree = P4FakeListFree;
    g_p4DoorJmp = (void*)P5bFakeDoor;
    void (*poolIn)() = g_p4PoolsEnterJob;
    void (*poolOut)() = g_p4PoolsLeaveJob;
    g_p4PoolsEnterJob = g_p4PoolsLeaveJob = NULL;
    static u8 guard12 = 1, guard27 = 1;
    static DWORD guard14[2] = {0, 3};
    g_p4Guards[0] = (DWORD)(uintptr_t)&guard12, g_p4Guards[1] = (DWORD)(uintptr_t)&guard14[0];
    g_p4Guards[2] = (DWORD)(uintptr_t)&guard14[1], g_p4Guards[3] = (DWORD)(uintptr_t)&guard27;
    k.snP4Ready = 1, k.snP4Mode = 2;
    g_p4On = 1, g_p4Kinds = 15;
    P4SetCloneProvider(&kP4Fake);
    g_p5On = 1, k.m2Take = 1, k.m2Ready = 1, k.m2Off = 0, g_p5Verify = 0, g_p5NSites = 0;
    g_p5GuardLock = lock;  // L2 already read for this "world"
    static float sp[16] = {1.5f, 2.0f, 3.0f}, gp[32] = {0};
    gp[16] = 3.5f, gp[17] = 4.0f, gp[18] = 5.0f;
    int s[4] = {(int)(uintptr_t)sp, (int)(uintptr_t)(sp + 16), (int)(uintptr_t)(sp + 16), 0};
    int g[4] = {(int)(uintptr_t)gp, (int)(uintptr_t)(gp + 32), (int)(uintptr_t)(gp + 32), 0};
    static unsigned __int64 ign[2] = {0x123, 0x456}, idset[3] = {0x11, 0x22, 0x33};
    static u8 opts[0x100];
    *(DWORD*)(opts + 0x38) = (DWORD)(uintptr_t)ign, *(DWORD*)(opts + 0x3C) = (DWORD)(uintptr_t)(ign + 2);
    *(DWORD*)(opts + 0x08) = (DWORD)(uintptr_t)idset, *(DWORD*)(opts + 0x0C) = (DWORD)(uintptr_t)(idset + 3);
    g_p4IdSet = idset;
    *(DWORD*)(opts + 0x78) = 0x7777;
    static int list[4] = {0, 0, 0x5A5A, 0x6B6B};
    g_p5bArgs[0] = list, g_p5bArgs[1] = s, g_p5bArgs[2] = g, g_p5bArgs[3] = (int*)opts;

    // window refusals on this thread (no job body): switch off / verify, not the owner, an acquire waiting, another lock
    g_p5bOn = 1;
    k.p5bRelease = 0;
    const LONG rf0 = k.p5bRefused[0], rf1 = k.p5bRefused[1], rf2 = k.p5bRefused[2], rf3 = k.p5bRefused[3];
    P5bBegin(lock, false);
    assert(t_p5b == P5B_DONE && k.p5bRefused[0] == rf0 + 1);
    k.p5bRelease = 1;
    P5bBegin(lock, true);  // a verify job keeps the hold (G4 compares against the held run)
    assert(k.p5bRefused[0] == rf0 + 2);
    P5bBegin(lock, false);  // no job running
    assert(k.p5bRefused[3] == rf3 + 1);
    g_async.lock = lock, g_async.state = A_RUNNING;
    P5bBegin(lock, false);  // the lock is not this thread's
    assert(k.p5bRefused[1] == rf1 + 1);
    P5bAcq(lock, NULL, &kP5bInf);
    InterlockedIncrement(&g_p5bIn);  // an acquire inside the game's Lock_Acquire: it would get the lock as soon as we let go
    P5bBegin(lock, false);
    assert(k.p5bRefused[2] == rf2 + 1 && !g_p5bWin && P5bMine());
    InterlockedDecrement(&g_p5bIn);
    P5bAcq(lock, NULL, &kP5bInf);  // a recursive hold: both levels lent out, both taken back
    const LONG wins0 = k.p5bWins;
    P5bBegin(lock, false);
    assert(t_p5b == P5B_OPEN && g_p5bWin && !P5bMine() && *(LONG*)(g_p5bW + 0x938) == 0 && k.p5bWins == wins0 + 1 && k.p5bRecMax >= 2);
    assert(P5bLock(lock, NULL, &kP5bTry) == -2);  // a try with no steering frame sees the worker's hold
    P5bEnd();
    assert(t_p5b == P5B_CLOSED && !g_p5bWin && P5bMine() && *(LONG*)(g_p5bW + 0x938) == 2);
    P5bRel(lock, NULL), P5bRel(lock, NULL);
    g_async.lock = NULL, g_async.state = A_IDLE;

    // threaded: 40 jobs with the lock kept (ReleaseLock off: the baseline), then 160 lent out
    g_p5bGo = CreateEventW(NULL, FALSE, FALSE, NULL);
    g_p5bTStop = 0;
    HANDLE work = CreateThread(NULL, 0, P5bWorker, NULL, 0, NULL);
    static char ref[8192], got[8192];
    ref[0] = 0;
    LONG steerJob[2] = {}, steerAll[2] = {}, destroysLent = 0, triesHeldOut = 0, waits = 0, jobs[2] = {};
    LONGLONG bodyUs[2] = {}, lentUs[2] = {}, steerWaitUs[2] = {};  // steering calls started during a job body: their wait
    g_rfSeed = 5150;
    const LONG taken0 = k.m2Taken, live0 = k.m2Fb[P4_AB_LIVELOCK], trip0 = k.p5bRetakeTrip, ask0 = k.p5bRetakeAsk;
    const LONG simAcq0 = k.p5bSimAcq, wd0 = k.p5bWatchdog;
    for (int i = 0; i < 200; i++) {
        const int ph = i < 40 ? 0 : 1;
        k.p5bRelease = ph;
        g_p5bVariant = ph && i % 8 == 0 ? 1 : 0;
        DWORD* fo = (DWORD*)VirtualAlloc(NULL, 4096, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
        fo[0] = 0x0B1EC7;
        g_p5bFrame = fo;
        AsyncJob& j = g_jobs[0];
        memset(&j, 0, sizeof(j));
        j.kind = 3, j.seq = 5000 + i, j.handle = 0x25000500 + i, j.lock = lock, j.x87 = GetX87(), j.mxcsr = _mm_getcsr();
        P4OnStart(&j);  // P5OnStart: armed to take
        assert(j.p4 == 2);
        const LONGLONG b0 = g_p5bBodyUs;
        const LONG w0 = k.p5bWinUs;
        InterlockedExchange(&j.state, J_QUEUED);
        SetEvent(g_p5bGo);
        bool destroyed = false;
        const ULONGLONG t0 = GetTickCount64();
        while (j.state != J_DONE) {
            if (GetTickCount64() - t0 > 5000) {
                printf("P5b threaded HANG at job %d: job state %ld, async %ld, window %ld, waiters %ld, lock owner %ld (sim %lu)\n", i,
                       j.state, g_async.state, g_p5bWin, g_p5bIn, P5bOwner(lock), simTid);
                assert(false);
            }
            const DWORD act = RfRnd(20);
            if (act < 15) {  // a steering call (rtsites.cpp RT_STEER frame: t_steerRet = its caller)
                t_steerRet = 0x0085FE10;
                const bool started = g_p5bBody != 0;
                LARGE_INTEGER s0;
                QueryPerformanceCounter(&s0);
                const LONG r = LockAcquireHook(lock, NULL, &kP5bInf);
                assert(r > 0 && P5bMine());
                const bool inJob = g_p5bBody != 0;
                if (inJob && !g_p5bWin) InterlockedIncrement(&g_p5bBad);  // only a lent-out lock can be ours during a job
                if (started) {
                    steerAll[ph]++;
                    steerWaitUs[ph] += UsSince(s0);
                    if (inJob) steerJob[ph]++;
                }
                assert(LockAcquireHook(lock, NULL, &kP5bInf) == r + 1);  // nested acquire of the holder
                g_p5bLive++;
                int* old = g_p5bPoly;
                g_p5bPoly = (int*)malloc(64);
                free(old);
                P5bSpin(100);
                g_p5bLive--;
                LockReleaseHook(lock, NULL);
                LockReleaseHook(lock, NULL);
                t_steerRet = 0;
            } else if (act < 17) {  // a try outside a steering frame: the worker's hold, lent out or not
                const bool lent = g_p5bWin != 0;
                const LONG r = LockAcquireHook(lock, NULL, &kP5bTry);
                if (r > 0) {
                    if (g_p5bBody) InterlockedIncrement(&g_p5bBad);
                    LockReleaseHook(lock, NULL);
                } else if (lent) triesHeldOut++;
            } else if (act < 19 || destroyed || !g_p5bBody) {  // a gate entry: waits for the lock, so for the job's end
                // (a destroy only once the job body runs: a destroy before the start keeps the start out in the game, g_rgOffSimOpen)
                const LONG r = LockAcquireHook(lock, NULL, &kP5bInf);
                assert(r > 0);
                if (g_p5bBody) InterlockedIncrement(&g_p5bBad);
                waits++;
                LockReleaseHook(lock, NULL);
            } else {  // a destroy of the frame's object (closure #4): waits for the job, then frees the page
                if (g_p5bWin) destroysLent++;
                static LONG us;
                RtWaitJob(&us, 0x02000000 | RT_DESTROY);
                if (g_p5bBody) InterlockedIncrement(&g_p5bBad);
                VirtualFree(fo, 0, MEM_RELEASE);
                destroyed = true;
            }
            Sleep(0);
        }
        if (!destroyed) VirtualFree(fo, 0, MEM_RELEASE);
        jobs[ph]++;
        bodyUs[ph] += g_p5bBodyUs - b0;
        lentUs[ph] += k.p5bWinUs - w0;
        // the answer: the clone run's (or, after the livelock tripwire, the game's), equal to the held baseline's
        static P4Ans a;
        assert(g_p5bR == 1 && g_p5bO2 == 1 && P4CaptureAnswerRaw(list, g_p5bR, 0, g_p5bO2, &a));
        P5AnsStr(a, got, sizeof(got));
        if (!ref[0]) strcpy_s(ref, got);
        assert(!strcmp(ref, got));
        P4FakeListFree(list, NULL);
        InterlockedExchange(&j.state, J_FREE);
    }
    g_p5bTStop = 1;
    SetEvent(g_p5bGo);
    WaitForSingleObject(work, 5000);
    CloseHandle(work), CloseHandle(g_p5bGo);
    free(g_p5bPoly);
    g_p5bPoly = NULL;
    const LONG livelocks = k.m2Fb[P4_AB_LIVELOCK] - live0, taken = k.m2Taken - taken0;
    assert(g_p5bBad == 0 && !g_p5bWin && g_p5bIn == 0 && k.p5bWatchdog == wd0);
    assert(steerJob[0] == 0 && steerJob[1] > 0 && k.p5bSimAcq > simAcq0 && destroysLent > 0 && lentUs[1] > 0 && lentUs[0] == 0);
    // a window refused at its open (a waiter in flight, rare) has no retake to count
    const LONG refusedWaiter = k.p5bRefused[2] - rf2 - 1;
    assert(livelocks == 20 && taken == 200 - livelocks && g_p5bLivePlans == livelocks);
    assert(k.p5bRetakeTrip - trip0 + refusedWaiter >= livelocks && k.p5bRetakeAsk - ask0 + refusedWaiter >= 140 && g_p5bAsks == 200);
    const double w0 = steerAll[0] ? steerWaitUs[0] / 1000.0 / steerAll[0] : 0, w1 = steerAll[1] ? steerWaitUs[1] / 1000.0 / steerAll[1] : 0;
    assert(steerAll[0] > 0 && steerAll[1] > 0 && 2 * steerJob[1] > steerAll[1] && w1 < w0);
    printf("P5b (ReleaseLock=1): counters v62; refusals switch / verify / no job / not owner / waiter, recursive hold lent and taken "
           "back; threaded (sim + worker, real +0x918), steering calls started during a job body: %ld held jobs: 0 of %ld got the "
           "lock inside the job (mean wait %.2f ms); %ld lent jobs: lent %.1f%% of job time (%.1f of %.1f ms), %ld of %ld got it "
           "inside the job (mean wait %.2f ms; granted while lent %ld); %ld tries held out, %ld gate waits and every destroy (%ld "
           "while lent) waited for the job, frame objects intact, answers equal (%ld taken, %ld livelock tripwires answered by the "
           "game's plan), door asks under the hold, no hang\n",
           jobs[0], steerAll[0], w0, jobs[1], bodyUs[1] ? 100.0 * lentUs[1] / bodyUs[1] : 0.0, lentUs[1] / 1000.0, bodyUs[1] / 1000.0,
           steerJob[1], steerAll[1], w1, k.p5bSimAcq - simAcq0, triesHeldOut, waits, destroysLent, taken, livelocks);

    k.p5bRelease = 0;
    g_p5bOn = 0;
    DeleteCriticalSection((CRITICAL_SECTION*)lock);
    VirtualFree(g_p5bW, 0, MEM_RELEASE);
    g_p5bW = NULL;
    for (int i = 0; i < 4; i++) g_p4Guards[i] = guardsSave[i];
    P4SetCloneProvider(NULL);
    g_p4PoolsEnterJob = poolIn, g_p4PoolsLeaveJob = poolOut;
    g_p4DoorJmp = doorSave;
    g_planOrig = planSave;
    g_tab = tab;
    k.workerMode = workerMode, k.budgetMode = budgetMode;
    k.snP4Mode = 0, k.snP4Ready = 0;
    g_p4On = 0, g_p5On = 0;
    k.rgOwnerTid = 0;
    g_async = savedAsync;
    g_rgLock = savedRgLock;
    g_lockOrig = savedAcq, g_rgRelOrig = savedRel;
    g_rtSimTidSlot = savedSim;
}
