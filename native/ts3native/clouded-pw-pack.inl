#pragma once
// Own lot page writer, work package 2: the page package (DBPF 2.0), its read-back, .ids and .hdr, on the clouded-offload worker
// (docs/handoff/pw-wp2-1231.md). Included by clouded.cpp after clouded-offload.inl. The worker only reads the job's malloc'd
// buffers and makes Win32 file calls: no Mono, no EA call, no EA lock, no game heap.
// Per file: <file>.tmp written, flushed, read back and compared, renamed. File order: .pkg, .ids, .hdr. A page without a valid
// .hdr does not exist, so a cut at any point leaves no page of the new generation, and files of other generations are never
// touched. Left .tmp files go with ClStaleTmp, a .pkg without a row with ClPruneRun.
// Resources are stored unpacked (compression word 0): EA's reader takes 0 and 0xFFFF [verified on Steam 1.67: 0x4A94C0,
// 0x4A7360; inferred on EA 1.69].
// Calls of one take: PwPackMeta, PwPackPost, PwPackPoll until it is not 0, then PwPackRow (swap) or PwPackCancel. A failed take
// has deleted its files already; PwPackCancel after PwPackRow does nothing.
// Shadow (armed by Mark op 28, one take): EA's page is the one the game uses, ours is only compared offline. Both the take's
// package and its temp live in <ts3native log folder>\pwpairs, never under EA's names; the job copies EA's page beside ours. The
// copy must have the length and CRC of the header EA's row names, else neither file is kept.
// mutant: ["a changed EA page passes", " || ~c != h.pkgCrc", ""]
// mutant: ["the row's seal is not checked", " && h->headerCrc == s->eaSeal", ""]
// mutant: ["a writer of EA's page locks the copy out", "path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE,", "path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_DELETE,"]
// mutant: ["PwPackRow accepts a shadow slot", "if (s && s->eaTo[0]) s = NULL;", ""]
// mutant: ["made is not cleared", "s->made = 0;  // the pair is complete", ";  // the pair is complete"]
// mutant: ["changed bytes pass the read-back", "if (got != n || memcmp(g_pwBuf, (const BYTE*)part[i].p + o, n))", "if (got != n)"]
// mutant: ["a longer file passes", "if (got) return PW_E_DIFF;", "if (got > 1) return PW_E_DIFF;"]
// mutant: ["a short write passes", "|| put != n) return", ") return"]
// mutant: ["an existing page is not refused", "return PW_E_EXISTS;", "{}"]
// mutant: ["a fault leaves the files", "if (rc < 0) PwUnlink(s);", "if (rc == PW_E_CANCEL) PwUnlink(s);"]
// mutant: ["the .hdr is not counted as made", "s->made |= 1 << f;", "s->made |= 1 << (f & 1);"]
// mutant: ["a cancel during the write is lost", "const bool gone = s->cancel != 0;", "const bool gone = s->cancel == 2;"]
// mutant: ["a done page is not held", "s.state == PW_DONE || s.state == PW_SWAPPED) && !_wcsicmp", "s.state == PW_SWAPPED) && !_wcsicmp"]
// mutant: ["the swap frees at once", "s->state = s->prunes > 0 ? PW_SWAPPED : PW_FREE;", "s->state = PW_FREE;"]
// mutant: ["the first prune frees", "--s.prunes <= 0", "--s.prunes <= 1"]
// mutant: ["a row for a page of another size", "size != h.pkgLength || ", ""]
// mutant: ["a double key is packed", " || (j->type[k] == j->type[i] && j->group[k] == j->group[i] && j->inst[k] == j->inst[i])", ""]
// mutant: ["a page at the size bound", "j->n * 32 >= PW_PAGE_MAX", "j->n * 32 > PW_PAGE_MAX"]
// mutant: ["two takes share a page", "!_wcsicmp(x.page, page)) ok = false;", "!_wcsicmp(x.page, page) && x.state == PW_BUSY) ok = false;"]
struct PwJob { uint32_t take; uint64_t lotId; uint32_t gen; const uint8_t* res[8]; uint32_t len[8]; uint32_t type[8]; uint32_t group[8]; uint64_t inst[8]; uint32_t n; };
struct PwMeta {  // what .hdr and .ids need beside the job, read on the sim thread
    const wchar_t* dir;  // ClDir
    ClU64 guid, ticks;
    DWORD world, stamp, count, census;
    const ClU64* ids;  // copied
    DWORD idsN;
    const wchar_t* ea;  // NULL = a normal take. Shadow: EA's page to copy, and dir is the pair folder
};
enum { PW_E_NONE = -1, PW_E_EXISTS = -2, PW_E_OPEN = -3, PW_E_WRITE = -4, PW_E_READ = -5, PW_E_DIFF = -6, PW_E_RENAME = -7, PW_E_CANCEL = -8, PW_E_FAULT = -9 };
static const DWORD PW_JOBS_MAX = 64u << 20;   // buffers of all takes together
static const DWORD PW_PAGE_MAX = 0x1000000;   // ClReadAll, which the page-in uses, reads files below this only
static const DWORD PW_CHUNK = 1u << 16;
enum { PW_FREE = 0, PW_META, PW_BUSY, PW_DONE, PW_FAILED, PW_DROP, PW_SWAPPED };
struct PwSlot {
    int state, rc;
    volatile LONG cancel;
    PwJob job;
    wchar_t page[MAX_PATH];
    ClPageHdr hdr;
    BYTE* ids;  // ClIdsHdr + ids
    DWORD idsN, bytes, err;
    HANDLE file;    // open now (closed after a fault)
    wchar_t tmp[MAX_PATH];  // not renamed yet
    LONG prunes;    // PW_SWAPPED: prune jobs posted before the swap and not run yet; their row list does not name this page
    int made;       // bit 0 .pkg, 1 .ids, 2 .hdr: renamed into place by this take
    wchar_t eaSrc[MAX_PATH], eaTo[MAX_PATH];  // shadow only (eaTo[0]): EA's page and our copy of it
    DWORD eaSeal;                              // shadow only: the .hdr CRC in EA's row, read on the sim thread
};
struct PwPart { const void* p; DWORD n; };
static const wchar_t* const kPwExt[3] = {L"", L".ids", L".hdr"};
static PwSlot g_pw[4];
static SRWLOCK g_pwLock = SRWLOCK_INIT;  // g_pw[].state and .cancel, the byte sum
static BYTE g_pwBuf[PW_CHUNK];           // worker only
static void (*g_pwPost)(CoJob*) = CoPost;                 // selftest: no worker thread
static void* (*g_pwAlloc)(size_t) = malloc;               // selftest: a failed allocation
static BOOL(WINAPI* g_pwWrite)(HANDLE, LPCVOID, DWORD, LPDWORD, LPOVERLAPPED) = WriteFile;  // selftest: a full disk
static void (*g_pwAt)(int);                               // selftest: called at each step (file * 4 + 0 opened, 1 written, 2 compared, 3 renamed)

