// [Clouded] Offload (docs/395): clouding file work on one worker thread, off the sim thread. Included by clouded.cpp.
// The worker makes plain Win32 file calls on our own files under lw\clouded\ (and the save-load .nhd copy): no EA engine call,
// no Mono object, no managed allocation. Managed clouding work cannot move: EA's Boehm GC has no allocation lock and scans only
// the collecting thread's stack (docs/120 §1.1, verified), so a managed worker would need the whole [MonoThread] machinery.
// Every decision still runs on the sim thread with the same inputs; the worker does what follows a decision:
//   flush     FlushFileBuffers of every clouded file write (ClWriteAll, the re-cloud page rename) instead of the sync flush
//             and write-through rename (the [SaveWrite] deferred-flush pattern, savewrite.cpp FlushMain)
//   snap      the save-load .nhd snapshot copy (docs/370 §10.3); a deferred page-in drains first
//   prune     the re-cloud page prune after a manifest write (the live rows are copied at the post)
//   check     the page file check (header + CRC, ClPageCheck) ahead of the page-in; the page-in takes the worker's verdict when
//             both files still have the size and write time the worker read (pages are immutable, docs/370 §75)
//   prefetch  ts3fixes' preload asks for a check of a lot it is about to page in (CloudedNative.Prefetch, ic version 10): the
//             worker's read warms the OS file cache for EA's synchronous ReadFile at the page-in (docs/08 §2.2)
// Order: one FIFO worker. The sim thread drains (waits until the worker is idle) before a step whose files a pending job
// touches: world open / quit, native save, a page-out while a prune is pending, a deferred page-in while a snapshot is pending.
// Results are applied on the sim thread only (CoPoll / CoDrain), in post order.
// Verify ([Clouded] OffloadVerify=1): both paths run and are compared, "cloudoff verify ok|diff kind=<k> ...".
// Exit: a job cut by ExitProcess loses nothing a later session needs (a flush: the OS writes its cache anyway; a prune: orphan
// pages go at the next save; a check: a cache only; a snapshot: removed at world quit, taken again at the next save load).
enum { CO_FLUSH = 1, CO_SNAP, CO_PRUNE, CO_CHECK };
struct CoJob {
    CoJob* next;
    int kind;
    wchar_t a[MAX_PATH], b[MAX_PATH];  // flush: path; snap: from, to; prune: dir; check: page, hdr
    u8* bytes;                         // flush (verify): the bytes written; prune: the live rows (ClLot)
    DWORD n;                           // bytes / rows
    ClU64 id, size, time, guid;        // check: lot, game; snap: the load's pin of the source; flush (verify): size / time after the write
    DWORD gen, world, stamp;           // check inputs
    int dryN;                          // prune (verify): the sim thread's dry run
    DWORD dryHash;
    void (*apply)(CoJob*);             // snap: sim-thread side (clouded.cpp ClSnapApply)
    // worker results
    int ok;                            // 1 done / 0 failed / -99 fault
    int ver;                           // verify: 0 not run, 1 equal, 2 differs, 3 skipped (the file changed since)
    const char* why;                   // check: ClPageCheck's verdict
    ClU64 r[6];                        // snap: s0, cs, ct, pin; check: hdr size, hdr time, page size, page time, bytes read, stable
    DWORD crcA, crcB, us, cnt, hash;   // snap verify CRCs; worker us; prune count / name hash
    DWORD ph;                          // flush: FNV of the path (g_coFlushPath)
};
struct CoVerdict { ClU64 id, guid, hs, ht, ps, pt; DWORD gen, world, stamp; const char* why; };
struct CoStats {
    LONG flushes, flushFails, snaps, snapFails, prunes, pruneDeleted, checks, checkStale, hits, misses, prefetches, waits, verOk, verDiff, verSkip, faults;
    ClU64 snapBytes, checkBytes, workerUs, waitUs;
};
static int g_coOn, g_coFlush, g_coSnap, g_coPrune, g_coCheck, g_coPrefetch, g_coVerify;
static CRITICAL_SECTION g_coCs;
static CoJob *g_coHead, *g_coTail, *g_coDoneHead, *g_coDoneTail;
static HANDLE g_coWake, g_coIdle;  // g_coThread: clouded.cpp (ClReadAll reads it)
static volatile LONG g_coSnapLeft, g_coPruneLeft;  // posted and not yet run by the worker
static CoStats g_coSt;                              // sim thread only (CoApply)
static CoVerdict g_coVer[CL_MAX];
static int g_coVerN;
static ClU64 g_coPend[CL_MAX];  // check jobs in flight (lot ids), sim thread only
static int g_coPendN;
static ClU64 g_coFlushIds[CL_MAX];  // lots whose page file has a flush in flight (until applied), sim thread only
static int g_coFlushIdN;
static DWORD g_coFlushPath[CL_MAX];  // FNV of the paths with a flush in flight (until applied), sim thread only
static int g_coFlushPathN;

