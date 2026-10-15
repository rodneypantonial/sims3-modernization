// [Verify]: runtime checks of the mapping-doc inferences (docs/34-48). Included by ts3native.cpp (one translation unit).
// Measurement only: every probe counts or times and then runs the game's own code; nothing is changed or skipped.
//
// One generic pass-through stub per probe (like routegate.cpp): pushad/pushfd, VfEnter(probe, return slot), then the
// stolen prologue (trampoline) with the same registers, flags and stack, so no probe needs the function's signature.
// Probes that need the leave (timers, in-flight counts) swap the return address for VfLeaveThunk and keep the real one
// on a per-thread stack of 16; a frame left without returning (exception unwind) is dropped at the thread's next entry,
// because its return slot is at or below the new entry's. Handlers do integer work only (no x87, no SSE state kept),
// so float returns in ST0 (0xC2A570) pass through. The 10 FPS gate site 0xECAA65 is mid-function: its own stub touches
// only the flags, which it saves.
// Prologues verified against the Steam 1.67 exe copy (capstone disassembly of game-copy/bin/TS3W.exe, 2026-10-15): each
// is whole instructions with no relative operand. A probe whose bytes differ at install (another section, S3SS or a
// different exe already patched it) is skipped and logged; the two halves of a pair (shape swap + ray, key list +
// register, package probe + index find) are skipped together, since one half alone gives numbers that mean nothing.
// Thread roles: main = [0x11D8A88], sim = [0x11D8A8C] (game globals, 0 until set), other = neither; off-device = not the
// device owner [[0x11CECC8]+0x10] (the test of Device_IsOwnerThread 0x60E820 [verified asm]).
// shortcut: *Us totals are LONG microseconds and wrap after ~35 min of summed time; readers take per-second deltas.

