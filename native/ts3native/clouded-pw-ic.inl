// Page writer: the icalls behind ts3fixes' PwNat (ic version 24). Included by clouded.cpp after clouded-pw-ea.inl. Nothing here
// runs by itself: ts3fixes reaches Open and the rest only in an own-page take ([Clouded] cloudedownpage). Sim thread only, any
// other thread, a fault or a missing address row answers below 0 = unknown.
// Order of the seal and the pack job: docs/handoff/pw-natbodies-0101.md. PwNatMetaPut and PwNatRowPut are in clouded-pw-row.inl.
static bool PwIcOnSim() { return PW_SIM_TID && *(const DWORD*)(uintptr_t)PW_SIM_TID == GetCurrentThreadId(); }
static const int PW_IC_IDS = 8192;  // = CL_IDS_MAX. Largest of 5698 EA pages: 1873 objects. More is refused, never cut
static uint32_t g_pwIcTake, g_pwIcDone;  // the handed take; the take whose page Poll saw in place
static uint64_t g_pwIcIds[PW_IC_IDS];  // PwNatStart keeps the pointer, a managed array may go
static PwNat g_pwIcNat;
// MonoArray: max_length +8, elements +16
static int PwIcCopy(const void* ids) {
    const uint32_t n = *(const uint32_t*)((const u8*)ids + 8);
    if (!n || n > PW_IC_IDS) return 0;
    memcpy(g_pwIcIds, (const u8*)ids + 16, n * 8);
    return (int)n;
}
static int __cdecl ClIcPwTaskCtx(const void* ids) {
    if (!g_clLive || !ids || !PwIcOnSim()) return -1;
    __try {
        return PwNatTaskCtx((const uint64_t*)((const u8*)ids + 16), *(const uint32_t*)((const u8*)ids + 8));
    } __except (EXCEPTION_EXECUTE_HANDLER) { return -1; }
}
static int __cdecl ClIcPwOpen(DWORD lo, DWORD hi) {
    if (!g_clLive || !PwIcOnSim()) return -1;
    __try {
        const int rc = PwNatOpen(ClU(lo, hi));
        if (!rc) memset(&g_pwIcNat, 0, sizeof g_pwIcNat), g_pwIcTake = g_pwIcDone = 0;  // an earlier take's progress must not be stepped on this session
        return rc;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return kPwNatFault; }
}
// 0 = started
static int __cdecl ClIcPwStart(const void* ids) {
    if (!g_clLive || !ids || !PwIcOnSim() || !PwNatOpenNow()) return kPwNatState;
    __try {
        const int n = PwIcCopy(ids);
        if (!n) return kPwNatLot;
        const int rc = PwNatStart(&g_pwIcNat, &g_pwOps, g_pwIcIds, (uint32_t)n);
        return rc == 1 ? 0 : rc;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return kPwNatFault; }
}
static int __cdecl ClIcPwSlice(__int64 budgetUs) {
    if (!g_clLive || !PwIcOnSim() || !PwNatOpenNow()) return kPwNatState;
    __try {
        return PwNatStep(&g_pwIcNat, budgetUs < 0 ? 0 : budgetUs > 1000000 ? 1000000u : (uint32_t)budgetUs);
    } __except (EXCEPTION_EXECUTE_HANDLER) { return kPwNatFault; }
}
static void __cdecl ClIcPwAbort() {
    if (!g_clLive) return;
    __try {
        PwNatAbort();  // off the sim thread it only marks the take
        if (PwIcOnSim()) memset(&g_pwIcNat, 0, sizeof g_pwIcNat), g_pwIcTake = g_pwIcDone = 0;
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
}
// script: byte[] of our script resource. doors: byte[24] or NULL = the lot has none. false = the take is over
static int __cdecl ClIcPwHand(int take, const void* script, const void* doors, int count, DWORD census) {
    if (!g_clLive || !PwIcOnSim() || !PwNatOpenNow() || !take || !script || g_pwIcTake || g_pwSess.stage) return 0;
    __try {
        const int total = (int)*(const uint32_t*)((const u8*)script + 8);
        bool ok = total > 0 && count > 0 && (!doors || *(const uint32_t*)((const u8*)doors + 8) == 24);
        for (int at = 0; ok && at < total; at += PW_SCRIPT_CHUNK)
            ok = PwPackScript((uint32_t)take, (const u8*)script + 16 + at, total - at < PW_SCRIPT_CHUNK ? total - at : PW_SCRIPT_CHUNK, total);
        if (ok) ok = PwNatMetaPut((uint32_t)take, doors ? (const u8*)doors + 16 : NULL, (DWORD)count, census);
        if (ok) return g_pwIcTake = (uint32_t)take, 1;
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
    PwNatAbort();
    return 0;
}
// 1 = again next slice, 0 = the temp is complete and nothing is posted yet, below 0 = everything thrown away
static int __cdecl ClIcPwSeal(int take) {
    if (!g_clLive || !PwIcOnSim() || !take || (uint32_t)take != g_pwIcTake) return kPwNatState;
    __try {
        if (g_pwSess.stage >= 2) return 0;
        const int rc = PwNatSeal(&g_pwIcNat);
        return rc < 0 ? rc : rc != 1 ? kPwNatState : g_pwSess.stage == 2 ? 0 : 1;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return kPwNatFault; }
}
static int __cdecl ClIcPwPost(int take) {
    if (!g_clLive || !PwIcOnSim() || !take || (uint32_t)take != g_pwIcTake || g_pwSess.stage != 2) return 0;
    __try {
        return PwNatSeal(&g_pwIcNat) == 1;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return 0; }
}
// 0 = pending, 1 = the page is in place (*bytes), below 0 = failed
static int __cdecl ClIcPwPoll(int take, int* bytes) {
    if (bytes) *bytes = 0;
    if (!g_clLive || !bytes || !PwIcOnSim() || !take || (uint32_t)take != g_pwIcTake) return kPwNatState;
    __try {
        if (g_pwIcDone != g_pwIcTake) {
            if (g_pwSess.stage != 3) return kPwNatState;
            const int rc = PwNatSeal(&g_pwIcNat);
            if (rc) return rc == 1 ? 0 : rc;
            g_pwIcDone = g_pwIcTake;
        }
        uint32_t crc = 0, n = 0;
        if (PwPackPoll(g_pwIcTake, &crc, &n) <= 0) return kPwNatPack;
        return *bytes = (int)n, 1;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return kPwNatFault; }
}
static int __cdecl ClIcPwRow(int take, DWORD lo, DWORD hi) {
    if (!g_clLive || !PwIcOnSim() || !take || (uint32_t)take != g_pwIcDone) return 0;
    __try {
        if (!PwNatRowPut((uint32_t)take, ClU(lo, hi))) return 0;
        g_pwIcTake = g_pwIcDone = 0;
        return 1;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return 0; }
}
// A take that is swapped in: PwPackCancel does nothing. A running job is only flagged, it frees its own buffers
static void __cdecl ClIcPwCancel(int take) {
    if (!g_clLive || !PwIcOnSim() || !take) return;
    __try {
        if ((uint32_t)take == g_pwIcTake) PwNatAbort(), g_pwIcTake = g_pwIcDone = 0;
        PwPackCancel((uint32_t)take);
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
}
