// A save can go out without its list (CloudedSaveManifest.cs): the load then reads an older one, and lots clouded since would load
// empty or with an older page, and the next prune would delete the newer page. Page files are the evidence: one no list names,
// written after the list and no later than the loaded save, is this save's page.
struct ClStaleLot { ClU64 id; int found; DWORD gen; ClPageHdr h; bool proven; ULONGLONG t; bool damaged; DWORD badGen; };  // found: 1 restored, 2 kept only, 3 older than the newest
static ClStaleLot g_clStale[CL_MAX];
static int g_clStaleN;
static ULONGLONG g_clStaleList, g_clStaleSave;
static int g_clStaleWait;  // ms a whole scan may still wait for locked files
// "<page>.older" (the row's stamp, then the clocks of the saves that hold this older row): the row's page is not the newest, its
// page-in runs the older-page duplicate filter. A sibling save has another clock. Every later save of this session is added.
static ClU64 g_clStaleTicks;  // the loaded save's clock: what names its list
static void ClOlderName(const wchar_t* dir, ClU64 id, DWORD gen, wchar_t* f) {
    wchar_t name[40];
    ClPageName(name, 40, id, gen);
    _snwprintf_s(f, MAX_PATH, _TRUNCATE, L"%s\\%s.older", dir, name);
}
#define CL_OLDER_N 17  // the stamp + 16 clocks. shortcut: past 16 the oldest save's clock drops out, never the loaded one's
static int ClOlderRead(const wchar_t* f, DWORD seal, ClU64* v) {  // values read; 0: none, or another write's
    DWORD n = 0, err = 0;
    u8* b = ClReadAll(f, &n, &err);
    int k = b && n >= 16 && n <= CL_OLDER_N * 8 && !(n % 8) && *(const ClU64*)b == seal ? (int)(n / 8) : 0;
    if (k) memcpy(v, b, n);
    free(b);
    return k;
}
// whether the save with clock `ticks` holds this older row; `add`: from now on the save with that clock does too
static bool ClOlderAt(const wchar_t* dir, const ClLot& r, ClU64 ticks, ClU64 add) {
    wchar_t f[MAX_PATH];
    ClOlderName(dir, r.id, r.gen, f);
    ClU64 v[CL_OLDER_N] = {r.seal};
    int k = ClOlderRead(f, r.seal, v), i = 1;
    while (i < k && v[i] != ticks) i++;
    const bool held = i < k;
    if (!add || (!held && ticks)) return held;
    for (i = 1; i < k; i++)
        if (v[i] == add) return held;
    if (!k) k = 1;
    if (k == CL_OLDER_N) {
        int drop = 1;
        while (drop < k - 1 && v[drop] == ticks) drop++;
        memmove(v + drop, v + drop + 1, (--k - drop) * sizeof *v);
    }
    v[k++] = add;
    if (!ClWriteAll(f, v, k * sizeof *v)) Log("clouded: ERROR older mark not written lot=0x%016I64X (error %lu): moved objects may load twice", r.id, GetLastError());
    return held;
}
static bool ClOlderRow(const ClLot& r) {
    wchar_t dir[MAX_PATH];
    return ClDir(dir) && ClOlderAt(dir, r, g_clStaleTicks, 0);
}
static void ClOlderCarry(const wchar_t* dir, const ClLot* rows, int n) {  // a save was written with `rows`
    if (!g_clStaleTicks) return;  // no loaded save: nothing is known to be older
    for (int i = 0; i < n; i++)
        if (rows[i].flags & CL_PAGED) ClOlderAt(dir, rows[i], g_clStaleTicks, g_clTicks);
}
// g_clStaleAll: clouded.cpp, beside g_clKeepAll
static int ClStaleObjsReal(ClU64 id) {
    const DWORD lot = ClFindLot(id);
    return lot ? ClLotObjects(lot) : -1;
}
static int (*g_clStaleObjs)(ClU64) = ClStaleObjsReal;  // selftest: no world
static void ClStaleSeen(const wchar_t* page, ClU64 id, DWORD gen) {
    wchar_t use[MAX_PATH];  // the file a load would read: the page, or its second copy
    ClCopyName(page, use);
    // "<page>.retry": a load found this page locked; it holds that load's list time and save time, so a later load of that save
    // still takes the page as its own. shortcut: the save written anew no longer matches; the page stays, kept
    wchar_t again[MAX_PATH];
    _snwprintf_s(again, MAX_PATH, _TRUNCATE, L"%s.retry", page);
    ULONGLONG lo = g_clStaleList;
    bool mine = false;  // the mark is this save's
    {
        DWORD n = 0, err = 0;
        u8* b = ClReadAll(again, &n, &err);
        const ULONGLONG* m = (const ULONGLONG*)b;
        mine = b && n == 2 * sizeof *m && g_clStaleSave && m[1] == g_clStaleSave;
        if (mine && m[0] < lo) lo = m[0];
        free(b);
    }
    auto in = [lo](ULONGLONG t) { return t > lo && (!g_clStaleSave || t <= g_clStaleSave); };
    const bool ours = in(ClPageTime(page)) || in(ClPageTime(use));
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
    ClCopyJob cj = ClCopyOf(page, id, gen, g_clGuid, ClWorldHash(), ClStamp());
    u8 *h = NULL, *p = NULL;
    DWORD pn;
    const char* why;
    for (;;) {  // the two reads alone say damaged or locked: a queued copy job (another lot's) says nothing about this one
        DWORD pe = 0, oe = 0, ce = 0;
        free(h), free(p);
        wcscpy_s(use, page);
        why = ClPairRead(page, cj, &h, &p, &pn, &pe);
        if (why && g_clCopyOn) {
            ClCopyJob c = cj;
            ClCopyName(page, f);
            u8* own = ClPageHdrRead(page, &oe);
            u8* seal = own ? NULL : ClPageHdrRead(f);
            c.seal = own || seal ? ((const ClPageHdr*)(own ? own : seal))->headerCrc : 0;
            u8 *ch, *cp;
            DWORD cn;
            const char* bad = ClPairRead(f, c, &ch, &cp, &cn, &ce);
            if (!bad) bad = ClCopyProof(own, ch, c.seal);
            if (!bad) free(h), free(p), h = ch, p = cp, why = NULL, wcscpy_s(use, f);
            else free(ch), free(cp);
            free(own), free(seal);
        }
        if (!why || !(ClLocked(pe) || ClLocked(oe) || ClLocked(ce))) break;
        why = CL_COPY_BUSY;
        if (g_clStaleWait <= 0) break;
        Sleep(50), g_clStaleWait -= 50;
    }
    const ULONGLONG mark[2] = {lo, g_clStaleSave};
    if (why != CL_COPY_BUSY) {
        if (mine) DeleteFileW(again);  // another save's mark waits for that save
    } else if (!ClWriteAll(again, mark, sizeof mark)) Log("clouded: ERROR retry mark not written lot=0x%016I64X gen=%lu (error %lu)", id, gen, GetLastError());
    const ULONGLONG at = ClPageTime(use), t = at ? at : ClPageTime((ClCopyName(page, f), f));
    // busy may be good: it holds its place. Another build's or world's page is not damaged: kept and told, nothing gives way to it
    const bool damaged = why && why != CL_COPY_BUSY && !strstr(why, "another game");
    if (damaged && gen > s.badGen) s.badGen = gen;
    // a damaged page never displaces a readable one, and gives way to it: the older good page is restored
    // else the last write before the save is that save's: a higher generation written earlier is another session's (Save As, a quit)
    if (!s.gen || (damaged == s.damaged ? t > s.t || (t == s.t && gen > s.gen) : s.damaged)) {
        s.gen = gen, s.t = t, s.damaged = damaged, s.proven = false;
        if (!why) {
            memcpy(&s.h, h, sizeof s.h);
            s.proven = lo && g_clStaleSave && in(t) && s.h.simTicks <= g_clTicks;  // no list: no lower bound, never restored
        }
    }
    free(h), free(p);
}
// listT: write time of the list read (0 = none); saveT: of the loaded save (0 = not known); stale: the list may not be this save's
static void ClStaleScan(const wchar_t* dir, ULONGLONG listT, ULONGLONG saveT, bool stale) {
    g_clStaleN = 0, g_clStaleList = listT, g_clStaleSave = saveT, g_clStaleAll = stale, g_clStaleWait = 250;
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
        // the lot loads a page behind a damaged newer one: this restore's, or the one the list already names
        const int now = ClFind(g_clSet, g_clSetN, s.id);
        const bool behind = now >= 0 && (g_clSet[now].flags & CL_PAGED) && !deferred && g_clSet[now].gen < s.badGen;
        if (behind && (s.found == 1 || (s.damaged && c == 0))) {
            ClOlderAt(dir, g_clSet[now], 0, g_clStaleTicks);
            s.found = 3;
        }
        if (s.found) Log("clouded: stale list: lot=0x%016I64X gen=%lu %s (objects=%d)", s.id, s.gen, s.found == 1 ? "restored from its page" : s.found == 3 ? "restored from an older page, the newest is damaged" : "page kept, not restored", c);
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
        if (g_clStale[i].id == id) return (g_clStale[i].found == 1 || g_clStale[i].found == 3) && !g_clStale[i].damaged && g_clStale[i].gen == gen;  // a damaged page stays for a by-hand repair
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