static const DWORD PW_SHADOW_ARMED = 0x50575348;  // Mark op 28's answer; an older native answers something else
static const ULONGLONG PW_PAIR_FLOOR = 25ull << 30;
static int g_pwShadowMax;      // armed: the next PwNatOpen is a shadow take; the most pairs of this session. Sim thread
static volatile LONG g_pwPairs;  // finished pairs of this session
static wchar_t g_pwPairDir[MAX_PATH];
static ULONGLONG PwDiskFree(const wchar_t* dir) {  // 0 = unknown, which stops the pairs
    ULARGE_INTEGER a;
    return GetDiskFreeSpaceExW(dir, &a, NULL, NULL) ? a.QuadPart : 0;
}
static ULONGLONG (*g_pwFree)(const wchar_t*) = PwDiskFree;  // selftest: a full disk
// pwpairs beside our module, where ts3native.log is. NULL = no folder
static const wchar_t* PwPairDir() {
    if (g_pwPairDir[0]) return g_pwPairDir;
    wchar_t p[MAX_PATH];
    HMODULE m = NULL;
    GetModuleHandleExW(GET_MODULE_HANDLE_EX_FLAG_FROM_ADDRESS | GET_MODULE_HANDLE_EX_FLAG_UNCHANGED_REFCOUNT, (LPCWSTR)PwPairDir, &m);
    const DWORD n = m ? GetModuleFileNameW(m, p, MAX_PATH) : 0;
    wchar_t* cut = n && n < MAX_PATH ? wcsrchr(p, L'\\') : NULL;
    if (!cut) return NULL;
    *cut = 0;
    if (_snwprintf_s(g_pwPairDir, MAX_PATH, _TRUNCATE, L"%s\\pwpairs", p) < 0 || (!CreateDirectoryW(g_pwPairDir, NULL) && GetLastError() != ERROR_ALREADY_EXISTS)) g_pwPairDir[0] = 0;
    return g_pwPairDir[0] ? g_pwPairDir : NULL;
}
static DWORD g_pwStamp;  // this process's part of a pair name; the selftest sets another session's
static DWORD PwStamp() {  // seconds since 1601 at the first pair, low 32 bits. Sim thread
    if (!g_pwStamp) {
        FILETIME t;
        GetSystemTimeAsFileTime(&t);
        g_pwStamp = (DWORD)((((ULONGLONG)t.dwHighDateTime << 32) | t.dwLowDateTime) / 10000000ull);
    }
    return g_pwStamp;
}
// mutant: ["a later session takes the same names", "dir, id, gen, PwStamp(),", "dir, id, gen, 0ul,"]
static bool PwPairName(wchar_t* out, const wchar_t* dir, ClU64 id, DWORD gen, const wchar_t* side) {
    return _snwprintf_s(out, MAX_PATH - 8, _TRUNCATE, L"%s\\pair.%016I64x.%08lx.%08lx.%s.%s.pwpage", dir, id, gen, PwStamp(),
                        TS3A_PICK(L"steam167", L"ea169", L"retail167"), side) >= 0;  // 8: ".temp"
}
static PwSlot* PwFind(uint32_t take) {  // under g_pwLock; a cancelled take is gone for its caller
    for (PwSlot& s : g_pw)
        if (s.state != PW_FREE && s.state != PW_DROP && s.state != PW_SWAPPED && !s.cancel && s.job.take == take) return &s;
    return NULL;
}
static void PwRelease(PwSlot* s) {  // the only place that frees; the slot is the caller's alone
    for (uint32_t i = 0; i < s->job.n; i++) free((void*)s->job.res[i]), s->job.res[i] = NULL;
    s->job.n = 0;
    free(s->ids), s->ids = NULL;
}
static void PwUnlink(PwSlot* s) {  // the files this take made, .hdr first: without it the rest is no page
    if (s->file) CloseHandle(s->file), s->file = NULL;
    if (s->tmp[0]) DeleteFileW(s->tmp), s->tmp[0] = 0;
    for (int f = 2; f >= 0; f--)
        if (s->made & (1 << f)) {
            wchar_t p[MAX_PATH];
            _snwprintf_s(p, MAX_PATH, _TRUNCATE, L"%s%s", s->page, kPwExt[f]);
            DeleteFileW(p);
        }
    s->made = 0;
}
// ClPruneRun asks before it deletes a page no row names (sim thread or worker): the page of a take that is being written, is done
// and not swapped yet, or was swapped while an older prune still waited. Pages of other generations are not held.
static bool PwPruneHeld(const wchar_t* page) {
    bool held = false;
    AcquireSRWLockShared(&g_pwLock);
    for (const PwSlot& s : g_pw)
        if ((s.state == PW_BUSY || s.state == PW_DONE || s.state == PW_SWAPPED) && !_wcsicmp(s.page, page)) held = true;
    ReleaseSRWLockShared(&g_pwLock);
    return held;
}
static void PwPruneRan() {  // worker, after each prune job (they run in post order). One lock for the count and the slots, as in PwPackRow
    AcquireSRWLockExclusive(&g_pwLock);
    InterlockedDecrement(&g_coPruneLeft);
    for (PwSlot& s : g_pw)
        if (s.state == PW_SWAPPED && --s.prunes <= 0) s.state = PW_FREE;
    ReleaseSRWLockExclusive(&g_pwLock);
}
static void PwState(PwSlot* s, int state) {
    AcquireSRWLockExclusive(&g_pwLock);
    s->state = state;
    if (state == PW_FREE) s->cancel = 0;
    ReleaseSRWLockExclusive(&g_pwLock);
}
static int PwFail(PwSlot* s, int rc) { return s->err = GetLastError(), rc; }
static void PwPairLog(const PwSlot* s, int rc) {  // one line per posted pair
    ClU64 own = 0, ea = 0, t = 0;
    ClStat(s->page, &own, &t), ClStat(rc > 0 ? s->eaTo : s->eaSrc, &ea, &t);
    Log("clouded: pwnat pair lot=0x%016I64X gen=%lu own=%lu ea=%lu result=%s rc=%d error=%lu", s->job.lotId, (DWORD)s->job.gen, (DWORD)own, (DWORD)ea,
        rc > 0 ? "ok" : rc == PW_E_CANCEL ? "cancelled" : "failed", rc, rc > 0 || rc == PW_E_CANCEL ? 0 : s->err);
}
static bool PwOpen(PwSlot* s, DWORD access, DWORD share, DWORD how) {
    int held = 0;
    HANDLE h;
    do h = CreateFileW(s->tmp, access, share, NULL, how, FILE_FLAG_SEQUENTIAL_SCAN, NULL);
    while (h == INVALID_HANDLE_VALUE && !s->cancel && HeldWait(&held));
    s->file = h == INVALID_HANDLE_VALUE ? NULL : h;
    return s->file != NULL;
}
static void PwClose(PwSlot* s) { CloseHandle(s->file), s->file = NULL; }
// EA's page is the one the game uses: whoever writes, renames or deletes it meanwhile must not be refused because of us
static HANDLE PwEaOpen(const wchar_t* path, const volatile LONG* cancel) {
    int held = 0;
    HANDLE h;
    do h = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, NULL, OPEN_EXISTING, FILE_FLAG_SEQUENTIAL_SCAN, NULL);
    while (h == INVALID_HANDLE_VALUE && !*cancel && HeldWait(&held));
    return h;
}
// EA's header, which must be the one its row names: the length and CRC the copy has to have
static int PwEaHeader(PwSlot* s, ClPageHdr* h) {
    wchar_t path[MAX_PATH];
    if (_snwprintf_s(path, MAX_PATH, _TRUNCATE, L"%s.hdr", s->eaSrc) < 0) return PW_E_OPEN;
    const HANDLE in = PwEaOpen(path, &s->cancel);
    if (in == INVALID_HANDLE_VALUE) return PwFail(s, PW_E_OPEN);
    DWORD got = 0;
    const int rc = ReadFile(in, h, sizeof *h, &got, NULL) ? 1 : PwFail(s, PW_E_READ);
    CloseHandle(in);
    if (rc < 0) return rc;
    return got == sizeof *h && h->headerCrc == ClCrc32((const u8*)h, 60) && h->headerCrc == s->eaSeal ? 1 : PW_E_DIFF;
}
static int PwEaStream(PwSlot* s, HANDLE in, const ClPageHdr& h) {  // EA's page into s->file
    DWORD c = 0xFFFFFFFF, all = 0, got = 0, put = 0;
    for (;;) {
        if (s->cancel) return PW_E_CANCEL;
        if (!ReadFile(in, g_pwBuf, PW_CHUNK, &got, NULL)) return PwFail(s, PW_E_READ);
        if (!got) break;
        if (got > h.pkgLength - all) return PW_E_DIFF;
        if (!g_pwWrite(s->file, g_pwBuf, got, &put, NULL) || put != got) return PwFail(s, PW_E_WRITE);
        c = CoCrcStep(c, g_pwBuf, got), all += got;
    }
    if (all != h.pkgLength || ~c != h.pkgCrc) return PW_E_DIFF;
    return FlushFileBuffers(s->file) ? 1 : PwFail(s, PW_E_WRITE);
}
// The worker's last shadow step. The pair is whole or absent: a failure, a mismatch or a cancel before the rename leaves made
// set, so PwUnlink deletes our page too.
static int PwPairCopy(PwSlot* s) {
    if (s->cancel) return PW_E_CANCEL;
    if (_snwprintf_s(s->tmp, MAX_PATH, _TRUNCATE, L"%s.tmp", s->eaTo) < 0) return s->tmp[0] = 0, PW_E_OPEN;
    ClPageHdr h;
    int rc = PwEaHeader(s, &h);
    if (rc < 0) return s->tmp[0] = 0, rc;
    const HANDLE in = PwEaOpen(s->eaSrc, &s->cancel);
    if (in == INVALID_HANDLE_VALUE) return s->tmp[0] = 0, PwFail(s, PW_E_OPEN);
    rc = PwOpen(s, GENERIC_WRITE, FILE_SHARE_READ, CREATE_ALWAYS) ? PwEaStream(s, in, h) : PwFail(s, PW_E_OPEN);
    CloseHandle(in);
    if (rc < 0) return rc;  // PwUnlink closes and deletes the .tmp
    PwClose(s);
    if (g_pwAt) g_pwAt(4);
    if (s->cancel) return PW_E_CANCEL;
    if (!MoveHeld(s->tmp, s->eaTo, MOVEFILE_WRITE_THROUGH)) return PwFail(s, PW_E_RENAME);
    s->tmp[0] = 0;
    s->made = 0;  // the pair is complete: no cancel deletes it
    return 1;
}
// one file of the page; *crc and *bytes are those of the bytes read back
static int PwFile(PwSlot* s, int f, const PwPart* part, int parts, DWORD* crc, DWORD* bytes) {
    wchar_t to[MAX_PATH];
    if (_snwprintf_s(to, MAX_PATH, _TRUNCATE, L"%s%s", s->page, kPwExt[f]) < 0 || _snwprintf_s(s->tmp, MAX_PATH, _TRUNCATE, L"%s.tmp", to) < 0) return s->tmp[0] = 0, PW_E_OPEN;
    if (!PwOpen(s, GENERIC_WRITE, FILE_SHARE_READ, CREATE_ALWAYS)) return PwFail(s, PW_E_OPEN);
    if (g_pwAt) g_pwAt(f * 4);
    for (int i = 0; i < parts; i++)
        for (DWORD o = 0; o < part[i].n;) {
            if (s->cancel) return PW_E_CANCEL;
            const DWORD n = min(PW_CHUNK, part[i].n - o);
            DWORD put = 0;
            if (!g_pwWrite(s->file, (const BYTE*)part[i].p + o, n, &put, NULL) || put != n) return PwFail(s, PW_E_WRITE);
            o += n;
        }
    if (!FlushFileBuffers(s->file)) return PwFail(s, PW_E_WRITE);
    PwClose(s);
    if (g_pwAt) g_pwAt(f * 4 + 1);
    if (!PwOpen(s, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, OPEN_EXISTING)) return PwFail(s, PW_E_READ);
    DWORD c = 0xFFFFFFFF, all = 0, got = 0;
    for (int i = 0; i < parts; i++)
        for (DWORD o = 0; o < part[i].n; o += got) {
            if (s->cancel) return PW_E_CANCEL;
            const DWORD n = min(PW_CHUNK, part[i].n - o);
            if (!ReadFile(s->file, g_pwBuf, n, &got, NULL)) return PwFail(s, PW_E_READ);
            if (got != n || memcmp(g_pwBuf, (const BYTE*)part[i].p + o, n)) return PW_E_DIFF;
            c = CoCrcStep(c, g_pwBuf, n), all += n;
        }
    if (!ReadFile(s->file, g_pwBuf, 1, &got, NULL)) return PwFail(s, PW_E_READ);
    if (got) return PW_E_DIFF;  // longer than what was written
    PwClose(s);
    if (g_pwAt) g_pwAt(f * 4 + 2);
    if (s->cancel) return PW_E_CANCEL;
    // the .pkg never replaces a file; an .ids or .hdr without its .pkg is no page
    if (!MoveHeld(s->tmp, to, MOVEFILE_WRITE_THROUGH | (f ? MOVEFILE_REPLACE_EXISTING : 0))) return PwFail(s, PW_E_RENAME);
    s->tmp[0] = 0, s->made |= 1 << f;
    if (g_pwAt) g_pwAt(f * 4 + 3);
    *crc = ~c, *bytes = all;
    return 1;
}
static int PwWork(PwSlot* s) {
    const PwJob& j = s->job;
    if (s->cancel) return PW_E_CANCEL;
    if (GetFileAttributesW(s->page) != INVALID_FILE_ATTRIBUTES) return PW_E_EXISTS;
    DWORD head[24] = {0x46504244, 2}, index[1 + 8 * 8] = {0}, at = sizeof head;  // index flags 0: no constant fields
    PwPart part[10] = {{head, sizeof head}};
    for (uint32_t i = 0; i < j.n; i++) {
        const DWORD e[8] = {j.type[i], j.group[i], (DWORD)(j.inst[i] >> 32), (DWORD)j.inst[i], at, j.len[i] | 0x80000000, j.len[i], 0x00010000};  // compression word 0, committed 1
        memcpy(index + 1 + i * 8, e, sizeof e);
        part[1 + i] = {j.res[i], j.len[i]}, at += j.len[i];
    }
    const DWORD isize = 4 + j.n * 32;
    head[9] = j.n, head[11] = isize, head[15] = 3, head[16] = at;
    part[1 + j.n] = {index, isize};
    DWORD crc, n;
    int rc = PwFile(s, 0, part, (int)j.n + 2, &crc, &n);
    if (rc < 0) return rc;
    s->hdr.pkgCrc = crc, s->hdr.pkgLength = n;
    if (s->eaTo[0]) return PwPairCopy(s);  // no .ids, no .hdr: nothing can take it for a page
    ClHdrSeal(&s->hdr);
    ClIdsHdr* h = (ClIdsHdr*)s->ids;
    *h = {CL_IDS_MAGIC, s->idsN, j.lotId, j.gen, s->hdr.pkgCrc, ClCrc32(s->ids + sizeof *h, s->idsN * sizeof(ClU64)), 0};
    h->headerCrc = ClCrc32(s->ids, offsetof(ClIdsHdr, headerCrc));
    const PwPart ids = {s->ids, (DWORD)(sizeof *h + s->idsN * sizeof(ClU64))}, hdr = {&s->hdr, sizeof s->hdr};
    if ((rc = PwFile(s, 1, &ids, 1, &crc, &n)) < 0) return rc;
    return PwFile(s, 2, &hdr, 1, &crc, &n);
}
static int PwGuarded(PwSlot* s) {
    __try {
        return PwWork(s);
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return PW_E_FAULT;
    }
}
static void PwRunJob(CoJob* cj) {  // worker (CoRun, kind CO_PACK)
    PwSlot* s = &g_pw[cj->n];
    const int rc = PwGuarded(s);
    cj->ok = rc > 0;
    if (rc < 0) PwUnlink(s);
    if (s->eaTo[0]) {
        if (rc > 0) InterlockedIncrement(&g_pwPairs);
        PwPairLog(s, rc);
    } else if (rc < 0 && rc != PW_E_CANCEL)
        Log("clouded: own page failed take=%lu lot=0x%016I64X gen=%lu rc=%d error=%lu", (DWORD)s->job.take, s->job.lotId, (DWORD)s->job.gen, rc, s->err);
    AcquireSRWLockExclusive(&g_pwLock);
    const bool gone = s->cancel != 0;
    if (!gone) PwRelease(s), s->rc = rc, s->state = rc > 0 ? PW_DONE : PW_FAILED;
    ReleaseSRWLockExclusive(&g_pwLock);
    if (gone) PwUnlink(s), PwRelease(s), PwState(s, PW_FREE);
}

