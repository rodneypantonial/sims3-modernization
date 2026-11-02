// [UnseenRootMotion] (docs/228, counters v151 rm*, Rodney 2026-11-02): EA's root-motion sub-steps in Animation_UpdateActors
// 0x571B90. Included by ts3native.cpp after unseenanim.cpp (needs its pass hook at 0xD81C73, classifier use, visible list,
// agent grid). Off by default; [UnseenAnim] Enabled=1 is required (its pass thunk calls RmPassBegin / RmPassClock / RmPassEnd).
//
// Loop [verified disassembly 0x571B90..0x571E24, Steam 1.67, docs/228 §1.1]: walk 1 visits every actor (entry; next link at
// +0x18, entry = link - 0x18; cursor at list +0x10; sentinel = list - 0x18): owner [entry+4] refcount +1, `call 0x942C00`
// (time step, thiscall(entry; float dt), ret 4) at 0x571BF3, root-motion test 0x93E190 (fastcall(entry) -> al), then either
// the non-root-motion pose at 0x571C3C ([UnseenAnim]'s) or, for a root-motion actor with a rig, `call 0xC0FD60` (a bare `ret`,
// ecx = entry) at 0x571C4C and the flag byte [esp+0x13] = 1. With the flag set: while dt >= 1/30 ([0x10434C4]): dt -= 1/30,
// then a full walk (refcount pair, 0x93E190, root-motion + rig: `call 0x940430(1/30)` at 0x571D20); then, if dt >= 1/60
// ([0xFC25C4]), one more full walk with `call 0x940430(dt)` at 0x571DDC. 0x571E0A pops esi/ebx and runs the drains.
//
// Mode 0 (probe, behaviour identical): rel32 rewrites at 0x571BF3, 0x571C4C, 0x571D20, 0x571DDC (PatchCalls: each must be an
// E8 to its expected target, else nothing is written). Counts every pass: the k histogram (EA's own float loop on dt), walk-1
// actors, root-motion actors (the walk-1 shortlist), sub-step walks, pose calls and calls of actors not flagged in walk 1
// (rmLateRm: what Mode 1 would not step). 1 pass in 16 is timed: walk 1 (pass start to the last time-step return), each time
// step, each root-motion pose call by class (visible Sim, unseen Sim, non-Sim) and, for unseen Sims, by first exact zone, the
// transform move across the call (rmDeltaCm), and the tail (last time step to pass end) minus the timed pose calls and the
// probe's own work = the sub-step walks + drains (passes without root motion give the drains alone). QPC floor per sample.
// Mode 1 (shortlist, rmMode 1, ini Shortlist=1 installs the jump): `jmp RmSubStub` at 0x571C83 (11 bytes byte-checked). The
// sub-steps and remainder run here: the same float loop, each walk follows EA's live cursor protocol over the real list and
// runs EA's per-actor body (refcount pair, 0x93E190, the pose) for an actor that is flagged in walk 1, a candidate, or has
// bit 15 of [entry+0x2C] (the test's forced flag, read directly); others are skipped (EA's test is false for them).
// v153 (docs/228 §10) closes the late starts the v151 smoke found (rmLateRm 1729): candidates = entries linked into the list
// during the pass (`call 0x5718C0` at 0x9402E3 hooked: activation links at the head, before the cursor, so walk 1 never saw
// them; this was the v151 count/XOR fallback "reason 2", now gone) and late root-motion finds; a root-motion clip assignment
// (the only clip write of the ClipController flag, `mov [esi+0x5FB],al` at 0x569CC9, replaced by `call RmClipStub; nop`)
// marks the pass dirty, and the next walk (and the rest of the current one) runs EA's body for every entry, adding new finds
// to the candidates. 1 Mode 1 pass in 64 is an audit: every walk runs EA's body for every entry and counts a find the rules
// above would have skipped (rmSlMiss, must stay 0; e.g. a controller with a root-motion clip linked into a tree). Only
// fallback left: shortlist full (> 512) before the first step = the whole pass to EA's code at 0x571C8E.
// Mode 2 (coarse unseen Sims, docs/228 §5.2): ini keys read and logged only; rmMode 2 runs as Mode 0.
typedef void(__fastcall* RmStepFn)(void* actor, void* edx, float dt);  // 0x942C00 / 0x940430, thiscall(entry; float), ret 4
typedef bool(__fastcall* RmTestFn)(void* actor);                       // 0x93E190
typedef void(__fastcall* RmInsFn)(void* list, void* edx, void* entry);  // 0x5718C0, thiscall(list; entry), ret 4: link at the head
typedef void(__fastcall* RmRelFn)(void* owner, void* edx, int del);   // owner vtable +0, thiscall(owner; 1)
static const DWORD RM_TS_CALL = 0x00571BF3, RM_TS = 0x00942C00, RM_FLAG_CALL = 0x00571C4C, RM_FLAG = 0x00C0FD60,
                   RM_STEP_CALL = 0x00571D20, RM_REM_CALL = 0x00571DDC, RM_POSE = 0x00940430, RM_TEST = 0x0093E190,
                   RM_SUB_AT = 0x00571C83, RM_SUB_EA = 0x00571C8E, RM_SUB_DONE = 0x00571E0A, RM_INS_CALL = 0x009402E3,
                   RM_INS = 0x005718C0, RM_CLIP_AT = 0x00569CC9;
