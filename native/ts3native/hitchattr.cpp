// [HitchAttr] (0.34.10, docs/96 §9, counters v66): how much of each sim frame the sim thread spent waiting for the route job.
// Observe only, no hook: the four places where the job owner (the sim thread) already times a wait for the job call HaNote
// after the wait. Classes (HA_*): 0 the routing lock world+0x918 (LockAcquireAsync pump; gate waits from RgEnter land here
// keyed by the leaf's caller, docs/84 keys), 1 another game lock taken while a job runs or is queued (same pump), 2 a wait
// for the running job itself (RtWaitJob: destroy / drain keys 0x02xxxxxx; the discourage drain 0x06000000), 3 a plan that
// waited for the job first (RunPlan, key 0x05000000).
// Frames: tools/frida/stutter-profile.js reads `ts3native_hitchattr` at each iteration boundary (GC_try_to_collect entry, on
// the sim thread) and zeroes it, so the frame split needs no clock fit: hitches.jsonl gets rtLock/rtOtherLock/rtJob/rtPlanWait
// ms, rtWaits, rtMaxMs, rtMaxKey; seconds.csv the same sums per second. tools/harness/hitch-attr-report.ts joins them.
// shortcut: a wait nested inside another wait's pump (a managed callback for the worker that waits again) is counted twice;
// H6 sends plans made in such callbacks to the worker and borrows the lock, so it is rare; split it if rtWaits ever shows it.
// Included by ts3native.cpp.
// HA_* classes: enum next to WaitNote in ts3native.cpp (the hook lines come before this file)
struct HaFrame {
    LONG version;      // +0x00, 1
    LONG enabled;      // +0x04, [HitchAttr] Enabled
    LONG us[HA_N];     // +0x08, wait us by class since the reader last zeroed this frame block
    LONG n;            // +0x18, waits
    LONG maxUs;        // +0x1C, the longest of them
    LONG maxKey;       // +0x20, its key
};
extern "C" __declspec(dllexport) HaFrame ts3native_hitchattr = {1, 0, {0, 0, 0, 0}, 0, 0, 0};

static void HaNote(DWORD key, LONG us, int cls) {
    if (!ts3native_hitchattr.enabled || us <= 0 || GetCurrentThreadId() != g_async.owner) return;
    HaFrame& f = ts3native_hitchattr;  // the owner thread only (the reader zeroes it on the same thread)
    f.us[cls] += us;
    f.n++;
    if (us > f.maxUs) f.maxUs = us, f.maxKey = (LONG)key;
    Ts3nCounters& k = ts3native_counters;
    InterlockedIncrement(&k.haWaits[cls]);
    InterlockedExchangeAdd(&k.haUs[cls], us);
    Max(&k.haMaxUs, us);
}

// --- [HitchAttr] Holders=1 (0.36.25, docs/165 §8 gap #2, counters v98): who holds the lock a long sim/main wait is on ---
// Every thread's outermost acquire through LockAcquireHook stores (lock, thread, return address) in a direct-mapped side
// table; the outermost release clears it (only the owner's own entry). A sim or main thread acquire of a lock another thread
// holds (CRITICAL_SECTION OwningThread at +0, plain read: the lock is live, we are about to take it) reads the holder's entry
// first, times the acquire, and at >= MinMs writes a record to `ts3native_lockholders` (ring, read by stutter-profile.js
// into hitches.jsonl `holders`) and a ts3native.log line. +0x918 waits stay [HitchAttr]'s (keys); the acquire itself goes
// through LockAcquirePlain unchanged, so with Holders=0 (default) the only cost is one global test in the hook.
// shortcut: the holder is read once at wait start; a lock handed through several holders during one wait names the first.
struct HoEntry { void* volatile lock; volatile DWORD tid, site; };
static HoEntry g_hoTab[1024];
static inline HoEntry& HoSlot(void* lock) { return g_hoTab[((uintptr_t)lock >> 4 ^ (uintptr_t)lock >> 14) & 1023]; }
enum { HO_SIM, HO_MAIN, HO_WORKER, HO_REPLAY, HO_OTHER, HO_ROLES };
struct HoRec {
    volatile LONG seq;  // +0x00, ring index + 1, written last (0 = never written)
    LONG waiter;        // +0x04, 0 sim thread, 1 main thread
    DWORD lock;         // +0x08
    LONG us;            // +0x0C, wait time
    DWORD holderTid;    // +0x10
    LONG holderRole;    // +0x14, HO_* (4 = other: EA job threads, loaders, audio)
    DWORD holderSite;   // +0x18, return address of the holder's acquire (0 = not in the side table)
    DWORD waiterSite;   // +0x1C, return address of the waiting acquire
};
struct HoRing {
    LONG version;         // +0x00, 1
    LONG enabled;         // +0x04
    LONG minUs;           // +0x08
    volatile LONG head;   // +0x0C, records written so far; record i (1-based) sits at r[(i - 1) & 63]
    HoRec r[64];          // +0x10
};
static_assert(sizeof(HoRec) == 32 && offsetof(HoRing, r) == 0x10, "ts3native_lockholders layout (stutter-profile.js)");
extern "C" __declspec(dllexport) HoRing ts3native_lockholders = {1, 0, 20000, 0, {}};