static const wchar_t* g_coPageFor;  // ClOutWriteImpl: the page path whose flush it posts now, and its lot
static ClU64 g_coPageId;
static bool CoFlushOn() { return g_coThread && g_coFlush; }
static bool CoSnapOn() { return g_coThread && g_coSnap; }
static DWORD CoCrcStep(DWORD c, const u8* p, size_t n) {  // ClCrc32 in steps: c starts 0xFFFFFFFF, the result is ~c
    for (size_t i = 0; i < n; i++) c = (c >> 8) ^ g_clCrcTab[(c ^ p[i]) & 0xFF];
    return c;
}
static bool CoCrcFile(const wchar_t* path, DWORD* crc, ClU64* bytes) {  // streams any size (ClReadAll stops at 16 MB)
    HANDLE f = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_EXISTING, FILE_FLAG_SEQUENTIAL_SCAN, NULL);
    if (f == INVALID_HANDLE_VALUE) return false;
    static u8 buf[1 << 16];  // worker only
    DWORD c = 0xFFFFFFFF, got = 0;
    ClU64 n = 0;
    bool ok = true;
    while ((ok = ReadFile(f, buf, sizeof buf, &got, NULL) != 0) && got) c = CoCrcStep(c, buf, got), n += got;
    CloseHandle(f);
    *crc = ~c, *bytes = n;
    return ok;
}

