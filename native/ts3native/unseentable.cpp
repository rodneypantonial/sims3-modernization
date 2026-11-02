// [UnseenTable] (docs/227 §6, counters v149 utb*, Rodney 2026-11-02): one "can the player see it?" answer per object per
// tick for every unseen consumer, instead of each check asking again (repeat ratio 1.36 script / 1.61 native on BP).
// Included by ts3native.cpp after unseenanim.cpp (uses unseen.cpp's classifier, camera and household table, simloop.cpp's
// SimPumpAdd and autshadow-run.cpp's g_asAddIc).
//
// Tick: a sim-pump callback (SimPumpAdd, sim thread) bumps g_utbTick. The table is built at the first ask after a bump
// (native UnObjClass or the script fetch), so at most once per pump and not at all while nobody asks.
// Build: the camera is read once (UnRefreshCamera), then every owner on the locomotion agent list (sentinel
// [0x11D9140]+0x40, node at agent+0x40, owner at agent+4; next pointer at node+0 [inferred, ledger I-418-4]) gets one row:
//   bit 0  class by the old native rule (UnObjClassBody: 1 m sphere on screen or within the camera reach) - 1 = unseen
//   bit 1  on screen with a sphere of RadiusM + 1 m 1 m above the position (default 3: UfWhy's kUfSimRadiusM; wider than the
//          1 m rule and than World.IsObjectOnScreen's model bounds for a Sim [inferred])
//   bit 2  within the camera reach max(80 m, 2 x camera height) + RadiusM of camera position or target, or a wide camera
//          (unseenfb.cpp kUfWideReachM) or no camera: UfSphereUnseen's rule, at least FarFromViewers' reach
//   bit 3  within 80 m of an active-household Sim (ts3fixes' viewer push, UtViewerWhyBody), bit 4 that table is fresh (2 s)
//   bit 5  parented (vehicle, horse, carried), bit 6 a Sim, bit 7 a valid row
// Answers (utbMode 1 = the runtime switch, --ab unseentable): UnObjClass returns bit 0 with the row's kind, position and
// parent flag (the position is the one at the build, earlier in the same tick); an object not in the table, another
// thread or mode 0 runs the old rule. The script fetch (UnseenTableNative::Fetch, one call per script tick) copies the rows
// sorted by object id; ts3fixes' Sim checks read bits 1-4 (UnseenTable.cs) and keep their own extra rules.
// Check=1: every table answer also runs the old rule; utbMisUnsafe = table unseen but old visible, utbMisSafe = the reverse.
enum { UTB_ROWS = 1024, UTB_HASH = 2048, UTB_WALK = 4096 };
enum { UTB_UNSEEN = 1, UTB_ONR = 2, UTB_REACH = 4, UTB_VIEWER = 8, UTB_FRESH = 16, UTB_PARENT = 32, UTB_SIM = 64, UTB_VALID = 128 };
struct UtbRow { void* obj; DWORD lo, hi; float pos[3]; LONG bits; };
static UtbRow g_utbRow[UTB_ROWS];
static int g_utbN;
static struct { void* obj; DWORD gen; int row; } g_utbHash[UTB_HASH];
static DWORD g_utbTick = 1, g_utbBuilt, g_utbGen, g_utbSortedGen;
static DWORD g_utbTid;
static float g_utbRadius = 3.0f;
static bool g_utbIcOk;
static int g_utbSorted[UTB_ROWS];  // row indices by object id (built at the first fetch after a build)

static int UtbFind(const void* obj) {
    for (DWORD h = ((uintptr_t)obj >> 4) & (UTB_HASH - 1), n = 0; n < UTB_HASH; h = (h + 1) & (UTB_HASH - 1), n++) {
        if (g_utbHash[h].gen != g_utbGen) return -1;
        if (g_utbHash[h].obj == obj) return g_utbHash[h].row;
    }
    return -1;
}
static void UtbInsert(void* obj, int row) {
    DWORD h = ((uintptr_t)obj >> 4) & (UTB_HASH - 1);
    while (g_utbHash[h].gen == g_utbGen) h = (h + 1) & (UTB_HASH - 1);  // never full: rows <= UTB_HASH / 2
    g_utbHash[h].obj = obj, g_utbHash[h].gen = g_utbGen, g_utbHash[h].row = row;
}