enum { VF_THREADS = 1, VF_RACES = 2, VF_COSTS = 4 };
enum {  // probe kinds
    VK_THREAD, VK_SWAP, VK_RAY, VK_KEYLIST, VK_REGDB, VK_IDLOOKUP, VK_PKG, VK_IDXFIND, VK_W2L, VK_FINDLOT, VK_TREE,
    VK_CONSUME, VK_FDBWAIT, VK_LOCK, VK_GATE
};
static const int VF_N = 27, VF_NT = 12, VF_NONE = 0xFF;
struct VfProbe { const char* name; DWORD at; u8 len; u8 pro[9]; u8 kind, group, pair; };
static const VfProbe kVf[VF_N] = {
    // Threads: per-thread calls and time (vfThread[i], i = probe index)
    {"thumbTex", 0x00D5D910, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8}, VK_THREAD, VF_THREADS, VF_NONE},           // docs/43
    {"texCreate", 0x00619540, 5, {0x55, 0x8B, 0xEC, 0x6A, 0xFF}, VK_THREAD, VF_THREADS, VF_NONE},                  // docs/40
    {"texUpload", 0x0060D290, 9, {0x55, 0x8B, 0xEC, 0x81, 0xEC, 0x78, 0x01, 0x00, 0x00}, VK_THREAD, VF_THREADS, VF_NONE},
    {"renderReq", 0x006F3DC0, 7, {0x83, 0xEC, 0x10, 0x8B, 0x44, 0x24, 0x20}, VK_THREAD, VF_THREADS, VF_NONE},    // docs/46
    {"execJob", 0x00599720, 7, {0x53, 0x55, 0x56, 0x8B, 0x74, 0x24, 0x10}, VK_THREAD, VF_THREADS, VF_NONE},
    {"jobMainCull", 0x006F1B00, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, VK_THREAD, VF_THREADS, VF_NONE},
    {"jobShadowCull", 0x006EBE30, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, VK_THREAD, VF_THREADS, VF_NONE},
    {"jobReflCull", 0x006EA260, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, VK_THREAD, VF_THREADS, VF_NONE},
    {"jobShadow2Cull", 0x006EBF50, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, VK_THREAD, VF_THREADS, VF_NONE},
    {"jobSortMain", 0x006F1D10, 6, {0x56, 0x8B, 0xF1, 0x8B, 0x46, 0x10}, VK_THREAD, VF_THREADS, VF_NONE},
    {"texDrain", 0x0050A860, 5, {0x83, 0xEC, 0x10, 0x53, 0x55}, VK_THREAD, VF_THREADS, VF_NONE},                  // docs/47
    {"asyncComplete", 0x007294F0, 8, {0x83, 0xEC, 0x08, 0x53, 0x8B, 0x5C, 0x24, 0x10}, VK_THREAD, VF_THREADS, VF_NONE},  // docs/39
    // Races
    {"shapeSwap", 0x00C2A840, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, VK_SWAP, VF_RACES, 13},                    // docs/38 C1
    {"ray", 0x00C2A570, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, VK_RAY, VF_RACES, 12},
    {"keyList", 0x004B1AE0, 6, {0x83, 0xEC, 0x10, 0x53, 0x33, 0xC0}, VK_KEYLIST, VF_RACES, 15},                  // docs/39 R2
    {"registerDb", 0x004B2D00, 5, {0x83, 0xEC, 0x10, 0x53, 0x55}, VK_REGDB, VF_RACES, 14},
    {"idLookup", 0x00939100, 8, {0x83, 0xEC, 0x08, 0x56, 0x8B, 0x74, 0x24, 0x14}, VK_IDLOOKUP, VF_RACES | VF_COSTS, VF_NONE},  // docs/45
    // Costs
    {"pkgSource", 0x004AFFC0, 5, {0x51, 0x53, 0x55, 0x56, 0x57}, VK_PKG, VF_COSTS, 18},                          // docs/39 R1
    {"indexFind", 0x004AA1B0, 7, {0x83, 0xEC, 0x0C, 0x57, 0x8B, 0x79, 0x50}, VK_IDXFIND, VF_COSTS, 17},
    {"worldToLocal", 0x00AB8540, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, VK_W2L, VF_COSTS, VF_NONE},             // docs/38 C2
    {"findLot", 0x00C60D30, 5, {0x53, 0x8B, 0x5C, 0x24, 0x08}, VK_FINDLOT, VF_COSTS, VF_NONE},                    // docs/38 C3
    {"treeRebuild", 0x00712480, 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, VK_TREE, VF_COSTS, VF_NONE},             // docs/48 S2
    {"fdbConsume", 0x00693780, 5, {0x83, 0xEC, 0x54, 0x53, 0x57}, VK_CONSUME, VF_COSTS, VF_NONE},                 // docs/41 S1
    {"fdbSync", 0x00593590, 5, {0x53, 0x56, 0x57, 0x8B, 0xF1}, VK_FDBWAIT, VF_COSTS, VF_NONE},
    {"fdbPublish", 0x00593600, 7, {0x56, 0x57, 0x8B, 0xF1, 0x8D, 0x7E, 0x48}, VK_FDBWAIT, VF_COSTS, VF_NONE},
    {"lockAcquire", 0x004E16F0, 9, {0x53, 0x55, 0x56, 0x8B, 0xF1, 0x80, 0x7E, 0x24, 0x00}, VK_LOCK, VF_COSTS, VF_NONE},  // docs/47 UI-L1
    {"fpsGate", 0x00ECAA65, 6, {0xD9, 0x05, 0x10, 0x5B, 0x0F, 0x01}, VK_GATE, VF_COSTS, VF_NONE},                 // docs/41 P5
};
static const DWORD VF_UI_LOCK = 0x00FBA5CC, VF_ID_BUCKETS = 0x409;

