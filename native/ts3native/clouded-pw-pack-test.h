// TestPwPack: the own page writer's packer (clouded-pw-pack.inl, docs/handoff/pw-wp2-1231.md). Included by clouded-test.h after
// clouded-offload-test.h (TcoPut, TcoPage, TcoHas), run by TestClouded after TestClOffload (the worker thread exists there).
// Jobs run on this thread through g_pwPost, except the last one, which goes to the real worker.
static const ClU64 TPW_ID = 0x31, TPW_IDS[3] = {11, 22, 33};
static const DWORD TPW_LEN[3] = {300, 200000, 70001};  // the last two span several write chunks
static wchar_t g_tpwDir[MAX_PATH];
static CoJob* g_tpwQ;
static int g_tpwAtStep, g_tpwDo, g_tpwSteps, g_tpwWrites, g_tpwFailAt, g_tpwShort, g_tpwAllocFail;
static uint32_t g_tpwTake;
enum { TPW_NONE, TPW_FAULT, TPW_CANCEL, TPW_FLIP, TPW_GROW, TPW_CUT, TPW_PRUNE };
static void TpwName(wchar_t* out, DWORD gen, const wchar_t* ext) {
    wchar_t n[40];
    ClPageName(n, 40, TPW_ID, gen);
    _snwprintf_s(out, MAX_PATH, _TRUNCATE, L"%s\\%s%s", g_tpwDir, n, ext);
}
static bool TpwHas(DWORD gen, const wchar_t* ext) {
    wchar_t p[MAX_PATH];
    TpwName(p, gen, ext);
    return TcoHas(p);
}
static const char* TpwCheck(DWORD gen) {
    wchar_t page[MAX_PATH], hdr[MAX_PATH];
    TpwName(page, gen, L""), TpwName(hdr, gen, L".hdr");
    DWORD hn = 0, pn = 0;
    u8 *h = ClReadAll(hdr, &hn), *p = ClReadAll(page, &pn);
    const char* why = ClPageCheck(h, hn, p, pn, TPW_ID, gen, 0x77, 0xAB, 0x52DEC247);
    free(h), free(p);
    return why;
}
static bool TpwNone(DWORD gen) {  // no file of this generation at all, .tmp included
    for (const wchar_t* e : {L"", L".ids", L".hdr", L".tmp", L".ids.tmp", L".hdr.tmp"})
        if (TpwHas(gen, e)) return false;
    return true;
}
static void TpwWipe() {
    wchar_t pat[MAX_PATH], f[MAX_PATH];
    _snwprintf_s(pat, MAX_PATH, _TRUNCATE, L"%s\\*", g_tpwDir);
    WIN32_FIND_DATAW d;
    HANDLE h = FindFirstFileW(pat, &d);
    if (h == INVALID_HANDLE_VALUE) return;
    do {
        _snwprintf_s(f, MAX_PATH, _TRUNCATE, L"%s\\%s", g_tpwDir, d.cFileName);
        DeleteFileW(f);
    } while (FindNextFileW(h, &d));
    FindClose(h);
}
static int TpwPrune(const ClLot* live, int n) {
    DWORD hash = 0;
    return ClPruneRun(g_tpwDir, live, n, true, &hash);
}
static void TpwAt(int step) {
    g_tpwSteps++;
    // a kill at any step: the old page is good, the new one is whole or no page
    assert(!TpwCheck(3));
    if (step < 11) assert(TpwCheck(4));
    else assert(!TpwCheck(4));
    if (step != g_tpwAtStep) return;
    wchar_t tmp[MAX_PATH];
    TpwName(tmp, 4, step / 4 == 0 ? L".tmp" : step / 4 == 1 ? L".ids.tmp" : L".hdr.tmp");
    if (g_tpwDo == TPW_FAULT) RaiseException(0xE0000001, 0, 0, NULL);
    else if (g_tpwDo == TPW_CANCEL) PwPackCancel(g_tpwTake);
    else if (g_tpwDo != TPW_NONE) {
        DWORD n = 0;
        u8* p = ClReadAll(tmp, &n);
        assert(p && n > 8);
        u8* q = (u8*)calloc(1, n + 1);
        memcpy(q, p, n);
        if (g_tpwDo == TPW_FLIP) q[n - 1] ^= 1;
        TcoPut(tmp, q, g_tpwDo == TPW_GROW ? n + 1 : g_tpwDo == TPW_CUT ? n - 1 : n);
        free(p), free(q);
    }
}
static void TpwPruneAt(int step) {
    if (step == g_tpwAtStep) assert(TpwPrune(NULL, 0) > 0 && TpwHas(4, L""));
}
static BOOL WINAPI TpwWrite(HANDLE h, LPCVOID p, DWORD n, LPDWORD put, LPOVERLAPPED o) {
    if (g_tpwWrites++ != g_tpwFailAt) return WriteFile(h, p, n, put, o);
    if (g_tpwShort) return WriteFile(h, p, n - 1, put, o);
    return *put = 0, SetLastError(ERROR_DISK_FULL), FALSE;
}
static void* TpwAlloc(size_t n) { return g_tpwAllocFail && !--g_tpwAllocFail ? NULL : malloc(n); }
static void TpwQueue(CoJob* j) { assert(!g_tpwQ), g_tpwQ = j; }
static void TpwRun() {
    assert(g_tpwQ);
    CoRun(g_tpwQ), free(g_tpwQ), g_tpwQ = NULL;
}
static u8 TpwByte(int res, DWORD i) { return (u8)(i * 7 + res * 41 + (i >> 8)); }
static PwJob TpwJob(uint32_t take, DWORD gen) {
    PwJob j = {};
    j.take = take, j.lotId = TPW_ID, j.gen = gen, j.n = 3;
    const uint32_t type[3] = {CL_T_SCRIPT, CL_T_OBJECTS, 0x05ED1226}, group[3] = {0, 0, 0xF0B54D};
    const uint64_t inst[3] = {1, TPW_ID, TPW_ID};
    for (int i = 0; i < 3; i++) {
        u8* p = (u8*)malloc(TPW_LEN[i]);
        for (DWORD k = 0; k < TPW_LEN[i]; k++) p[k] = TpwByte(i, k);
        j.res[i] = p, j.len[i] = TPW_LEN[i], j.type[i] = type[i], j.group[i] = group[i], j.inst[i] = inst[i];
    }
    return j;
}
static void TpwFree(PwJob* j) {
    for (int i = 0; i < 3; i++) free((void*)j->res[i]), j->res[i] = NULL;
}
static PwMeta TpwMeta() { return {g_tpwDir, 0x77, 5, 0xAB, 0x52DEC247, 40, 9, TPW_IDS, 3}; }
static bool TpwAsk(const PwJob& j) {
    const PwMeta m = TpwMeta();
    return PwPackMeta(&j, &m);
}
static void TpwPost(uint32_t take, DWORD gen) {
    PwJob j = TpwJob(take, gen);
    g_tpwTake = take;
    assert(TpwAsk(j) && PwPackPost(&j));
}
static int TpwPoll(uint32_t take) {
    uint32_t crc = 0, bytes = 0;
    return PwPackPoll(take, &crc, &bytes);
}
static bool TpwAllFree() {
    for (const PwSlot& s : g_pw)
        if (s.state != PW_FREE && s.state != PW_FAILED) return false;
    return true;
}
// one take of gen 4 next to the good gen 3, with whatever the hooks were told to break
static int TpwBreak(uint32_t take, int step, int what) {
    g_tpwAtStep = step, g_tpwDo = what, g_tpwSteps = 0, g_tpwWrites = 0;
    TpwPost(take, 4);
    TpwRun();
    g_tpwAtStep = -1, g_tpwDo = TPW_NONE, g_tpwFailAt = -1, g_tpwShort = 0;
    return TpwPoll(take);
}
static void TpwFailed(uint32_t take) {  // nothing of the take is left, the old page is good, the number works again after a cancel
    assert(TpwNone(4) && !TpwCheck(3));
    PwPackCancel(take);
    assert(TpwAllFree() && TpwPoll(take) == PW_E_NONE);
}
// selftest --pwrepack <out dir> <lot hex> {<type> <group> <inst> <resource file>}: packs a real page's unpacked resources, for a
// record by record compare outside (no EA bytes in the repo). Returns 0 when the page is written and passes ClPageCheck.
static int TestPwRepack(int argc, char** argv) {
    if (argc < 8 || (argc - 4) % 4 || (argc - 4) / 4 > 8) return 2;
    MultiByteToWideChar(CP_ACP, 0, argv[2], -1, g_tpwDir, MAX_PATH);
    PwJob j = {};
    j.take = 1, j.gen = 1, j.lotId = _strtoui64(argv[3], NULL, 16);
    for (int a = 4; a < argc; a += 4, j.n++) {
        wchar_t f[MAX_PATH];
        MultiByteToWideChar(CP_ACP, 0, argv[a + 3], -1, f, MAX_PATH);
        DWORD n = 0;
        j.res[j.n] = ClReadAll(f, &n), j.len[j.n] = n;
        j.type[j.n] = strtoul(argv[a], NULL, 16), j.group[j.n] = strtoul(argv[a + 1], NULL, 16), j.inst[j.n] = _strtoui64(argv[a + 2], NULL, 16);
    }
    const PwMeta m = {g_tpwDir, 0x77, 5, 0xAB, 0x52DEC247, 0, 0, NULL, 0};
    g_coThread = (HANDLE)1, g_pwPost = TpwQueue;  // no worker in this process: the job runs here
    ClLot row = {};
    if (!PwPackMeta(&j, &m) || !PwPackPost(&j)) return puts("pwrepack refused"), 1;
    TpwRun();
    const bool ok = TpwPoll(1) == 1 && PwPackRow(1, true, &row);
    wchar_t page[MAX_PATH], hdr[MAX_PATH];
    wchar_t n[40];
    ClPageName(n, 40, j.lotId, 1);
    _snwprintf_s(page, MAX_PATH, _TRUNCATE, L"%s\\%s", g_tpwDir, n), _snwprintf_s(hdr, MAX_PATH, _TRUNCATE, L"%s.hdr", page);
    DWORD hn = 0, pn = 0;
    u8 *h = ClReadAll(hdr, &hn), *p = ClReadAll(page, &pn);
    const char* why = ClPageCheck(h, hn, p, pn, j.lotId, 1, 0x77, 0xAB, 0x52DEC247);
    printf("pwrepack %s\n", !ok ? "failed" : why ? why : "ok");
    return ok && !why ? 0 : 1;
}
// Shadow takes: EA's page and temp of gen 4 lie where a normal take would make its own, and must stay byte for byte
static wchar_t g_tpwOwn[MAX_PATH], g_tpwCopy[MAX_PATH];
static ULONGLONG g_tpwFree;
static int g_tpwCancelAt;
static ULONGLONG TpwDisk(const wchar_t*) { return g_tpwFree; }
static void TpwCancelAt(int step) {
    if (step == g_tpwCancelAt) PwPackCancel(g_tpwTake);
}
static bool TpwIs(const wchar_t* path, const char* want) {
    DWORD n = 0;
    u8* p = ClReadAll(path, &n);
    const bool ok = p && n == strlen(want) && !memcmp(p, want, n);
    free(p);
    return ok;
}
static bool TpwEaKept() {
    wchar_t page[MAX_PATH], temp[MAX_PATH];
    TpwName(page, 4, L""), TpwName(temp, 4, L".temp");
    return TpwIs(page, "EA's page") && TpwIs(temp, "EA's temp");
}
// armed, opened and named as a shadow take is, with our temp written (the session's part)
static void TpwShadow() {
    assert(ClMarkImpl(28, 0, 100, 0, 0, 0) == (int)PW_SHADOW_ARMED && !PwShadowOpen(TPW_ID) && g_pwShadowGen == 4);
    memset(&g_pwEa, 0, sizeof g_pwEa);
    g_pwEa.id = TPW_ID, g_pwEa.gen = 4;
    PwEaNames(g_tpwDir, TPW_ID, 4);
    wchar_t page[MAX_PATH], temp[MAX_PATH];
    TpwName(page, 4, L""), TpwName(temp, 4, L".temp");
    assert(!_wcsicmp(g_pwEa.eaPage, page));
    assert(_wcsicmp(g_pwEa.page, page) && !wcsncmp(g_pwEa.page, g_pwPairDir, wcslen(g_pwPairDir)));
    assert(_wcsicmp(g_pwEa.temp, temp) && !wcsncmp(g_pwEa.temp, g_pwPairDir, wcslen(g_pwPairDir)));
    wcscpy_s(g_tpwOwn, g_pwEa.page), PwPairName(g_tpwCopy, g_pwPairDir, TPW_ID, 4, L"ea");
    TcoPut(g_pwEa.temp, "ours", 4);
}
static void TpwShadowPost(uint32_t take) {
    TpwShadow();
    PwJob j = TpwJob(take, 4);
    PwMeta m = TpwMeta();
    m.dir = g_pwPairDir, m.ea = g_pwEa.eaPage;
    g_tpwTake = take;
    assert(PwPackMeta(&j, &m) && PwPackPost(&j));
}
static bool TpwNoPair() {
    wchar_t tmp[2][MAX_PATH];
    _snwprintf_s(tmp[0], MAX_PATH, _TRUNCATE, L"%s.tmp", g_tpwOwn), _snwprintf_s(tmp[1], MAX_PATH, _TRUNCATE, L"%s.tmp", g_tpwCopy);
    return !TcoHas(g_tpwOwn) && !TcoHas(g_tpwCopy) && !TcoHas(tmp[0]) && !TcoHas(tmp[1]);
}
static void TpwShadowEnd(uint32_t take) {  // what the session does after its pack job: only our temp goes
    PwPackCancel(take);
    PwEaPkgClose(NULL);
    assert(!TcoHas(g_pwEa.temp) && TpwEaKept() && TpwAllFree());
}
// F1: beside a posted shadow job the lot writer starts for another lot, and the job's poll still finds it
static void TpwShadowBeside(uint32_t take) {
    TpwShadowPost(take);
    const bool live0 = g_clLive;
    const DWORD pp0 = CL_WM_PP;
    g_clLive = true, CL_WM_PP = 0;  // no world: -2 is the refusal right after the one-session gate (-1)
    g_pwNatDrop = false, g_pwSess = {};
    g_pwSess.ea.poll = PwEaPoll, g_pwSess.ea.cancel = PwEaCancel, g_pwSess.ea.discard = PwEaDiscard;
    g_pwSess.take = take, g_pwSess.sealed = true, g_pwSess.stage = 2;
    assert(ClOutBeginImpl(TPW_ID + 1) == -1);  // the temp is complete but the job is not posted
    g_pwSess.stage = 3;
    const wchar_t ea0 = g_pwEa.eaPage[0];
    g_pwEa.eaPage[0] = 0, assert(ClOutBeginImpl(TPW_ID + 1) == -1), g_pwEa.eaPage[0] = ea0;  // a normal take's job
    assert(ClOutBeginImpl(TPW_ID + 1) == -2 && g_pwSess.stage == 3 && g_pwSess.take == take);
    PwNat t = {};
    t.phase = 3;
    assert(PwNatSeal(&g_pwSess, &t) == kPwNatMore);
    TpwRun();
    assert(PwNatSeal(&g_pwSess, &t) == 0 && !g_pwSess.stage && !PwNatOpenNow());
    g_clLive = live0, CL_WM_PP = pp0, g_pwSess = {};
}
static void TestPwShadow() {
    static ClLot set0;
    const int setN = g_clSetN;
    set0 = g_clSet[0];
    memset(&g_clSet[0], 0, sizeof g_clSet[0]), g_clSet[0].id = TPW_ID, g_clSet[0].gen = 4, g_clSetN = 1;
    _snwprintf_s(g_pwPairDir, MAX_PATH, _TRUNCATE, L"%s\\pwpairs", g_tpwDir), CreateDirectoryW(g_pwPairDir, NULL);
    g_pwFree = TpwDisk, g_tpwFree = PW_PAIR_FLOOR, g_pwPairs = 0, g_pwShadowMax = 0, g_pwAt = TpwCancelAt, g_tpwCancelAt = -1;
    wchar_t page[MAX_PATH], temp[MAX_PATH], hdr[MAX_PATH];
    TpwName(page, 4, L""), TpwName(temp, 4, L".temp");
    TcoPut(page, "EA's page", 9), TcoPut(temp, "EA's temp", 9);
    wchar_t eaHdr[MAX_PATH];  // EA's header and the row that names it
    TpwName(eaHdr, 4, L".hdr");
    ClPageHdr eh = {};
    eh.lotId = TPW_ID, eh.generation = 4, eh.pkgLength = 9, eh.pkgCrc = ClCrc32((const u8*)"EA's page", 9);
    ClHdrSeal(&eh);
    TcoPut(eaHdr, &eh, sizeof eh);
    g_clSet[0].seal = eh.headerCrc;

    TpwShadowPost(70), TpwRun();  // success
    uint32_t crc = 0, bytes = 0;
    DWORD n = 0;
    assert(PwPackPoll(70, &crc, &bytes) == 1 && g_pwPairs == 1 && TpwIs(g_tpwCopy, "EA's page"));
    u8* p = ClReadAll(g_tpwOwn, &n);
    assert(p && n == bytes && ClCrc32(p, n) == crc);
    free(p);
    ClLot row = {};
    _snwprintf_s(hdr, MAX_PATH, _TRUNCATE, L"%s.hdr", g_tpwOwn);
    assert(!TcoHas(hdr));
    static const ClPageHdr blank = {};
    TcoPut(hdr, &blank, sizeof blank);  // all a row looks for is there
    assert(!PwPackRow(70, false, &row) && !row.id);
    DeleteFileW(hdr);
    TpwShadowEnd(70);
    assert(TcoHas(g_tpwOwn) && TpwIs(g_tpwCopy, "EA's page"));  // the cancel deleted nothing
    DeleteFileW(g_tpwOwn), DeleteFileW(g_tpwCopy);

    TpwShadowPost(71), PwPackCancel(71), TpwRun();  // cancel while queued
    TpwShadowEnd(71);
    assert(TpwNoPair());
    for (int step : {0, 1, 3, 4}) {  // cancel while the package is written, and between the copy and its rename
        g_tpwCancelAt = step;
        TpwShadowPost(72), TpwRun();
        g_tpwCancelAt = -1;
        TpwShadowEnd(72);
        assert(TpwNoPair());
    }
    g_tpwWrites = 0, g_tpwFailAt = 0;  // failed write
    TpwShadowPost(73), TpwRun();
    g_tpwFailAt = -1;
    assert(TpwPoll(73) == PW_E_WRITE && TpwNoPair());
    TpwShadowEnd(73);
    HANDLE h = CreateFileW(page, GENERIC_READ, 0, NULL, OPEN_EXISTING, 0, NULL);  // failed copy: EA's page is held
    assert(h != INVALID_HANDLE_VALUE);
    g_heldSpent = 0;
    TpwShadowPost(74), TpwRun();
    CloseHandle(h);
    assert(TpwPoll(74) == PW_E_OPEN && TpwNoPair());
    TpwShadowEnd(74);
    g_heldSpent = 0;
    // a writer that has EA's page open does not stop the copy
    h = CreateFileW(page, GENERIC_WRITE | DELETE, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_EXISTING, 0, NULL);
    assert(h != INVALID_HANDLE_VALUE);
    TpwShadowPost(77), TpwRun();
    CloseHandle(h);
    assert(TpwPoll(77) == 1 && TpwIs(g_tpwCopy, "EA's page"));
    TpwShadowEnd(77);
    DeleteFileW(g_tpwOwn), DeleteFileW(g_tpwCopy);
    // mismatch with EA's row: other bytes, shorter, longer, another row. Neither file of the pair is left
    const char* const bad[] = {"EA's pagX", "EA's pag", "EA's page!", "EA's page"};
    for (int i = 0; i < 4; i++) {
        TpwShadow();  // only to have the names; the page changes after it
        PwEaPkgClose(NULL);
        TcoPut(page, bad[i], (DWORD)strlen(bad[i]));
        if (i == 3) g_clSet[0].seal = eh.headerCrc + 1;
        TpwShadow();
        PwJob j = TpwJob(78, 4);
        PwMeta m = TpwMeta();
        m.dir = g_pwPairDir, m.ea = g_pwEa.eaPage, g_tpwTake = 78;
        assert(PwPackMeta(&j, &m) && PwPackPost(&j));
        TpwRun();
        assert(TpwPoll(78) == PW_E_DIFF && TpwNoPair());
        TcoPut(page, "EA's page", 9), g_clSet[0].seal = eh.headerCrc;
        TpwShadowEnd(78);
    }
    TpwShadow(), TcoPut(g_tpwCopy, "old pair", 8);  // failed rename: an old copy is never replaced
    g_heldSpent = 0;
    TpwShadowPost(75), TpwRun();
    assert(TpwPoll(75) == PW_E_RENAME && !TcoHas(g_tpwOwn) && TpwIs(g_tpwCopy, "old pair"));
    TpwShadowEnd(75);
    DeleteFileW(g_tpwCopy);

    g_pwPairs = 0;
    TpwShadowBeside(76);
    assert(g_pwPairs == 1 && TpwIs(g_tpwCopy, "EA's page") && TcoHas(g_tpwOwn));
    TpwShadowEnd(76);
    DeleteFileW(g_tpwOwn), DeleteFileW(g_tpwCopy);

    wchar_t first[2][MAX_PATH];  // the same lot and gen in two sessions: two pairs
    const DWORD stamp0 = g_pwStamp;
    g_pwPairs = 0;
    for (int session = 0; session < 2; session++) {
        g_pwStamp = 1 + session;
        TpwShadowPost(79), TpwRun();
        assert(TpwPoll(79) == 1);
        TpwShadowEnd(79);
        if (!session) wcscpy_s(first[0], g_tpwOwn), wcscpy_s(first[1], g_tpwCopy);
    }
    assert(g_pwPairs == 2 && TcoHas(first[0]) && TcoHas(first[1]) && TcoHas(g_tpwOwn) && TcoHas(g_tpwCopy));
    assert(_wcsicmp(first[0], g_tpwOwn) && _wcsicmp(first[1], g_tpwCopy));
    DeleteFileW(first[0]), DeleteFileW(first[1]), DeleteFileW(g_tpwOwn), DeleteFileW(g_tpwCopy);
    g_pwStamp = stamp0;

    for (int forget = 0; forget < 2; forget++) {  // abort and forget: the session's own clean-up
        TpwShadow();
        g_pwSess = {};
        g_pwSess.ea.discard = PwEaDiscard, g_pwSess.sealed = true;
        if (forget) PwNatForget(TPW_ID);
        else g_pwSess.ea.step[0] = {PwEaPkg, PwEaPkgClose}, g_pwSess.depth = 1, PwNatAbort();
        assert(!TcoHas(g_pwEa.temp) && TpwEaKept());
        g_pwSess = {};
    }

    g_pwPairs = 2;  // the limits
    g_pwShadowMax = 3, assert(!PwShadowOpen(TPW_ID));
    g_pwShadowMax = 2, assert(PwShadowOpen(TPW_ID) == kPwNatShadowStop && !g_pwShadowGen);
    g_pwShadowMax = 3, g_tpwFree = PW_PAIR_FLOOR - 1, assert(PwShadowOpen(TPW_ID) == kPwNatShadowStop);
    g_tpwFree = PW_PAIR_FLOOR, g_clSetN = 0, g_pwShadowMax = 3, assert(PwShadowOpen(TPW_ID) == kPwNatShadowRow);
    g_clSetN = 1;
    assert(!g_pwShadowMax && !PwShadowOpen(TPW_ID) && !g_pwShadowGen);  // every open used up its arm
    memset(&g_pwEa, 0, sizeof g_pwEa);  // unarmed: EA's names as before
    PwEaNames(g_tpwDir, TPW_ID, 4);
    assert(!_wcsicmp(g_pwEa.page, page) && !_wcsicmp(g_pwEa.temp, temp) && !g_pwEa.eaPage[0]);

    memset(&g_pwEa, 0, sizeof g_pwEa);
    DeleteFileW(page), DeleteFileW(temp), DeleteFileW(eaHdr);
    RemoveDirectoryW(g_pwPairDir), g_pwPairDir[0] = 0;
    g_pwFree = PwDiskFree, g_pwPairs = 0, g_pwAt = TpwAt, g_clSet[0] = set0, g_clSetN = setN, g_heldSpent = 0;
}
static void TestPwPack() {
    assert(CoStart());  // a no-op after TestClOffload; EA 1.69 and --pwpack start it here
    GetTempPathW(MAX_PATH, g_tpwDir);
    wchar_t t[40];
    _snwprintf_s(t, 40, _TRUNCATE, L"ts3pw-%lu", GetCurrentProcessId()), wcscat_s(g_tpwDir, t), CreateDirectoryW(g_tpwDir, NULL);
    TpwWipe(), TcoPage(g_tpwDir, TPW_ID, 3, 0x33);
    const bool keepAll0 = g_clKeepAll;
    g_clKeepAll = false;
    CoDrain("test"), CoPoll();
    assert(!g_coPruneLeft && TpwAllFree());
    g_pwPost = TpwQueue, g_pwAt = TpwAt, g_pwWrite = TpwWrite, g_pwAlloc = TpwAlloc;
    g_tpwAtStep = -1, g_tpwDo = TPW_NONE, g_tpwFailAt = -1;
    wchar_t page[MAX_PATH], hdr[MAX_PATH], ids[MAX_PATH], tmp[MAX_PATH];
    TpwName(page, 4, L""), TpwName(hdr, 4, L".hdr"), TpwName(ids, 4, L".ids"), TpwName(tmp, 4, L".tmp");

    {  // round trip
        TpwPost(1, 4);
        assert(TpwPoll(1) == 0 && PwPruneHeld(page));
        g_tpwSteps = 0, TpwRun();
        assert(g_tpwSteps == 12 && TpwPoll(1) == 1 && !TpwCheck(4) && !TpwHas(4, L".tmp"));
        uint32_t crc = 0, bytes = 0;
        DWORD pn = 0, in = 0;
        assert(PwPackPoll(1, &crc, &bytes) == 1);
        u8 *p = ClReadAll(page, &pn), *d = ClReadAll(ids, &in);
        assert(p && pn == bytes && ClCrc32(p, pn) == crc && *(DWORD*)(p + 36) == 3);
        const PwJob want = TpwJob(1, 4);
        for (int i = 0; i < 3; i++) {
            DWORD size = 0, loc[3] = {};
            assert(ClDbpf(p, pn, want.type[i], want.inst[i], &size, loc) == 3 && size == TPW_LEN[i] && loc[1] == TPW_LEN[i] && !loc[2]);
            assert(!memcmp(p + loc[0], want.res[i], TPW_LEN[i]));
        }
        const ClIdsHdr* h = (const ClIdsHdr*)d;
        assert(d && in == sizeof *h + sizeof TPW_IDS && h->magic == CL_IDS_MAGIC && h->count == 3 && h->lotId == TPW_ID && h->gen == 4 && h->pkgCrc == crc);
        assert(h->idsCrc == ClCrc32(d + sizeof *h, sizeof TPW_IDS) && h->headerCrc == ClCrc32(d, offsetof(ClIdsHdr, headerCrc)) && !memcmp(d + sizeof *h, TPW_IDS, sizeof TPW_IDS));
        free(p), free(d);
        ClLot row = {};
        assert(PwPackRow(1, true, &row) && row.id == TPW_ID && row.gen == 4 && row.count == 40 && row.census == 9 && row.flags == ClPageRowFlags(true) && row.seal);
        PwPackCancel(1);  // after the swap: the page stays
        assert(!TpwCheck(4) && TpwHas(4, L".ids") && TpwAllFree() && !PwPruneHeld(page));
        TpwFree((PwJob*)&want);
        DeleteFileW(page), DeleteFileW(hdr), DeleteFileW(ids);
    }
    {  // refusals: PwPackMeta keeps nothing, a refused post leaves the buffers with the caller
        PwJob j = TpwJob(2, 4);
        const PwMeta m0 = TpwMeta();
        PwMeta m = m0;
        j.take = 0, assert(!TpwAsk(j)), j.take = 2;
        j.gen = 0, assert(!TpwAsk(j)), j.gen = 4;
        m.dir = L"", assert(!PwPackMeta(&j, &m)), m = m0;
        m.idsN = CL_IDS_MAX + 1, assert(!PwPackMeta(&j, &m)), m = m0;
        m.ids = NULL, assert(!PwPackMeta(&j, &m)), m = m0;
        g_tpwAllocFail = 1, assert(!TpwAsk(j) && TpwAllFree());
        assert(!PwPackPost(&j));  // no meta
        assert(TpwAsk(j));
        PwJob k = j;
        assert(!TpwAsk(k));  // the take twice
        k.take = 3, assert(!TpwAsk(k));  // the page twice
        const HANDLE thread = g_coThread;
        g_coThread = NULL, assert(!PwPackPost(&j)), g_coThread = thread;
        k = j, k.n = 0, assert(!PwPackPost(&k));
        k = j, k.n = 9, assert(!PwPackPost(&k));
        k = j, k.len[2] = 0, assert(!PwPackPost(&k));
        k = j, k.res[2] = NULL, assert(!PwPackPost(&k));
        k = j, k.res[2] = k.res[1], assert(!PwPackPost(&k));
        k = j, k.type[2] = k.type[1], k.group[2] = k.group[1], assert(!PwPackPost(&k));
        k = j, k.type[0] = 7, assert(!PwPackPost(&k));  // no script resource
        k = j, k.type[1] = 7, assert(!PwPackPost(&k));  // no object resource
        k = j, k.len[2] = PW_PAGE_MAX - 96 - 4 - 3 * 32 - TPW_LEN[0] - TPW_LEN[1], assert(!PwPackPost(&k));  // the first size too large
        k = j, k.gen = 5, assert(!PwPackPost(&k));
        g_tpwAllocFail = 1, assert(!PwPackPost(&j));
        assert(!g_tpwQ && TpwPoll(2) == PW_E_NONE);
        for (int i = 0; i < 3; i++)
            for (DWORD b = 0; b < TPW_LEN[i]; b += 997) assert(j.res[i][b] == TpwByte(i, b));
        assert(PwPackPost(&j));  // the same buffers are still good
        TpwRun();
        assert(TpwPoll(2) == 1);
        PwPackCancel(2);
        assert(TpwNone(4) && TpwAllFree());
        for (uint32_t i = 0; i < 4; i++) {
            PwJob s = {};
            s.take = 10 + i, s.lotId = TPW_ID, s.gen = 20 + i;
            assert(TpwAsk(s));
        }
        PwJob s = {};
        s.take = 14, s.lotId = TPW_ID, s.gen = 24;
        assert(!TpwAsk(s));  // four slots
        for (uint32_t i = 0; i < 4; i++) PwPackCancel(10 + i);
        assert(TpwAllFree());
    }
    for (int step = 0; step < 12; step++) {  // a fault and a cancel at every step
        assert(TpwBreak(30, step, TPW_FAULT) == PW_E_FAULT);
        TpwFailed(30);
        assert(TpwBreak(31, step, TPW_CANCEL) == PW_E_NONE && g_tpwSteps >= step + 1);
        TpwFailed(31);
    }
    for (int w = 0;; w++) {  // a full disk and a short write at every write call
        g_tpwFailAt = w;
        const int rc = TpwBreak(32, -1, TPW_NONE);
        if (rc == 1) {
            assert(w > 8);
            PwPackCancel(32);
            break;
        }
        assert(rc == PW_E_WRITE);
        TpwFailed(32);
        g_tpwFailAt = w, g_tpwShort = 1;
        assert(TpwBreak(32, -1, TPW_NONE) == PW_E_WRITE);
        TpwFailed(32);
    }
    for (int f = 0; f < 3; f++)  // bytes changed, added or lost before the read-back
        for (int what : {TPW_FLIP, TPW_GROW, TPW_CUT}) {
            assert(TpwBreak(33, f * 4 + 1, what) == PW_E_DIFF);
            TpwFailed(33);
        }
    {  // the .pkg is there already: not touched
        TcoPut(page, "mine", 4);
        g_pwAt = NULL;
        assert(TpwBreak(34, -1, TPW_NONE) == PW_E_EXISTS);
        DWORD n = 0;
        u8* p = ClReadAll(page, &n);
        assert(p && n == 4 && !memcmp(p, "mine", 4));
        free(p), DeleteFileW(page);
        TpwFailed(34);
        // a .tmp another process holds
        HANDLE h = CreateFileW(tmp, GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, 0, NULL);
        assert(h != INVALID_HANDLE_VALUE);
        g_heldSpent = 0;
        assert(TpwBreak(35, -1, TPW_NONE) == PW_E_OPEN && !TpwHas(4, L""));
        CloseHandle(h), DeleteFileW(tmp);
        TpwFailed(35);
        // an .hdr that cannot be replaced: the .pkg and .ids of the take go, the other file stays
        TcoPut(hdr, "held", 4);
        h = CreateFileW(hdr, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
        g_heldSpent = 0;
        assert(TpwBreak(36, -1, TPW_NONE) == PW_E_RENAME && !TpwHas(4, L"") && !TpwHas(4, L".ids") && !TpwHas(4, L".hdr.tmp") && TpwHas(4, L".hdr"));
        CloseHandle(h), DeleteFileW(hdr);
        TpwFailed(36);
        g_heldSpent = 0;
        g_pwAt = TpwAt;
    }
    {  // cancel while queued and after done; a row is refused when the files are not as written
        TpwPost(40, 4);
        PwPackCancel(40);
        assert(TpwPoll(40) == PW_E_NONE && PwPruneHeld(page));
        wchar_t next[MAX_PATH];  // EA's fallback begins while the cancelled job still runs: another name, no wait
        assert(ClOutName(next, g_tpwDir, TPW_ID, 4) == 5 && _wcsicmp(next, page));
        TpwRun();
        assert(TpwNone(4) && TpwAllFree());
        assert(ClOutName(next, g_tpwDir, TPW_ID, 4) == 4 && !_wcsicmp(next, page));  // released
        ClLot row = {}, zero = {};
        TpwPost(41, 4);
        assert(!PwPackRow(41, false, &row));  // not run yet
        TpwRun();
        assert(ClOutName(next, g_tpwDir, TPW_ID, 4) == 5);  // done, not collected: held too
        PwPackCancel(41);
        assert(ClOutName(next, g_tpwDir, TPW_ID, 4) == 4);
        assert(TpwNone(4) && TpwAllFree() && !PwPackRow(41, false, &row) && !PwPruneHeld(page));
        TpwPost(42, 4), TpwRun();
        DeleteFileW(hdr);
        assert(!PwPackRow(42, false, &row) && !memcmp(&row, &zero, sizeof row));
        PwPackCancel(42);
        assert(TpwNone(4) && TpwAllFree());
        TpwPost(43, 4), TpwRun();
        TcoPut(page, "short", 5);
        assert(!PwPackRow(43, false, &row) && !memcmp(&row, &zero, sizeof row));
        PwPackCancel(43);
        assert(TpwNone(4) && TpwAllFree());
    }
    {  // prune
        ClLot old = {};
        old.id = TPW_ID, old.gen = 3, old.flags = CL_PAGED;
        TcoPage(g_tpwDir, TPW_ID, 2, 0x22);
        TcoPage(g_tpwDir, TPW_ID, 1, 0x11);
        g_tpwAtStep = 3, g_tpwDo = TPW_PRUNE, g_tpwSteps = 0;  // the .pkg is in place, no .ids, no .hdr: a prune with no rows
        g_pwAt = TpwPruneAt;
        TpwPost(50, 4), TpwRun();
        g_tpwAtStep = -1, g_tpwDo = TPW_NONE, g_pwAt = TpwAt;
        assert(TpwPoll(50) == 1 && !TpwHas(1, L"") && !TpwHas(2, L""));  // older unnamed pages still go
        TcoPage(g_tpwDir, TPW_ID, 3, 0x33), TcoPage(g_tpwDir, TPW_ID, 2, 0x22);
        assert(TpwPrune(&old, 1) == 1 && !TpwHas(2, L"") && TpwHas(3, L"") && !TpwCheck(4));  // done, not swapped: held
        g_coPruneLeft = 2;  // two prunes posted before the swap, with the old rows
        ClLot row = {};
        assert(PwPackRow(50, false, &row) && PwPruneHeld(page));
        PwPackCancel(50);
        assert(TpwPrune(&old, 1) == 0 && !TpwCheck(4));
        PwPruneRan();
        assert(g_coPruneLeft == 1 && PwPruneHeld(page) && TpwPrune(&old, 1) == 0);
        PwJob again = {};
        again.take = 51, again.lotId = TPW_ID, again.gen = 4;
        assert(!TpwAsk(again));  // the page is still held
        PwPruneRan();
        assert(!g_coPruneLeft && !PwPruneHeld(page) && TpwAllFree());
        assert(TpwPrune(&row, 1) == 1 && !TpwHas(3, L"") && !TpwCheck(4));  // the new row is published: the old page goes
        assert(TpwPrune(NULL, 0) == 1 && !TpwHas(4, L""));                  // and nothing holds the new one by itself
        TpwWipe(), TcoPage(g_tpwDir, TPW_ID, 3, 0x33);
    }
    TestPwShadow();
    {  // the real worker
        g_pwPost = CoPost;
        TpwPost(60, 4);
        assert(CoDrain("test") && TpwPoll(60) == 1 && !TpwCheck(4));
        PwPackCancel(60);
        assert(TpwNone(4) && TpwAllFree());
    }
    g_pwPost = CoPost, g_pwAt = NULL, g_pwWrite = WriteFile, g_pwAlloc = malloc, g_clKeepAll = keepAll0, g_heldSpent = 0;
    TpwWipe(), RemoveDirectoryW(g_tpwDir);
    puts("selftest pwpack ok (round trip, refusals, fault and cancel at 12 steps, write failures, read-back, locks, row, prune hold, shadow, worker)");
}
