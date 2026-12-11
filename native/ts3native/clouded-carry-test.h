// TestClCarry (docs/1001 [Clouded] CarrySave pure part, clouded-carry.inl). Included by clouded-test.h.
static void TcPut(u8* r, int o, int v) { ClCarryWr(r + o, v); }
static void TcPut64(u8* r, int o, ClU64 v) { ClCarryWr(r + o, (int)(DWORD)v), ClCarryWr(r + o + 4, (int)(DWORD)(v >> 32)); }
// one object: u64 id, u32 0xA, filler, script chain (6, len, len bytes, u8, script idx, stack idx), filler; returns the end
static int TcObj(u8* r, int o, ClU64 id, int fill, int len, int idx, int stack) {
    TcPut64(r, o, id), TcPut(r, o + 8, 0xA), o += 12;
    memset(r + o, 0x11, fill), o += fill;
    TcPut(r, o, 6), TcPut(r, o + 4, len), memset(r + o + 8, 0x22, len), r[o + 8 + len] = 1, o += 9 + len;
    TcPut(r, o, idx), TcPut(r, o + 4, stack), o += 8;
    memset(r + o, 0x33, 5);
    return o + 5;
}
static void TestClCarryBuild() {
    static u8 rec[512], keep[512];
    static ClCarryTab t;
    ClU64 tid[4];
    const ClU64 ids[2] = {0x1111222233334444ull, 0x5555666677778888ull};
    memset(rec, 0x44, sizeof rec);
    TcPut(rec, 0, 0x14);
    // header filler 0..39, group index at 40, section size at 44, count at 48, objects from 52
    TcPut(rec, 40, 9), TcPut(rec, 48, 2);
    int e = TcObj(rec, 52, ids[1], 12, 10, 4, -1);   // record order need not follow id order
    e = TcObj(rec, e, ids[0], 3, 0, 5, -1);
    TcPut(rec, 44, e - 48);
    const DWORD size = (DWORD)e + 20;
    assert(ClCarryBuild(rec, size, ids, 2, &t, tid) == 0 && t.n == 2 && t.groupOff == 40);
    assert(tid[0] == ids[1] && tid[1] == ids[0] && ClCarryRd(rec + t.off[0]) == 4 && ClCarryRd(rec + t.off[1]) == 5);
    assert(ClCarryRd(rec + t.off[0] + 4) == -1);
    {   // built table feeds the patch: old 4 -> 40, 5 -> 50, group 9 -> 70
        const int o[2] = {4, 5}, nw[2] = {40, 50};
        memcpy(keep, rec, sizeof rec);
        assert(ClCarryPatch(rec, size, &t, 70, o, nw, 2) == 0 && ClCarryRd(rec + 40) == 70 && ClCarryRd(rec + t.off[0]) == 40 && ClCarryRd(rec + t.off[1]) == 50);
        memcpy(rec, keep, sizeof rec);
    }
    assert(ClCarryBuild(rec, size, ids, 1, &t, tid) == -2);                    // count field 2 != 1 held: no section
    const ClU64 bad[2] = {ids[1], ids[0]};
    assert(ClCarryBuild(rec, size, bad, 2, &t, tid) == -1);                    // ids not ascending
    TcPut(rec, 44, e - 48 - 30);                                               // section ends inside object 2
    assert(ClCarryBuild(rec, size, ids, 2, &t, tid) == -3);
    TcPut(rec, 44, e - 48);
    memcpy(keep, rec, sizeof rec);
    TcPut(rec, 52 + 12, 6), TcPut(rec, 52 + 16, 0);                            // a second chain inside object 1's filler
    assert(ClCarryBuild(rec, size, ids, 2, &t, tid) == -4);
    memcpy(rec, keep, sizeof rec);
    TcPut(rec, 52 + 12 + 12, 7);                                             // object 1's chain broken: none left
    assert(ClCarryBuild(rec, size, ids, 2, &t, tid) == -4);
    memcpy(rec, keep, sizeof rec);
    assert(ClCarryBuild(rec, 23, ids, 2, &t, tid) == -1 && ClCarryBuild(NULL, size, ids, 2, &t, tid) == -1);
    // key table: handles out of order map back by handle; twice / out of range refused
    static u8 kt[128];
    static DWORD keys[16];
    memset(kt, 0, sizeof kt), kt[0] = 3, kt[2] = 1, TcPut(kt, 3, 2);
    TcPut(kt, 7, 0xAA), TcPut(kt, 11, 0xBB), TcPut(kt, 15, 0xC1), TcPut(kt, 19, 0xC2), kt[23] = 1;
    TcPut(kt, 25, 0xDD), TcPut(kt, 29, 0xEE), TcPut(kt, 33, 0xF1), TcPut(kt, 37, 0xF2), kt[41] = 0;
    TcPut(kt, 43, 1), kt[47] = 0;
    assert(ClCarryKeys(kt, 49, keys, 4) == 2 && keys[0] == 0xDD && keys[3] == 0xF2 && keys[4] == 0xAA && keys[7] == 0xC2);
    {   // the m-list marks local handles (I-827-4); an entry out of range refused
        u8 loc[4] = {9, 9, 9, 9};
        assert(ClCarryKeys(kt, 49, keys, 4, loc) == 2 && loc[0] == 1 && loc[1] == 0 && loc[2] == 9);
        kt[47] = 1, assert(ClCarryKeys(kt, 49, keys, 4, loc) == 2 && loc[0] == 0 && loc[1] == 1);
        kt[47] = 2, assert(ClCarryKeys(kt, 49, keys, 4, loc) == -3 && ClCarryKeys(kt, 49, keys, 4) == 2), kt[47] = 0;
    }
    assert(ClCarryKeys(kt, 48, keys, 4) == -2 && ClCarryKeys(kt, 49, keys, 1) == -1);
    kt[41] = 1, assert(ClCarryKeys(kt, 49, keys, 4) == -3);
    kt[41] = 2, assert(ClCarryKeys(kt, 49, keys, 4) == -3), kt[41] = 0;
    kt[0] = 2, assert(ClCarryKeys(kt, 49, keys, 4) == -1), kt[0] = 3;
    // resource from a package: stored plain, missing, too big for the buffer
    static u8 pk[256], outb[16];
    memset(pk, 0, sizeof pk), memcpy(pk, "DBPF", 4);
    DWORD* dw = (DWORD*)pk;
    dw[1] = 2, dw[9] = 1, dw[16] = 120;
    memcpy(pk + 100, "HELLOWORLD", 10);
    DWORD* q = (DWORD*)(pk + 120);
    q[0] = 0, q[1] = CL_T_OBJECTS, q[2] = 0, q[3] = 0, q[4] = 0x31, q[5] = 100, q[6] = 10 | 0x80000000, q[7] = 10, q[8] = 0x10000;
    dw[11] = 36;
    assert(ClCarryRes(pk, 156, CL_T_OBJECTS, 0x31, outb, 16) == 10 && !memcmp(outb, "HELLOWORLD", 10));
    assert(ClCarryRes(pk, 156, CL_T_OBJECTS, 0x32, outb, 16) == -1 && ClCarryRes(pk, 156, CL_T_OBJECTS, 0x31, outb, 9) == -2);
    q[8] = 0x10005, assert(ClCarryRes(pk, 156, CL_T_OBJECTS, 0x31, outb, 16) == -3);   // unknown packing
    q[8] = 0x1FFFF, assert(ClCarryRes(pk, 156, CL_T_OBJECTS, 0x31, outb, 16) == -3);   // RefPack flag on plain bytes
}
// a record with real object headers (V-827-5): u64 id, 0xA, nComp, type ids, 3 u16 handles, then the bodies (script chain inside)
static int TcObjH(u8* r, int o, ClU64 id, int idx, bool script = true) {
    TcPut64(r, o, id), TcPut(r, o + 8, 0xA), TcPut(r, o + 12, 2), TcPut(r, o + 16, 0x11111111), TcPut(r, o + 20, script ? 0x23177498 : 0x22222222);
    memset(r + o + 24, 0, 6), o += 30;
    memset(r + o, 0x11, 3), o += 3;
    TcPut(r, o, 6), TcPut(r, o + 4, 4), memset(r + o + 8, 0x22, 4), r[o + 12] = 1, o += 13;
    TcPut(r, o, idx), TcPut(r, o + 4, -1);
    return o + 8;
}
static void TestClCarryWriter() {
    static u8 rec[400];
    static ClU64 ids[8], tid[8];
    static ClCarryTab t;
    const ClU64 A = 0x00000077000000AAull, B = 0x0000007700000055ull;
    memset(rec, 0x44, sizeof rec), TcPut(rec, 0, 0x14);
    int e = TcObjH(rec, 60, A, 300);
    e = TcObjH(rec, e, B, 301);
    TcPut(rec, 48, 0), TcPut(rec, 52, e - 56), TcPut(rec, 56, 2);  // group index 0 at 48, section size at 52, count at 56, objects from 60
    assert(ClCarryIds(rec, e + 8, ids, 8) == 2 && ids[0] == B && ids[1] == A);          // ascending
    assert(ClCarryBuild(rec, e + 8, ids, 2, &t, tid) == 0 && t.groupOff == 48 && tid[0] == A && ClCarryRd(rec + t.off[0]) == 300 && ClCarryRd(rec + t.off[1]) == 301);
    assert(ClCarryIds(rec, e + 8, ids, 1) == -3 && ClCarryIds(NULL, 99, ids, 8) == -1 && ClCarryIds(rec, 23, ids, 8) == -1 && ClCarryIds(rec, e + 8, ids, 0) == -1);
    TcPut(rec, 56, 3), assert(ClCarryIds(rec, e + 8, ids, 8) == -3);   // count says 3, two headers
    TcPut(rec, 56, 1), assert(ClCarryIds(rec, e + 8, ids, 8) == -3);   // a third (header-looking) run: refused
    TcPut(rec, 56, 0), assert(ClCarryIds(rec, e + 8, ids, 8) == -2);   // count 0: no section
    TcPut(rec, 56, 2), TcPut(rec, 52, e - 56 + 400), assert(ClCarryIds(rec, e + 8, ids, 8) == -2);  // section past the end
    TcPut(rec, 52, e - 56);
    {   // the second object without the script type, or nComp out of range: no header there
        u8 keep[400];
        memcpy(keep, rec, sizeof keep);
        TcPut(rec, 60 + 54 + 20, 0x22222222), assert(ClCarryIds(rec, e + 8, ids, 8) == -3);
        memcpy(rec, keep, sizeof keep), TcPut(rec, 60 + 54 + 12, 65), assert(ClCarryIds(rec, e + 8, ids, 8) == -3);
        memcpy(rec, keep, sizeof keep), TcPut(rec, 60 + 54 + 20, 0x23177498), TcPut(rec, 60 + 54 + 16, 0x23177498), assert(ClCarryIds(rec, e + 8, ids, 8) == -3);  // script type twice
        memcpy(rec, keep, sizeof keep), TcPut(rec, 60 + 54 + 12, 1), TcPut(rec, 60 + 54 + 16, 0x23177498), assert(ClCarryIds(rec, e + 8, ids, 8) == 2);           // nComp 1 is a header
        memcpy(rec, keep, sizeof keep), TcPut64(rec, 60 + 54, A), assert(ClCarryIds(rec, e + 8, ids, 8) == -4);                                                  // an id twice
        memcpy(rec, keep, sizeof keep);
    }
    // the thunk's plan: not marked or not prepared = EA's write; a failure after the pick = EA's write and the save marked failed
    assert(ClCarryWritePlan(false, true, true, 0) == 1 && ClCarryWritePlan(true, false, true, 0) == 1 && ClCarryWritePlan(true, true, true, 0) == 0);
    assert(ClCarryWritePlan(true, true, false, 0) == 2 && ClCarryWritePlan(true, true, true, -5) == 2 && ClCarryWritePlan(false, false, false, -1) == 1);
    {   // ops 7 / 8 on a lot: old indexes, the group, the end mark; new indexes set by object or 0x7FFFFFFF (group), negatives refused
        ClCarryLot c;
        int idx[4] = {300, -1, 0, 0};
        memset(&c, 0, sizeof c), c.tab.n = 2, c.oldIdx = idx, c.newIdx = idx + 2, c.oldGroup = 7, c.newGroup = -1;
        assert(ClCarryOld(&c, 0, false) == 300 && ClCarryOld(&c, 1, false) == -1 && ClCarryOld(&c, 2, false) == CL_CARRY_END && ClCarryOld(&c, -1, false) == CL_CARRY_END);
        assert(ClCarryOld(&c, 5, true) == 7 && ClCarryOld(NULL, 0, false) == CL_CARRY_END);
        assert(ClCarrySetNew(&c, 1, 0) == 1 && idx[3] == 0 && ClCarrySetNew(&c, 0x7FFFFFFF, 0) == 1 && c.newGroup == 0);
        assert(ClCarrySetNew(&c, 2, 5) == 0 && ClCarrySetNew(&c, 0, -1) == 0 && ClCarrySetNew(NULL, 0, 1) == 0 && idx[2] == 0);
    }
    {   // the emitter handle: a MonoMethod whose name (+0x10) is exactly CarryEmit
        static const char nm[] = "CarryEmit", other[] = "CarryEmitX";
        DWORD m[5] = {0, 0, 0, 0, (DWORD)(uintptr_t)nm};
        assert(ClCarryMethodIs((DWORD)(uintptr_t)m, "CarryEmit") && !ClCarryMethodIs(0, "CarryEmit"));
        m[4] = (DWORD)(uintptr_t)other, assert(!ClCarryMethodIs((DWORD)(uintptr_t)m, "CarryEmit"));
        m[4] = 0, assert(!ClCarryMethodIs((DWORD)(uintptr_t)m, "CarryEmit"));
    }
    {   // ready (op 0) answers 0 without the thunk or the emitter
        const int on = g_clCarryOn, sl = g_clSaveLoad, hk = g_clCarryHook;
        const DWORD em = g_clCarryEmit;
        const int ar = g_clCarryArmed;
        g_clCarryOn = 1, g_clSaveLoad = 1, g_clCarryHook = 0, g_clCarryEmit = 1, g_clCarryArmed = 1;
        assert(ClCarryPrepare(0x55) == 0);
        g_clCarryHook = 1, g_clCarryEmit = 0, assert(ClCarryPrepare(0x55) == 0);
        g_clCarryEmit = 1, g_clCarryArmed = 0, assert(ClCarryPrepare(0x55) == 0 && g_clCarryCur == NULL);  // not armed: never ready
        g_clCarryOn = on, g_clSaveLoad = sl, g_clCarryHook = hk, g_clCarryEmit = em, g_clCarryArmed = ar;
    }
}
static int g_clCarryFakeWrites;
static void __fastcall ClCarryFakeWrite(DWORD, DWORD, DWORD ctx, DWORD, DWORD) { g_clCarryFakeWrites++, CL_RB(ctx + 0x14) &= 1; }
static void TestClCarryFail() {  // a post-pick failure: EA's own write runs once and the save is marked failed (ctx+0x14 = 0)
    static DWORD vt[16], lot[0x60 / 4], ctx[8];
    static u8 rec[8];
    static ClCarryLot c;
    vt[0x28 / 4] = (DWORD)(uintptr_t)&ClCarryFakeWrite, lot[0] = (DWORD)(uintptr_t)vt, lot[0x48 / 4] = 0x1234, lot[0x4C / 4] = 0x56;
    const ClU64 id = 0x0000005600001234ull;
    c.id = id, c.rec = rec, c.size = 8, c.tab.n = 0;
    const int markN = g_clCarryMarkN, lotN = g_clCarryLotN, ft = g_clCarryFailTest;
    g_clCarryMark[0] = id, g_clCarryMarkN = 1, g_clCarryLot[0] = &c, g_clCarryLotN = 1, g_clCarryFailTest = 1;
    const ClLot set0 = g_clSet[0];
    const int setN = g_clSetN;
    g_clSet[0].id = id, g_clSetN = 1;
    ctx[0x14 / 4] = 1, g_clCarryFakeWrites = 0;
    ClCarryWrite((DWORD)(uintptr_t)lot, 0, (DWORD)(uintptr_t)ctx, 0, 0);
    assert(g_clCarryFakeWrites == 1 && (ctx[0x14 / 4] & 0xFF) == 0);
    g_clCarryMarkN = 0, ctx[0x14 / 4] = 1, ClCarryWrite((DWORD)(uintptr_t)lot, 0, (DWORD)(uintptr_t)ctx, 0, 0);  // not marked: EA's write, flag kept
    assert(g_clCarryFakeWrites == 2 && (ctx[0x14 / 4] & 0xFF) == 1);
    g_clCarryMarkN = 1, g_clSetN = 0, ctx[0x14 / 4] = 1, ClCarryWrite((DWORD)(uintptr_t)lot, 0, (DWORD)(uintptr_t)ctx, 0, 0);  // marked but paged in since (docs/1005 section 1): EA's write, flag kept
    assert(g_clCarryFakeWrites == 3 && (ctx[0x14 / 4] & 0xFF) == 1);
    g_clSet[0] = set0, g_clSetN = setN;
    g_clCarryMarkN = markN, g_clCarryLotN = lotN, g_clCarryFailTest = ft, g_clCarryCur = NULL;
}
static void TestClCarryFile() {  // ClCarryFileRes: header + index + the one resource read from saveload-source.nhd (temp root)
    wchar_t keep[MAX_PATH], tmp[MAX_PATH], path[MAX_PATH];
    wcscpy_s(keep, g_clRoot);
    if (!GetTempPathW(MAX_PATH, tmp)) return;
    _snwprintf_s(g_clRoot, MAX_PATH, _TRUNCATE, L"%sts3n-carry-%lu\\", tmp, GetCurrentProcessId());
    CreateDirectoryW(g_clRoot, NULL);
    static u8 f[200];
    memset(f, 0, sizeof f), memcpy(f, "DBPF", 4);
    DWORD* dw = (DWORD*)f;
    dw[1] = 2, dw[9] = 1, dw[16] = 101;
    memcpy(f + 96, "abcde", 5);
    DWORD* q = (DWORD*)(f + 101);
    *q++ = 0, *q++ = 0x4D1A5589, *q++ = 0, *q++ = 0x12, *q++ = 0x34, *q++ = 96, *q++ = 5 | 0x80000000, *q++ = 5, *q++ = 0x10000;
    dw[11] = 36;
    assert(ClSnapPath(path));
    HANDLE h = CreateFileW(path, GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, 0, NULL);
    DWORD put = 0;
    assert(h != INVALID_HANDLE_VALUE && WriteFile(h, f, 137, &put, NULL) && put == 137), CloseHandle(h);
    DWORD len = 0;
    u8* r = ClCarryFileRes(0x4D1A5589, 0x0000001200000034ull, &len);
    assert(r && len == 5 && !memcmp(r, "abcde", 5)), free(r);
    assert(!ClCarryFileRes(0x05ED1226, 0x0000001200000034ull, &len) && len == 0);  // absent resource
    DeleteFileW(path), RemoveDirectoryW(g_clRoot);
    assert(!ClCarryFileRes(0x4D1A5589, 0x0000001200000034ull, &len));  // no file
    wcscpy_s(g_clRoot, keep);
}
static void TestClCarry() {
    TestClCarryBuild();
    TestClCarryFile();
    TestClCarryFail();
    TestClCarryWriter();
    {   // Carry icall gate: needs both CarrySave and SaveLoad; mark / clear when on
        const int on = g_clCarryOn, sl = g_clSaveLoad;
        g_clCarryOn = 1, g_clSaveLoad = 0, assert(ClCarryImpl(3, 0) == -1);
        g_clCarryOn = 0, g_clSaveLoad = 1, assert(ClCarryImpl(3, 0) == -1);
        g_clCarryOn = 1, assert(ClCarryImpl(2, 0x77) == 1 && ClCarryImpl(2, 0x77) == 1 && g_clCarryMarkN == 1 && ClCarryImpl(3, 0) == 0 && g_clCarryMarkN == 0);
        g_clCarryOn = on, g_clSaveLoad = sl;
    }
    {   // group index 0 is a valid new index
        static ClCarryTab t0;
        u8 r[8] = {1, 0, 0, 0, 0, 0, 0, 0};
        t0.groupOff = 0, t0.n = 0;
        assert(ClCarryPatch(r, 8, &t0, 0, NULL, NULL, 0) == 0 && ClCarryRd(r) == 0);
        u8 r2[12] = {0, 0, 0, 0, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF};  // group 0; object script index 0, stack -1
        const int o0[1] = {0}, n0[1] = {5};
        t0.n = 1, t0.off[0] = 4;
        assert(ClCarryPatch(r2, 12, &t0, 0, o0, n0, 1) == 0 && ClCarryRd(r2 + 4) == 5);  // old script index 0 is patched too
        t0.n = 0;
    }
    static ClCarryTab t;
    u8 rec[64], keep[64];
    const int oldI[3] = {7, 9, 12}, newI[3] = {101, 102, 103};
    memset(rec, 0xAB, sizeof rec);
    t.groupOff = 4, t.n = 3, t.off[0] = 16, t.off[1] = 30, t.off[2] = 50;
    TcPut(rec, 4, 33);
    TcPut(rec, 16, 9), TcPut(rec, 20, -1), TcPut(rec, 30, 7), TcPut(rec, 34, -1), TcPut(rec, 50, -1), TcPut(rec, 54, -1);
    memcpy(keep, rec, sizeof rec);
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == 0);
    assert(ClCarryRd(rec + 4) == 77 && ClCarryRd(rec + 16) == 102 && ClCarryRd(rec + 30) == 101);
    assert(ClCarryRd(rec + 50) == -1);                                  // no script object: stays -1
    assert(ClCarryRd(rec + 20) == -1 && ClCarryRd(rec + 34) == -1);     // stack indexes unchanged
    for (int i = 0; i < 64; i++) if (i < 4 || (i >= 8 && i < 16) || (i >= 24 && i < 30) || (i >= 38 && i < 50) || i >= 58) assert(rec[i] == keep[i]);  // nothing else moves
    // refusals leave the record untouched
    memcpy(rec, keep, sizeof rec), TcPut(rec, 34, 5), memcpy(keep, rec, sizeof rec);
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -4 && !memcmp(rec, keep, sizeof rec));  // a task stack: page in
    TcPut(rec, 34, -1), memcpy(keep, rec, sizeof rec);
    TcPut(rec, 16, 12), memcpy(keep, rec, sizeof rec);
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 2) == -5 && !memcmp(rec, keep, sizeof rec));  // an old index not re-emitted
    assert(ClCarryPatch(rec, sizeof rec, &t, -1, oldI, newI, 3) == -6 && !memcmp(rec, keep, sizeof rec));  // no new group index
    assert(ClCarryPatch(rec, 57, &t, 77, oldI, newI, 3) == -2 && !memcmp(rec, keep, sizeof rec));          // last pair past the end
    assert(ClCarryPatch(rec, 58, &t, 77, oldI, newI, 3) == 0);                                              // exactly fits
    memcpy(rec, keep, sizeof rec), t.off[1] = 20;
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -3 && !memcmp(rec, keep, sizeof rec));  // pairs overlap
    t.off[1] = 30, t.off[0] = 2;
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -3);                                     // overlaps the group field
    t.off[0] = 16, t.groupOff = 61;
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -2);                                     // group past the end
    t.groupOff = 4, t.n = CL_CARRY_MAXOBJ + 1;
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -1 && ClCarryPatch(NULL, 64, &t, 77, oldI, newI, 3) == -1);
    t.n = 0;
    assert(ClCarryPatch(rec, sizeof rec, &t, 5, oldI, newI, 0) == 0 && ClCarryRd(rec + 4) == 5);           // a lot with no script objects
    assert(ClCarryFind(oldI, newI, 3, 12) == 103 && ClCarryFind(oldI, newI, 3, 8) == -1);
    assert(ClCarryRowT0(true, 0x1234) == 0x1234 && ClCarryRowT0(false, 0x1234) == 0);
    {   // the defer row's t0 column: written only for a carried row, read back exact; a row without it reads 0 (the load's clock)
        static char buf[1024];
        ClLot l[2] = {{0x55, 9, 0xC0FFEE, 3, 0}, {0x56, 4, 1, 0, CL_VACANT}};
        l[0].t0 = 0x00000ABC12345678ull;
        const int k = ClDeferFormat(buf, sizeof buf, 1, 2, l, 2);
        ClLot b[2];
        assert(k > 0 && ClParseList(buf, k, b, 2) == 2 && b[0].t0 == 0x00000ABC12345678ull && b[1].t0 == 0);
        assert(b[0].count == 9 && b[0].census == 0xC0FFEE && b[0].ext == 0 && b[0].gen == 0 && b[1].flags == CL_VACANT);
        assert(strstr(buf, "0000000000000056 4 00000001 0 2\n") != NULL);  // an uncarried row keeps the 5-column form
    }
}