// ---- worker ----
static void CoRunCheck(CoJob* j) {
    ClU64 hs0 = 0, ht0 = 0, ps0 = 0, pt0 = 0, hs1 = 0, ht1 = 0, ps1 = 0, pt1 = 0;
    const bool st0 = ClStat(j->b, &hs0, &ht0) && ClStat(j->a, &ps0, &pt0);
    DWORD hn = 0, pn = 0;
    u8* h = ClReadAll(j->b, &hn);
    u8* p = h ? ClReadAll(j->a, &pn) : NULL;
    j->why = ClPageCheck(h, hn, p, pn, j->id, j->gen, j->guid, j->world, j->stamp);
    free(h), free(p);
    const bool st1 = ClStat(j->b, &hs1, &ht1) && ClStat(j->a, &ps1, &pt1);
    j->r[0] = hs0, j->r[1] = ht0, j->r[2] = ps0, j->r[3] = pt0, j->r[4] = (ClU64)hn + pn;
    j->r[5] = st0 && st1 && hs0 == hs1 && ht0 == ht1 && ps0 == ps1 && pt0 == pt1;  // nothing rewrote them while the worker read
    j->ok = 1;
}
static void CoRunFlush(CoJob* j) {
    if (j->bytes) {  // verify first (a flush never changes the bytes): the file on disk is what the sync write put there
        ClU64 s = 0, t = 0;
        DWORD n = 0;
        if (!ClStat(j->a, &s, &t) || s != j->size || t != j->time) j->ver = 3;
        else if (!j->n) j->ver = s == 0 ? 1 : 2;  // an empty write (ClReadAll answers NULL for an empty file)
        else {
            u8* p = ClReadAll(j->a, &n);
            j->ver = p && n == j->n && !memcmp(p, j->bytes, n) ? 1 : 2;
            free(p);
        }
    }
    HANDLE h = CreateFileW(j->a, GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, NULL);
    j->ok = h != INVALID_HANDLE_VALUE && FlushFileBuffers(h) ? 1 : 0;
    if (h != INVALID_HANDLE_VALUE) CloseHandle(h);
}
static void CoRunSnap(CoJob* j) {  // ClSnapTake's file steps, unchanged
    ClU64 s0 = 0, t0 = 0, s1 = 0, t1 = 0, cs = 0, ct = 0;
    const bool pin = ClStat(j->a, &s0, &t0) && s0 == j->size && t0 == j->time;
    const bool ok = pin && j->b[0] && CopyFileW(j->a, j->b, FALSE) && ClStat(j->a, &s1, &t1) && s1 == s0 && t1 == t0 && ClStat(j->b, &cs, &ct) && cs == s0;
    if (!ok && pin && j->b[0]) DeleteFileW(j->b);
    j->r[0] = s0, j->r[1] = cs, j->r[2] = ct, j->r[3] = pin, j->ok = ok ? 1 : 0;
    if (ok && g_coVerify) {
        ClU64 na = 0, nb = 0;
        j->ver = CoCrcFile(j->a, &j->crcA, &na) && CoCrcFile(j->b, &j->crcB, &nb) && na == nb && j->crcA == j->crcB ? 1 : 2;
    }
}
static void CoRun(CoJob* j) {
    if (j->kind == CO_FLUSH) CoRunFlush(j);
    else if (j->kind == CO_SNAP) CoRunSnap(j);
    else if (j->kind == CO_CHECK) CoRunCheck(j);
    else if (j->kind == CO_PRUNE) {
        j->cnt = (DWORD)ClPruneRun(j->a, (const ClLot*)j->bytes, (int)j->n, true, &j->hash);
        j->ok = 1;
        if (g_coVerify) j->ver = (int)j->cnt == j->dryN && j->hash == j->dryHash ? 1 : 2;
    }
}
static int CoRunGuarded(CoJob* j) {
    __try {
        CoRun(j);
        return 0;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        j->ok = -99;
        return 1;
    }
}
static DWORD WINAPI CoMain(LPVOID) {
    for (;;) {
        EnterCriticalSection(&g_coCs);
        CoJob* j = g_coHead;
        if (j) g_coHead = j->next, g_coTail = g_coHead ? g_coTail : NULL;
        else SetEvent(g_coIdle);  // under the lock: a post resets it under the same lock
        LeaveCriticalSection(&g_coCs);
        if (!j) {
            WaitForSingleObject(g_coWake, INFINITE);
            continue;
        }
        const LONGLONG t = ClQpc();
        CoRunGuarded(j);
        j->us = ClUs(ClQpc() - t), j->next = NULL;
        if (j->kind == CO_SNAP) InterlockedDecrement(&g_coSnapLeft);
        if (j->kind == CO_PRUNE) InterlockedDecrement(&g_coPruneLeft);
        EnterCriticalSection(&g_coCs);
        if (g_coDoneTail) g_coDoneTail->next = j;
        else g_coDoneHead = j;
        g_coDoneTail = j;
        LeaveCriticalSection(&g_coCs);
    }
}

