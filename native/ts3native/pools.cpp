// [RouteSnap] private pools for the replay clone and the P4 clone run (docs/94 §16.6: I-106-6 refuted; 0.29.0). Included
// by ts3native.cpp before replay.cpp.
//
// The game's quadtree leaf / inner node pools, the planner's footprint map node pool and the A*, goal, cell and quadtree
// cell pools are unlocked free lists (pool object: +0x10 free head, node +0 next; refill 0x4E42F0 through the block
// callback +0x14) that ~70 entry points use without +0x918, one on the main thread. The clone must not pop or push them.
// Each pool's pop and push read the pool pointer with one `mov eax, [global]` (A1 imm32, 5 bytes) [verified, Steam 1.67]:
// that instruction becomes `call PlPop<i>` / `call PlPush<i>`, which hand back the pool to use:
//   pop:  the private pool when this thread is a clone thread (g_snapRunTid: a P4 clone run, every pool; g_rpOpTid: a
//         replay build / rebase / drain, the two tree pools), else the game's;
//   push: the private pool when the node lies in our region (whatever the thread), else the game's; a clone thread pushing
//         a node of the game's pool counts rpLivePool (must stay 0).
// Private pools are copies of the live pool objects (size, alignment, count) with no blocks and our block callback, which
// carves from one reserved region (kPlRegionMB, committed as it grows, never handed back: the free lists recycle it). The
// map pool has no site: the clone's map gets its own allocator object (M+0x1C) whose pool is private (PlMapAlloc).
// Only eax changes in the stubs; flags are free at every site (the next instruction writes them).

enum { PL_LEAF, PL_INNER, PL_ASTAR, PL_GOAL, PL_CELL, PL_QCELL, PL_N, PL_MAP = PL_N };
static DWORD g_plPopAt[PL_N] = {0x00667920, 0x00667990, 0x0061AC90, 0x0061AE80, 0x0061EB90, 0x0066BB50};
static DWORD g_plPushAt[PL_N] = {0x00668962, 0x006679D8, 0x0061AD13, 0x0061B533, 0x0061EBE5, 0x0066BFAE};
static DWORD g_plGlobal[PL_N] = {0x011CF42C, 0x011CF430, 0x011CEF50, 0x011CEF68, 0x011CEF90, 0x011CF448};  // selftest: its own
static const u8 kPlPushReg[PL_N] = {0, 1, 0, 0, 0, 0};  // node register at the push site: 0 esi, 1 ecx
static volatile LONG g_rpOpTid;    // the thread doing replay clone work (build, rebase, drain); set inside the +0x918 hold
static __declspec(align(16)) u8 g_plPool[PL_N + 1][0x20];
static volatile LONG g_plMade[PL_N + 1];
static LONG g_plOn;                // sites patched (tree pools: replay; A* pools: P4) and the region reserved
static LONG g_plAstarOn;
static u8* g_plBase;               // region [base, top) handed out, [top, end) reserved
static u8* volatile g_plTop;
static u8* g_plEnd;
static u8* g_plCommit;
static volatile LONG g_plLock;
static const DWORD kPlRegionMB = 96;

// block callback of the private pools (cdecl(size, ctx), as 0x624590): bump from the region; NULL when full (the game's pop
// then returns 0: a fault in our clone work, caught there)
static void* __cdecl PlBlockAlloc(DWORD size, DWORD) {
    Ts3nCounters& k = ts3native_counters;
    while (InterlockedExchange(&g_plLock, 1)) YieldProcessor();
    u8* p = (u8*)(((uintptr_t)g_plTop + 15) & ~(uintptr_t)15);
    u8* e = p + size;
    if (!g_plBase || e > g_plEnd || e < p) { InterlockedExchange(&g_plLock, 0); InterlockedIncrement(&k.rpPoolFull); return NULL; }
    if (e > g_plCommit) {
        u8* c = (u8*)(((uintptr_t)e + 0xFFFF) & ~(uintptr_t)0xFFFF);
        if (c > g_plEnd) c = g_plEnd;
        if (!VirtualAlloc(g_plCommit, c - g_plCommit, MEM_COMMIT, PAGE_READWRITE)) {
            InterlockedExchange(&g_plLock, 0);
            InterlockedIncrement(&k.rpPoolFull);
            return NULL;
        }
        g_plCommit = c;
        k.rpPoolKB = (LONG)((g_plCommit - g_plBase) >> 10);
    }
    g_plTop = e;
    InterlockedExchange(&g_plLock, 0);
    return p;
}
static void __cdecl PlBlockFree(void*, DWORD) {}  // never called: nothing destroys our pool objects