// before PwPackPost of the same take. false = refused (no slot, bad input, no memory), nothing kept
static bool PwPackMeta(const PwJob* j, const PwMeta* m) {
    wchar_t name[40], page[MAX_PATH];
    if (!j->take || !j->gen || !m->dir || !m->dir[0] || m->idsN > CL_IDS_MAX || (m->idsN && !m->ids)) return false;
    wchar_t eaTo[MAX_PATH] = L"";
    ClPageName(name, 40, j->lotId, j->gen);
    const int row = m->ea ? ClFind(g_clSet, g_clSetN, j->lotId) : -1;  // sim thread
    const DWORD eaSeal = row >= 0 && g_clSet[row].gen == j->gen ? g_clSet[row].seal : 0;  // 0 matches no header
    if (m->ea) {
        if (!PwPairName(page, m->dir, j->lotId, j->gen, L"own") || !PwPairName(eaTo, m->dir, j->lotId, j->gen, L"ea") || wcslen(m->ea) >= MAX_PATH) return false;
    } else if (_snwprintf_s(page, MAX_PATH - 8, _TRUNCATE, L"%s\\%s", m->dir, name) < 0) return false;  // 8: ".ids.tmp"
    BYTE* ids = (BYTE*)g_pwAlloc(sizeof(ClIdsHdr) + m->idsN * sizeof(ClU64));
    if (!ids) return false;
    if (m->idsN) memcpy(ids + sizeof(ClIdsHdr), m->ids, m->idsN * sizeof(ClU64));
    AcquireSRWLockExclusive(&g_pwLock);
    PwSlot* s = NULL;
    bool ok = !PwFind(j->take);
    for (PwSlot& x : g_pw) {
        if ((x.state == PW_BUSY || x.state == PW_DONE || x.state == PW_META || x.state == PW_DROP || x.state == PW_SWAPPED) && !_wcsicmp(x.page, page)) ok = false;  // two takes never share a file
        if (x.state == PW_FREE || (x.state == PW_FAILED && !s)) s = &x;
    }
    if (ok && s) {
        memset(s, 0, sizeof *s);
        s->state = PW_META, s->job.take = j->take, s->job.lotId = j->lotId, s->job.gen = j->gen, s->ids = ids, s->idsN = m->idsN;
        wcscpy_s(s->page, page), wcscpy_s(s->eaTo, eaTo), wcscpy_s(s->eaSrc, m->ea ? m->ea : L""), s->eaSeal = eaSeal;
        s->hdr.lotId = j->lotId, s->hdr.generation = j->gen, s->hdr.worldHash = m->world, s->hdr.gameGuid = m->guid, s->hdr.simTicks = m->ticks;
        s->hdr.linkStamp = m->stamp, s->hdr.objectCount = m->count, s->hdr.censusHash = m->census;
    }
    ReleaseSRWLockExclusive(&g_pwLock);
    if (!ok || !s) free(ids);
    return ok && s;
}
// true: the buffers (malloc) are the packer's, freed once whatever happens. false: they are still the caller's, nothing was posted
static bool PwPackPost(const PwJob* j) {
    ClU64 sum = 0;
    bool objs = false, script = false;
    if (!g_coThread || !j->n || j->n > 8) return false;
    for (uint32_t i = 0; i < j->n; i++) {
        if (!j->res[i] || !j->len[i]) return false;
        for (uint32_t k = 0; k < i; k++)
            if (j->res[k] == j->res[i] || (j->type[k] == j->type[i] && j->group[k] == j->group[i] && j->inst[k] == j->inst[i])) return false;
        objs |= j->type[i] == CL_T_OBJECTS && j->inst[i] == j->lotId, script |= j->type[i] == CL_T_SCRIPT && j->inst[i] == 1;
        sum += j->len[i];
    }
    if (!objs || !script || sum + 96 + 4 + j->n * 32 >= PW_PAGE_MAX) return false;
    CoJob* cj = (CoJob*)g_pwAlloc(sizeof(CoJob));
    if (!cj) return false;
    memset(cj, 0, sizeof *cj);
    AcquireSRWLockExclusive(&g_pwLock);
    ClU64 busy = sum;
    for (const PwSlot& x : g_pw)
        for (uint32_t i = 0; i < x.job.n; i++) busy += x.job.len[i];
    PwSlot* s = PwFind(j->take);
    const bool ok = s && s->state == PW_META && s->job.lotId == j->lotId && s->job.gen == j->gen && busy <= PW_JOBS_MAX;
    if (ok) s->job = *j, s->bytes = (DWORD)sum, s->state = PW_BUSY, cj->kind = CO_PACK, cj->n = (DWORD)(s - g_pw), cj->id = j->lotId, cj->gen = j->gen;
    ReleaseSRWLockExclusive(&g_pwLock);
    if (!ok) return free(cj), false;
    g_pwPost(cj);
    return true;
}
static int PwPackPoll(uint32_t take, uint32_t* crc, uint32_t* bytes) {
    AcquireSRWLockShared(&g_pwLock);
    const PwSlot* s = PwFind(take);
    int r = !s || s->state == PW_META ? PW_E_NONE : s->state == PW_BUSY ? 0 : s->rc;
    if (r > 0) *crc = s->hdr.pkgCrc, *bytes = s->hdr.pkgLength;
    ReleaseSRWLockShared(&g_pwLock);
    return r;
}
// The swap: fills the lot's row and hands the files over to it (sim thread). false: not a finished take, or a prune took its files
static bool PwPackRow(uint32_t take, bool keeps, ClLot* row) {
    AcquireSRWLockExclusive(&g_pwLock);
    PwSlot* s = PwFind(take);
    if (s && s->state != PW_DONE) s = NULL;
    if (s && s->eaTo[0]) s = NULL;  // shadow: never a row
    if (s) {
        wchar_t hdr[MAX_PATH];
        _snwprintf_s(hdr, MAX_PATH, _TRUNCATE, L"%s.hdr", s->page);
        ClU64 size = 0, hs = 0, t = 0;
        const ClPageHdr& h = s->hdr;
        if (!ClStat(s->page, &size, &t) || size != h.pkgLength || !ClStat(hdr, &hs, &t) || hs != sizeof h) s = NULL;
        else {
            row->id = h.lotId, row->count = h.objectCount, row->census = h.censusHash, row->worth = 0, row->ext = 0, row->defer = 0;
            row->flags = ClPageRowFlags(keeps), row->gen = h.generation, row->seal = h.headerCrc;
            s->made = 0, s->prunes = g_coPruneLeft, s->state = s->prunes > 0 ? PW_SWAPPED : PW_FREE;
        }
    }
    ReleaseSRWLockExclusive(&g_pwLock);
    return s != NULL;
}
static void PwPackCancel(uint32_t take) {
    AcquireSRWLockExclusive(&g_pwLock);
    PwSlot* s = PwFind(take);
    if (s && s->state == PW_BUSY) s->cancel = 1, s = NULL;  // the worker deletes and frees
    if (s) s->state = PW_DROP;
    ReleaseSRWLockExclusive(&g_pwLock);
    if (s) PwUnlink(s), PwRelease(s), PwState(s, PW_FREE);
}
