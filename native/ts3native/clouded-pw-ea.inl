// Page writer WP1: the EA calls behind PwNatOpen / Seal / Close (recipe: docs/handoff/pw-wp1-1231.md). No caller yet.
// Everything is written into a private package (a temp page file), never into EA's save package.
static const DWORD PW_RES_OPEN = TS3A(0x007D8290), PW_RES_CLOSE = TS3A(0x007D7840), PW_HT_RESET = TS3A(0x007D3D10);
static const DWORD PW_SET_VER = TS3A(0x00936E80), PW_SET_TAB = TS3A(0x00936D40), PW_SET_LOT = TS3A(0x00936E40);
static struct PwEaState {
    __declspec(align(16)) u8 ctx[0x40];
    __declspec(align(16)) u8 set[0x80];
    __declspec(align(16)) u8 wr[0x200];
    __declspec(align(16)) u8 table_[0x100];
    wchar_t page[MAX_PATH], temp[MAX_PATH];
    ClU64 id;
    DWORD pkg, script, gen;
    DWORD pad[5];  // no tail padding (C4324 is an error under /WX)
} g_pwEa;
static PwNatSess g_pwSess;

static bool PwEaBusy(void*) { return g_clOut.pkg != 0; }
static bool PwEaPkg(void*, uint32_t, uint64_t id) {
    wchar_t dir[MAX_PATH], name[40];
    if (!ClDir(dir)) return false;
    const DWORD gen = ClNextGenIn(dir, id);
    if (!gen) return false;
    memset(&g_pwEa, 0, sizeof g_pwEa);
    ClPageName(name, 40, id, gen);
    _snwprintf_s(g_pwEa.page, MAX_PATH, _TRUNCATE, L"%s\\%s", dir, name), _snwprintf_s(g_pwEa.temp, MAX_PATH, _TRUNCATE, L"%s.temp", g_pwEa.page);
    DeleteFileW(g_pwEa.temp);
    g_pwEa.id = id, g_pwEa.gen = gen;
    g_pwEa.pkg = ClOpen(g_pwEa.temp, true);
    return g_pwEa.pkg != 0;
}
static void PwEaPkgClose(void*) {
    const DWORD pkg = g_pwEa.pkg;
    g_pwEa.pkg = 0;
    if (pkg) ClClose(pkg, false);
    DeleteFileW(g_pwEa.temp);
}
static bool PwEaSet(void*, uint32_t, uint64_t) {
    CL_T0(CL_SET_INIT, g_pwEa.set), CL_T0(CL_WR_CTOR, g_pwEa.wr), CL_T0(CL_WR_INIT, g_pwEa.wr);
    CL_T2(CL_SET_FILL, g_pwEa.set, 0, g_pwEa.wr);
    CL_T1(CL_SET_MODE, g_pwEa.set, 0);
    return true;
}
static void PwEaSetClose(void*) { ClQuiet(CL_SET_DTOR, g_pwEa.set), ClQuiet(CL_WR_DTOR, g_pwEa.wr); }
static bool PwEaCtx(void*, uint32_t, uint64_t) { return CL_T2(CL_CTX_CTOR, g_pwEa.ctx, g_pwEa.pkg, 1), true; }
static void PwEaCtxClose(void*) { ClQuiet(CL_CTX_DTOR, g_pwEa.ctx); }
static bool PwEaTable(void*, uint32_t, uint64_t) { return CL_T1(CL_TAB_CTOR, g_pwEa.table_, 0), true; }
static void PwEaTableClose(void*) { ClQuiet(CL_TAB_DTOR, g_pwEa.table_); }
static bool PwEaScript(void*, uint32_t, uint64_t) {
    const DWORD sc = ClScriptCtx(g_pwEa.set);
    if (!sc || CL_RB(sc + 0x42) || CL_RB(sc + 0x41) || CL_RB(sc + 0x40)) return false;  // in use: not ours to end
    g_pwEa.script = sc;
    CL_T0(CL_SCRIPT_SAVE, sc);
    return CL_RB(sc + 0x41) != 0;
}
static bool PwEaScriptOpen(void*) { return g_pwEa.script && CL_RB(g_pwEa.script + 0x41); }
static void PwEaScriptEnd(void*) { CL_T1(CL_SCRIPT_END, g_pwEa.script, g_pwEa.ctx); }
static void PwEaScriptClose(void* g) {
    if (PwEaScriptOpen(g)) PwEaScriptEnd(g);
    g_pwEa.script = 0;
}
static bool PwEaRes(void*, uint32_t, uint64_t id) {
    const DWORD key[4] = {(DWORD)id, (DWORD)(id >> 32), CL_T_OBJECTS, 0};
    return (CL_T2(PW_RES_OPEN, g_pwEa.ctx, key, 1) & 0xFF) != 0;
}
// Read on both exes (callee and call site in the lot save): thiscall; 0x7D3D10 no argument, `ret`, ecx = [set+0x14]; the other
// three one argument, `ret 4`, ecx = set; only 0x936E40 has a result (al). EA skips 0x7D3D10 when set+0x19 is set: PwEaSet clears it.
static bool PwEaPersist(void*, uint32_t lot, uint64_t) {
    CL_T0(PW_HT_RESET, CL_RD(g_pwEa.set + 0x14));
    CL_T1(PW_SET_VER, g_pwEa.set, 0x14);
    CL_T1(PW_SET_TAB, g_pwEa.set, g_pwEa.table_);
    return (CL_T1(PW_SET_LOT, g_pwEa.set, lot) & 0xFF) != 0;
}
static void PwEaNone(void*) {}  // the context's destructor closes the stream; the persist tables go with the set
static bool PwEaFinish(void*) {
    CL_T0(PW_HT_RESET, CL_RD(g_pwEa.set + 0x14));
    CL_T0(PW_RES_CLOSE, g_pwEa.ctx);
    if (!g_pwEa.ctx[0x14]) return false;
    CL_T5(CL_TAB_SAVE, g_pwEa.table_, g_pwEa.ctx, CL_TABLE_GROUP, (DWORD)g_pwEa.id, (DWORD)(g_pwEa.id >> 32), 0);
    return g_pwEa.ctx[0x14] != 0;
}
static bool PwEaCommit(void*) {
    const DWORD pkg = g_pwEa.pkg;
    g_pwEa.pkg = 0;
    ClClose(pkg, true);  // logs its own fault; the caller checks the file (PwEaScriptBytes, then WP5's page check)
    return GetFileAttributesW(g_pwEa.temp) != INVALID_FILE_ATTRIBUTES;
}
static uint32_t PwEaScriptBytes(void*) {
    DWORD len = 0, size = 0;
    u8* p = ClReadAll(g_pwEa.temp, &len);
    if (p && ClDbpf(p, len, CL_T_SCRIPT, 1, &size) < 0) size = 0;
    free(p);
    return size;
}
static void PwEaNote(void*, uint32_t us, uint32_t bytes) {
    Log("clouded: pwnat script-end lot=0x%016I64X us=%u bytes=%u", g_pwEa.id, us, bytes);
}
static bool PwNatOpenNow() { return g_pwSess.depth != 0; }
static void PwNatAbort() { PwNatClose(&g_pwSess); }
// 0 = open: run the managed seed, then PwNatStart with ops on g_pwEa.ctx. Sim thread.
static int PwNatOpen(DWORD lot, ClU64 id) {
    static const uint32_t rows[] = {CL_NEW_TAGGED, CL_PKG_CTOR,  CL_CTX_CTOR, CL_CTX_DTOR, CL_SET_INIT,  CL_SET_FILL,    CL_SET_DTOR,
                                    CL_WR_CTOR,    CL_WR_INIT,   CL_WR_DTOR,  CL_SET_MODE, CL_TAB_CTOR,  CL_TAB_DTOR,    CL_TAB_SAVE,
                                    CL_SCRIPT_SAVE, CL_SCRIPT_END, PW_RES_OPEN, PW_RES_CLOSE, PW_HT_RESET, PW_SET_VER,  PW_SET_TAB,
                                    PW_SET_LOT};
    static const PwNatEa ea = {NULL, rows, sizeof rows / sizeof *rows, PwEaBusy,
                               {{PwEaPkg, PwEaPkgClose}, {PwEaSet, PwEaSetClose}, {PwEaCtx, PwEaCtxClose}, {PwEaTable, PwEaTableClose},
                                {PwEaScript, PwEaScriptClose}, {PwEaRes, PwEaNone}, {PwEaPersist, PwEaNone}},
                               PwEaScriptOpen, PwEaScriptEnd, PwEaFinish, PwEaCommit, PwEaScriptBytes, PwEaNote};
    return PwNatOpen(&g_pwSess, &ea, lot, id);
}
static int PwNatSeal(PwNat* t) { return PwNatSeal(&g_pwSess, t); }  // on 0 the page is g_pwEa.temp, not yet moved to g_pwEa.page
