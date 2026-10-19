// [OptsInit] (0.34.1, docs/94 §21.16, I-94-322): the planner's search options (a stack struct at 0x65E828, ctor 0x652BF0)
// leave the start and goal lot hub references +4 / +0x34 unset for a start or goal on open ground, and the world A* costs
// compare a node's hub with +0x34 before testing flag 0x20 (RouteCost_Mode1 0x674F7B; modes 3 and 4 0x67438C, 0x6745A6,
// 0x675989, 0x6759F0) [verified disassembly, steerro-test K8]. So an answer can depend on what an earlier call left on the
// stack, and a P4 shadow compares two stacks (the job's and the shadow's). Enabled=1 sets both references to 0 before the
// ctor runs, i.e. what K8's cleared stack gives (K8: all plans equal live vs copy); the ctor and the planner still set them
// for a start or goal on a lot. Default off: it changes the game's own answers where the stack held a hub (decision open).
// Included by ts3native.cpp. One detour at the ctor's entry (5 bytes: xorps xmm0,xmm0; mov eax,ecx), thiscall, ecx = this.
static void* g_oiJmp;
static __declspec(naked) void OiStub() {
    __asm {
        mov dword ptr [ecx + 4], 0
        mov dword ptr [ecx + 34h], 0
        jmp dword ptr [g_oiJmp]
    }
}
static bool OiInstall() {
    if (g_oiJmp) return true;
    static const u8 kPro[] = {0x0F, 0x57, 0xC0, 0x8B, 0xC1};
    g_oiJmp = InstallDetour("RoutePlanOptions_ctor (I-94-322 hub refs)", 0x00652BF0, kPro, sizeof(kPro), (void*)OiStub);
    return g_oiJmp != NULL;
}
static bool ApplyOptsInit(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"OptsInit", L"Enabled", 0, ini)) return false;
    if (!OiInstall()) { Log("FAIL OptsInit: ctor 0x00652BF0 bytes differ, nothing patched"); return false; }
    Log("OK   OptsInit: search options hub references +4 / +0x34 start at 0 (I-94-322)");
    return true;
}
