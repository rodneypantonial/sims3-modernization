// [UnseenProbe] (docs/143, counters v78): splits the sim thread's per-agent locomotion work, its +0x918 acquires and waits,
// footprint updates and route plans by "visible" vs "unseen" agent. Observe only: nothing is skipped or reordered.
// Included by ts3native.cpp after hitchattr.cpp.
//
// Sites [verified disassembly, Steam 1.67]:
//   Locomotion_Update 0x83CED0 walks the agent list [sys+0x40] (node at agent+0x40) and calls Locomotion_UpdateAgent
//   0x957210 once per agent whose [agent+8+8] is set, at 0x83CF52 (`fld [ebp+8]; push ecx; mov ecx,esi; fstp [esp];
//   call 0x957210`): thiscall(agent; float dt), `ret 4` (0x957451). The rel32 is rewritten (PatchCalls), as locowin.cpp
//   does one level up. The agent is the steering component (docs/45: 0x110 bytes); [agent+4] = its owner object.
//   UpdateSimFootprint 0x833560: thiscall(world; obj, enable, force, arg), `ret 0x10`, prologue `83 EC 10 80 7C 24 1C 00`
//   (whole instructions, no relative operand; docs/89 §5.1). A detour that only times and classifies.
//   Route plans: IcPlanHook (ts3native.cpp, needs [RouteAsync]) calls UnPlan around IcCollect.
// Class of an object (the ts3fixes rule, Fixes.cs FarFromViewers, minus the household part):
//   visible = on screen (the game's own frustum test 0x68D130 on the camera of 0x96B850, as IC_World_IsObjectOnScreenImpl
//   0x78AAB0, but with a fixed 1 m sphere at the object position instead of its model bounds) or within `reach` of the camera
//   target or position, reach = max(80 m, 2 * |camera y - target y|) (Camera_GetPosition 0x73D410 / GetTarget 0x73D480,
//   read once per locomotion pass); else unseen. shortcut: no active-household test (natively unknown); a household Sim
//   walking far off screen counts as unseen. ts3fixes' TownieUnseen adds it; [UnseenThrottle] would need it from ts3fixes.
// Kind: Sim = the owner has the Sim component (bit global 0x11E90FC, docs/45); other = cars, boats, other agents [inferred:
// traffic cars are "Car" steering agents with Locomotion/CarBrain, strings at 0xC44474 / 0xC44683].
typedef void(__fastcall* UnAgentFn)(void* agent, void* edx, float dt);
typedef void(__fastcall* UnUsfFn)(void* world, void* edx, void* obj, DWORD enable, DWORD force, DWORD arg);
typedef void*(__fastcall* UnCompFn)(void* obj, void* edx, DWORD bit);        // Object_GetComponent 0x935770, ret 4
typedef float*(__fastcall* UnPosFn)(void* tc, void* edx, float* out16);       // Transform position 0x959000, ret 4 (movaps)
typedef void*(__cdecl* UnFrustumFn)();                                        // camera frustum 0x96B850 (camera + 0x280)
typedef u8(__fastcall* UnInFrustumFn)(const void* fr, void* edx, const float* sphere16);  // 0x68D130, ret 4 (movaps)
typedef float*(__cdecl* UnCamFn)(float* out);                                  // Camera_GetPosition / GetTarget ICs, 12 bytes
typedef void*(__fastcall* UnFindFn)(void* mgr, void* edx, DWORD lo, DWORD hi);  // object by id 0x939560, ret 8

