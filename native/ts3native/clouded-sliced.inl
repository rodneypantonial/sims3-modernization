// docs/384 §13 P2: the fiber core of the sliced page-in ([Clouded] SlicedPageIn=1, default 0). Included by clouded.cpp (Steam 1.67
// part) before the proxies that use it; the page-in side (Begin / Step / Flush, the icalls) is clouded-sliced-ops.inl.
//
// EA's lot load 0xC70320 runs unchanged on a fiber of the sim thread (same OS thread: TLS, thread id, critical-section owner).
// Every callee that can reach the script VM is a proxy: on our fiber it posts a request and switches to the main fiber, where
// the step loop runs the real call on the sim thread's own stack (Mono / Boehm scan that stack from its sp) and switches back
// with the result. The step loop ends a slice after a create / begin / drain that passed the budget, and gives a begin or a
// drain a slice of its own. Pure parts and the request / serve round trip are host-tested (clouded-sliced-test.h).

enum { CL_SL_NONE, CL_SL_BEGIN, CL_SL_END, CL_SL_CREATE, CL_SL_PROGRESS, CL_SL_DESTROY, CL_SL_LOT30, CL_SL_KINDS };
typedef DWORD (*ClSlServeFn)(int kind, const DWORD* a);
typedef void (*ClSlBodyFn)();
struct ClSlCore {
    void* main;   // the sim thread as a fiber (converted once, never back)
    void* fiber;  // the page-in fiber, NULL when none
    DWORD tid;
    ClSlBodyFn body;
    ClSlServeFn serve;
    volatile int req;  // request posted by the fiber, not yet served
    DWORD a[12], ret;
    volatile bool done, faulted;
    bool inSlice;
    DWORD slices, maxUs, busyUs;  // of the current / last sliced load
};
static ClSlCore g_clSlc;
static int ClFault(const EXCEPTION_POINTERS* x);  // clouded.cpp: logs "native fault", counts it
static bool ClSlOnFiber() { return g_clSlc.fiber && GetCurrentFiber() == g_clSlc.fiber; }  // a non-fiber thread reads 0x1E00 there: never equal
// fiber side: post the request, run the main fiber, return what it served
static DWORD ClSlCall(int kind, const DWORD* a, int n) {
    ClSlCore& s = g_clSlc;
    for (int i = 0; i < n && i < 12; i++) s.a[i] = a[i];
    s.req = kind;
    SwitchToFiber(s.main);
    return s.ret;
}
static void WINAPI ClSlFiberProc(void*) {
    ClSlCore& s = g_clSlc;
    __try {
        s.body();
    } __except (ClFault(GetExceptionInformation())) {
        s.faulted = true;
    }
    s.done = true;
    for (;;) SwitchToFiber(s.main);  // a fiber proc must never return (it would end the thread); deleted by ClSlEnd
}
// pure (selftest): 1 = end the slice before serving this request (a begin or drain runs at the start of a slice of its own);
// budget 0 = a flush, never cut
static int ClSlCutBefore(int kind, bool did, DWORD budgetUs) { return budgetUs && did && (kind == CL_SL_BEGIN || kind == CL_SL_END) ? 1 : 0; }
// pure (selftest): 1 = end the slice after serving (the budget is checked after each create, begin and drain only: the tail
// after the drain runs in one slice, so the lot vtable copy is only installed inside a slice)
static int ClSlCutAfter(int kind, DWORD elapsedUs, DWORD budgetUs) {
    return budgetUs && elapsedUs >= budgetUs && (kind == CL_SL_CREATE || kind == CL_SL_BEGIN || kind == CL_SL_END) ? 1 : 0;
}
static const char* ClSlStart(ClSlBodyFn body, ClSlServeFn serve) {
    ClSlCore& s = g_clSlc;
    if (s.fiber) return "a sliced load in flight";
    if (!s.main) {
        s.main = IsThreadAFiber() ? GetCurrentFiber() : ConvertThreadToFiberEx(NULL, FIBER_FLAG_FLOAT_SWITCH);
        if (!s.main) return "ConvertThreadToFiberEx failed";
        s.tid = GetCurrentThreadId();
    } else if (GetCurrentThreadId() != s.tid || GetCurrentFiber() != s.main) return "not on the sim thread's main fiber";
    s.fiber = CreateFiberEx(64 * 1024, 1024 * 1024, FIBER_FLAG_FLOAT_SWITCH, ClSlFiberProc, NULL);
    if (!s.fiber) return "CreateFiberEx failed";
    s.body = body, s.serve = serve, s.req = CL_SL_NONE, s.done = s.faulted = false, s.inSlice = false;
    s.slices = s.maxUs = s.busyUs = 0;
    return NULL;
}
// main side: one slice; true when the fiber is done (or faulted). A fault while serving propagates to the caller (it aborts).
static bool ClSlRun(DWORD budgetUs) {
    ClSlCore& s = g_clSlc;
    if (!s.fiber || s.inSlice || GetCurrentFiber() != s.main) return s.done;
    s.inSlice = true;
    const LONGLONG t0 = ClQpc();
    bool did = false;
    for (;;) {
        if (s.req) {
            const int kind = s.req;
            if (ClSlCutBefore(kind, did, budgetUs)) break;
            s.req = CL_SL_NONE;
            s.ret = s.serve(kind, s.a);
            did = true;
            if (ClSlCutAfter(kind, ClUs(ClQpc() - t0), budgetUs)) break;  // the fiber waits for s.ret until the next slice
        }
        SwitchToFiber(s.fiber);
        if (s.done) break;
    }
    const DWORD us = ClUs(ClQpc() - t0);
    s.slices++, s.busyUs += us;
    if (us > s.maxUs) s.maxUs = us;
    s.inSlice = false;
    return s.done;
}
static void ClSlEnd() {  // the fiber's stack goes; on a fault EA's frame on it is dropped without unwinding (logged by the caller)
    ClSlCore& s = g_clSlc;
    if (s.fiber) DeleteFiber(s.fiber);
    s.fiber = NULL, s.body = NULL, s.serve = NULL, s.req = CL_SL_NONE, s.inSlice = false;
}
// lot+0xD0 between slices: left completely, its recursion count on this thread kept and entered again at the next slice
static LONG ClSlCsLeaveAll(CRITICAL_SECTION* cs) {
    if ((DWORD)(uintptr_t)cs->OwningThread != GetCurrentThreadId()) return 0;
    const LONG n = cs->RecursionCount;
    for (LONG i = 0; i < n; i++) LeaveCriticalSection(cs);
    return n;
}
static void ClSlCsEnterN(CRITICAL_SECTION* cs, LONG n) {
    for (LONG i = 0; i < n; i++) EnterCriticalSection(cs);
}
// the lot's private vtable copy (from the drain's return until the fiber ends): every slot EA's, +0x30 a proxy that passes
// straight through off our fiber. Lot vtable 0x01065268 has 30 slots (slot 30 is string data) [verified, bytes 1.67].
enum { CL_SL_VT_SLOTS = 30 };
static DWORD g_clSlVt[1 + CL_SL_VT_SLOTS];  // [0] = the word before EA's table (the RTTI slot)
static DWORD g_clSlVtObj, g_clSlVtEa, g_clSlVt30Ea;
static DWORD __fastcall ClSlLot30(DWORD self, DWORD, DWORD a) {  // lot vtable +0x30 0xACDFC0: thiscall, 1 stack arg, ret 4 [verified capstone]
    if (ClSlOnFiber()) {
        const DWORD v[2] = {self, a};
        return ClSlCall(CL_SL_LOT30, v, 2);
    }
    return ((DWORD(__fastcall*)(DWORD, DWORD, DWORD))(uintptr_t)g_clSlVt30Ea)(self, 0, a);  // kept after removal: a stale copy still works
}
static bool ClSlVtInstall(DWORD obj, int slots) {
    const DWORD vt = *(const DWORD*)(uintptr_t)obj;
    if (g_clSlVtObj || slots > CL_SL_VT_SLOTS || slots <= 0x30 / 4 || !Readable((const void*)(uintptr_t)(vt - 4), (size_t)(slots + 1) * 4)) return false;
    memcpy(g_clSlVt, (const void*)(uintptr_t)(vt - 4), (size_t)(slots + 1) * 4);
    g_clSlVt30Ea = g_clSlVt[1 + 0x30 / 4], g_clSlVt[1 + 0x30 / 4] = (DWORD)(uintptr_t)ClSlLot30;
    g_clSlVtObj = obj, g_clSlVtEa = vt;
    *(volatile DWORD*)(uintptr_t)obj = (DWORD)(uintptr_t)&g_clSlVt[1];
    return true;
}
static void ClSlVtRemove() {
    if (g_clSlVtObj && *(volatile DWORD*)(uintptr_t)g_clSlVtObj == (DWORD)(uintptr_t)&g_clSlVt[1]) *(volatile DWORD*)(uintptr_t)g_clSlVtObj = g_clSlVtEa;
    g_clSlVtObj = 0;
}
static bool ClIsLotVt(DWORD vt) { return vt == CL_LOT_VT || (g_clSlVtObj && vt == (DWORD)(uintptr_t)&g_clSlVt[1]); }
// the two patched E8 sites of the create loop / tail (pass through off our fiber)
static const DWORD CL_PROGRESS_FN = 0x00C5FB60, CL_PROGRESS_SITE = 0x00C7112C, CL_DESTROY_FN = 0x00939420, CL_DESTROY_SITE = 0x00C7122A;
static void __cdecl ClSlProgress() {  // 0xC5FB60: cdecl, no args, calls the global callback [0x11ECBC8] [verified capstone]
    if (ClSlOnFiber()) {
        ClSlCall(CL_SL_PROGRESS, NULL, 0);
        return;
    }
    ((void(__cdecl*)())(uintptr_t)CL_PROGRESS_FN)();
}
static DWORD __fastcall ClSlDestroy(DWORD self, DWORD, DWORD lo, DWORD hi) {  // 0x939420: thiscall, 2 stack args, ret 8 [verified capstone]
    if (ClSlOnFiber()) {
        const DWORD v[3] = {self, lo, hi};
        return ClSlCall(CL_SL_DESTROY, v, 3);
    }
    return ((DWORD(__fastcall*)(DWORD, DWORD, DWORD, DWORD))(uintptr_t)CL_DESTROY_FN)(self, 0, lo, hi);
}
static const CallSite kClSlSites[] = {{CL_PROGRESS_SITE, CL_PROGRESS_FN, (void*)ClSlProgress}, {CL_DESTROY_SITE, CL_DESTROY_FN, (void*)ClSlDestroy}};
// the layer-load state of one page-in (sync: on the caller's stack; sliced: g_clSlL, it outlives the slices)
struct ClLayerState {
    DWORD lot, pkg;
    ClU64 id;
    int keepGate, rsMode;
    DWORD r, script, swapped, loadUs;
    u8 flag, ctxOk;
    bool locked, table;
    int err;
    LONGLONG t0, tLoad;
    unsigned __int64 ea0, ea1;
};
static bool ClSlFlush(const char* why);  // clouded-sliced-ops.inl: finish the sliced page-in in flight now; false when none (or refused)
static void ClSlQuitReset();  // clouded-sliced-ops.inl: world quit drops an unread rc