// ---- sim thread ----
static CoJob* CoNew(int kind) {
    CoJob* j = (CoJob*)calloc(1, sizeof(CoJob));
    if (j) j->kind = kind;
    return j;
}
static void CoPost(CoJob* j) {
    if (j->kind == CO_SNAP) InterlockedIncrement(&g_coSnapLeft);
    if (j->kind == CO_PRUNE) InterlockedIncrement(&g_coPruneLeft);
    EnterCriticalSection(&g_coCs);
    ResetEvent(g_coIdle);
    if (g_coTail) g_coTail->next = j;
    else g_coHead = j;
    g_coTail = j;
    LeaveCriticalSection(&g_coCs);
    SetEvent(g_coWake);
}
// the line cadence counts per kind: many write lines must not hide the first snap / check / prune line the queue requires
static LONG g_coVerK[4][2];  // write, snap, prune, check x ok, diff
static void CoVerLine(const char* kind, int ver, const char* fmt, ...) {
    if (ver == 3) {
        g_coSt.verSkip++;
        return;
    }
    if (ver == 1) g_coSt.verOk++;
    else g_coSt.verDiff++;
    LONG* c = g_coVerK[kind[0] == 'w' ? 0 : kind[0] == 's' ? 1 : kind[0] == 'p' ? 2 : 3];
    const LONG k = ver == 1 ? ++c[0] : ++c[1];
    if (ver == 1 ? k > 8 && k % 100 : k > 64) return;
    char d[400];
    va_list ap;
    va_start(ap, fmt);
    _vsnprintf_s(d, sizeof d, _TRUNCATE, fmt, ap);
    va_end(ap);
    Log("cloudoff verify %s kind=%s %s", ver == 1 ? "ok" : "diff", kind, d);
}
static int CoFind64(const ClU64* a, int n, ClU64 id) {
    for (int i = 0; i < n; i++)
        if (a[i] == id) return i;
    return -1;
}
static int CoFind32(DWORD h) {
    for (int i = 0; i < g_coFlushPathN; i++)
        if (g_coFlushPath[i] == h) return i;
    return -1;
}
static int CoPendFind(ClU64 id) { return CoFind64(g_coPend, g_coPendN, id); }
static void CoVerPut(const CoJob* j) {
    int k = 0;
    while (k < g_coVerN && g_coVer[k].id != j->id) k++;
    if (k == g_coVerN && g_coVerN < CL_MAX) g_coVerN++;
    if (k >= g_coVerN) return;
    CoVerdict& v = g_coVer[k];
    v.id = j->id, v.guid = j->guid, v.gen = j->gen, v.world = j->world, v.stamp = j->stamp, v.why = j->why;
    v.hs = j->r[0], v.ht = j->r[1], v.ps = j->r[2], v.pt = j->r[3];
}
static void CoApply(CoJob* j) {
    g_coSt.workerUs += j->us;
    if (j->ok == -99) {
        if (++g_coSt.faults <= 8) Log("cloudoff: worker fault in job kind %d (%S): the sim-thread path runs for it", j->kind, ClRel(j->a));
    } else if (j->kind == CO_FLUSH) {
        g_coSt.flushes++;
        const int f = j->id ? CoFind64(g_coFlushIds, g_coFlushIdN, j->id) : -1;
        if (f >= 0) g_coFlushIds[f] = g_coFlushIds[--g_coFlushIdN];
        const int q = CoFind32(j->ph);
        if (q >= 0) g_coFlushPath[q] = g_coFlushPath[--g_coFlushPathN];
        if (!j->ok && ++g_coSt.flushFails <= 16) Log("cloudoff io flush-fail %S (the bytes stay in the OS cache)", ClRel(j->a));
        if (j->ver) CoVerLine("write", j->ver, "%S bytes=%lu", ClRel(j->a), j->n);
    } else if (j->kind == CO_SNAP) {
        g_coSt.snaps++, g_coSt.snapBytes += j->r[1];
        if (!j->ok) g_coSt.snapFails++;
        if (j->ver) CoVerLine("snap", j->ver, "size=%I64u crc %08lx %08lx", j->r[1], j->crcA, j->crcB);
    } else if (j->kind == CO_PRUNE) {
        g_coSt.prunes++, g_coSt.pruneDeleted += (LONG)j->cnt;
        if (j->ver) CoVerLine("prune", j->ver, "deleted=%lu hash=%08lx sim-thread dry run deleted=%d hash=%08lx", j->cnt, j->hash, j->dryN, j->dryHash);
    } else if (j->kind == CO_CHECK) {
        const int p = CoPendFind(j->id);
        if (p >= 0) g_coPend[p] = g_coPend[--g_coPendN];
        g_coSt.checks++, g_coSt.checkBytes += j->r[4];
        if (!j->r[5]) g_coSt.checkStale++;
        else if (g_coCheck) CoVerPut(j);
    }
    if (j->apply && j->ok != -99) j->apply(j);
    free(j->bytes);
    free(j);
}
static void CoPoll() {  // apply what the worker finished, in post order
    if (!g_coThread) return;
    EnterCriticalSection(&g_coCs);
    CoJob* j = g_coDoneHead;
    g_coDoneHead = g_coDoneTail = NULL;
    LeaveCriticalSection(&g_coCs);
    while (j) {
        CoJob* n = j->next;
        CoApply(j);
        j = n;
    }
}
static void CoDrain(const char* why) {  // waits until every posted job ran, then applies them
    if (!g_coThread) return;
    if (WaitForSingleObject(g_coIdle, 0) == WAIT_TIMEOUT) {
        const LONGLONG t = ClQpc();
        const DWORD w = WaitForSingleObject(g_coIdle, 120000);  // shortcut: 120 s bound, then the step runs anyway (logged); a hung disk is the only cause seen
        const DWORD us = ClUs(ClQpc() - t);
        g_coSt.waits++, g_coSt.waitUs += us;
        if (w != WAIT_OBJECT_0) Log("cloudoff: drain timeout at %s after %lu us (worker still busy)", why, us);
        else if (us > 50000) Log("cloudoff: drain at %s waited %lu us", why, us);
    }
    CoPoll();
}
// a page-in of this lot must not open its page while the worker holds it for a flush: drain first (EA's share mode is not known)
// (also its check read: EA's share mode for the open is not known [inferred: shares read], so no worker handle meets it)
static bool CoPageHeld(ClU64 id) { return CoFind64(g_coFlushIds, g_coFlushIdN, id) >= 0 || CoPendFind(id) >= 0; }
static void CoPageReady(ClU64 id) {
    if (!g_coThread || !CoPageHeld(id)) return;
    CoPoll();
    if (CoPageHeld(id)) CoDrain("paged page-in");
}
// the sim thread rewrites `path` (ClWriteAll): MoveFileEx cannot rename over a file the worker still holds for its flush
static void CoBeforeRewrite(const wchar_t* path) {
    if (!g_coFlushPathN) return;
    const DWORD h = CoNameHash(2166136261u, path);
    if (CoFind32(h) < 0) return;
    CoPoll();
    if (CoFind32(h) >= 0) CoDrain("rewrite");
}
static void CoPostFlush(const wchar_t* path, const void* data, DWORD n) {
    if (g_coFlushPathN >= CL_MAX || g_coFlushIdN >= CL_MAX) CoDrain("flush list full");
    CoJob* j = CoNew(CO_FLUSH);
    if (!j) {  // no memory for the job: flush here, as before
        static CoJob t;  // sim thread only
        memset(&t, 0, sizeof t), wcscpy_s(t.a, path), CoRunFlush(&t), g_coSt.flushes++;
        return;
    }
    wcscpy_s(j->a, path);
    j->ph = CoNameHash(2166136261u, path), g_coFlushPath[g_coFlushPathN++] = j->ph;
    if (path == g_coPageFor) j->id = g_coPageId, g_coFlushIds[g_coFlushIdN++] = g_coPageId;  // a re-cloud page file (ClOutWriteImpl)
    if (g_coVerify && data && (j->bytes = (u8*)malloc(n ? n : 1)) != NULL) memcpy(j->bytes, data, n), j->n = n, ClStat(path, &j->size, &j->time);
    CoPost(j);
}
static bool CoPrunePost(const wchar_t* dir, const ClLot* live, int n) {
    if (!g_coThread || !g_coPrune) return false;
    CoJob* j = CoNew(CO_PRUNE);
    if (!j || !(j->bytes = (u8*)malloc((n ? n : 1) * sizeof(ClLot)))) return free(j), false;
    memcpy(j->bytes, live, n * sizeof(ClLot)), j->n = (DWORD)n, wcscpy_s(j->a, dir);
    if (g_coVerify) j->dryN = ClPruneRun(dir, live, n, false, &j->dryHash);  // what the sync path would delete now
    CoPost(j);
    return true;
}
// a check (and OS cache warm-up) of a paged row's page file in dir; false = not posted (off, one in flight for the lot)
static bool CoPostCheckAt(const wchar_t* dir, ClU64 id, DWORD gen, ClU64 guid, DWORD world, DWORD stamp, bool prefetch) {
    if (!g_coThread || !(prefetch ? g_coPrefetch : g_coCheck) || CoPendFind(id) >= 0 || g_coPendN >= CL_MAX) return false;
    wchar_t name[40];
    CoJob* j = CoNew(CO_CHECK);
    if (!j) return false;
    ClPageName(name, 40, id, gen);
    _snwprintf_s(j->a, MAX_PATH, _TRUNCATE, L"%s\\%s", dir, name), _snwprintf_s(j->b, MAX_PATH, _TRUNCATE, L"%s.hdr", j->a);
    j->id = id, j->gen = gen, j->guid = guid, j->world = world, j->stamp = stamp;
    g_coPend[g_coPendN++] = id;
    if (prefetch) g_coSt.prefetches++;
    CoPost(j);
    return true;
}
static bool CoPostCheck(ClU64 id, DWORD gen, bool prefetch) {  // this game and world's folder (ClDir)
    wchar_t dir[MAX_PATH];
    return g_coThread && (prefetch ? g_coPrefetch : g_coCheck) && ClDir(dir) && CoPostCheckAt(dir, id, gen, g_clGuid, ClWorldHash(), ClStamp(), prefetch);
}
// the page-in's check: 1 = the worker's verdict for exactly these inputs, both files unchanged since its read (why set); 0 = none
static int CoCheckTake(ClU64 id, DWORD gen, const wchar_t* page, const wchar_t* hdr, ClU64 guid, DWORD world, DWORD stamp, const char** why) {
    if (!g_coThread || !g_coCheck) return 0;
    CoPoll();
    for (int k = 0; k < g_coVerN; k++) {
        const CoVerdict& v = g_coVer[k];
        if (v.id != id) continue;
        ClU64 hs = 0, ht = 0, ps = 0, pt = 0;
        const bool same = v.gen == gen && v.guid == guid && v.world == world && v.stamp == stamp && ClStat(hdr, &hs, &ht) && ClStat(page, &ps, &pt) && hs == v.hs &&
                          ht == v.ht && ps == v.ps && pt == v.pt;
        if (!same) break;
        g_coSt.hits++, *why = v.why;
        return 1;
    }
    g_coSt.misses++;
    return 0;
}
static void CoSummary(const char* when) {
    if (!g_coOn) return;
    const CoStats& s = g_coSt;
    Log("cloudoff summary %s flushes=%ld fail=%ld snaps=%ld fail=%ld snap-bytes=%I64u prunes=%ld pruned=%ld checks=%ld stale=%ld check-bytes=%I64u hits=%ld misses=%ld "
        "prefetch=%ld worker-us=%I64u waits=%ld wait-us=%I64u verify ok=%ld diff=%ld skip=%ld faults=%ld",
        when, s.flushes, s.flushFails, s.snaps, s.snapFails, s.snapBytes, s.prunes, s.pruneDeleted, s.checks, s.checkStale, s.checkBytes, s.hits, s.misses, s.prefetches,
        s.workerUs, s.waits, s.waitUs, s.verOk, s.verDiff, s.verSkip, s.faults);
}
static LONG g_coPageIns;
static void CoPageInDone() {
    if (!g_coThread) return;
    CoPoll();
    const LONG n = ++g_coPageIns;
    if (n <= 8 || !(n % 16)) CoSummary("pagein");
}
static void CoQuit() {  // world quit (ClQuitImpl drained first): the verdicts belong to this world's game folder
    CoSummary("world");
    g_coVerN = 0, g_coPendN = 0;
}
static bool CoStart() {
    if (g_coThread) return true;
    ClUs(0);  // its lazy frequency read happens here, on the sim thread, not first on the worker
    InitializeCriticalSection(&g_coCs);
    g_coWake = CreateEventW(NULL, FALSE, FALSE, NULL), g_coIdle = CreateEventW(NULL, TRUE, TRUE, NULL);
    g_coThread = g_coWake && g_coIdle ? CreateThread(NULL, 256 << 10, CoMain, NULL, STACK_SIZE_PARAM_IS_A_RESERVATION, NULL) : NULL;
    return g_coThread != NULL;
}
// [Clouded] Offload=1 (default 0) turns the worker on; each part has its own key (default 1 under Offload=1); OffloadVerify default 0
static void CoApplyIni(const wchar_t* ini) {
    if (GetPrivateProfileIntW(L"Clouded", L"Offload", 0, ini) != 1) return;
    g_coOn = 1;
    g_coFlush = GetPrivateProfileIntW(L"Clouded", L"OffloadFlush", 1, ini) == 1;
    g_coSnap = GetPrivateProfileIntW(L"Clouded", L"OffloadSnap", 1, ini) == 1;
    g_coPrune = GetPrivateProfileIntW(L"Clouded", L"OffloadPrune", 1, ini) == 1;
    g_coCheck = GetPrivateProfileIntW(L"Clouded", L"OffloadCheck", 1, ini) == 1;
    g_coPrefetch = GetPrivateProfileIntW(L"Clouded", L"OffloadPrefetch", 1, ini) == 1;
    g_coVerify = GetPrivateProfileIntW(L"Clouded", L"OffloadVerify", 0, ini) == 1;
    const bool ok = CoStart();
    if (!ok) g_coOn = 0;
    Log("%s clouded: offload Offload=1 flush=%d snap=%d prune=%d check=%d prefetch=%d verify=%d: %s", ok ? "OK  " : "SKIP", g_coFlush, g_coSnap, g_coPrune, g_coCheck,
        g_coPrefetch, g_coVerify, ok ? "one worker thread (docs/395)" : "worker thread not created");
}