static const DWORD UN_AGENT_CALL = 0x0083CF52, UN_AGENT = 0x00957210, UN_USF = 0x00833560;
static const u8 kUnUsfPrologue[] = {0x83, 0xEC, 0x10, 0x80, 0x7C, 0x24, 0x1C, 0x00};
// game pointers; selftest swaps them for fakes
static UnAgentFn g_unAgentOrig = (UnAgentFn)(uintptr_t)UN_AGENT;
static UnUsfFn g_unUsfOrig;
static UnCompFn g_unComp = (UnCompFn)(uintptr_t)0x00935770;
static UnPosFn g_unPos = (UnPosFn)(uintptr_t)0x00959000;
static UnFrustumFn g_unFrustum = (UnFrustumFn)(uintptr_t)0x0096B850;
static UnInFrustumFn g_unInFrustum = (UnInFrustumFn)(uintptr_t)0x0068D130;
static UnCamFn g_unCamPos = (UnCamFn)(uintptr_t)0x0073D410, g_unCamTgt = (UnCamFn)(uintptr_t)0x0073D480;
static UnFindFn g_unFind = (UnFindFn)(uintptr_t)0x00939560;
static AsRouteFn g_unRoute = (AsRouteFn)(uintptr_t)0x0074B2C0;  // RouteHandle_Lookup, as AsyncLosRoute
static const DWORD* g_unBitTransform = (const DWORD*)(uintptr_t)0x011E9158;
static const DWORD* g_unBitSim = (const DWORD*)(uintptr_t)0x011E90FC;
static u8* const* g_unLocoSys = (u8* const*)(uintptr_t)0x011D9140;  // Locomotion_Update's ecx
static void* const* g_unObjMgr = (void* const*)(uintptr_t)0x011DC350;
static const u8* const* g_unRmSlot = (const u8* const*)(uintptr_t)0x011D40C4;

static __declspec(thread) int t_unCls;  // 1 + class while this thread runs an agent update or a footprint update, else 0
static DWORD g_unSimTid;                // the thread that runs Locomotion_Update (learned at the first agent)
static struct { float pos[3], tgt[3], reach; bool ok; LARGE_INTEGER at; } g_unCam;  // sim thread only
static void* g_unLast[512];  // last class per agent (hash slot): agent pointer, class in bit 0
enum { UN_STEER, UN_AVOID, UN_FOOT, UN_OTHER };

// visible (0) or unseen (1) for a world position, given the on-screen answer; no camera = visible (never "unseen" by error)
static int UnClassify(const float* p, bool onScreen) {
    if (onScreen || !g_unCam.ok) return 0;
    float d2t = 0, d2p = 0;
    for (int i = 0; i < 3; i++) {
        d2t += (p[i] - g_unCam.tgt[i]) * (p[i] - g_unCam.tgt[i]);
        d2p += (p[i] - g_unCam.pos[i]) * (p[i] - g_unCam.pos[i]);
    }
    const float r2 = g_unCam.reach * g_unCam.reach;
    return d2t < r2 || d2p < r2 ? 0 : 1;
}