static bool PlRegion() {
    if (g_plBase) return true;
    DWORD mb = kPlRegionMB;  // smaller when the address space has no such block (offline tests map the whole exe)
    for (; mb >= 16 && !(g_plBase = (u8*)VirtualAlloc(NULL, mb << 20, MEM_RESERVE, PAGE_NOACCESS)); mb /= 2) {}
    if (!g_plBase) return false;
    g_plTop = g_plCommit = g_plBase;
    g_plEnd = g_plBase + (mb << 20);
    if (mb != kPlRegionMB) Log("private pools: region %lu MB (no %lu MB block free)", mb, kPlRegionMB);
    return true;
}
static inline bool PlOwns(const void* p) { return (const u8*)p >= g_plBase && (const u8*)p < g_plTop; }

// the private pool i, made from the live pool object's parameters on first use; the live pointer when that is not possible
static u8* __cdecl PlPrivate(int i, const u8* live) {
    if (g_plMade[i]) return g_plPool[i];
    if (!live || !g_plBase) { InterlockedIncrement(&ts3native_counters.rpLivePool); return (u8*)live; }
    while (InterlockedExchange(&g_plLock, 1)) YieldProcessor();
    if (!g_plMade[i]) {
        u8* p = g_plPool[i];
        memcpy(p, live, 0x20);  // +0 size, +4 alignment, +8 per block: the live pool's parameters
        *(DWORD*)(p + 0xC) = 0, *(DWORD*)(p + 0x10) = 0;  // no blocks, empty free list
        *(void**)(p + 0x14) = (void*)PlBlockAlloc, *(void**)(p + 0x18) = (void*)PlBlockFree, *(DWORD*)(p + 0x1C) = 0;
        g_plMade[i] = 1;
    }
    InterlockedExchange(&g_plLock, 0);
    return g_plPool[i];
}
static u8* __cdecl PlPopSlow(int i) { return PlPrivate(i, *(const u8* const*)(uintptr_t)g_plGlobal[i]); }

// the map: M's allocator object is inline at M+0x1C (`this` of 0x624A10 / 0x624AB0 is M+0x1C; +0 the 0x18-byte node pool,
// +4 the EA sub-allocator for buckets, locked heap). The clone's M keeps +4.. and gets the private pool at +0 (NULL = none).
static u8* PlMapPool(const u8* livePool) {
    if (!g_plOn || !livePool) return NULL;
    return PlPrivate(PL_MAP, livePool) == g_plPool[PL_MAP] && g_plMade[PL_MAP] ? g_plPool[PL_MAP] : NULL;
}

// pop stub: tree pools also take the replay op thread
#define PL_POP(i, tree) static __declspec(naked) void PlPop##i() { __asm { \
    __asm mov eax, dword ptr fs:[24h] __asm cmp eax, g_snapRunTid __asm je priv \
    __asm cmp eax, tree __asm jne live __asm cmp eax, g_rpOpTid __asm je priv \
    __asm live: __asm mov eax, dword ptr [g_plGlobal + i * 4] __asm mov eax, [eax] __asm ret \
    __asm priv: __asm push ecx __asm push edx __asm push i __asm call PlPopSlow __asm add esp, 4 __asm pop edx __asm pop ecx __asm ret } }
// push stub: node in esi (reg 0) or ecx (reg 1)
#define PL_PUSH(i, tree, nodereg) static __declspec(naked) void PlPush##i() { __asm { \
    __asm mov eax, nodereg __asm cmp eax, g_plBase __asm jb live __asm cmp eax, g_plTop __asm jae live \
    __asm lea eax, [g_plPool + i * 0x20] __asm ret \
    __asm live: __asm mov eax, dword ptr fs:[24h] __asm cmp eax, g_snapRunTid __asm je bad \
    __asm cmp eax, tree __asm jne game __asm cmp eax, g_rpOpTid __asm je bad \
    __asm game: __asm mov eax, dword ptr [g_plGlobal + i * 4] __asm mov eax, [eax] __asm ret \
    __asm bad: __asm lock inc ts3native_counters.rpLivePool __asm jmp game } }