// game globals; the selftest points them at its own
static const DWORD* g_vfMainTidSlot = (const DWORD*)(uintptr_t)0x011D8A88;
static const DWORD* g_vfSimTidSlot = (const DWORD*)(uintptr_t)0x011D8A8C;
static u8* const* g_vfDevSlot = (u8* const*)(uintptr_t)0x011CECC8;      // GraphicsDevice wrapper, owner tid +0x10
static const LONG* g_vfTreeBytes = (const LONG*)(uintptr_t)0x011D8628;  // g_SpeedTreeAllocBytes (docs/34)
static u8* const* g_vfDevCfgSlot = (u8* const*)(uintptr_t)0x011CDD10;   // DeviceConfig singleton (getter 0x58E3F0)
static u8* const* g_vfResMgrSlot = (u8* const*)(uintptr_t)0x011C78D8;   // resource manager (docs/08)
static u8* const* g_vfSimSvcSlot = (u8* const*)(uintptr_t)0x011CE6A0;   // SimService (getter 0x5EB7C0, docs/42)

static void* g_vfTramp[VF_N];
static LONGLONG g_vfFreq = 1;
static int g_vfGroups;
static volatile LONG g_vfRayIn, g_vfKeyIn, g_vfRegIn;  // threads inside 0xC2A570 / GetKeyList / RegisterDatabase
static volatile LONG g_vfTreeFrame;                    // tree rebuilds since the last FrameDb consume
static volatile LONG g_vfRayK, g_vfIdK, g_vfW2lK;      // low 10 bits of the K counters
static volatile LONG g_vfSeen[VF_NT];                  // thread probes: roles already logged (1 main, 2 sim, 4 other, 8 off-device)
static volatile LONG g_vfOverlapLogs;
static SRWLOCK g_vfRetLock = SRWLOCK_INIT;
static HANDLE g_vfLog = INVALID_HANDLE_VALUE;
static SRWLOCK g_vfLogLock = SRWLOCK_INIT;
static HANDLE g_vfPoll;

struct VfFrame { DWORD* slot; DWORD ret; LONGLONG t0; LONG extra; u8 probe, role; };
struct VfThread { int n; LONG rayDepth, keyDepth, regDepth, pkgDepth, walked; VfFrame f[16]; };
static __declspec(thread) VfThread t_vf;

static inline LONG VfUs(LONGLONG dt) { return (LONG)(dt * 1000000 / g_vfFreq); }
static inline void VfMax(volatile LONG* m, LONG v) {
    for (LONG o = *m; v > o; o = *m)
        if (InterlockedCompareExchange(m, v, o) == o) return;
}
static inline void VfAddK(volatile LONG* low, LONG* k) {  // counts in units of 1024 without a 64-bit counter
    if ((InterlockedIncrement(low) & 1023) == 0) InterlockedIncrement(k);
}
static inline int VfRole(DWORD tid) {  // 0 main, 1 sim, 2 other
    if (tid == *g_vfMainTidSlot) return 0;
    return *g_vfSimTidSlot && tid == *g_vfSimTidSlot ? 1 : 2;
}

static void VfLogLine(const char* fmt, ...) {
    if (g_vfLog == INVALID_HANDLE_VALUE) return;
    char buf[512];
    int n = _snprintf_s(buf, sizeof(buf), _TRUNCATE, "{\"t\":%llu,", LsUnixMs());
    va_list ap;
    va_start(ap, fmt);
    const int m = n < 0 ? -1 : _vsnprintf_s(buf + n, sizeof(buf) - n - 2, _TRUNCATE, fmt, ap);
    va_end(ap);
    if (m < 0) { InterlockedIncrement(&ts3native_counters.vfLogDropped); return; }
    n += m;
    buf[n++] = '}';
    buf[n++] = '\n';
    DWORD w;
    AcquireSRWLockExclusive(&g_vfLogLock);
    if (!WriteFile(g_vfLog, buf, (DWORD)n, &w, NULL)) InterlockedIncrement(&ts3native_counters.vfLogDropped);
    ReleaseSRWLockExclusive(&g_vfLogLock);
}

static const char* const kVfRoles[4] = {"main", "sim", "other", "offDevice"};

