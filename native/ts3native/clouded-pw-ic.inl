// Page writer: the icalls behind ts3fixes' PwNat (ic version 24). Included by clouded.cpp after clouded-pw-ea.inl. Nothing here
// runs by itself: ts3fixes reaches Open and the rest only in an own-page take ([Clouded] cloudedownpage). Sim thread only, any
// other thread, a fault or a missing address row answers below 0 = unknown.
// Not here: the seal. PwNatSeal answers over several slices and needs PwPackMeta first; ts3fixes' Seal is one call.
static bool PwIcOnSim() { return PW_SIM_TID && *(const DWORD*)(uintptr_t)PW_SIM_TID == GetCurrentThreadId(); }
static const int PW_IC_IDS = 8192;  // shortcut: a lot with more objects is refused, raise it when the log shows one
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
        if (!rc) memset(&g_pwIcNat, 0, sizeof g_pwIcNat);  // an earlier take's progress must not be stepped on this session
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
        if (PwIcOnSim()) memset(&g_pwIcNat, 0, sizeof g_pwIcNat);
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
}