// 0x571C83: cmp byte ptr [esp+13h],0 / je 0x571E0A
static const u8 kRmSubPro[11] = {0x80, 0x7C, 0x24, 0x13, 0x00, 0x0F, 0x84, 0x7C, 0x01, 0x00, 0x00};
static RmStepFn g_rmTsOrig = (RmStepFn)(uintptr_t)RM_TS, g_rmPoseOrig = (RmStepFn)(uintptr_t)RM_POSE;
static RmTestFn g_rmTest = (RmTestFn)(uintptr_t)RM_TEST;
static RmInsFn g_rmInsOrig = (RmInsFn)(uintptr_t)RM_INS;
// 0x569CC9: mov byte ptr [esi+5FBh],al (ClipController root-motion flag from the clip, in the clip assign 0x569C50)
static const u8 kRmClipPro[6] = {0x88, 0x86, 0xFB, 0x05, 0x00, 0x00};
static const float* g_rmStepC = (const float*)(uintptr_t)0x010434C4;  // 1/30, EA's sub-step
static const float* g_rmRemC = (const float*)(uintptr_t)0x00FC25C4;   // 1/60, remainder threshold
static DWORD g_rmJmpEa = RM_SUB_EA, g_rmJmpDone = RM_SUB_DONE;
enum { RM_SET = 1024, RM_SLMAX = 512 };
enum { RMZ_PARENT, RMZ_SACS, RMZ_STARTED, RMZ_NEARVIS, RMZ_VIEWER, RMZ_NOAGENT, RMZ_NONE, RMZ_NOGRID };
static void* g_rmSet[2][RM_SET];  // walk-1 root-motion actors: [g_rmCur] this pass, other = last pass (compared, never read)
static int g_rmCur, g_rmSlN, g_rmPrevN;
static bool g_rmSlFull, g_rmIn, g_rmSample;
static void* g_rmCand[RM_SET];  // this pass: entries linked during it and late root-motion finds (EA's body in every walk)
static int g_rmCandN;
static bool g_rmAllFull, g_rmAudit;  // candidates full: every later walk runs EA's body; audit pass (Mode 1, 1 in 64)
static volatile LONG g_rmDirty, g_rmClipN;  // RmClipStub: a root-motion clip was assigned (since pass start)
static LONG g_rmNodes;
static float g_rmDt;
static DWORD g_rmPassN;
static LARGE_INTEGER g_rmT0, g_rmTw1;
static LONGLONG g_rmPoseTk, g_rmOwnTk;  // sampled pass: ticks in root-motion pose calls, in the probe's own reads
static u64 g_rmCarry[72];               // per counter: sub-us remainder (ticks x 1e6 mod qpf), so short calls add up
static struct { LONG mergeSteps, goalM, portalM, nearVisM, marginPct, leadMs, hystPasses, camIcPasses, place; } g_rm2;  // Mode 2 stub