static void VfThreadEnter(int id, DWORD tid, int role, DWORD ret) {
    LONG* s = ts3native_counters.vfThread[id];
    InterlockedIncrement(&s[role]);
    LONG bits = 1 << role;
    const u8* dev = *g_vfDevSlot;
    if (dev && tid != *(const DWORD*)(dev + 0x10)) { InterlockedIncrement(&s[3]); bits |= 8; }
    if ((g_vfSeen[id] & bits) == bits) return;
    const LONG old = InterlockedOr(&g_vfSeen[id], bits);
    for (int r = 0; r < 4; r++)
        if ((bits & ~old) & (1 << r))
            VfLogLine("\"kind\":\"first\",\"probe\":\"%s\",\"role\":\"%s\",\"tid\":%lu,\"ret\":\"0x%08X\"", kVf[id].name, kVfRoles[r], tid, ret);
}

static void VfIdOffSim(DWORD tid, DWORD ret) {
    Ts3nCounters& k = ts3native_counters;
    InterlockedIncrement(&k.vfIdOffSim);
    if (k.vfIdOffSimRet[7]) return;  // 8 distinct callers recorded
    AcquireSRWLockExclusive(&g_vfRetLock);
    int i = 0;
    while (i < 8 && k.vfIdOffSimRet[i] && (DWORD)k.vfIdOffSimRet[i] != ret) i++;
    const bool add = i < 8 && !k.vfIdOffSimRet[i];
    if (add) k.vfIdOffSimRet[i] = (LONG)ret;
    ReleaseSRWLockExclusive(&g_vfRetLock);
    if (add) VfLogLine("\"kind\":\"idOffSim\",\"tid\":%lu,\"role\":\"%s\",\"ret\":\"0x%08X\"", tid, kVfRoles[VfRole(tid)], ret);
}

// ObjectId_Lookup 0x939100 [verified asm]: ecx = bucket array (service +0x10), [esp+8] = id pointer, bucket id_lo % 0x409,
// chain through node +0x10, ids at node +8/+0xC; object count at bucket array +0x1028 (service +0x1038). Sim thread only:
// the walk reads the unlocked hash just as the lookup does.
static void VfIdChain(const DWORD* slot) {
    Ts3nCounters& k = ts3native_counters;
    const DWORD* buckets = (const DWORD*)(uintptr_t)slot[-2];
    const DWORD* id = (const DWORD*)(uintptr_t)slot[2];
    if (!buckets || !id) return;
    const DWORD lo = id[0], hi = id[1];
    const DWORD* node = (const DWORD*)(uintptr_t)buckets[lo % VF_ID_BUCKETS];
    LONG steps = 0;
    for (; node && steps < 64; node = (const DWORD*)(uintptr_t)node[4]) {
        steps++;
        if (node[2] == lo && node[3] == hi) break;
    }
    k.vfIdChain[steps == 0 ? 0 : steps == 1 ? 1 : steps < 4 ? 2 : steps < 8 ? 3 : steps < 16 ? 4 : 5]++;
    if (steps > k.vfIdMaxChain) k.vfIdMaxChain = steps;
    k.vfIdObjects = *(const LONG*)((const u8*)buckets + 0x1028);
}

static void VfUnwind(VfThread& t, const VfFrame& f) {  // in-flight state of a frame that ends (left or dropped)
    switch (kVf[f.probe].kind) {
        case VK_RAY: InterlockedDecrement(&g_vfRayIn); t.rayDepth--; break;
        case VK_KEYLIST: InterlockedDecrement(&g_vfKeyIn); t.keyDepth--; break;
        case VK_REGDB: InterlockedDecrement(&g_vfRegIn); t.regDepth--; break;
        case VK_PKG: t.pkgDepth--; break;
    }
}

static void __cdecl VfLeaveThunk();

static void VfPush(VfThread& t, int id, DWORD* slot, int role, LONG extra) {
    VfFrame& f = t.f[t.n++];
    f.slot = slot;
    f.ret = *slot;
    f.probe = (u8)id;
    f.role = (u8)role;
    f.extra = extra;
    LARGE_INTEGER q;
    QueryPerformanceCounter(&q);
    f.t0 = q.QuadPart;
    *slot = (DWORD)(uintptr_t)VfLeaveThunk;
}

