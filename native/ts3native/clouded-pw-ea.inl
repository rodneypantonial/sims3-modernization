// Page writer WP1: the EA calls behind PwNatOpen / Seal / Close (recipe: docs/handoff/pw-wp1-1231.md). No caller yet.
// Everything is written into a private package (a temp page file), never into EA's save package.
static const DWORD PW_RES_OPEN = TS3A(0x007D8290), PW_RES_CLOSE = TS3A(0x007D7840);
static const DWORD PW_HOST = TS3A(0x007692B0);
static PwNatSess g_pwSess;

static bool PwEaBusy(void*) { return g_clOut.pkg != 0; }
// mutant: ["shadow keeps EA's package name", "PwPairName(g_pwEa.page, PwPairDir(), id, gen, L\"own\");", ";"]
// mutant: ["shadow keeps EA's temp name", "L\"%s.temp\", g_pwEa.page);", "L\"%s.temp\", g_pwEa.eaPage[0] ? g_pwEa.eaPage : g_pwEa.page);"]
// mutant: ["the pair limit is one late", "g_pwPairs >= max", "g_pwPairs > max"]
// mutant: ["no disk floor", "free < PW_PAIR_FLOOR", "!free"]
static DWORD g_pwShadowGen;  // the take being opened: 0 = normal, else the gen of EA's row
// Consumes the arm of Mark op 28. 0 = go on (normal or shadow), below 0 = refuse the open
static int PwShadowOpen(ClU64 id) {
    static bool told;
    const int max = g_pwShadowMax;
    g_pwShadowMax = 0, g_pwShadowGen = 0;
    if (!max) return 0;
    const wchar_t* dir = PwPairDir();
    const ULONGLONG free = dir ? g_pwFree(dir) : 0;
    if (g_pwPairs >= max || free < PW_PAIR_FLOOR) {
        if (!told) Log("clouded: pwnat pair stop: pairs=%ld max=%d free_mb=%lu", g_pwPairs, max, (DWORD)(free >> 20));
        told = true;
        return kPwNatShadowStop;
    }
    const int i = ClFind(g_clSet, g_clSetN, id);
    if (i < 0 || !g_clSet[i].gen) return kPwNatShadowRow;
    g_pwShadowGen = g_clSet[i].gen;
    return 0;
}
// dir = ClDir. A shadow take gets neither of EA's names: not the package, not the temp
static void PwEaNames(const wchar_t* dir, ClU64 id, DWORD gen) {
    wchar_t name[40];
    ClPageName(name, 40, id, gen);
    _snwprintf_s(g_pwEa.page, MAX_PATH, _TRUNCATE, L"%s\\%s", dir, name);
    g_pwEa.eaPage[0] = 0;
    if (g_pwShadowGen) {
        wcscpy_s(g_pwEa.eaPage, g_pwEa.page);
        PwPairName(g_pwEa.page, PwPairDir(), id, gen, L"own");
    }
    _snwprintf_s(g_pwEa.temp, MAX_PATH, _TRUNCATE, L"%s.temp", g_pwEa.page);
}
static bool PwEaPkg(void*, uint32_t lot, uint64_t id) {
    wchar_t dir[MAX_PATH];
    if (!ClDir(dir)) return false;
    const DWORD gen = g_pwShadowGen ? g_pwShadowGen : ClNextGenIn(dir, id);
    if (!gen) return false;
    memset(&g_pwEa, 0, sizeof g_pwEa);
    PwEaNames(dir, id, gen);
    DeleteFileW(g_pwEa.temp);
    g_pwEa.id = id, g_pwEa.gen = gen, g_pwEa.lot = lot, g_pwEa.t0 = ClQpc();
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
static bool PwEaScript(void*, uint32_t, uint64_t) {  // no session yet: only claims the context
    const DWORD sc = ClScriptCtx(g_pwEa.set);
    if (!sc || CL_RB(sc + 0x42) || CL_RB(sc + 0x41) || CL_RB(sc + 0x40)) return false;  // in use: not ours to end
    g_pwEa.script = sc;
    return true;
}
static void PwEaScriptBegin(void*) { CL_T0(CL_SCRIPT_SAVE, g_pwEa.script); }
static bool PwEaScriptOpen(void*) { return g_pwEa.script && CL_RB(g_pwEa.script + 0x41); }
static void PwEaScriptEnd(void*) { CL_T1(CL_SCRIPT_END, g_pwEa.script, g_pwEa.ctx); }
// Field is cleared before the release: 0x94ED90 makes a new handle only when it is 0, so a faulted release leaks and is never reused.
static bool PwEaScriptLeft(void*) {
    const DWORD h = g_pwEa.script ? CL_RD(g_pwEa.script + 0x3C) : 0;
    if (!h) return false;
    *(DWORD*)(uintptr_t)(g_pwEa.script + 0x3C) = 0;
    __try {
        const DWORD host = ((DWORD(__cdecl*)())(uintptr_t)PW_HOST)();
        if (host) CL_T1(CL_VT(host, 0xD8), host, h);
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
    return true;
}
static void PwEaScriptClose(void* g) {
    if (PwEaScriptOpen(g)) PwEaScriptEnd(g);
    PwEaScriptLeft(g);
    g_pwEa.script = 0;
}
static bool PwEaRes(void*, uint32_t, uint64_t id) {
    const DWORD key[4] = {(DWORD)id, (DWORD)(id >> 32), CL_T_OBJECTS, 0};
    return (CL_T2(PW_RES_OPEN, g_pwEa.ctx, key, 1) & 0xFF) != 0;
}
static void PwEaNone(void*) {}  // the context's destructor closes the stream
static bool PwEaFinish(void*) {
    CL_T0(PW_RES_CLOSE, g_pwEa.ctx);
    if (!g_pwEa.ctx[0x14]) return false;
    CL_T5(CL_TAB_SAVE, g_pwEa.table_, g_pwEa.ctx, CL_TABLE_GROUP, (DWORD)g_pwEa.id, (DWORD)(g_pwEa.id >> 32), 0);
    return g_pwEa.ctx[0x14] != 0;
}
static bool PwEaCommit(void*) {
    const DWORD pkg = g_pwEa.pkg;
    g_pwEa.pkg = 0;
    ClClose(pkg, true);  // logs its own fault; the caller checks the file (WP5's page check)
    return GetFileAttributesW(g_pwEa.temp) != INVALID_FILE_ATTRIBUTES;
}
static bool PwEaObjectsOk(void*) { return PwObjectsOk(g_pwEa.temp, g_pwEa.id); }
static void PwEaNote(void*, const char* what, uint32_t us) { Log("clouded: pwnat %s lot=0x%016I64X us=%u", what, g_pwEa.id, us); }
static void PwEaDiscard(void*) { DeleteFileW(g_pwEa.temp); }  // our own name
#ifdef PW_PACK_BUILT  // set where clouded.cpp includes clouded-pw-pack.inl; without it the third seal step refuses (kPwNatPack)
#include "clouded-pw-seal.inl"
static int PwEaPost(void*, uint32_t take, uint8_t* script, uint32_t len) { return PwSealPost(g_pwEa.temp, g_pwEa.id, g_pwEa.gen, take, script, len); }
static int PwEaPoll(void*, uint32_t take) { return PwSealPoll(take); }
static void PwEaCancel(void*, uint32_t take) { PwPackCancel(take); }
#endif
static bool PwPackScript(uint32_t take, const uint8_t* p, int n, int total) { return PwPackScript(&g_pwSess, take, p, n, total); }
// a posted shadow job (stage 3) holds no script session: the lot writer may run beside it
// mutant: ["a posted shadow job blocks the lot writer", " && !(g_pwSess.stage == 3 && g_pwEa.eaPage[0])", ""]
// mutant: ["any posted take lets the lot writer run", "g_pwSess.stage == 3 && g_pwEa.eaPage[0]", "g_pwSess.stage == 3"]
static bool PwNatOpenNow() { return g_pwSess.depth != 0 || (g_pwSess.stage != 0 && !(g_pwSess.stage == 3 && g_pwEa.eaPage[0])); }
static void PwNatAbort() { PwNatDrop(&g_pwSess); }
// The lot writer of clouded.cpp is about to make files for this lot: it may get our temp name, so ours goes first.
static void PwNatForget(ClU64 id) {
    if (g_pwEa.id != id) return;
    if (g_pwSess.stage >= 2) PwNatDrop(&g_pwSess);  // its pack job would make a page of the same name
    else PwNatDiscard(&g_pwSess);
}
// 0 = open: run the managed seed, then PwNatStart(t, &g_pwOps, ids, n). Sim thread.
// -2 = no world, EA is writing a save, or the lot is not there or has no objects: nothing was opened.
static int PwNatOpen(ClU64 id) {
    const int shadow = PwShadowOpen(id);  // first: every open uses up the arm
    if (shadow) return shadow;
    static const uint32_t rows[] = {CL_NEW_TAGGED, CL_PKG_CTOR,  CL_CTX_CTOR, CL_CTX_DTOR, CL_SET_INIT,  CL_SET_FILL,    CL_SET_DTOR,
                                    CL_WR_CTOR,    CL_WR_INIT,   CL_WR_DTOR,  CL_SET_MODE, CL_TAB_CTOR,  CL_TAB_DTOR,    CL_TAB_SAVE,
                                    CL_SCRIPT_SAVE, CL_SCRIPT_END, PW_RES_OPEN, PW_RES_CLOSE, PW_HT_RESET, PW_SET_VER,  PW_SET_TAB,
                                    PW_SET_LOT,    PW_REG,       PW_KEYS,     PW_KEY_IDX,  PW_KT_CTOR,   PW_KT_ADD,     PW_KT_WRITE,
                                    PW_KT_CLEAR,   PW_EA_FREE,      PW_ROWS12,   PW_FLOAT,    PW_TELL,      PW_RECORD,     PW_SECTIONS,
                                    PW_HANDLES,    PW_HOST,       PW_SAVE_FN[0], PW_SAVE_FN[1], PW_SAVE_FN[2], PW_SIM_BIT, PW_SIM_TID};
    static const PwNatEa ea = {NULL, rows, sizeof rows / sizeof *rows, PwEaBusy,
                               {{PwEaPkg, PwEaPkgClose}, {PwEaSet, PwEaSetClose}, {PwEaCtx, PwEaCtxClose}, {PwEaTable, PwEaTableClose},
                                {PwEaScript, PwEaScriptClose}, {PwEaRes, PwEaNone}},
                               PwEaScriptOpen, PwEaScriptBegin, PwEaScriptLeft, PwEaScriptEnd, PwEaFinish, PwEaCommit, PwEaObjectsOk, PwEaNote,
                               PwEaDiscard,
#ifdef PW_PACK_BUILT
                               PwEaPost, PwEaPoll, PwEaCancel
#endif
    };
    for (int i = 0; i < 3; i++)  // a wrong row would let a Sim, Model or Animation object through
        if (!PW_SAVE_FN[i] || !Matches((const u8*)(uintptr_t)PW_SAVE_FN[i], PW_SAVE_SIG[i], 7)) return kPwNatRow;
    if (!PW_SIM_TID || *(const DWORD*)(uintptr_t)PW_SIM_TID != GetCurrentThreadId()) return kPwNatThread;
    const DWORD wm = ClWorld();  // the same checks as ClOutBeginImpl
    if (!wm || !Readable((const void*)(uintptr_t)wm, 0xB4) || !CL_RB(wm + 0x41) || CL_RB(wm + 0x45)) return kPwNatLot;
    const DWORD lot = ClFindLotWalk(id);
    if (!lot || !CL_RD(lot + 0x2D0) || ClLotObjects(lot) <= 0) return kPwNatLot;
    return PwNatOpen(&g_pwSess, &ea, lot, id);
}
static int PwNatSeal(PwNat* t) { return PwNatSeal(&g_pwSess, t); }  // 1 = again next slice; 0 = the pack job's page is in place, then PwPackRow or PwPackCancel
