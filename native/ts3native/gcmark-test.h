// TestGcMarkHelpers (gcmark.cpp, docs/287 §6): the [GC] MarkHelpers P2 pool on a toy heap. Included by selftest.cpp.
// Toy heap: node i has out-edges g_tEdge[g_tOff[i] .. g_tOff[i + 1]). Toy marker (TMarkFrom, the stand-in for
// GC_mark_from): an entry is (node, first edge); it scans at most 16 edges per entry (pushing the rest back, like a
// partial scan of a large object), spends one credit per edge, sets mark bits with _interlockedbittestandset (the P3
// lock bts) and pushes newly marked children; on overflow it raises g_tOvf and drops the 512 newest entries (0xE4C390).
// The driver emulates GC_mark_some_inner: roots in batches, short windows, a rescan of marked nodes after an overflow
// or a helper fault (state 5).

static DWORD *g_tOff, *g_tEdge;
static LONG g_tN, g_tNRoots, g_tCredit = 128;
static volatile LONG *g_tMark, *g_tScan;
static volatile LONG g_tPush, g_tPop, g_tDrop, g_tOvf, g_tPoison, g_tViol, g_tAvArm;
static DWORD g_tCoord;

static G5E* __cdecl TMarkFrom(G5E* top, G5E* base, G5E* limit) {
    const int helper = GetCurrentThreadId() != g_tCoord;
    if (helper && g_tPoison) InterlockedIncrement(&g_tViol);  // started after G5WindowLeave
    LONG credit = g_tCredit, push = 0, pop = 0, drop = 0;
    auto put = [&](DWORD s, DWORD d) {
        if (top + 1 >= limit) {
            InterlockedExchange(&g_tOvf, 1);
            const LONG n = G5Depth(top, base) < 512 ? G5Depth(top, base) : 512;
            top -= n, drop += n;
        }
        ++top, top->start = s, top->descr = d, push++;
    };
    while (top >= base && credit > 0) {
        const G5E e = *top--;
        pop++;
        if (helper && g_tAvArm && InterlockedExchange(&g_tAvArm, 0)) *(volatile int*)(uintptr_t)8 = 1;  // toy fault
        if (!e.descr) InterlockedIncrement(&g_tScan[e.start]);
        const DWORD beg = g_tOff[e.start] + e.descr, end = g_tOff[e.start + 1];
        DWORD stop = end;
        if (end - beg > 16) stop = beg + 16, put(e.start, e.descr + 16);
        for (DWORD j = beg; j < stop; j++, credit--) {
            const DWORD c = g_tEdge[j];
            if (!_interlockedbittestandset(&g_tMark[c >> 5], c & 31)) put(c, 0);
        }
    }
    InterlockedExchangeAdd(&g_tPush, push), InterlockedExchangeAdd(&g_tPop, pop), InterlockedExchangeAdd(&g_tDrop, drop);
    if (helper && g_tPoison) InterlockedIncrement(&g_tViol);  // still inside fn after G5WindowLeave returned
    return top;
}

static void TBuild(LONG n, unsigned seed) {
    static DWORD s;
    s = seed;
    auto rnd = [] { return s = s * 1664525u + 1013904223u, s >> 8; };
    free(g_tOff), free(g_tEdge), free((void*)g_tMark), free((void*)g_tScan);
    g_tN = n, g_tNRoots = 16 + (LONG)(rnd() % 64);
    g_tOff = (DWORD*)malloc((n + 1) * sizeof(DWORD));
    LONG m = 0;
    for (LONG i = 0; i < n; i++) g_tOff[i] = m, m += (rnd() % 64 == 0) ? 40 + rnd() % 60 : rnd() % 6;  // a few large objects
    g_tOff[n] = m;
    g_tEdge = (DWORD*)malloc((m ? m : 1) * sizeof(DWORD));
    for (LONG j = 0; j < m; j++) g_tEdge[j] = rnd() % (DWORD)n;
    g_tMark = (volatile LONG*)calloc(n / 32 + 1, 4), g_tScan = (volatile LONG*)calloc(n, 4);
}
static void TClear() {
    memset((void*)g_tMark, 0, (g_tN / 32 + 1) * 4), memset((void*)g_tScan, 0, g_tN * 4);
    g_tPush = g_tPop = g_tDrop = g_tOvf = 0;
}
static LONG* TSerial() {  // the reference closure, plain single-thread DFS
    LONG* mk = (LONG*)calloc(g_tN / 32 + 1, 4);
    DWORD* st = (DWORD*)malloc(g_tN * sizeof(DWORD));
    LONG sp = 0;
    for (LONG r = 0; r < g_tNRoots; r++)
        if (!(mk[r >> 5] & (1 << (r & 31)))) mk[r >> 5] |= 1 << (r & 31), st[sp++] = r;
    while (sp) {
        const DWORD v = st[--sp];
        for (DWORD j = g_tOff[v]; j < g_tOff[v + 1]; j++) {
            const DWORD c = g_tEdge[j];
            if (!(mk[c >> 5] & (1 << (c & 31)))) mk[c >> 5] |= 1 << (c & 31), st[sp++] = c;
        }
    }
    free(st);
    return mk;
}

