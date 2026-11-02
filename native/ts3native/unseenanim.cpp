// [UnseenAnim] (docs/144 §3.4, design U-A1, counters v147 aa*, Rodney 2026-11-02): the animation pose pass runs less often
// for Sims the player cannot see. Included by ts3native.cpp after ghost.cpp (uses unseen.cpp's classifier and viewer table).
//
// Sites [verified disassembly, Steam 1.67]:
//   0xD81C73 in MonoScriptHost_Simulate: `call 0x571B90` (Animation_UpdateActors), thiscall(actor list; float dt), `ret 4`.
//   0x571B90 walks the actor list; per actor 0x942C00(dt) (time step, never touched here), then, when the actor has a rig
//   ([actor+0x24]+0xB0 = its TrackManager) and dt > 0: 0x93E190 = flag bit 15 of [actor+0x2C] or 0x582830 (any track's
//   vtable +0x2C, the root-motion getter: ClipController 0x5681C0 = clip flag byte +0x5FB, docs/22 §5.1a). True = the
//   actor is posed later in EA's fixed 1/30 s sub-steps (0x571D20 / 0x571DDC, untouched). False = one call
//   0x571C3C `call 0x940430` (rig pose, thiscall(actor; float dt), `ret 4`) with the whole tick's dt: that call is ours.
//   So only actors whose tracks carry no root motion are ever decimated; EA itself already feeds this call any dt the tick
//   has (large at fast speeds), so a summed step stays in the range the function sees from EA [inferred: no clamp read].
// Rule (sim thread only), per call at 0x571C3C for an actor whose owner [actor+4] has the Sim component:
//   - class from unseen.cpp's UnObjClass (on screen, or within the camera reach of max(80 m, 2 x height) = visible);
//   - an unseen Sim with no hold reason runs every Every-th pass (staggered by actor address) with dt summed over the
//     skipped passes (CapPasses: the debt cap scales with the pass's dt); holds (run now with whatever it owes): parented (vehicle, horse, carried), within NearVisM of a Sim that
//     was visible last pass (social partner, crowd edge), within 80 m of an active-household Sim or no fresh household table
//     (ts3fixes UnseenViewers.cs, same rule as [UnseenThrottle]), hash slot held by another actor with debt, debt + dt over
//     MaxOwedMs;
//   - visible again (or the switch turned off): runs that same pass with the owed time (snap-back, aaSnap / aaFlushOff).
// What a skipped call delays for that Sim by at most Every-1 passes [verified as the content of 0x940430, docs/22 §2]:
// clip events of non-root-motion tracks (sound, VFX, SACS script events, AnimationDone), the routing notify / footprint
// refresh (0x947590 -> 0x833560) and the transform publish to the render side; time is summed, not dropped.
// Timing: every call at the site is timed by class (aaN / aaUs), the whole pass too (aaPassUs), in both arms.
typedef void(__fastcall* AaPoseFn)(void* actor, void* edx, float dt);
typedef void(__fastcall* AaPassFn)(void* list, void* edx, float dt);
static const DWORD AA_PASS_CALL = 0x00D81C73, AA_PASS = 0x00571B90, AA_POSE_CALL = 0x00571C3C, AA_POSE = 0x00940430;
static AaPoseFn g_aaPoseOrig = (AaPoseFn)(uintptr_t)AA_POSE;
static AaPassFn g_aaPassOrig = (AaPassFn)(uintptr_t)AA_PASS;
enum { AA_VMAX = 64, AA_SLOTS = 1024 };
enum { AAH_PARENT, AAH_NEARVIS, AAH_VIEWER, AAH_NOVIEW, AAH_SLOT, AAH_CAP, AAH_VISFULL, AAH_NOCLASS, AAH_N };
struct AaSlot { void* actor; DWORD lo, hi; float owed; };
static AaSlot g_aaSlot[AA_SLOTS];
static struct { float pos[AA_VMAX][3]; int n; bool full; } g_aaVis[2];  // [g_aaCur] = this pass, other = last pass
static int g_aaCur;
static DWORD g_aaTid, g_aaPass;
static LONG g_aaEvery = 4;
static float g_aaMaxOwed = 0.25f, g_aaNearVis2 = 100.0f;  // MaxOwedMs 250, NearVisM 10 (squared)
// CapPasses (docs/144 §3.5, 2026-11-02): 0 = the debt cap is MaxOwedMs of game time (as built). bp-ua-ab / -r2: that cap held
// ~90% of unseen Sims' pose calls (aaHold[AAH_CAP] ~2,800-3,300/s of ~3,200 class-1 asks/s, aaSkipped ~50/s): at the test
// speed one pass already carries ~0.25 s of game time [inferred: CAP fires with no debt], so no skip ever fit. N = the cap is
// max(MaxOwedMs, N x this pass's dt), i.e. at most N passes' time in one step, never above HardCapMs.
static LONG g_aaCapPasses = 0;
static float g_aaHardCap = 1.5f;
static float AaCap(float dt) {
    if (g_aaCapPasses <= 0) return g_aaMaxOwed;
    const float c = (float)g_aaCapPasses * dt;
    return c < g_aaMaxOwed ? g_aaMaxOwed : c > g_aaHardCap ? g_aaHardCap : c;
}