static void __cdecl VfEnter(int id, DWORD* slot) {
    Ts3nCounters& k = ts3native_counters;
    if (k.vfMode != 1) return;
    const VfProbe& p = kVf[id];
    if (p.kind == VK_LOCK && slot[-2] != VF_UI_LOCK) return;  // every engine lock comes here: only the UI lock counts
    VfThread& t = t_vf;
    while (t.n && t.f[t.n - 1].slot <= slot) VfUnwind(t, t.f[--t.n]);  // frames left without returning
    const DWORD tid = GetCurrentThreadId();
    const int role = VfRole(tid);
    const bool timed = p.kind == VK_THREAD || p.kind == VK_RAY || p.kind == VK_KEYLIST || p.kind == VK_REGDB ||
                       p.kind == VK_PKG || p.kind == VK_CONSUME || p.kind == VK_FDBWAIT || p.kind == VK_LOCK;
    if (timed && t.n == 16) { InterlockedIncrement(&k.vfUntracked); return; }
    switch (p.kind) {
        case VK_THREAD: VfThreadEnter(id, tid, role, *slot); break;
        case VK_SWAP:
            InterlockedIncrement(&k.vfSwaps);
            if (g_vfRayIn - t.rayDepth > 0) {
                InterlockedIncrement(&k.vfSwapsInRay);
                if (InterlockedIncrement(&g_vfOverlapLogs) <= 16)
                    VfLogLine("\"kind\":\"swapInRay\",\"tid\":%lu,\"rays\":%ld,\"ret\":\"0x%08X\"", tid, g_vfRayIn - t.rayDepth, *slot);
            }
            break;
        case VK_RAY:
            VfAddK(&g_vfRayK, &k.vfRayCallsK);
            VfMax(&k.vfRayMaxInFlight, InterlockedIncrement(&g_vfRayIn));
            t.rayDepth++;
            break;
        case VK_KEYLIST:
            InterlockedIncrement(&k.vfKeyLists);
            InterlockedIncrement(&g_vfKeyIn);
            t.keyDepth++;
            if (g_vfRegIn - t.regDepth > 0) InterlockedIncrement(&k.vfKeyListOverlaps);
            break;
        case VK_REGDB:
            InterlockedIncrement(&k.vfRegDbs);
            InterlockedIncrement(&g_vfRegIn);
            t.regDepth++;
            if (g_vfKeyIn - t.keyDepth > 0) {
                InterlockedIncrement(&k.vfKeyListOverlaps);
                if (InterlockedIncrement(&g_vfOverlapLogs) <= 16)
                    VfLogLine("\"kind\":\"registerInKeyList\",\"tid\":%lu,\"keyLists\":%ld,\"ret\":\"0x%08X\"", tid, g_vfKeyIn - t.keyDepth, *slot);
            }
            break;
        case VK_IDLOOKUP:
            VfAddK(&g_vfIdK, &k.vfIdLookupsK);
            if (role == 1) { if (g_vfGroups & VF_COSTS) VfIdChain(slot); }
            else if ((g_vfGroups & VF_RACES) && *g_vfSimTidSlot) VfIdOffSim(tid, *slot);
            return;
        case VK_PKG: t.pkgDepth++; break;
        case VK_IDXFIND: if (t.pkgDepth) t.walked++; return;
        case VK_W2L: VfAddK(&g_vfW2lK, &k.vfW2lCallsK); return;
        case VK_FINDLOT: InterlockedIncrement(&k.vfFindLotCalls); return;
        case VK_TREE: InterlockedIncrement(&k.vfTreeRebuilds); InterlockedIncrement(&g_vfTreeFrame); return;
        case VK_CONSUME: if (role == 0) VfMax(&k.vfTreeMaxPerFrame, InterlockedExchange(&g_vfTreeFrame, 0)); break;
        default: break;
    }
    if (timed) VfPush(t, id, slot, role, t.walked);
}