static unsigned RmHash(const void* p) { return ((unsigned)((uintptr_t)p >> 4) * 2654435761u) >> 22; }  // 10 bits = RM_SET
static bool RmHas(void* const* t, const void* p) {
    for (unsigned h = RmHash(p), n = 0; n < RM_SET; h = (h + 1) & (RM_SET - 1), n++) {
        if (t[h] == p) return true;
        if (!t[h]) return false;
    }
    return false;
}
static bool RmAdd(void** t, void* p) {  // true = new; caller keeps the count <= RM_SLMAX, so a free slot exists
    for (unsigned h = RmHash(p);; h = (h + 1) & (RM_SET - 1)) {
        if (t[h] == p) return false;
        if (!t[h]) { t[h] = p; return true; }
    }
}
// counter += ticks in us (scale 1e6) or ns (1e9), remainder kept per counter
static void RmTime(LONG* ctr, LONGLONG ticks, u64 scale = 1000000) {
    if (ticks <= 0) return;
    u64& c = g_rmCarry[ctr - &ts3native_counters.rmReady];
    const u64 v = c + (u64)ticks * scale;
    *ctr += (LONG)(v / (u64)g_qpf.QuadPart), c = v % (u64)g_qpf.QuadPart;
}
static LONGLONG RmNow() { LARGE_INTEGER t; QueryPerformanceCounter(&t); return t.QuadPart; }
static bool RmOnThread() { return g_rmIn && GetCurrentThreadId() == g_aaTid; }

// EA's sub-step count for this dt (same float ops as 0x571C8E..0x571D5F) and whether the remainder walk runs
static int RmStepsFor(float d, bool* rem) {
    const float c = *g_rmStepC;
    int n = 0;
    while (d >= c && n < 64) d -= c, n++;
    if (rem) *rem = d >= *g_rmRemC;
    return n;
}
static int RmKBucket(int k) { return k <= 3 ? k : k <= 5 ? 4 : k <= 7 ? 5 : k <= 9 ? 6 : 7; }

// ---- pass hook (from AaPassThunk) ----
static bool RmPassBegin(float dt) {
    g_rmPassN++;
    g_rmSample = (g_rmPassN & 15) == 0;
    g_rmPrevN = g_rmSlFull ? -1 : g_rmSlN;  // -1: last pass's set is incomplete, no flips counted
    g_rmCur ^= 1;
    memset(g_rmSet[g_rmCur], 0, sizeof g_rmSet[0]);
    g_rmSlN = 0, g_rmSlFull = false, g_rmNodes = 0, g_rmDt = dt, g_rmPoseTk = g_rmOwnTk = 0;
    if (g_rmCandN) memset(g_rmCand, 0, sizeof g_rmCand), g_rmCandN = 0;
    g_rmAllFull = false, g_rmAudit = (g_rmPassN & 63) == 8, g_rmDirty = g_rmClipN = 0;  // 8: never a sampled (timed) pass
    if (g_rmSample) {  // the probe's floor: 4 bare QPC pairs
        Ts3nCounters& k = ts3native_counters;
        for (int i = 0; i < 4; i++) {
            const LONGLONG a = RmNow();
            RmTime(&k.rmFloorNs, RmNow() - a, 1000000000);
        }
        k.rmFloorN += 4;
    }
    return g_rmSample;
}
static void RmPassClock(const LARGE_INTEGER& t0) { g_rmT0 = g_rmTw1 = t0, g_rmIn = true; }
static void RmPassEnd() {
    Ts3nCounters& k = ts3native_counters;
    const LONGLONG end = RmNow();
    g_rmIn = false;
    k.rmPasses++;
    k.rmSlClip += g_rmClipN;
    bool rem;
    const int steps = RmStepsFor(g_rmDt, &rem);
    k.rmK[RmKBucket(steps)]++;
    if (rem) k.rmRem++;
    k.rmActSum += g_rmNodes, k.rmRmSum += g_rmSlN;
    Max(&k.rmActMax, g_rmNodes), Max(&k.rmRmMax, g_rmSlN), Max(&k.rmSlMax, g_rmSlN);
    const int walks = g_rmSlN ? steps + (rem ? 1 : 0) : 0;
    if (g_rmSlN) k.rmPassesRm++, k.rmWalks += walks;
    if (g_rmPrevN >= 0 && !g_rmSlFull) {  // started = in this set, not the last; ended = last's size minus the kept ones
        int started = 0;
        for (int i = 0; i < RM_SET; i++)
            if (g_rmSet[g_rmCur][i] && !RmHas(g_rmSet[g_rmCur ^ 1], g_rmSet[g_rmCur][i])) started++;
        k.rmFlips += started + (g_rmPrevN - (g_rmSlN - started));
    }
    if (!g_rmSample) return;
    k.rmSampled++, k.rmSWalks += walks;
    RmTime(&k.rmW1Us, g_rmTw1.QuadPart - g_rmT0.QuadPart);
    const int had = g_rmSlN ? 1 : 0;
    k.rmTailN[had]++;
    RmTime(&k.rmTailUs[had], end - g_rmTw1.QuadPart - g_rmOwnTk);
    if (had) RmTime(&k.rmWalkUs, end - g_rmTw1.QuadPart - g_rmPoseTk - g_rmOwnTk);
}