static G5E g_tStack[4096];
struct TOpt {
    int win;      // calls per window (1..win)
    int resetAt;  // G5Reset + full re-mark after this many calls (0 = never)
    int poisonSleepMs;
};
// returns the number of rescans (overflow or helper fault); checks I1 at every empty return
static int TDrive(const TOpt& o, unsigned seed) {
    G5E *const base = g_tStack, *const limit = g_tStack + _countof(g_tStack);
    G5E* top = base - 1;
    LONG phase = 0, pos = 0, calls = 0, inWin = 0, rescans = 0, win = 1 + (LONG)(seed % (unsigned)o.win);
    TClear();
    G5WindowEnter();
    for (;;) {
        if (top < base) {
            if (phase == 0) {  // roots, 1024 per batch
                for (LONG i = 0; pos < g_tNRoots && i < 1024; pos++, i++)
                    if (!_interlockedbittestandset(&g_tMark[pos >> 5], pos & 31)) ++top, top->start = pos, top->descr = 0, InterlockedIncrement(&g_tPush);
                if (pos >= g_tNRoots) phase = 1;
            } else if (phase == 2) {  // state 5: rescan from marked nodes
                for (LONG i = 0; pos < g_tN && i < 1024; pos++)
                    if (g_tMark[pos >> 5] & (1 << (pos & 31))) ++top, top->start = pos, top->descr = 0, i++, InterlockedIncrement(&g_tPush);
                if (pos >= g_tN) phase = 1;
            }
            if (top < base && phase == 1) {
                if (!InterlockedExchange(&g_tOvf, 0) & !G5TakeAv()) break;
                phase = 2, pos = 0, rescans++;
            }
            continue;
        }
        top = G5ParMarkFrom(top, base, limit), calls++;
        if (top < base) assert(G5OutsideN() == 0);  // I1
        if (o.resetAt && calls == o.resetAt) {  // cycle restart mid-mark, then a full re-mark
            G5Reset();
            assert(G5OutsideN() == 0);
            TClear();
            top = base - 1, phase = 0, pos = 0;
            continue;
        }
        if (++inWin >= win) {
            G5WindowLeave();
            InterlockedExchange(&g_tPoison, 1);
            if (o.poisonSleepMs && calls % 400 == 0) Sleep(o.poisonSleepMs);
            if (calls % 3 == 0 && top >= base) {  // a call outside the window: hand-back path
                top = G5ParMarkFrom(top, base, limit), calls++;
                if (top < base) assert(G5OutsideN() == 0);
            }
            InterlockedExchange(&g_tPoison, 0);
            G5WindowEnter();
            inWin = 0;
        }
    }
    G5WindowLeave();
    assert(G5OutsideN() == 0);
    return rescans;
}

static DWORD WINAPI TModeFlipper(void* p) {  // flips g5Mode every ~0.5 ms until *p is cleared
    for (int i = 0; *(volatile LONG*)p; i++) {
        InterlockedExchange(&ts3native_counters.g5Mode, i & 1);
        for (int j = 0; j < 2000; j++) YieldProcessor();
    }
    InterlockedExchange(&ts3native_counters.g5Mode, 1);
    return 0;
}

static void TCheck(const LONG* ref, int clean, const char* what) {
    const LONG words = g_tN / 32 + 1;
    if (memcmp(ref, (const void*)g_tMark, words * 4)) {
        printf("gc mark helpers: %s: marked set differs from the serial closure\n", what);
        assert(!"gcmark: marked set");
    }
    assert(g_tViol == 0);  // no helper touched the heap after G5WindowLeave
    if (!clean) return;
    assert(g_tPush == g_tPop && g_tDrop == 0);  // no entry lost or duplicated across donate / take / hand-back
    for (LONG i = 0; i < g_tN; i++) assert(g_tScan[i] == ((ref[i >> 5] >> (i & 31)) & 1));
}