static DWORD __cdecl VfLeave() {
    Ts3nCounters& k = ts3native_counters;
    VfThread& t = t_vf;
    const VfFrame f = t.f[--t.n];
    LARGE_INTEGER q;
    QueryPerformanceCounter(&q);
    const LONG us = VfUs(q.QuadPart - f.t0);
    VfUnwind(t, f);
    switch (kVf[f.probe].kind) {
        case VK_THREAD: {
            LONG* s = k.vfThread[f.probe];
            InterlockedExchangeAdd(&s[4], us);
            VfMax(&s[5], us);
            break;
        }
        case VK_PKG:
            if (t.pkgDepth) break;  // outermost call only
            InterlockedIncrement(&k.vfPkgCalls);
            InterlockedExchangeAdd(&k.vfPkgUs, us);
            VfMax(&k.vfPkgMaxUs, us);
            InterlockedExchangeAdd(&k.vfPkgWalked, t.walked - f.extra);
            VfMax(&k.vfPkgMaxWalked, t.walked - f.extra);
            break;
        case VK_CONSUME:
            if (f.role != 0) break;
            InterlockedIncrement(&k.vfFdbHolds);
            InterlockedExchangeAdd(&k.vfFdbHoldUs, us);
            VfMax(&k.vfFdbHoldMaxUs, us);
            break;
        case VK_FDBWAIT:
            if (f.role != 1) break;
            InterlockedIncrement(&k.vfFdbWaits);
            InterlockedExchangeAdd(&k.vfFdbWaitUs, us);
            VfMax(&k.vfFdbWaitMaxUs, us);
            break;
        case VK_LOCK: {
            LONG* s = k.vfUiLock[f.role];
            InterlockedIncrement(&s[0]);
            InterlockedExchangeAdd(&s[1], us);
            VfMax(&s[2], us);
            break;
        }
        default: break;
    }
    return f.ret;
}

// The probe returned here (ret or ret N): back to its real caller with eax, edx, flags and the x87 stack as it left them.
static __declspec(naked) void __cdecl VfLeaveThunk() {
    __asm {
        push eax  // becomes the return address
        pushad
        pushfd
        call VfLeave
        mov [esp + 36], eax
        popfd
        popad
        ret
    }
}

#define VF_STUB(i) static __declspec(naked) void VfStub##i() { __asm pushad __asm pushfd __asm lea eax, [esp + 36] \
    __asm push eax __asm push i __asm call VfEnter __asm add esp, 8 __asm popfd __asm popad __asm jmp dword ptr [g_vfTramp + i * 4] }
VF_STUB(0) VF_STUB(1) VF_STUB(2) VF_STUB(3) VF_STUB(4) VF_STUB(5) VF_STUB(6) VF_STUB(7) VF_STUB(8) VF_STUB(9) VF_STUB(10)
VF_STUB(11) VF_STUB(12) VF_STUB(13) VF_STUB(14) VF_STUB(15) VF_STUB(16) VF_STUB(17) VF_STUB(18) VF_STUB(19) VF_STUB(20)
VF_STUB(21) VF_STUB(22) VF_STUB(23) VF_STUB(24) VF_STUB(25)
// 0xECAA65 sits inside Frame_RenderAndPresent with ST0 and possibly SSE registers live: no call, flags saved, one locked add
static __declspec(naked) void VfStub26() {
    __asm {
        pushfd
        cmp ts3native_counters.vfMode, 1
        jne skip
        lock inc ts3native_counters.vfFpsGate
    skip:
        popfd
        jmp dword ptr [g_vfTramp + 26 * 4]
    }
}
static void (*const kVfStubs[VF_N])() = {VfStub0, VfStub1, VfStub2, VfStub3, VfStub4, VfStub5, VfStub6, VfStub7, VfStub8,
                                         VfStub9, VfStub10, VfStub11, VfStub12, VfStub13, VfStub14, VfStub15, VfStub16,
                                         VfStub17, VfStub18, VfStub19, VfStub20, VfStub21, VfStub22, VfStub23, VfStub24,
                                         VfStub25, VfStub26};