// ---- walk 1 ----
static void __fastcall RmTsThunk(void* actor, void* edx, float dt) {
    if (!RmOnThread()) { g_rmTsOrig(actor, edx, dt); return; }
    g_rmNodes++;
    if (!g_rmSample) { g_rmTsOrig(actor, edx, dt); return; }
    Ts3nCounters& k = ts3native_counters;
    const LONGLONG a = RmNow();
    g_rmTsOrig(actor, edx, dt);
    g_rmTw1.QuadPart = RmNow();
    k.rmTsN++;
    RmTime(&k.rmTsUs, g_rmTw1.QuadPart - a);
}
// replaces `call 0xC0FD60` (a bare ret, ecx = the root-motion actor): nothing to call
static void __fastcall RmFlagThunk(void* actor) {
    if (!RmOnThread() || g_rmSlFull) return;
    if (g_rmSlN >= RM_SLMAX) { g_rmSlFull = true; return; }
    if (RmAdd(g_rmSet[g_rmCur], actor)) g_rmSlN++;
}

// ---- root-motion pose calls ----
// class 0 visible Sim (or unclassified), 1 unseen Sim, 2 non-Sim; zone for class 1; pos = the Sim's position (posOk)
static int RmClassOf(void* actor, int* zone, float* pos, bool* posOk) {
    Ts3nCounters& k = ts3native_counters;
    *zone = -1, *posOk = false;
    void* owner = NULL;
    __try {
        owner = *(void* const*)((const u8*)actor + 4);
        if (!owner || !g_unComp(owner, NULL, *g_unBitSim)) return 2;
    } __except (EXCEPTION_EXECUTE_HANDLER) { k.rmFaults++; return 2; }
    int kind = 0;
    bool par = false;
    const int c = UnObjClass(owner, &kind, pos, &par);
    if (c < 0) return 0;
    *posOk = true;
    if (c != 1) return 0;
    bool sacs = true;
    __try {
        const u8* sc = (const u8*)g_unComp(owner, NULL, *g_aaBitSacs);
        sacs = sc && *(void* const*)(sc + 8) != *(void* const*)(sc + 0xC);
    } __except (EXCEPTION_EXECUTE_HANDLER) { k.rmFaults++; }
    *zone = par ? RMZ_PARENT : sacs ? RMZ_SACS : !RmHas(g_rmSet[g_rmCur ^ 1], actor) ? RMZ_STARTED
            : AaNearVisible(pos) ? RMZ_NEARVIS : UtViewerWhy(pos) >= 0 ? RMZ_VIEWER : !g_aoAg.ok ? RMZ_NOGRID
            : AoNear(owner, pos) != 3 ? RMZ_NOAGENT : RMZ_NONE;
    return 1;
}
static bool RmPosOf(void* actor, float* out) {
    __try {
        void* owner = *(void* const*)((const u8*)actor + 4);
        void* tc = owner ? g_unComp(owner, NULL, *g_unBitTransform) : NULL;
        if (!tc) return false;
        __declspec(align(16)) float p[4];
        memcpy(out, g_unPos(tc, NULL, p), 12);
        return true;
    } __except (EXCEPTION_EXECUTE_HANDLER) { ts3native_counters.rmFaults++; return false; }
}
static void RmPose(void* actor, void* edx, float dt) {
    Ts3nCounters& k = ts3native_counters;
    if (!RmOnThread()) { g_rmPoseOrig(actor, edx, dt); return; }
    k.rmCallsAll++;
    if (!g_rmSlFull && !RmHas(g_rmSet[g_rmCur], actor)) k.rmLateRm++;
    if (!g_rmSample) { g_rmPoseOrig(actor, edx, dt); return; }
    const LONGLONG a = RmNow();
    int zone;
    float p0[3], p1[3];
    bool posOk;
    const int c = RmClassOf(actor, &zone, p0, &posOk);
    const LONGLONG t0 = RmNow();
    g_rmPoseOrig(actor, edx, dt);
    const LONGLONG t1 = RmNow(), us = t1 - t0;
    g_rmPoseTk += us;
    k.rmN[c]++;
    RmTime(&k.rmUs[c], us);
    if (zone >= 0) k.rmZoneN[zone]++, RmTime(&k.rmZoneUs[zone], us);
    if (c != 2 && posOk && RmPosOf(actor, p1)) {
        const float dx = p1[0] - p0[0], dy = p1[1] - p0[1], dz = p1[2] - p0[2];
        const LONG cm = (LONG)(sqrtf(dx * dx + dy * dy + dz * dz) * 100.0f + 0.5f);
        k.rmDeltaN[c]++, k.rmDeltaCm[c] += cm;
        Max(&k.rmDeltaMaxCm, cm);
    }
    g_rmOwnTk += (t0 - a) + (RmNow() - t1);
}
static void __fastcall RmStepThunk(void* actor, void* edx, float dt) { RmPose(actor, edx, dt); }  // 0x571D20
static void __fastcall RmRemThunk(void* actor, void* edx, float dt) { RmPose(actor, edx, dt); }   // 0x571DDC