static void AaRun(void* actor, void* edx, float dt, int cls) {
    Ts3nCounters& k = ts3native_counters;
    LARGE_INTEGER t0;
    QueryPerformanceCounter(&t0);
    g_aaPoseOrig(actor, edx, dt);
    InterlockedIncrement(&k.aaN[cls]);
    InterlockedExchangeAdd(&k.aaUs[cls], UsSince(t0));
}

static bool AaNearVisibleBody(const float* p) {
    const auto& v = g_aaVis[g_aaCur ^ 1];
    for (int i = 0; i < v.n; i++) {
        float d2 = 0;
        for (int j = 0; j < 3; j++) d2 += (p[j] - v.pos[i][j]) * (p[j] - v.pos[i][j]);
        if (d2 < g_aaNearVis2) return true;
    }
    return false;
}
static bool AaNearVisible(const float* p) { return g_ucOn ? UcTime(UC_NEARVIS, [&] { return AaNearVisibleBody(p); }) : AaNearVisibleBody(p); }

// -1 = may skip; else the hold reason
static int AaHoldWhy(bool parented, const float* pos, const AaSlot* s, bool mine, float owed, float dt) {
    if (parented) return AAH_PARENT;
    if (g_aaVis[g_aaCur ^ 1].full) return AAH_VISFULL;
    if (AaNearVisible(pos)) return AAH_NEARVIS;
    const int vw = UtViewerWhy(pos);
    if (vw >= 0) return vw == UTW_VIEWER ? AAH_VIEWER : AAH_NOVIEW;
    if (!mine && s->actor && s->owed > 0) return AAH_SLOT;
    if (owed + dt > AaCap(dt)) return AAH_CAP;
    return -1;
}

static void __fastcall AaPoseThunk(void* actor, void* edx, float dt) {
    Ts3nCounters& k = ts3native_counters;
    if (GetCurrentThreadId() != g_aaTid) { g_aaPoseOrig(actor, edx, dt); return; }
    void* owner = NULL;
    DWORD lo = 0, hi = 0;
    bool sim = false;
    __try {
        owner = *(void* const*)((const u8*)actor + 4);
        sim = owner && g_unComp(owner, NULL, *g_unBitSim) != NULL;
        if (sim) lo = *(const DWORD*)((const u8*)owner + 8), hi = *(const DWORD*)((const u8*)owner + 0xC);
    } __except (EXCEPTION_EXECUTE_HANDLER) { sim = false; }
    if (!sim) { AaRun(actor, edx, dt, 2); return; }
    int kind = 1;
    float pos[3] = {};
    bool parented = false;
    const int c = UnObjClass(owner, &kind, pos, &parented);
    AaSlot* s = &g_aaSlot[((uintptr_t)actor >> 4) & (AA_SLOTS - 1)];
    if (s->actor == actor && (s->lo != lo || s->hi != hi)) s->actor = NULL, s->owed = 0;  // address reused by another Sim
    const bool mine = s->actor == actor;
    const float owed = mine ? s->owed : 0;
    if (c == 0) {
        auto& v = g_aaVis[g_aaCur];
        if (v.n < AA_VMAX) memcpy(v.pos[v.n++], pos, 12); else v.full = true;
    }
    if (c == 0 && g_utWatch.armed && !g_utWatch.animFlipped && UtWatched(owner))  // unseen_snapback (code 24): the owed pose time at the flip
        g_utWatch.animFlipped = true, g_utWatch.animOwed = owed;
    if (c != 1 || k.aaMode != 1) {
        if (owed > 0) InterlockedIncrement(c == 0 ? &k.aaSnap : k.aaMode != 1 ? &k.aaFlushOff : &k.aaHold[AAH_NOCLASS]);
        if (mine) s->owed = 0;
        AaRun(actor, edx, dt + owed, c == 1 ? 1 : 0);
        return;
    }
    const int why = AaHoldWhy(parented, pos, s, mine, owed, dt);
    if (why < 0 && (g_aaPass + (DWORD)((uintptr_t)actor >> 4)) % (DWORD)g_aaEvery != 0) {
        if (!mine) s->actor = actor, s->lo = lo, s->hi = hi;
        s->owed = owed + dt;
        InterlockedIncrement(&k.aaSkipped);
        Max(&k.aaDebtMaxUs, (LONG)(s->owed * 1e6f));
        return;
    }
    if (why >= 0) InterlockedIncrement(&k.aaHold[why]);
    if (owed > 0) InterlockedIncrement(&k.aaOwedRuns);
    if (mine) s->owed = 0;
    AaRun(actor, edx, dt + owed, 1);
}

