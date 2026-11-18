// [GC] MarkHelpers piece P2 (docs/287 §4.3, §5, §6): helper pool for the Boehm mark phase. Library only: nothing is
// created until a caller runs G5Init (no caller in P2, no ini switch, no thread at DLL load) and nothing in the game is
// patched. Included by ts3native.cpp after gcgate.cpp (ts3native_counters, UsTk, TicksSince, g_qpf). The API has external
// linkage: no caller in the asi until P3 (no C4505).
//
// Coordinator API, one thread only (the sim thread in P3): G5WindowEnter / G5WindowLeave around the window (0xE49F49 in
// P3), G5ParMarkFrom in place of GC_mark_from 0xE4C3E0 (cdecl (top, base, limit) -> new top; empty = top < base),
// G5Reset at a cycle restart (0xE49FDF), G5TakeAv after a window (a helper faulted: replay the SEH handler 0xE4D4D4).
// Entries live in four places: the coordinator's (game's) stack, the shared pool, the private stacks, and inside a running
// fn call. Invariant I1 (docs/287 §4.3): G5ParMarkFrom never returns an empty stack while the pool or a private stack
// holds an entry or a helper is inside fn. Helpers take entries only under g_g5.lock and set busy there, so "pool empty
// and no helper busy" read under the lock means closure.

struct G5E {
    DWORD start, descr;  // one mark-stack entry (8 bytes, Boehm's mse)
};
typedef G5E*(__cdecl* G5MarkFromFn)(G5E* top, G5E* base, G5E* limit);

struct G5Helper {
    G5E *base, *top, *limit;  // private stack, allocated by the helper on its first window; top = base - 1: empty
    volatile LONG busy;       // holds private entries or is inside fn; set to 1 only under g_g5.lock
    HANDLE th;
};
static struct {
    G5MarkFromFn fn;
    const volatile LONG* ovf;  // the game's overflow flag ([0x11F307C] in P3): counts private overflows
    G5Helper h[4];
    LONG n, privCap, minSplit;
    G5E* pool;  // shared chunk pool (LIFO), under lock
    volatile LONG poolN;  // read without the lock as a hint only
    LONG poolCap;
    SRWLOCK lock;
    HANDLE wake;  // manual reset: set while a window is open
    volatile LONG active, inside, quit, wantDonate, avPending;
    LARGE_INTEGER winT0;
} g_g5;

static LONG G5Depth(const G5E* top, const G5E* base) { return (LONG)(top - base) + 1; }
static LONG G5ModeOn() { return *(volatile LONG*)&ts3native_counters.g5Mode; }

// under lock: moves up to n of the oldest entries of [base, top] into the pool; returns the new top
static G5E* G5DonateLk(G5E* top, G5E* base, LONG n) {
    Ts3nCounters& k = ts3native_counters;
    if (n > g_g5.poolCap - g_g5.poolN) n = g_g5.poolCap - g_g5.poolN;
    if (n <= 0) return top;
    memcpy(g_g5.pool + g_g5.poolN, base, n * sizeof(G5E));
    memmove(base, base + n, (G5Depth(top, base) - n) * sizeof(G5E));
    g_g5.poolN += n;
    k.g5Donated++;
    if (g_g5.poolN > k.g5PoolHigh) k.g5PoolHigh = g_g5.poolN;
    return top - n;
}
// under lock: pops up to n pool entries onto top; returns the new top
static G5E* G5TakeLk(G5E* top, LONG n) {
    if (n > g_g5.poolN) n = g_g5.poolN;
    g_g5.poolN -= n;
    memcpy(top + 1, g_g5.pool + g_g5.poolN, n * sizeof(G5E));
    return top + n;
}

static G5E* G5RunFn(G5Helper* h, int* av) {
    __try {
        return g_g5.fn(h->top, h->base, h->limit);
    } __except (GetExceptionCode() == EXCEPTION_ACCESS_VIOLATION ? EXCEPTION_EXECUTE_HANDLER : EXCEPTION_CONTINUE_SEARCH) {
        *av = 1;
        return h->base - 1;
    }
}