// ---- Mode 1: the sub-step walks over the walk-1 shortlist ----
static void RmCandAdd(void* e) {
    if (g_rmAllFull || RmHas(g_rmCand, e)) return;
    if (g_rmCandN >= RM_SLMAX) { g_rmAllFull = true, ts3native_counters.rmSlCandFull++; return; }
    RmAdd(g_rmCand, e), g_rmCandN++;
}
// replaces `call 0x5718C0` at 0x9402E3 (anim component activation 0x9402C0 links the entry at the list head)
static void __fastcall RmInsThunk(void* list, void* edx, void* entry) {
    g_rmInsOrig(list, edx, entry);
    if (RmOnThread()) ts3native_counters.rmSlIns++, RmCandAdd(entry);
}
// replaces `mov byte ptr [esi+5FBh],al` at 0x569CC9 (call + nop; flags are dead there: next come mov, mov, test)
static __declspec(naked) void RmClipStub() {
    __asm {
        mov byte ptr [esi + 0x5FB], al
        test al, al
        jz rm_clip_done
        mov dword ptr [g_rmDirty], 1
        inc dword ptr [g_rmClipN]
    rm_clip_done:
        ret
    }
}
// One walk with EA's cursor protocol (cursor at list +0x10 always points at the next entry, so an entry unlinked by a pose
// call is skipped as in EA). EA's per-actor body runs for flagged actors, candidates and bit-15 actors; for every entry when
// the walk is full (audit, candidates full) or dirty (a root-motion clip was assigned since the last walk start, or by a
// pose call earlier in this walk: then the flag stays set, so the next walk covers the entries before that point).
static void RmSlWalk(u8* list, float step) {
    Ts3nCounters& k = ts3native_counters;
    const bool full = g_rmAllFull || g_rmAudit;
    bool dirty = g_rmDirty != 0;
    g_rmDirty = 0;
    if (full || dirty) k.rmSlFullWalks++;
    u8* const sent = list - 0x18;
    u8** const cur = (u8**)(list + 0x10);
    u8* const head = *(u8**)list;
    *cur = head ? head - 0x18 : NULL;
    while (*cur != sent) {
        u8* const e = *cur;
        u8* const nx = *(u8**)(e + 0x18);
        *cur = nx ? nx - 0x18 : NULL;
        if (!dirty && g_rmDirty) dirty = true, k.rmSlFullWalks += full ? 0 : 1;
        const bool known = RmHas(g_rmSet[g_rmCur], e) || (g_rmCandN && RmHas(g_rmCand, e));  // flagged in walk 1 or a candidate
        const bool b15 = (*(const DWORD*)(e + 0x2C) & 0x8000) != 0;
        if (!known && !b15 && !full && !dirty) continue;
        u8* const owner = *(u8**)(e + 4);
        if (owner) InterlockedIncrement((LONG*)(owner + 4));
        if (g_rmTest(e)) {
            const u8* rig = *(const u8* const*)(e + 0x24);
            if (rig && *(void* const*)(rig + 0xB0)) {
                if (!known) {  // a late find (rmLateRm counts the calls)
                    k.rmSlLate++;
                    if (b15 && !full && !dirty) k.rmSlBit15++;
                    if (!b15 && !dirty && !g_rmAllFull) k.rmSlMiss++;  // only an audit walk gets here
                    RmCandAdd(e);
                }
                RmPose(e, NULL, step);
            }
        }
        if (owner && InterlockedDecrement((LONG*)(owner + 4)) == 0) {  // EA: xchg [owner+4],1 then vtable +0 (owner, 1)
            InterlockedExchange((LONG*)(owner + 4), 1);
            ((RmRelFn)(**(void***)owner))(owner, NULL, 1);
        }
    }
    k.rmSlSteps++;
}
// from RmSubStub (flag set): 1 = sub-steps and remainder ran here, caller goes to 0x571E0A; 0 = EA's code at 0x571C8E runs
// them (Mode 1 off, not the sim thread's pass, or the walk-1 shortlist overflowed: rmSlFallback_1)
static int __cdecl RmSubSteps(u8* list, float* dt) {
    Ts3nCounters& k = ts3native_counters;
    if (k.rmMode != 1 || !RmOnThread()) return 0;
    if (g_rmSlFull) { k.rmSlFallback[1]++; return 0; }
    k.rmSlPasses++;
    if (g_rmAudit) k.rmSlAudit++;
    const float c = *g_rmStepC;
    float d = *dt;
    while (d >= c) d -= c, RmSlWalk(list, c);
    if (d >= *g_rmRemC) RmSlWalk(list, d);
    return 1;
}
// replaces `cmp byte ptr [esp+13h],0 / je 0x571E0A` at 0x571C83 (reached by jmp: EA's frame, edi = list, [esp+0x1C] = dt)
static __declspec(naked) void RmSubStub() {
    __asm {
        cmp byte ptr [esp + 0x13], 0
        je rm_done
        lea eax, [esp + 0x1C]
        push eax
        push edi
        call RmSubSteps
        add esp, 8
        test eax, eax
        jnz rm_done
        jmp dword ptr [g_rmJmpEa]
    rm_done:
        jmp dword ptr [g_rmJmpDone]
    }
}