static void TestGcMarkHelpers() {
    Ts3nCounters& k = ts3native_counters;
    LARGE_INTEGER t0;
    QueryPerformanceCounter(&t0);
    g_tCoord = GetCurrentThreadId();
    const LONG sizes[] = {100000, 200000, 1000000};
    for (int n = 1; n <= 4; n++) {
        assert(G5Init(n, TMarkFrom, &g_tOvf) == n && k.g5Ready == 1 && k.g5Mode == 1);
        for (unsigned seed = 1; seed <= 3; seed++) {
            TBuild(sizes[(seed + n) % (n == 4 ? 3 : 2)], seed * 7919u + n);
            LONG* ref = TSerial();
            const LONG w0 = k.g5Windows, d0 = k.g5Donated, t0n = k.g5Taken;
            const TOpt plain = {20, 0, 0};
            const int rescans = TDrive(plain, seed);
            TCheck(ref, rescans == 0, "plain");
            assert(k.g5Windows > w0 && k.g5Donated > d0 && k.g5Taken > t0n);  // helpers really shared the work
            const TOpt reset = {8, 150 + (int)seed * 40, 0};  // G5Reset mid-mark, then a full re-mark
            TCheck(ref, TDrive(reset, seed + 5) == 0, "reset");
            if (seed == 1) {  // mode flips mid-mark from another thread
                volatile LONG run = 1;
                HANDLE th = CreateThread(NULL, 0, TModeFlipper, (void*)&run, 0, NULL);
                const TOpt flip = {20, 0, 0};
                TCheck(ref, TDrive(flip, seed) == 0, "mode flip");
                InterlockedExchange(&run, 0);
                WaitForSingleObject(th, INFINITE), CloseHandle(th);
            }
            if (seed == 2) {  // a helper faults: contained, counted, the rescan makes the result exact
                const LONG av0 = k.g5HelperAv;
                g_tAvArm = 1;
                const TOpt plainAv = {20, 0, 0};
                TDrive(plainAv, seed);
                TCheck(ref, 0, "helper fault");
                assert(g_tAvArm == 0 && k.g5HelperAv == av0 + 1);
                const TOpt poison = {4, 0, 1};  // window Leave joins: helpers stay off the heap while parked
                TCheck(ref, TDrive(poison, seed) == 0, "poison");
            }
            free(ref);
        }
        G5Shutdown();
        assert(k.g5Ready == 0 && k.g5Mode == 0);
    }
    // forced tiny private stacks: overflow is reported through the game's flag (g5PrivOverflow) and the rescan is exact
    {
        const LONG ov0 = k.g5PrivOverflow;
        assert(G5Init(3, TMarkFrom, &g_tOvf, 16, 4096, 8) == 3);
        TBuild(100000, 4242);
        LONG* ref = TSerial();
        const TOpt plain = {20, 0, 0};
        const int rescans = TDrive(plain, 9);
        TCheck(ref, 0, "tiny private stacks");
        assert(rescans > 0 && k.g5PrivOverflow > ov0);
        free(ref);
        G5Shutdown();
    }
    // no G5Init: serial pass-through, nothing created
    {
        G5Init(0, TMarkFrom, &g_tOvf);
        assert(!g_g5.n && !g_g5.pool && !g_g5.wake && k.g5Ready == 0);
        TBuild(50000, 77);
        LONG* ref = TSerial();
        const TOpt plain = {20, 0, 0};
        TCheck(ref, TDrive(plain, 1) == 0, "no helpers");
        free(ref);
        G5Shutdown();
    }
    free(g_tOff), free(g_tEdge), free((void*)g_tMark), free((void*)g_tScan);
    g_tOff = g_tEdge = NULL, g_tMark = g_tScan = NULL;
    const LONG ms = UsSince(t0) / 1000;
    memset(&k.g5Mode, 0, 24 * sizeof(LONG));
    printf("gc mark helpers: N=1..4 toy heaps exact (I1, reset, mode flip, fault, overflow, join) in %ld ms\n", ms);
}
