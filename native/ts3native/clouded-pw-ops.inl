// Page writer WP1: the real PwNatOps, each a call into EA's code on the session's own context (docs/handoff/pw-wp1-1231.md).
// All arguments were read at the call sites in the lot save, both exes. Sim thread. No offline test.
static const DWORD PW_HT_RESET = TS3A(0x007D3D10), PW_SET_VER = TS3A(0x00936E80), PW_SET_TAB = TS3A(0x00936D40), PW_SET_LOT = TS3A(0x00936E40);
static const DWORD PW_REG = TS3A(0x00938B50), PW_KEYS = TS3A(0x00939000), PW_KEY_IDX = TS3A(0x009389D0), PW_KT_CTOR = TS3A(0x0093C130);
static const DWORD PW_KT_ADD = TS3A(0x0093C270), PW_KT_WRITE = TS3A(0x0093BFC0), PW_KT_CLEAR = TS3A(0x006258F0), PW_EA_FREE = TS3A(0x004E3F70);
static const DWORD PW_ROWS12 = TS3A(0x007D7960), PW_FLOAT = TS3A(0x004DDFF0), PW_TELL = TS3A(0x007D8240), PW_RECORD = TS3A(0x00939220);
static const DWORD PW_SECTIONS = TS3A(0x00937450), PW_HANDLES = TS3A(0x007D44E0);
// Component save functions the guard knows an object by: Sim, Model, Animation. Never called. Bytes equal on both exes.
static const DWORD PW_SAVE_FN[3] = {TS3A(0x00950580), TS3A(0x0094BBE0), TS3A(0x0093E890)};
static const u8 PW_SAVE_SIG[3][7] = {{0x53, 0x55, 0x8B, 0x6C, 0x24, 0x10, 0x56}, {0x81, 0xEC, 0x40, 0x01, 0x00, 0x00, 0x53},
                                     {0x83, 0xEC, 0x10, 0x53, 0x56, 0x33, 0xDB}};
static const DWORD PW_SIM_BIT = TS3A(0x011E90FC), PW_SIM_TID = TS3A(0x011D8A8C);
static struct PwEaState {
    __declspec(align(16)) u8 ctx[0x40];
    __declspec(align(16)) u8 set[0x80];
    __declspec(align(16)) u8 wr[0x200];
    __declspec(align(16)) u8 table_[0x100];
    wchar_t page[MAX_PATH], temp[MAX_PATH];
    wchar_t eaPage[MAX_PATH];  // shadow take only: the page EA wrote, only read
    ClU64 id;
    LONGLONG t0;
    DWORD pkg, script, gen, lot;
    DWORD next;    // lot vector index of the next record
    DWORD pad[1];  // no tail padding (C4324 is an error under /WX)
} g_pwEa;