static int HoRole(DWORD tid) {
    return tid == g_mainTid ? HO_MAIN : RgIsSim(tid) ? HO_SIM : RgIsWorker(tid) ? HO_WORKER : g_rpTid && tid == g_rpTid ? HO_REPLAY : HO_OTHER;
}
static const char* const kHoRoleName[HO_ROLES] = {"sim", "main", "route worker", "replay consumer", "thread"};

static void HoNote(int waiter, void* lock, LONG us, DWORD htid, DWORD hsite, DWORD wsite) {
    Ts3nCounters& k = ts3native_counters;
    const int role = htid ? HoRole(htid) : HO_OTHER;
    InterlockedIncrement(&k.hoWaits[waiter]);
    InterlockedExchangeAdd(&k.hoUs[waiter], us);
    Max(&k.hoMaxUs, us);
    InterlockedIncrement(&k.hoByRole[role]);
    if (!hsite) InterlockedIncrement(&k.hoNoSite);
    HoRing& g = ts3native_lockholders;
    const LONG i = InterlockedIncrement(&g.head);
    HoRec& r = g.r[(i - 1) & 63];
    r.seq = 0;
    r.waiter = waiter, r.lock = (DWORD)(uintptr_t)lock, r.us = us, r.holderTid = htid, r.holderRole = role;
    r.holderSite = hsite, r.waiterSite = wsite;
    _WriteBarrier();
    r.seq = i;
    if (i <= 200 || i % 100 == 0)  // the first 200, then every 100th
        Log("lock holders: %s waited %ld ms on lock %p (at 0x%08lX), held by %s %lu from 0x%08lX (wait #%ld)", waiter ? "main" : "sim",
            us / 1000, lock, wsite, kHoRoleName[role], htid, hsite, i);
}

static __declspec(noinline) LONG HoAcquire(void* lock, void* edx, const DWORD* deadline, DWORD ret) {
    const DWORD tid = __readfsdword(0x24);
    const int waiter = tid == g_mainTid ? 1 : RgIsSim(tid) ? 0 : -1;
    const DWORD htid = (DWORD)(uintptr_t)((const CRITICAL_SECTION*)lock)->OwningThread;
    LONG r;
    if (waiter < 0 || lock == g_rgLock || *deadline == 0 || !htid || htid == tid) {
        r = LockAcquirePlain(lock, edx, deadline, ret);
    } else {
        HoEntry& e = HoSlot(lock);
        void* const l1 = e.lock;
        const DWORD etid = e.tid, esite = e.site;
        const DWORD hsite = l1 == lock && e.lock == lock && etid == htid ? esite : 0;
        LARGE_INTEGER t0;
        QueryPerformanceCounter(&t0);
        r = LockAcquirePlain(lock, edx, deadline, ret);
        const LONG us = UsSince(t0);
        if (us >= ts3native_lockholders.minUs) HoNote(waiter, lock, us, htid, hsite, ret);
    }
    if (r == 1) {  // outermost acquire: this thread holds it now
        HoEntry& e = HoSlot(lock);
        e.lock = NULL;
        _WriteBarrier();
        e.tid = tid, e.site = ret;
        _WriteBarrier();
        e.lock = lock;
    }
    return r;
}

static __declspec(noinline) void HoRelease(void* lock) {
    HoEntry& e = HoSlot(lock);
    if (*(const LONG*)((const u8*)lock + 0x20) == 1 && e.lock == lock && e.tid == __readfsdword(0x24)) e.lock = NULL;
}

static bool ApplyHitchAttr(const wchar_t* ini) {
    if (GetPrivateProfileIntW(L"HitchAttr", L"Holders", 0, ini)) {
        ts3native_lockholders.minUs = Clamp(GetPrivateProfileIntW(L"HitchAttr", L"HoldersMinMs", 20, ini), 1, 10000) * 1000;
        ts3native_lockholders.enabled = 1;
        ts3native_counters.hoReady = 1;
        g_hoOn = 1;
        Log("OK   HitchAttr Holders: sim/main waits >= %ld ms on any game lock with the holder's thread and acquire site "
            "(ts3native_lockholders, needs the Lock_Acquire hook: [RouteAsync] or [RouteGate])", ts3native_lockholders.minUs / 1000);
    }
    if (!GetPrivateProfileIntW(L"HitchAttr", L"Enabled", 0, ini)) return g_hoOn != 0;
    ts3native_hitchattr.enabled = 1;
    ts3native_counters.haReady = 1;
    Log("OK   HitchAttr: sim waits for the route job per frame (ts3native_hitchattr, read by stutter-profile.js)");
    return true;
}