// one row; false = no transform or a fault (the object is left out: its asks run the old rule)
static bool UtbRowOf(void* obj, UtbRow* r) {
    int kind = 1;
    bool par = false;
    float pos[3];
    const int c = UnObjClassBody(obj, &kind, pos, &par);
    if (c < 0) return false;
    // centre 1 m up (EA's model middle), radius RadiusM + 1: covers UfPosUnseen's sphere (Sim position, RadiusM)
    __declspec(align(16)) float sph[4] = {pos[0], pos[1] + 1.0f, pos[2], g_utbRadius + 1.0f};
    bool onR = true;  // a fault counts as seen
    __try {
        const void* fr = g_unFrustum();
        onR = fr && g_unInFrustum(fr, NULL, sph) != 0;
        r->lo = *(const DWORD*)((const u8*)obj + 8), r->hi = *(const DWORD*)((const u8*)obj + 0xC);
    } __except (EXCEPTION_EXECUTE_HANDLER) { return false; }
    // reach as UfSphereUnseen (reach + RadiusM; a wide camera or no camera = seen): at least as wide as FarFromViewers' reach
    bool reach = !g_unCam.ok || g_unCam.reach >= kUfWideReachM;
    for (int j = 0; j < 2 && !reach; j++) {
        const float* q = j ? g_unCam.tgt : g_unCam.pos;
        float d2 = 0;
        for (int i = 0; i < 3; i++) d2 += (pos[i] - q[i]) * (pos[i] - q[i]);
        const float rr = g_unCam.reach + g_utbRadius;
        reach = d2 < rr * rr;
    }
    const bool fresh = g_utView.at && GetTickCount() - g_utView.at <= UT_VIEWER_AGE_MS;
    const bool viewer = fresh && UtViewerWhyBody(pos) == UTW_VIEWER;
    r->obj = obj;
    memcpy(r->pos, pos, 12);
    r->bits = UTB_VALID | (c ? UTB_UNSEEN : 0) | (onR ? UTB_ONR : 0) | (reach ? UTB_REACH : 0) | (viewer ? UTB_VIEWER : 0) |
              (fresh ? UTB_FRESH : 0) | (par ? UTB_PARENT : 0) | (kind == 0 ? UTB_SIM : 0);
    return true;
}

static void UtbWalk(bool* cap) {
    const u8* sys = *g_unLocoSys;
    u8* const sent = sys ? (u8*)sys + 0x40 : NULL;
    int walked = 0;
    for (u8* node = sent ? *(u8* const*)sent : NULL; node && node != sent && walked < UTB_WALK; node = *(u8* const*)node, walked++) {
        if (g_utbN == UTB_ROWS) { *cap = true; return; }
        void* owner = *(void* const*)(node - 0x40 + 4);
        if (!owner || UtbFind(owner) >= 0) continue;
        if (UtbRowOf(owner, &g_utbRow[g_utbN])) UtbInsert(owner, g_utbN++);
    }
    if (walked == UTB_WALK) *cap = true;
}

static void UtbBuild() {
    Ts3nCounters& k = ts3native_counters;
    LARGE_INTEGER t0;
    QueryPerformanceCounter(&t0);
    g_utbBuilt = g_utbTick;
    g_utbGen++;
    g_utbN = 0;
    UnRefreshCamera();  // the same camera read for every answer of this tick
    bool fault = false, cap = false;
    __try { UtbWalk(&cap); } __except (EXCEPTION_EXECUTE_HANDLER) { fault = true; }
    if (fault) g_utbN = 0, g_utbGen++, k.utbFaults++;  // an empty table: every ask runs the old rule
    if (cap) k.utbListCap++;
    k.utbBuilds++;
    k.utbRows = g_utbN;
    Max(&k.utbRowsMax, (LONG)g_utbN);
    InterlockedExchangeAdd(&k.utbBuildUs, UsSince(t0));
}

// g_utbClass (unseen.cpp UnObjClass): -2 = no answer
static int UtbClass(void* obj, int* kind, float* posOut, bool* parented) {
    Ts3nCounters& k = ts3native_counters;
    if (k.utbMode != 1 || !obj || GetCurrentThreadId() != g_utbTid) return -2;
    if (g_utbBuilt != g_utbTick) UtbBuild();
    const int i = UtbFind(obj);
    if (i < 0) { k.utbMiss++; return -2; }
    const UtbRow& r = g_utbRow[i];
    if (kind) *kind = r.bits & UTB_SIM ? 0 : 1;
    if (posOut) memcpy(posOut, r.pos, 12);
    if (parented) *parented = (r.bits & UTB_PARENT) != 0;
    const int c = r.bits & UTB_UNSEEN;
    k.utbHits++;
    if (k.utbCheck) {
        int k2 = 1;
        bool p2 = false;
        float q[3];
        const int o = UnObjClassOld(obj, &k2, q, &p2);
        if (o >= 0 && o != c) InterlockedIncrement(c ? &k.utbMisUnsafe : &k.utbMisSafe);
    }
    return c;
}