static void __fastcall AaPassThunk(void* list, void* edx, float dt) {
    Ts3nCounters& k = ts3native_counters;
    g_aaTid = GetCurrentThreadId();
    g_aaPass++;
    InterlockedIncrement(&k.aaPasses);
    k.aaVisSims = g_aaVis[g_aaCur].n;
    g_aaCur ^= 1;
    g_aaVis[g_aaCur].n = 0, g_aaVis[g_aaCur].full = false;
    UnRefreshCamera();  // the locomotion pass refreshes it too; the anim pass must not depend on [UnseenProbe] being on
    LARGE_INTEGER t0;
    QueryPerformanceCounter(&t0);
    g_aaPassOrig(list, edx, dt);
    InterlockedExchangeAdd(&k.aaPassUs, UsSince(t0));
}

// [UnseenAnim] Enabled=1: both call sites, or neither
static bool ApplyUnseenAnim(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"UnseenAnim", L"Enabled", 0, ini)) return false;
    Ts3nCounters& k = ts3native_counters;
    if (!g_qpf.QuadPart) QueryPerformanceFrequency(&g_qpf);
    const int every = (int)GetPrivateProfileIntW(L"UnseenAnim", L"Every", 4, ini);
    const int maxMs = (int)GetPrivateProfileIntW(L"UnseenAnim", L"MaxOwedMs", 250, ini);
    const int nearM = (int)GetPrivateProfileIntW(L"UnseenAnim", L"NearVisM", 10, ini);
    const int capPasses = (int)GetPrivateProfileIntW(L"UnseenAnim", L"CapPasses", 0, ini);
    const int hardMs = (int)GetPrivateProfileIntW(L"UnseenAnim", L"HardCapMs", 1500, ini);
    g_aaCapPasses = capPasses <= 0 ? 0 : capPasses < 2 ? 2 : capPasses > 8 ? 8 : capPasses;
    g_aaHardCap = (hardMs < 250 ? 250 : hardMs > 3000 ? 3000 : hardMs) / 1000.0f;
    g_aaEvery = every < 2 ? 2 : every > 8 ? 8 : every;
    g_aaMaxOwed = (maxMs < 50 ? 50 : maxMs > 500 ? 500 : maxMs) / 1000.0f;
    g_aaNearVis2 = (float)(nearM < 0 ? 0 : nearM) * (float)(nearM < 0 ? 0 : nearM);
    const CallSite sites[] = {{AA_PASS_CALL, AA_PASS, (void*)AaPassThunk}, {AA_POSE_CALL, AA_POSE, (void*)AaPoseThunk}};
    if (PatchCalls("unseen anim (pass 0xD81C73, pose 0x571C3C)", sites, 2)) {
        k.aaReady = 3;
        g_aaOn = true;  // unseen.cpp UtViewerMsg: accept the household table without [UnseenThrottle]
        k.aaMode = GetPrivateProfileIntW(L"UnseenAnim", L"Mode", 1, ini) == 1 ? 1 : 0;
    }
    Log("%s unseen anim: ready 0x%lX, mode %ld, Every=%ld MaxOwedMs=%d NearVisM=%d CapPasses=%ld HardCapMs=%d; unseen Sims' "
        "non-root-motion pose calls summed over Every passes (--ab unseenanim)", g_aaOn ? "OK  " : "FAIL", k.aaReady, k.aaMode,
        g_aaEvery, maxMs, nearM, g_aaCapPasses, (int)(g_aaHardCap * 1000));
    return true;
}