static bool PwOpOk(void*) { return g_pwEa.ctx[0x14] != 0; }
static void PwAnd(DWORD r) { g_pwEa.ctx[0x14] &= (u8)r; }  // as EA's 0x7D77C0
static uint32_t PwOpUs(void*) { return ClUs(ClQpc() - g_pwEa.t0); }
static uint32_t PwOpTell(void*) {
    const DWORD at = CL_T0(PW_TELL, g_pwEa.ctx);
    return (int)at < 0 ? 0xFFFFFFFF : at;
}
static bool PwOpSeek(void*, uint32_t pos) {
    const DWORD s = CL_RD(g_pwEa.ctx + 8);
    return (CL_T2(CL_VT(s, 0x28), s, pos, 0) & 0xFF) != 0;
}
static bool PwOpWrite(void*, const void* p, uint32_t n) {  // the slot EA's u32 and id writers call
    const DWORD s = CL_RD(g_pwEa.ctx + 8);
    PwAnd(CL_T2(CL_VT(s, 0x38), s, p, n));
    return PwOpOk(NULL);
}
// Asked at the start of every slice, so it also proves the lot is still in the world.
static uint32_t PwOpLotCount(void*) {
    const int n = ClFindLotWalk(g_pwEa.id) == g_pwEa.lot ? ClLotObjects(g_pwEa.lot) : -1;
    return n < 0 ? 0xFFFFFFFF : (uint32_t)n;
}
static DWORD PwLotObj(DWORD i) { return CL_RD(CL_RD(g_pwEa.lot + 0x14) + i * 4); }
static void* PwOpFind(void*, uint64_t id) {  // only at its own place: a changed order ends the take as well
    if ((int)g_pwEa.next >= ClLotObjects(g_pwEa.lot)) return NULL;
    const DWORD o = PwLotObj(g_pwEa.next);
    if (!o || CL_RD(o + 8) != (DWORD)id || CL_RD(o + 0xC) != (DWORD)(id >> 32)) return NULL;
    g_pwEa.next++;
    return (void*)(uintptr_t)o;
}
static void PwKeyAdd(u8* table, DWORD reg, const DWORD* key) {
    const DWORD i = CL_T3(PW_KEY_IDX, reg, key[0], key[1], CL_RD(table + 0x48));
    if (i) CL_T3(PW_KT_ADD, table, key[0], key[1], i + 1);
}
static void PwKeyFree(u8* table) {
    CL_T2(PW_KT_CLEAR, table + 0x28, CL_RD(table + 0x2C), CL_RD(table + 0x30));
    *(DWORD*)(table + 0x34) = 0;
    if (CL_RD(table + 0x30) > 1) ((void(__cdecl*)(DWORD))(uintptr_t)PW_EA_FREE)(CL_RD(table + 0x2C));
}
// shortcut: one uncut loop over the lot's objects, as in EA's save; cut it when the logged time goes over 10 ms
static bool PwOpHeader(void* g) {
    if (CL_RD(g_pwEa.ctx + 0x10) != 1) return false;  // PwOpWrite does not swap bytes
    const LONGLONG t0 = ClQpc();
    const DWORD lot = g_pwEa.lot, reg = ((DWORD(__cdecl*)())(uintptr_t)PW_REG)(), ver = 0x14;
    g_pwEa.next = 0;
    if (!reg || !PwOpWrite(g, &ver, 4)) return false;
    __declspec(align(16)) u8 a[0x50], b[0x50];
    CL_T0(PW_KT_CTOR, a), CL_T0(PW_KT_CTOR, b);
    *(DWORD*)(a + 0x48) = 0x02DC343F, *(DWORD*)(b + 0x48) = 0x736884F1;
    const int n = CL_RB(lot + 0x9D) ? ClLotObjects(lot) : 0;
    for (int i = 0; i < n; i++) {
        DWORD ka[4] = {}, kb[4] = {};
        if (!(CL_T3(PW_KEYS, reg, PwLotObj(i) + 0x18, ka, kb) & 0xFF)) continue;
        PwKeyAdd(a, reg, ka), PwKeyAdd(b, reg, kb);
    }
    CL_T1(PW_KT_WRITE, a, CL_RD(g_pwEa.ctx + 8)), CL_T1(PW_KT_WRITE, b, CL_RD(g_pwEa.ctx + 8));
    PwKeyFree(b), PwKeyFree(a);
    __declspec(align(16)) float m[16];
    CL_T1(PW_ROWS12, g_pwEa.ctx, CL_T1(CL_VT(lot, 0x64), lot, m));
    const float f = ((float(__fastcall*)(ClP, ClP))(uintptr_t)CL_VT(lot, 0x68))((ClP)(uintptr_t)lot, 0);
    PwAnd(((DWORD(__cdecl*)(DWORD, float, DWORD))(uintptr_t)PW_FLOAT)(CL_RD(g_pwEa.ctx + 8), f, 1));
    Log("clouded: pwnat header lot=0x%016I64X us=%u keyed objects=%d", g_pwEa.id, ClUs(ClQpc() - t0), n);
    return PwOpOk(g);
}
// Read on both exes (callee and call site in the lot save): thiscall; 0x7D3D10 no argument, `ret`, ecx = [set+0x14]; the other
// three one argument, `ret 4`, ecx = set; only 0x936E40 has a result (al). EA skips 0x7D3D10 when set+0x19 is set: PwEaSet clears it.
static bool PwOpPersist(void*) {
    CL_T0(PW_HT_RESET, CL_RD(g_pwEa.set + 0x14));
    CL_T1(PW_SET_VER, g_pwEa.set, 0x14);
    CL_T1(PW_SET_TAB, g_pwEa.set, g_pwEa.table_);
    return (CL_T1(PW_SET_LOT, g_pwEa.set, g_pwEa.lot) & 0xFF) != 0;
}
static bool PwOpRecord(void*, void* obj) {
    const DWORD reg = ((DWORD(__cdecl*)())(uintptr_t)PW_REG)();
    return (CL_T3(PW_RECORD, reg, obj, g_pwEa.ctx, g_pwEa.set) & 0xFF) != 0;
}
static bool PwOpSections(void*) { return (CL_T2(PW_SECTIONS, g_pwEa.set, g_pwEa.lot, g_pwEa.ctx) & 0xFF) != 0; }
static bool PwOpHandles(void*) {  // no result of its own: a lost write shows in PwOpOk
    const DWORD table = CL_RD(g_pwEa.set + 0x14);
    CL_T1(PW_HANDLES, table, g_pwEa.ctx);
    CL_T0(PW_HT_RESET, table);
    return PwOpOk(NULL);
}
// +0x41 as well, only inside a slice: with it 0 the record call writes both script indexes as -1 (0x94EEA0). No session is begun
// for it, so the caller must have its own writer in the managed statics while a slice runs (PwRec.Run).
static void PwOpSkipTask(void*, bool on) { CL_RB(g_pwEa.script + 0x42) = on, CL_RB(g_pwEa.script + 0x41) = on; }
static uint32_t PwOpGuard(void*, void* obj) {
    const uint32_t fn[3] = {PW_SAVE_FN[0], PW_SAVE_FN[1], PW_SAVE_FN[2]};
    const uint32_t why = PwNatGuard(obj, *(const DWORD*)(uintptr_t)PW_SIM_BIT, fn);
    if (why) Log("clouded: pwnat refused lot=0x%016I64X why=%u (1 sim, 2 model key, 4 anim clock, 8 unreadable)", g_pwEa.id, why);
    return why;
}
// For PwNatStart, after PwNatOpen returned 0; the managed seed goes into the caller's own writer.
static const PwNatOps g_pwOps = {NULL, PwOpHeader, PwOpPersist, PwOpTell, PwOpSeek, PwOpWrite, PwOpLotCount, PwOpFind, PwOpRecord,
                                 PwOpOk, PwOpSections, PwOpHandles, PwOpSkipTask, PwOpUs, PwOpGuard};