// UnseenTableNative::Fetch(ulong[] ids, int[] bits) (MonoArray: max_length +8, elements +16, as AsIcObjClassTake): the rows by
// object id; -1 = no table (mode 0, not the sim thread)
static int __cdecl UtbIcFetch(void* ids, void* bits) {
    Ts3nCounters& k = ts3native_counters;
    if (k.utbMode != 1 || !ids || !bits || GetCurrentThreadId() != g_utbTid) { k.utbFetchOff++; return -1; }
    if (g_utbBuilt != g_utbTick) UtbBuild();
    if (g_utbSortedGen != g_utbGen) {
        for (int i = 0; i < g_utbN; i++) g_utbSorted[i] = i;
        qsort(g_utbSorted, (size_t)g_utbN, sizeof(int), [](const void* a, const void* b) {
            const UtbRow &x = g_utbRow[*(const int*)a], &y = g_utbRow[*(const int*)b];
            const unsigned __int64 u = x.lo | (unsigned __int64)x.hi << 32, v = y.lo | (unsigned __int64)y.hi << 32;
            return u < v ? -1 : u > v ? 1 : 0;
        });
        g_utbSortedGen = g_utbGen;
    }
    const LONG capI = *(const LONG*)((const u8*)ids + 8), capB = *(const LONG*)((const u8*)bits + 8);
    unsigned __int64* outI = (unsigned __int64*)((u8*)ids + 16);
    LONG* outB = (LONG*)((u8*)bits + 16);
    int n = 0;
    for (; n < g_utbN && n < capI && n < capB; n++) {
        const UtbRow& r = g_utbRow[g_utbSorted[n]];
        outI[n] = r.lo | (unsigned __int64)r.hi << 32, outB[n] = r.bits;
    }
    k.utbFetches++;
    k.utbFetchRows += n;
    return n;
}

// UnseenTableNative::PosUnseen(float[] q), q = x, y, z, radius (MonoArray: max_length +8, elements +16): unseenfb.cpp's camera
// query in one call instead of the four viewer-channel codes 3-6 (ts3fixes UfPosUnseen, docs/227 probe run 2: 1379 calls/s);
// the same answer as code 6 after 3-5 (1 = unseen for sure, 0 = seen or unknown). Codes 3-6 stay for older ts3fixes.
static int __cdecl UtbIcPosUnseen(void* q) {
    if (!q || *(const LONG*)((const u8*)q + 8) < 4) return 0;
    const float* f = (const float*)((const u8*)q + 16);
    if (!(f[3] >= 0.0f && f[3] < 1000.0f)) return 0;  // as code 6, also NaN
    return UfSphereUnseen(f);
}

// viewer channel code 25: 1 = the ICs are registered (ts3fixes may call Fetch and PosUnseen); 26: 1 = Check is on (ts3fixes compares too)
static u8 UtbReadyMsg(DWORD code) { return code == 26 ? (ts3native_counters.utbCheck ? 1 : 0) : g_utbIcOk ? 1 : 0; }

static void __cdecl UtbPump() {
    g_utbTid = GetCurrentThreadId();
    if (!g_utbIcOk && g_asAddIc) {  // first pump: Mono is up (as AsSimEnter's registration at the first Simulate)
        g_asAddIc("Ts3Fixes.UnseenTableNative::Fetch", (const void*)UtbIcFetch);
        g_asAddIc("Ts3Fixes.UnseenTableNative::PosUnseen", (const void*)UtbIcPosUnseen);
        g_utbIcOk = true;
        ts3native_counters.utbReady |= 2;
    }
    g_utbTick++;
}

// [UnseenTable] Enabled=1: the pump callback and the UnObjClass hook (no call sites)
static bool ApplyUnseenTable(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"UnseenTable", L"Enabled", 0, ini)) return false;
    Ts3nCounters& k = ts3native_counters;
    if (!g_qpf.QuadPart) QueryPerformanceFrequency(&g_qpf);
    const int r = (int)GetPrivateProfileIntW(L"UnseenTable", L"RadiusM", 3, ini);
    g_utbRadius = (float)(r < 1 ? 1 : r > 10 ? 10 : r);
    k.utbCheck = GetPrivateProfileIntW(L"UnseenTable", L"Check", 0, ini) ? 1 : 0;
    if (SimPumpAdd(UtbPump, "unseen table: tick + UnseenTableNative ICs")) {
        k.utbReady |= 1;
        g_utbOn = true;  // unseen.cpp UtViewerMsg: accept the household table without [UnseenThrottle]
        g_utbClass = UtbClass;
        k.utbMode = GetPrivateProfileIntW(L"UnseenTable", L"Mode", 1, ini) == 1 ? 1 : 0;
    }
    Log("%s unseen table: ready 0x%lX, mode %ld, Check=%ld RadiusM=%d; one unseen answer per object per tick for UnObjClass and "
        "the ts3fixes checks (--ab unseentable)", g_utbOn ? "OK  " : "FAIL", k.utbReady, k.utbMode, k.utbCheck, (int)g_utbRadius);
    return true;
}