static void UnRefreshCamera() {
    __declspec(align(16)) float a[4] = {}, b[4] = {};
    g_unCam.ok = false;
    __try {
        if (g_unFrustum() && g_unCamPos(a) && g_unCamTgt(b)) {
            memcpy(g_unCam.pos, a, 12), memcpy(g_unCam.tgt, b, 12);
            const float dy = a[1] > b[1] ? a[1] - b[1] : b[1] - a[1];
            g_unCam.reach = 2 * dy > 80.0f ? 2 * dy : 80.0f;
            g_unCam.ok = true;
            ts3native_counters.unReachX10 = (LONG)(g_unCam.reach * 10);
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
    if (!g_unCam.ok) InterlockedIncrement(&ts3native_counters.unCamFail);
    QueryPerformanceCounter(&g_unCam.at);
}

// class of an object (0 visible, 1 unseen) and its kind (0 Sim, 1 other); -1 = no transform or a fault
static int UnObjClass(void* obj, int* kind) {
    __declspec(align(16)) float pos[4], sphere[4];
    __try {
        void* tc = obj ? g_unComp(obj, NULL, *g_unBitTransform) : NULL;
        if (!tc) return -1;
        const float* p = g_unPos(tc, NULL, pos);
        sphere[0] = p[0], sphere[1] = p[1] + 1.0f, sphere[2] = p[2], sphere[3] = 1.0f;  // shortcut: fixed 1 m sphere, not model bounds
        const void* fr = g_unFrustum();
        const bool on = fr && g_unInFrustum(fr, NULL, sphere) != 0;
        if (kind) *kind = g_unComp(obj, NULL, *g_unBitSim) ? 0 : 1;
        return UnClassify(sphere, on);
    } __except (EXCEPTION_EXECUTE_HANDLER) { return -1; }
}

static void __fastcall UnAgentThunk(void* agent, void* edx, float dt) {
    Ts3nCounters& k = ts3native_counters;
    if (t_unCls) { g_unAgentOrig(agent, edx, dt); return; }  // nested (never seen): the outer update owns the attribution
    g_unSimTid = GetCurrentThreadId();
    // a new pass = the list head's agent, or 250 ms without a refresh (the head was disabled)
    const u8* sys = *g_unLocoSys;
    const u8* head = NULL;
    __try { head = sys ? *(u8* const*)(sys + 0x40) : NULL; } __except (EXCEPTION_EXECUTE_HANDLER) {}
    LARGE_INTEGER now;
    QueryPerformanceCounter(&now);
    if ((head && agent == head - 0x40) || !g_unCam.at.QuadPart || (now.QuadPart - g_unCam.at.QuadPart) * 4 > g_qpf.QuadPart) {
        InterlockedIncrement(&k.unPasses);
        UnRefreshCamera();
    }
    int kind = 1, c = -1;
    __try { c = UnObjClass(*(void* const*)((const u8*)agent + 4), &kind); } __except (EXCEPTION_EXECUTE_HANDLER) {}
    if (c < 0) { InterlockedIncrement(&k.unSkipped); g_unAgentOrig(agent, edx, dt); return; }
    void** slot = &g_unLast[((uintptr_t)agent >> 4) & 511];
    if (((uintptr_t)*slot & ~(uintptr_t)1) == (uintptr_t)agent && (int)((uintptr_t)*slot & 1) != c) InterlockedIncrement(&k.unFlips);
    *slot = (void*)((uintptr_t)agent | (uintptr_t)c);  // agents are at least 4-byte aligned
    t_unCls = 1 + c;
    LARGE_INTEGER t0;
    QueryPerformanceCounter(&t0);
    __try {
        g_unAgentOrig(agent, edx, dt);
    } __finally {
        t_unCls = 0;
        const LONG us = UsSince(t0);
        InterlockedIncrement(&k.unAgents[c][kind]);
        InterlockedExchangeAdd(&k.unAgentUs[c][kind], us);
        Max(&k.unAgentMaxUs[c], us);
    }
    // EA's own visibility byte, recomputed at the update's entry (0x954240 -> 0x980E00: frustum test of 3x the model bounds,
    // off beyond 100x that radius); 0 = off screen, which picks OffScreenSimBrain + SimpleBody for a walking Sim
    __try { if (!((const u8*)agent)[0xC8]) InterlockedIncrement(&k.unEaOff[c]); } __except (EXCEPTION_EXECUTE_HANDLER) {}
}

static int UnKeyGroup(DWORD key, bool waits) {
    return key == 0x0085FE10 ? UN_STEER : key == 0x00846D21 ? UN_AVOID : waits && key == 0x00833593 ? UN_FOOT : waits ? UN_OTHER : 2;
}

// LockAcquireHook: a first (non-recursive) acquire of +0x918 on the sim thread, keyed as WaitNote
static void UnAcq(DWORD key) {
    if (GetCurrentThreadId() != g_unSimTid) return;
    InterlockedIncrement(&ts3native_counters.unAcq[t_unCls ? t_unCls - 1 : 2][UnKeyGroup(key, false)]);
}

// WaitNote (owner thread): one keyed wait for the route job
static void UnWait(DWORD key, LONG us) {
    const int c = t_unCls ? t_unCls - 1 : 2, g = UnKeyGroup(key, true);
    InterlockedIncrement(&ts3native_counters.unWaitN[c][g]);
    InterlockedExchangeAdd(&ts3native_counters.unWaitUs[c][g], us);
}

static void __fastcall UnUsfHook(void* world, void* edx, void* obj, DWORD enable, DWORD force, DWORD arg) {
    if (GetCurrentThreadId() != g_unSimTid) { g_unUsfOrig(world, edx, obj, enable, force, arg); return; }
    int c = t_unCls ? t_unCls - 1 : UnObjClass(obj, NULL);
    if (c < 0) c = 2;
    const int prev = t_unCls;
    if (c < 2) t_unCls = 1 + c;  // its own +0x918 wait (key 0x833593) lands in the same class
    LARGE_INTEGER t0;
    QueryPerformanceCounter(&t0);
    __try {
        g_unUsfOrig(world, edx, obj, enable, force, arg);
    } __finally {
        t_unCls = prev;
        InterlockedIncrement(&ts3native_counters.unFp[c]);
        InterlockedExchangeAdd(&ts3native_counters.unFpUs[c], UsSince(t0));
    }
}

// IC_Route_Plan (IcPlanHook): kind 1 = a car-only route (RouteOption DisablePlanningAsPedestrian 0x20 in the option word
// route+0x158+0x28, docs/15; CarRoutingComponent.CreateRoute sets it with BeginAsCar / EndAsCar), class of the follower
// object (route+0x40/+0x44, written by Route_SetFollower 0x74B1B0 [verified]); 2 = no follower or not classified
static void UnPlanClass(DWORD handle, int* kind, int* cls) {
    *kind = 0, *cls = 2;
    __try {
        const u8* rm = *g_unRmSlot;
        const u8* route = rm ? g_unRoute(rm, NULL, handle) : NULL;
        if (!route) return;
        *kind = (*(const DWORD*)(route + 0x158 + 0x28) & 0x20) ? 1 : 0;
        const DWORD lo = *(const DWORD*)(route + 0x40), hi = *(const DWORD*)(route + 0x44);
        void* mgr = *g_unObjMgr;
        void* obj = mgr && (lo | hi) ? g_unFind(mgr, NULL, lo, hi) : NULL;
        const int c = obj ? UnObjClass(obj, NULL) : -1;
        if (c >= 0) *cls = c;
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
}

static u8* UnPlan(u8* out, DWORD handle, const void* ret) {
    int kind, c;
    if (!g_unCam.ok) UnRefreshCamera();  // plans before the first locomotion pass
    UnPlanClass(handle, &kind, &c);
    LARGE_INTEGER t0;
    QueryPerformanceCounter(&t0);
    u8* r = IcCollect(0, out, handle, NULL, ret);
    InterlockedIncrement(&ts3native_counters.unPlan[kind][c]);
    InterlockedExchangeAdd(&ts3native_counters.unPlanUs[kind][c], UsSince(t0));
    return r;
}

// [UnseenProbe] Enabled=1: the agent call site is checked first (refused and logged when it differs)
static bool ApplyUnseenProbe(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"UnseenProbe", L"Enabled", 0, ini)) return false;
    Ts3nCounters& k = ts3native_counters;
    if (!g_qpf.QuadPart) QueryPerformanceFrequency(&g_qpf);
    const CallSite site = {UN_AGENT_CALL, UN_AGENT, (void*)UnAgentThunk};
    if (!PatchCalls("unseen probe agent update", &site, 1)) return false;
    LONG ready = 1;
    if (GetPrivateProfileIntW(L"UnseenProbe", L"Footprint", 1, ini) &&
        (g_unUsfOrig = (UnUsfFn)InstallDetour("UpdateSimFootprint (unseen probe)", UN_USF, kUnUsfPrologue, sizeof(kUnUsfPrologue),
                                              (void*)UnUsfHook)) != NULL)
        ready |= 2;
    if (g_icPlanOrig) ready |= 4;  // plans are split only through the async plan detour
    if (k.rgEnforce) ready |= 8;   // +0x918 acquires and waits keyed through [RouteGate] Sites / Enforce
    k.unReady = ready;
    g_unOn = true;
    Log("OK   unseen probe: agent updates split visible / unseen, ready 0x%lX (footprint %s, plans %s, keyed lock %s)", ready,
        ready & 2 ? "on" : "off", ready & 4 ? "on" : "off ([RouteAsync] not installed)", ready & 8 ? "on" : "off");
    return true;
}