// `tree`: eax (the tid itself, so the compare passes) for the tree pools, 0 (never equal to a tid) for the A* pools
PL_POP(0, eax) PL_POP(1, eax) PL_POP(2, 0) PL_POP(3, 0) PL_POP(4, 0) PL_POP(5, 0)
PL_PUSH(0, eax, esi) PL_PUSH(1, eax, ecx) PL_PUSH(2, 0, esi) PL_PUSH(3, 0, esi) PL_PUSH(4, 0, esi) PL_PUSH(5, 0, esi)
static void* const kPlPopStub[PL_N] = {(void*)PlPop0, (void*)PlPop1, (void*)PlPop2, (void*)PlPop3, (void*)PlPop4, (void*)PlPop5};
static void* const kPlPushStub[PL_N] = {(void*)PlPush0, (void*)PlPush1, (void*)PlPush2, (void*)PlPush3, (void*)PlPush4, (void*)PlPush5};

// pools [first, last]: every pop and push site must read `mov eax, [global]` first (all or none); then call-site redirects
static bool PlPatch(int first, int last, const char* what) {
    char hex[32];
    for (int i = first; i <= last; i++)
        for (int s = 0; s < 2; s++) {
            const u8* p = (const u8*)(uintptr_t)(s ? g_plPushAt[i] : g_plPopAt[i]);
            u8 want[5] = {0xA1};
            *(DWORD*)(want + 1) = g_plGlobal[i];
            if (Matches(p, want, 5)) continue;
            if (Readable(p, 5)) Hex(p, 5, hex, sizeof(hex)); else strcpy_s(hex, "<unreadable>");
            Log("SKIP private pools (%s): %s site 0x%08lX bytes %s differ, nothing patched", what, s ? "push" : "pop", (DWORD)(uintptr_t)p, hex);
            return false;
        }
    if (!PlRegion()) { Log("SKIP private pools (%s): no %lu MB region", what, kPlRegionMB); return false; }
    for (int i = first; i <= last; i++)
        for (int s = 0; s < 2; s++) {
            u8* p = (u8*)(uintptr_t)(s ? g_plPushAt[i] : g_plPopAt[i]);
            u8 b[5] = {0xE8};
            *(LONG*)(b + 1) = (LONG)((u8*)(s ? kPlPushStub[i] : kPlPopStub[i]) - (p + 5));
            if (!Write(p, b, 5)) { Log("FAIL private pools (%s): write at 0x%p (err %lu)", what, p, GetLastError()); return false; }
        }
    return true;
}

// the live pool objects at the clone's build; a change (PathPlanner_Reset 0x635B70 recreates them) is a new epoch
static DWORD g_plSeen[3];
static void PlSeenNow(DWORD* out, const u8* p) {
    out[0] = out[1] = out[2] = 0;
    if (!g_plOn) return;  // no sites: the globals may not even be mapped (offline tests)
    __try {
        out[0] = *(const DWORD*)(uintptr_t)g_plGlobal[PL_LEAF], out[1] = *(const DWORD*)(uintptr_t)g_plGlobal[PL_INNER];
        if (p) out[2] = *(const DWORD*)(p + 0x28);
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
}
static bool PlLiveMoved(const u8* p) {
    if (!g_plOn) return false;
    DWORD now[3];
    PlSeenNow(now, p);
    return memcmp(now, g_plSeen, sizeof(now)) != 0;
}

// this thread's tree pool pops are private between RpOpEnter and RpOpLeave (replay clone work; the caller holds +0x918).
// Functions, not a scope object: the callers use __try.
static LONG RpOpEnter() { return InterlockedExchange(&g_rpOpTid, (LONG)GetCurrentThreadId()); }
static void RpOpLeave(LONG prev) { InterlockedExchange(&g_rpOpTid, prev); }