// [UnseenRootMotion] Enabled=1 (needs [UnseenAnim] Enabled=1 installed first): the four probe call sites, or none; Shortlist=1
// also the jump at 0x571C83 (Mode 1 runs only with it); Mode = start value of rmMode (0, 1; 2 is logged and runs as 0)
static bool ApplyUnseenRootMotion(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"UnseenRootMotion", L"Enabled", 0, ini)) return false;
    Ts3nCounters& k = ts3native_counters;
    if (k.aaReady != 3) {
        Log("FAIL unseen root motion: needs [UnseenAnim] Enabled=1 with both its sites patched (ready 0x%lX); nothing written", k.aaReady);
        return true;
    }
    const auto in = [&](const wchar_t* key, int def, int lo, int hi) { return Clamp((int)GetPrivateProfileIntW(L"UnseenRootMotion", key, def, ini), lo, hi); };
    g_rm2.mergeSteps = in(L"MergeSteps", 4, 2, 8), g_rm2.goalM = in(L"GoalM", 3, 0, 30), g_rm2.portalM = in(L"PortalM", 3, 0, 30);
    g_rm2.nearVisM = in(L"NearVisM", 10, 0, 50), g_rm2.marginPct = in(L"MarginPct", 25, 0, 100), g_rm2.leadMs = in(L"LeadMs", 500, 0, 3000);
    g_rm2.hystPasses = in(L"HystPasses", 8, 0, 64), g_rm2.camIcPasses = in(L"CamIcPasses", 30, 0, 300), g_rm2.place = in(L"Place", 0, 0, 1);
    const CallSite sites[] = {{RM_TS_CALL, RM_TS, (void*)RmTsThunk}, {RM_FLAG_CALL, RM_FLAG, (void*)RmFlagThunk},
                              {RM_STEP_CALL, RM_POSE, (void*)RmStepThunk}, {RM_REM_CALL, RM_POSE, (void*)RmRemThunk}};
    if (!PatchCalls("unseen root motion (0x571BF3, 0x571C4C, 0x571D20, 0x571DDC)", sites, 4)) return true;
    k.rmReady = 1;
    g_rmOn = true;
    if (in(L"Shortlist", 0, 0, 1)) {  // late-start hooks first (insert call, clip flag write), the jump only after both
        const CallSite ins[] = {{RM_INS_CALL, RM_INS, (void*)RmInsThunk}};
        u8 cl[sizeof kRmClipPro] = {0xE8, 0, 0, 0, 0, 0x90};
        *(LONG*)(cl + 1) = (LONG)((DWORD)(uintptr_t)RmClipStub - (RM_CLIP_AT + 5));
        if (!Matches((const void*)(uintptr_t)RM_SUB_AT, kRmSubPro, sizeof kRmSubPro) ||
            !Matches((const void*)(uintptr_t)RM_CLIP_AT, kRmClipPro, sizeof kRmClipPro)) {
            Log("SKIP unseen root motion shortlist: bytes at 0x%08lX or 0x%08lX differ, nothing written (Mode 1 unavailable)",
                RM_SUB_AT, RM_CLIP_AT);
        } else if (!PatchCalls("unseen root motion shortlist insert (0x9402E3)", ins, 1)) {
            // logged by PatchCalls; no jump, Mode 1 unavailable
        } else if (!Write((void*)(uintptr_t)RM_CLIP_AT, cl, sizeof cl)) {
            Log("FAIL unseen root motion shortlist: write at 0x%08lX (err %lu)", RM_CLIP_AT, GetLastError());
        } else {
            u8 j[sizeof kRmSubPro];
            memset(j, 0x90, sizeof j);
            j[0] = 0xE9, *(LONG*)(j + 1) = (LONG)((DWORD)(uintptr_t)RmSubStub - (RM_SUB_AT + 5));
            if (Write((void*)(uintptr_t)RM_SUB_AT, j, sizeof j)) k.rmReady |= 2;
            else Log("FAIL unseen root motion shortlist: write at 0x%08lX (err %lu)", RM_SUB_AT, GetLastError());
        }
    }
    const int mode = in(L"Mode", 0, 0, 2);
    k.rmMode = mode == 1 && (k.rmReady & 2) ? 1 : 0;
    Log("OK   unseen root motion: ready 0x%lX, mode %ld (ini %d); probe 1 pass in 16 timed; Mode 1 = sub-steps over the walk-1 "
        "shortlist + late starts (insert 0x9402E3, clip 0x569CC9, bit 15; audit 1 pass in 64) (--ab unseenrm, needs Shortlist=1)%s", k.rmReady, k.rmMode, mode,
        mode == 2 ? "; Mode 2 (coarse unseen Sims) is not built, runs as 0" : "");
    Log("     unseen root motion Mode 2 keys (not wired): MergeSteps=%ld GoalM=%ld PortalM=%ld NearVisM=%ld MarginPct=%ld LeadMs=%ld "
        "HystPasses=%ld CamIcPasses=%ld Place=%ld", g_rm2.mergeSteps, g_rm2.goalM, g_rm2.portalM, g_rm2.nearVisM, g_rm2.marginPct,
        g_rm2.leadMs, g_rm2.hystPasses, g_rm2.camIcPasses, g_rm2.place);
    return true;
}