static DWORD WINAPI G5Thread(void* p) {
    G5Helper* const h = (G5Helper*)p;
    Ts3nCounters& k = ts3native_counters;
    for (;;) {
        WaitForSingleObject(g_g5.wake, INFINITE);
        if (g_g5.quit) return 0;
        InterlockedIncrement(&g_g5.inside);  // before reading active: G5WindowLeave clears active, then waits for inside == 0
        if (!g_g5.active) {
            InterlockedDecrement(&g_g5.inside);
            continue;
        }
        if (!h->base) {
            h->base = (G5E*)VirtualAlloc(NULL, g_g5.privCap * sizeof(G5E), MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
            if (!h->base) {  // this helper never works; the others and the coordinator still do
                InterlockedIncrement(&k.g5Fallback);
                InterlockedDecrement(&k.g5Threads);
                InterlockedDecrement(&g_g5.inside);
                return 1;
            }
            h->top = h->base - 1, h->limit = h->base + g_g5.privCap;
        }
        LARGE_INTEGER t0;
        QueryPerformanceCounter(&t0);
        int spins = 0;
        while (g_g5.active) {
            const LONG d = G5Depth(h->top, h->base);
            if (d > 0 && G5ModeOn()) {
                const LONG ov0 = g_g5.ovf ? *g_g5.ovf : 0;
                int av = 0;
                h->top = G5RunFn(h, &av);
                if (av) {  // entries of this stack are lost: the coordinator rescans (state 5) after the window
                    h->top = h->base - 1;
                    InterlockedExchange(&g_g5.avPending, 1);
                    InterlockedIncrement(&k.g5HelperAv);
                } else if (g_g5.ovf && *g_g5.ovf && !ov0)
                    InterlockedIncrement(&k.g5PrivOverflow);  // fn dropped entries and raised the game's flag itself
                const LONG d2 = G5Depth(h->top, h->base);
                if (d2 > 1 && (d2 > g_g5.privCap / 2 || g_g5.wantDonate)) {
                    AcquireSRWLockExclusive(&g_g5.lock);
                    h->top = G5DonateLk(h->top, h->base, d2 / 2);
                    ReleaseSRWLockExclusive(&g_g5.lock);
                }
                if (h->top < h->base) InterlockedExchange(&h->busy, 0);
                spins = 0;
                continue;
            }
            if (d > 0) {  // mode 0 in an open window: hand everything back through the pool
                AcquireSRWLockExclusive(&g_g5.lock);
                h->top = G5DonateLk(h->top, h->base, d);
                ReleaseSRWLockExclusive(&g_g5.lock);
                if (h->top < h->base) InterlockedExchange(&h->busy, 0);
                else SwitchToThread();  // pool full: the coordinator drains it
                continue;
            }
            if (G5ModeOn() && g_g5.poolN) {
                int got = 0;
                AcquireSRWLockExclusive(&g_g5.lock);
                LONG n = g_g5.poolN / 2 > g_g5.minSplit ? g_g5.poolN / 2 : g_g5.minSplit;
                if (n > g_g5.privCap / 2) n = g_g5.privCap / 2;
                if (n < 1) n = 1;
                if (g_g5.poolN) h->top = G5TakeLk(h->top, n), h->busy = 1, got = 1;
                ReleaseSRWLockExclusive(&g_g5.lock);
                if (got) {
                    InterlockedIncrement(&k.g5Taken);
                    continue;
                }
            }
            if (++spins < 64) YieldProcessor();
            else SwitchToThread();
        }
        UsAdd(&k.g5HelperUs, TicksSince(t0));
        InterlockedDecrement(&g_g5.inside);
    }
}

// n helper threads (1..4), fn = the marker, ovf = the game's overflow flag (may be NULL); privCap / poolCap in entries.
// Returns the number of helpers started (0 = serial only; G5ParMarkFrom then just calls fn).
int G5Init(int n, G5MarkFromFn fn, const volatile LONG* ovf, LONG privCap = 65536, LONG poolCap = 65536, LONG minSplit = 64) {
    Ts3nCounters& k = ts3native_counters;
    if (g_g5.fn) return g_g5.n;
    g_g5.fn = fn, g_g5.ovf = ovf, g_g5.privCap = privCap, g_g5.poolCap = poolCap, g_g5.minSplit = minSplit;
    if (n < 1 || n > 4 || privCap < 4) return 0;
    InitializeSRWLock(&g_g5.lock);
    g_g5.pool = (G5E*)VirtualAlloc(NULL, poolCap * sizeof(G5E), MEM_RESERVE | MEM_COMMIT, PAGE_READWRITE);
    g_g5.wake = CreateEventW(NULL, TRUE, FALSE, NULL);
    if (!g_g5.pool || !g_g5.wake) return k.g5Fallback++, 0;
    for (int i = 0; i < n; i++) {
        G5Helper& h = g_g5.h[i];
        h.th = CreateThread(NULL, 256 << 10, G5Thread, &h, STACK_SIZE_PARAM_IS_A_RESERVATION, NULL);
        if (!h.th) {
            k.g5Fallback++;
            break;
        }
        g_g5.n++;
    }
    k.g5Threads = g_g5.n, k.g5Ready = g_g5.n > 0, k.g5Mode = g_g5.n > 0;
    return g_g5.n;
}

static void G5Join() {  // after this no helper is inside fn or touches a private stack until the next G5WindowEnter
    InterlockedExchange(&g_g5.active, 0);
    ResetEvent(g_g5.wake);
    for (int i = 0; g_g5.inside; i++)
        if (i < 256) YieldProcessor();
        else SwitchToThread();
}
void G5WindowEnter() {
    if (!g_g5.n || g_g5.active || !G5ModeOn()) return;
    ts3native_counters.g5Windows++;
    QueryPerformanceCounter(&g_g5.winT0);
    InterlockedExchange(&g_g5.active, 1);
    SetEvent(g_g5.wake);
}
void G5WindowLeave() {
    if (!g_g5.active) return;
    G5Join();
    ts3native_counters.g5WindowUs += UsTk(&ts3native_counters.g5WindowUs, TicksSince(g_g5.winT0));
}

// coordinator: moves pool entries (and, with no window open, parked private entries) onto top while the stack stays
// under room entries; *idle = nothing is left outside the coordinator's stack
static G5E* G5Fill(G5E* top, G5E* base, LONG room, int* idle) {
    Ts3nCounters& k = ts3native_counters;
    AcquireSRWLockExclusive(&g_g5.lock);
    LONG d = G5Depth(top, base);
    if (g_g5.poolN && d < room) top = G5TakeLk(top, room - d), d = G5Depth(top, base), k.g5HandBack++;
    int busy = 0;
    for (LONG i = 0; i < g_g5.n; i++) {
        G5Helper& h = g_g5.h[i];
        if (!g_g5.active && h.base && h.top >= h.base && d < room) {  // helpers are joined: their stacks are ours
            LONG m = G5Depth(h.top, h.base);
            if (m > room - d) m = room - d;
            memcpy(top + 1, h.top - m + 1, m * sizeof(G5E));
            top += m, h.top -= m, d += m, k.g5HandBack++;
            if (h.top < h.base) h.busy = 0;
        }
        busy |= h.busy;
    }
    *idle = !g_g5.poolN && !busy;
    ReleaseSRWLockExclusive(&g_g5.lock);
    return top;
}

G5E* __cdecl G5ParMarkFrom(G5E* top, G5E* base, G5E* limit) {
    Ts3nCounters& k = ts3native_counters;
    if (!g_g5.n) return g_g5.fn(top, base, limit);
    const LONG cap = (LONG)(limit - base), room = cap - (cap > 1024 ? 512 : cap / 2);  // keep the game's 512-entry overflow drop free
    int idle;
    if (g_g5.active && G5ModeOn()) {
        const LONG d = G5Depth(top, base);
        if (d > g_g5.minSplit && g_g5.poolN < g_g5.minSplit * g_g5.n) {
            AcquireSRWLockExclusive(&g_g5.lock);
            top = G5DonateLk(top, base, d / 2);
            ReleaseSRWLockExclusive(&g_g5.lock);
        }
    } else
        top = G5Fill(top, base, room, &idle);  // mode 0 or no window: hand back what fits first
    top = g_g5.fn(top, base, limit);
    if (top >= base) return top;
    LARGE_INTEGER t0 = {};
    for (int i = 0;; i++) {  // I1: empty only when nothing is left outside
        top = G5Fill(top, base, room, &idle);
        if (top >= base || idle) break;
        if (!t0.QuadPart) QueryPerformanceCounter(&t0), k.g5SimWaits++;
        InterlockedExchange(&g_g5.wantDonate, 1);
        if (i < 64) YieldProcessor();
        else SwitchToThread();
    }
    if (t0.QuadPart) InterlockedExchange(&g_g5.wantDonate, 0), k.g5SimWaitUs += UsTk(&k.g5SimWaitUs, TicksSince(t0));
    return top;
}

// cycle restart (the GC_clear_marks site): drop every pool and private entry
void G5Reset() {
    if (!g_g5.n) return;
    const LONG was = g_g5.active;
    if (was) G5Join();
    AcquireSRWLockExclusive(&g_g5.lock);
    g_g5.poolN = 0;
    for (LONG i = 0; i < g_g5.n; i++)
        if (g_g5.h[i].base) g_g5.h[i].top = g_g5.h[i].base - 1;
    for (LONG i = 0; i < g_g5.n; i++) g_g5.h[i].busy = 0;
    ReleaseSRWLockExclusive(&g_g5.lock);
    InterlockedExchange(&g_g5.avPending, 0);
    ts3native_counters.g5Resets++;
    if (was) InterlockedExchange(&g_g5.active, 1), SetEvent(g_g5.wake);
}

LONG G5TakeAv() { return InterlockedExchange(&g_g5.avPending, 0); }

// entries outside the coordinator's stack plus busy helpers (I1 instrumentation; exact only with helpers idle or joined)
LONG G5OutsideN() {
    AcquireSRWLockExclusive(&g_g5.lock);
    LONG n = g_g5.poolN;
    for (LONG i = 0; i < g_g5.n; i++) n += g_g5.h[i].busy + (g_g5.h[i].base ? G5Depth(g_g5.h[i].top, g_g5.h[i].base) : 0);
    ReleaseSRWLockExclusive(&g_g5.lock);
    return n;
}

// stops and frees everything (selftest; never from DllMain: it waits for threads)
void G5Shutdown() {
    if (!g_g5.fn) return;
    G5WindowLeave();
    InterlockedExchange(&g_g5.quit, 1);
    if (g_g5.wake) SetEvent(g_g5.wake);
    for (LONG i = 0; i < 4; i++)
        if (g_g5.h[i].th) {
            WaitForSingleObject(g_g5.h[i].th, INFINITE);
            CloseHandle(g_g5.h[i].th);
            if (g_g5.h[i].base) VirtualFree(g_g5.h[i].base, 0, MEM_RELEASE);
        }
    if (g_g5.wake) CloseHandle(g_g5.wake);
    if (g_g5.pool) VirtualFree(g_g5.pool, 0, MEM_RELEASE);
    memset(&g_g5, 0, sizeof g_g5);
    ts3native_counters.g5Ready = ts3native_counters.g5Threads = ts3native_counters.g5Mode = 0;
}
