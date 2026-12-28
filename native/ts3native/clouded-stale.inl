// A save can go out without its list (CloudedSaveManifest.cs): the load then reads an older one, and lots clouded since would load
// empty or with an older page, and the next prune would delete the newer page. Page files are the evidence: one no list names,
// written after the list and no later than the loaded save, is this save's page.
struct ClStaleLot { ClU64 id; int found; DWORD gen; ClPageHdr h; bool proven; };  // found: 1 restored, 2 kept only
static ClStaleLot g_clStale[CL_MAX];
static int g_clStaleN;
static ULONGLONG g_clStaleList, g_clStaleSave;
static bool g_clStaleAll;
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
    if (gen <= s.gen) return;  // the highest generation is the latest state
    s.gen = gen, s.proven = false;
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
        if (c == 0 && s.proven && older && !deferred && (at >= 0 || g_clSetN < CL_MAX)) {
            const ClLot row = {s.id, s.h.objectCount, s.h.censusHash, 0, ClPageRowFlags(false), 0, 0, s.gen};
            if (at >= 0) g_clSet[at] = row, g_clGen++;
            else ClSetAdd(row);
            ClHistAdd(s.id, s.gen, s.h.pkgCrc);
            s.found = 1;
        } else if (older && (c == 0 || (s.proven && c > 0 && (DWORD)c < s.h.objectCount)))
            s.found = 2;
        if (s.found) Log("clouded: stale list: lot=0x%016I64X gen=%lu %s (objects=%d)", s.id, s.gen, s.found == 1 ? "restored from its page" : "page kept, not restored", c);
    }
}
static int ClStaleOf(ClU64 id) {
    for (int i = 0; i < g_clStaleN; i++)
        if (g_clStale[i].id == id) return g_clStale[i].found;
    return 0;
}