// Readouts, no hooks: game globals read under SEH (a pointer may be stale or not created yet).
static void VfPollOnce() {
    Ts3nCounters& k = ts3native_counters;
    __try { k.vfSpeedTreeKB = *g_vfTreeBytes / 1024; } __except (EXCEPTION_EXECUTE_HANDLER) { k.vfSpeedTreeKB = -1; }
    __try {
        const u8* dc = *g_vfDevCfgSlot;  // hw info at +0x174 (DeviceConfig_Init 0x592A30), VRAM MB at hw info +0xC4 (0x613EAE)
        k.vfVramMB = dc ? *(const LONG*)(dc + 0x174 + 0xC4) : -1;
    } __except (EXCEPTION_EXECUTE_HANDLER) { k.vfVramMB = -1; }
    __try {
        const u8* dev = *g_vfDevSlot;
        k.vfDeviceTid = dev ? *(const LONG*)(dev + 0x10) : 0;
    } __except (EXCEPTION_EXECUTE_HANDLER) { k.vfDeviceTid = -1; }
    __try {
        const u8* s = *g_vfSimSvcSlot;
        k.vfSimSlice = s ? s[0x139] : -1;
    } __except (EXCEPTION_EXECUTE_HANDLER) { k.vfSimSlice = -1; }
    __try {  // as tools/probe/agent.js resCache(): cache array +0xA0/+0xA4 of {cache*, priority}; ResourceCache vtable 0xFFDD94
        const u8* m = *g_vfResMgrSlot;
        LONGLONG bytes = 0, flush = 0;
        LONG budget = -1;
        if (m && (*(const DWORD*)m == 0xFFE250 || *(const DWORD*)m == 0xFB2DA0)) {
            const u8* const* b = *(u8* const* const*)(m + 0xA0);
            const u8* const* e = *(u8* const* const*)(m + 0xA4);
            for (int i = 0; b + 2 * i < e && i < 16; i++) {
                const u8* c = b[2 * i];
                if (!c || *(const DWORD*)c != 0xFFDD94) continue;
                bytes += *(const DWORD*)(c + 0x94);
                flush += *(const DWORD*)(c + 0x98);
                if (budget < 0) budget = (LONG)(*(const DWORD*)(c + 0x8C) >> 20);
            }
        }
        k.vfRcBytesKB = (LONG)(bytes >> 10);
        k.vfRcFlushKB = (LONG)(flush >> 10);
        k.vfRcBudgetMB = budget;
    } __except (EXCEPTION_EXECUTE_HANDLER) { k.vfRcBudgetMB = -2; }
}

static DWORD WINAPI VfPollThread(void* memory) {
    for (int i = 0;; i++) {
        VfPollOnce();
        const Ts3nCounters& k = ts3native_counters;
        if (memory && i % 10 == 0)
            VfLogLine("\"kind\":\"mem\",\"speedTreeKB\":%ld,\"vramMB\":%ld,\"rcBytesKB\":%ld,\"rcFlushKB\":%ld,\"rcBudgetMB\":%ld,\"simSlice\":%ld",
                      k.vfSpeedTreeKB, k.vfVramMB, k.vfRcBytesKB, k.vfRcFlushKB, k.vfRcBudgetMB, k.vfSimSlice);
        Sleep(1000);
    }
}

// One probe at `at` with prologue `pro` of the probe's length: the game address and its verified bytes, or a selftest dummy.
static bool VfInstallAt(int id, DWORD at, const u8* pro) {
    char name[48];
    sprintf_s(name, "%s (verify)", kVf[id].name);
    return (g_vfTramp[id] = InstallDetour(name, at, pro, kVf[id].len, (void*)kVfStubs[id])) != NULL;
}

