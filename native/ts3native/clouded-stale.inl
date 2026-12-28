// A save can go out without its list (CloudedSaveManifest.cs): the load then reads an older one, and lots clouded since would load
// empty or with an older page, and the next prune would delete the newer page. Page files are the evidence: one no list names,
// written after the list and no later than the loaded save, is this save's page.
struct ClStaleLot { ClU64 id; int found; DWORD gen; ClPageHdr h; bool proven; ULONGLONG t; };  // found: 1 restored, 2 kept only
static ClStaleLot g_clStale[CL_MAX];
static int g_clStaleN;
static ULONGLONG g_clStaleList, g_clStaleSave;
// g_clStaleAll: clouded.cpp, beside g_clKeepAll
static int ClStaleObjsReal(ClU64 id) {
    const DWORD lot = ClFindLot(id);
    return lot ? ClLotObjects(lot) : -1;
}
static int (*g_clStaleObjs)(ClU64) = ClStaleObjsReal;  // selftest: no world
static void ClStaleSeen(const wchar_t* page, ClU64 id, DWORD gen) {
    const ULONGLONG t = ClPageTime(page);
    const bool ours = t > g_clStaleList && (!g_clStaleSave || t <= g_clStaleSave);
    if (!ours && !g_clStaleAll) return;  // normal load: a page of an unsaved session, pruned as before
    wchar_t f[MAX_PATH];
    _snwprintf_s(f, MAX_PATH, _TRUNCATE, L"%s.keep", page);
    if (!ClKeepMarked(page) && !ClWriteAll(f, "", 0)) g_clKeepAll = true, Log("clouded: ERROR keep mark not written (error %lu): no page is pruned until the game quits", GetLastError());
    if (!ours) return;
    int i = 0;
    while (i < g_clStaleN && g_clStale[i].id != id) i++;
    if (i == g_clStaleN) {
        if (i >= CL_MAX) return;
        g_clStale[g_clStaleN++] = ClStaleLot{id};
    }
    ClStaleLot& s = g_clStale[i];
    // the last write before the save is that save's: a higher generation written earlier is another session's (Save As, a quit)
    if (s.gen && (t < s.t || (t == s.t && gen <= s.gen))) return;
    s.gen = gen, s.t = t, s.proven = false;
    _snwprintf_s(f, MAX_PATH, _TRUNCATE, L"%s.hdr", page);
    DWORD hn = 0, pn = 0;
    u8* h = ClReadAll(f, &hn);
    u8* p = h ? ClReadAll(page, &pn) : NULL;
    if (!ClPageCheck(h, hn, p, pn, id, gen, g_clGuid, ClWorldHash(), ClStamp())) {
        memcpy(&s.h, h, sizeof s.h);
        s.proven = g_clStaleList && g_clStaleSave && s.h.simTicks <= g_clTicks;  // no list: no lower bound, never restored
    }
    free(h), free(p);
}
// listT: write time of the list read (0 = none); saveT: of the loaded save (0 = not known); stale: the list may not be this save's
static void ClStaleScan(const wchar_t* dir, ULONGLONG listT, ULONGLONG saveT, bool stale) {
    g_clStaleN = 0, g_clStaleList = listT, g_clStaleSave = saveT, g_clStaleAll = stale;
    DWORD hash = 0;
    ClPruneRun(dir, g_clSet, g_clSetN, false, &hash, ClStaleSeen);
    for (int i = 0; i < g_clStaleN; i++) {
        ClStaleLot& s = g_clStale[i];
        const int c = g_clStaleObjs(s.id), at = ClFind(g_clSet, g_clSetN, s.id);
        const bool older = at < 0 || !(g_clSet[at].flags & CL_PAGED) || g_clSet[at].gen < s.gen;
        const bool deferred = at >= 0 && (g_clSet[at].defer & CL_SLDEF);
        s.found = 0;
        // shortcut: a lot that kept some objects (keep row) is not empty and is only told about, its page stays for a by-hand repair
        if (c == 0 && s.proven && older && !deferred && !ClBad(dir, s.id) && (at >= 0 || g_clSetN < CL_MAX)) {  // a bad page is kept, told, never loaded
            ClLot row = {s.id, s.h.objectCount, s.h.censusHash, 0, ClPageRowFlags(false), 0, 0, s.gen};
            row.seal = s.h.headerCrc;  // the row now names this write
            if (at >= 0) g_clSet[at] = row, g_clGen++;
            else ClSetAdd(row);
            ClHistAdd(s.id, s.gen, s.h.pkgCrc);
            s.found = 1;
        } else if (older && (c == 0 || (s.proven && c > 0 && (DWORD)c < s.h.objectCount)))
            s.found = 2;
        if (s.found) Log("clouded: stale list: lot=0x%016I64X gen=%lu %s (objects=%d)", s.id, s.gen, s.found == 1 ? "restored from its page" : "page kept, not restored", c);
    }
    if (!stale && !g_clStaleN) return;
    wchar_t pat[MAX_PATH];
    _snwprintf_s(pat, MAX_PATH, _TRUNCATE, L"%s\\page.*.keep", dir);
    WIN32_FIND_DATAW d;
    const HANDLE h = FindFirstFileW(pat, &d);
    int kept = 0;
    if (h != INVALID_HANDLE_VALUE) {
        do kept++;
        while (FindNextFileW(h, &d));
        FindClose(h);
    }
    Log("clouded: stale list: kept pages=%d", kept);  // no cap
}
// `rows`: what the list just written really names. A kept page's mark goes once its lot's row is at that very page, or at a newer
// one after this session restored that page into the set (a later session knows no restore: kept). A newer page's object count is
// no proof it holds the old content (older save clouded again, a refurnished lot only told "may be missing").
// shortcut: a lot never clouded again, or whose kept page was never restored, keeps that page for good.
static bool ClStaleRestored(ClU64 id, DWORD gen) {
    for (int i = 0; i < g_clStaleN; i++)
        if (g_clStale[i].id == id) return g_clStale[i].found == 1 && g_clStale[i].gen == gen;
    return false;
}
static void ClStaleRelease(const wchar_t* dir, const ClLot* rows, int n) {
    wchar_t pat[MAX_PATH], f[MAX_PATH];
    _snwprintf_s(pat, MAX_PATH, _TRUNCATE, L"%s\\page.*.keep", dir);
    WIN32_FIND_DATAW d;
    const HANDLE h = FindFirstFileW(pat, &d);
    if (h == INVALID_HANDLE_VALUE) return;
    do {
        ClU64 id = 0;
        DWORD gen = 0;
        if (swscanf_s(d.cFileName, L"page.%16I64x.%8lx.pkg.keep", &id, &gen) != 2) continue;
        const int at = ClFind(rows, n, id);
        if (at < 0 || !(rows[at].flags & CL_PAGED) || rows[at].gen < gen) continue;
        if (rows[at].gen > gen && !ClStaleRestored(id, gen)) continue;
        _snwprintf_s(f, MAX_PATH, _TRUNCATE, L"%s\\%s", dir, d.cFileName);
        DeleteFileW(f);
    } while (FindNextFileW(h, &d));
    FindClose(h);
}
static int ClStaleOf(ClU64 id) {
    for (int i = 0; i < g_clStaleN; i++)
        if (g_clStale[i].id == id) return g_clStale[i].found;
    return 0;
}
