// lot-page-copy-1228 [Clouded] PageCopy=1 (default 1): a second, verified copy of each re-cloud page (copy.<id>.<gen>.pkg + .hdr),
// written on a pool thread. A page is immutable per generation, so the copy is exact: when the page fails its check the page-in
// loads the copy (no lost progress, no stale ids) and the damaged page stays. Included by clouded.cpp before ClPruneRun.
static int g_clCopyOn = 1;
static ClU64 g_clCopyCap = 1024ull << 20;  // per world folder; over it no new copy is written (nothing is ever deleted for room)
static volatile LONG g_clCopyFull;         // "over the cap" logged
struct ClCopyJob {
    ClU64 id, guid;
    DWORD gen, world, stamp;
    wchar_t page[MAX_PATH];
};
static ClCopyJob ClCopyOf(const wchar_t* page, ClU64 id, DWORD gen, ClU64 guid, DWORD world, DWORD stamp) {
    ClCopyJob j = {id, guid, gen, world, stamp};
    wcscpy_s(j.page, page);
    return j;
}
static void ClCopyName(const wchar_t* page, wchar_t* out) {  // ...\page.X -> ...\copy.X (out[MAX_PATH])
    wcscpy_s(out, MAX_PATH, page);
    wchar_t* s = wcsrchr(out, L'\\');
    memcpy(s ? s + 1 : out, L"copy", 4 * sizeof(wchar_t));
}
// NULL = file and file.hdr are this job's page; *h / *p are the bytes read (the caller frees both)
static const char* ClPairRead(const wchar_t* file, const ClCopyJob& j, u8** h, u8** p, DWORD* pn) {
    wchar_t hdr[MAX_PATH];
    DWORD hn = 0;
    *pn = 0;
    _snwprintf_s(hdr, MAX_PATH, _TRUNCATE, L"%s.hdr", file);
    *h = ClReadAll(hdr, &hn);
    *p = *h ? ClReadAll(file, pn) : NULL;
    return ClPageCheck(*h, hn, *p, *pn, j.id, j.gen, j.guid, j.world, j.stamp);
}
static const char* ClPairCheck(const wchar_t* file, const ClCopyJob& j) {
    u8 *h, *p;
    DWORD pn;
    const char* why = ClPairRead(file, j, &h, &p, &pn);
    free(h), free(p);
    return why;
}
static ClU64 ClCopyBytes(const wchar_t* page) {  // bytes of all page copies in the page's folder
    wchar_t pat[MAX_PATH];
    wcscpy_s(pat, page);
    wchar_t* s = wcsrchr(pat, L'\\');
    if (!s) return 0;
    wcscpy_s(s + 1, MAX_PATH - (s + 1 - pat), L"copy.*.pkg");
    ClU64 n = 0;
    WIN32_FIND_DATAW d;
    HANDLE f = FindFirstFileW(pat, &d);
    if (f == INVALID_HANDLE_VALUE) return 0;
    do n += ((ClU64)d.nFileSizeHigh << 32) | d.nFileSizeLow;
    while (FindNextFileW(f, &d));
    FindClose(f);
    return n;
}
// 1 written and read back, 0 the copy is already good, -1 the page itself is not, -2 over the cap, -3 write or read-back failed.
// A good copy is never overwritten. shortcut: a prune between the read and the write leaves an orphan copy (bytes only)
static int ClCopyMake(const ClCopyJob& j) {
    wchar_t copy[MAX_PATH], hdr[MAX_PATH];
    ClCopyName(j.page, copy);
    if (!ClPairCheck(copy, j)) return 0;
    u8 *h, *p;
    DWORD pn;
    int rc = -1;
    if (!ClPairRead(j.page, j, &h, &p, &pn)) {
        _snwprintf_s(hdr, MAX_PATH, _TRUNCATE, L"%s.hdr", copy);
        if (ClCopyBytes(j.page) + pn > g_clCopyCap) rc = -2;
        else rc = ClWriteAll(copy, p, pn, true) && ClWriteAll(hdr, h, sizeof(ClPageHdr), true) && !ClPairCheck(copy, j) ? 1 : -3;
    }
    free(h), free(p);
    return rc;
}
static DWORD WINAPI ClCopyRun(void* arg) {
    ClCopyJob* j = (ClCopyJob*)arg;
    const int rc = ClCopyMake(*j);
    if (rc == -1 || rc == -3) Log("clouded: recloud page-copy not written lot=0x%016I64X gen=%lu: %s", j->id, j->gen, rc == -1 ? "the page fails its check" : "write or read-back failed");
    if (rc == -2 && !InterlockedExchange(&g_clCopyFull, 1)) Log("clouded: recloud page-copy cap %I64u MB reached: no new copies", g_clCopyCap >> 20);
    free(j);
    return 0;
}
static void ClCopyPost(const ClCopyJob& j) {  // never a wait: the sim thread only queues it
    if (!g_clCopyOn) return;
    ClCopyJob* c = (ClCopyJob*)malloc(sizeof j);
    if (!c) return;
    *c = j;
    if (!QueueUserWorkItem(ClCopyRun, c, WT_EXECUTEDEFAULT)) free(c);
}
// the page check's verdict `why` -> the file to load: a good page gets its copy queued (pages written earlier too); a bad one is
// read from the copy when that passes, `page` then names the copy. The damaged page is hard-linked aside so a prune keeps its bytes
static const char* ClPageOrCopy(const char* why, const ClCopyJob& j, wchar_t* page) {
    if (!g_clCopyOn) return why;
    if (!why) return ClCopyPost(j), why;
    wchar_t copy[MAX_PATH], keep[MAX_PATH];
    ClCopyName(j.page, copy);
    const char* bad = ClPairCheck(copy, j);
    if (bad) {
        Log("clouded: recloud page-copy unusable lot=0x%016I64X gen=%lu: %s (page: %s)", j.id, j.gen, bad, why);
        return why;
    }
    _snwprintf_s(keep, MAX_PATH, _TRUNCATE, L"%s.damaged", j.page);
    CreateHardLinkW(keep, j.page, NULL);
    Log("clouded: recloud page-copy used lot=0x%016I64X gen=%lu: page %s; damaged file kept", j.id, j.gen, why);
    wcscpy_s(page, MAX_PATH, copy);
    return NULL;
}