// [Verify] Enabled=1 (master) with Threads / Races / Costs / Memory = 1 per group; Mode = start value of vfMode;
// Log=1 writes <asi>-verify.jsonl (first thread role per probe, off-sim id lookups, overlaps, memory every 10 s).
static bool ApplyVerify(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"Verify", L"Enabled", 0, ini)) { Log("verify disabled (Enabled=0)"); return false; }
    Ts3nCounters& k = ts3native_counters;
    LARGE_INTEGER f;
    QueryPerformanceFrequency(&f);
    g_vfFreq = f.QuadPart;
    g_vfGroups = (GetPrivateProfileIntW(L"Verify", L"Threads", 0, ini) ? VF_THREADS : 0) |
                 (GetPrivateProfileIntW(L"Verify", L"Races", 0, ini) ? VF_RACES : 0) |
                 (GetPrivateProfileIntW(L"Verify", L"Costs", 0, ini) ? VF_COSTS : 0);
    const bool memory = GetPrivateProfileIntW(L"Verify", L"Memory", 0, ini) != 0;
    bool ok[VF_N];
    char hex[64];
    for (int i = 0; i < VF_N; i++) {
        const VfProbe& p = kVf[i];
        ok[i] = (p.group & g_vfGroups) && Matches((const void*)(uintptr_t)p.at, p.pro, p.len);
        if ((p.group & g_vfGroups) && !ok[i]) {
            if (Readable((const void*)(uintptr_t)p.at, p.len)) Hex((const u8*)(uintptr_t)p.at, p.len, hex, sizeof(hex)); else strcpy_s(hex, "<unreadable>");
            Log("SKIP verify %s: prologue at 0x%08X differs (found %s)", p.name, p.at, hex);
        }
    }
    bool pairOk[VF_N];
    for (int i = 0; i < VF_N; i++) pairOk[i] = ok[i] && (kVf[i].pair == VF_NONE || ok[kVf[i].pair]);
    for (int i = 0; i < VF_N; i++)
        if (ok[i] && !pairOk[i]) Log("SKIP verify %s: its pair %s is not hooked", kVf[i].name, kVf[kVf[i].pair].name);
    k.vfMode = GetPrivateProfileIntW(L"Verify", L"Mode", 1, ini) == 0 ? 0 : 1;
    if ((g_vfGroups || memory) && GetPrivateProfileIntW(L"Verify", L"Log", 1, ini)) {
        wchar_t path[MAX_PATH];
        wcscpy_s(path, ini);
        wchar_t* dot = wcsrchr(path, L'.');
        if (dot) *dot = 0;
        wcscat_s(path, L"-verify.jsonl");
        g_vfLog = CreateFileW(path, GENERIC_WRITE, FILE_SHARE_READ, NULL, CREATE_ALWAYS, FILE_ATTRIBUTE_NORMAL, NULL);
        if (g_vfLog == INVALID_HANDLE_VALUE) Log("verify: cannot create %ls (err %lu), no event log", path, GetLastError());
    }
    LONG ready = 0;
    int n = 0, want = 0;
    for (int i = 0; i < VF_N; i++) {
        want += (kVf[i].group & g_vfGroups) != 0;
        if (pairOk[i] && VfInstallAt(i, kVf[i].at, kVf[i].pro)) { ready |= 1 << i; n++; }
    }
    if ((memory || (g_vfGroups & VF_COSTS)) && (g_vfPoll = CreateThread(NULL, 64 * 1024, VfPollThread, (void*)(uintptr_t)memory,
                                                                         STACK_SIZE_PARAM_IS_A_RESERVATION, NULL)) != NULL)
        ready |= 1 << 28;
    k.vfReady = ready;
    Log("%s verify: %d of %d probes hooked (groups 0x%X, memory %d), ready 0x%lX, Mode=%ld, event log %s", n == want ? "OK  " : "PART",
        n, want, g_vfGroups, memory ? 1 : 0, ready, k.vfMode, g_vfLog != INVALID_HANDLE_VALUE ? "on" : "off");
    return ready != 0;
}
