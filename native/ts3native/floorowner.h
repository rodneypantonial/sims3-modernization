// [EaCrashFixes] FloorOwnerScrub (default 1 on Steam 1.67, 0 on EA 1.69; active where every address below is mapped: Steam 1.67 and EA 1.69, retail is skipped;
// docs/handoff/floor-owner-scrub-0101.md): EA use-after-free in Build mode. The floor geometry's draw lists +0x2E0
// (0xA851F0, by index) and +0x268 (0xA85E40) hold the owners of its maps +0x278 / +0x298 without a reference; the rebuild,
// the reset, the reload and the single delete free owners and leave the lists as they are until the dirty flush refills
// them. Every list entry whose owner is freed is taken out: after the clears and single deletes the entries in neither map,
// before the reload all of them (it frees every +0x278 owner and allocates new ones of the same size, at count 0, in the
// same call). Aliases (map +0x298) borrow the base owner's vertex buffer (+0x70) without a reference: one whose buffer no
// +0x278 owner holds any more gets +0x70 = +0x78 = 0 and leaves the lists; the next rebuild (0xA89580) frees and re-creates
// every alias from +0x278. +0x2E0 keeps its length (the draw index is used outside), the entry becomes a static owner with
// count +0x78 = 0, which 0xA851F0 skips (cmp [edi+0x78],0); +0x268 is compacted (only walked begin to end). The refill 0xA8A490
// does not clear the entries past the end, so a queued draw with an index at or past the count is skipped too (not shown to
// happen, not ruled out: docs/51 I-1061-6).
static const DWORD kFoClearA = TS3A(0x00A89592), kFoResetA = TS3A(0x00A88A6F), kFoResetB = TS3A(0x00A88A7B), kFoReload = TS3A(0x00A9EE66),
    kFoSingleA = TS3A(0x00A89452), kFoSingleB = TS3A(0x00A89E7E), kFoFreeMap = TS3A(0x00A88650), kFoReloadFn = TS3A(0x00A89CB0),
    kFoOneFn = TS3A(0x00A890F0), kFoDraw = TS3A(0x00A851F0), kFoSlot = TS3A(0x01062698), kFoGeomVt = TS3A(0x01062680);
struct FloorOwnerCounters { volatile LONG on, clear, reload, single, staleDraws, scrubs, other, liveHw, pastDraws, us, maxUs; };
// entries taken out after a map clear / reload / single delete, draws that met a taken-out entry, scrubs run, geometries
// left alone (other vtable), most live owners collected (the size of the one buffer), draws skipped at an index past the count
extern "C" __declspec(dllexport) FloorOwnerCounters ts3native_floorowner = {};
__declspec(align(16)) static u8 g_foNone[0x80];  // the owner that draws nothing: every field 0
static DWORD* g_foLive;
static DWORD g_foCap, g_foN;
static DWORD g_foVt = kFoGeomVt;  // selftest swaps it and the four originals
typedef DWORD(__cdecl* FoFreeMapFn)(u8* map);
typedef DWORD(__fastcall* FoReloadCallFn)(u8* g);
typedef DWORD(__fastcall* FoOneCallFn)(u8* g, void* edx, DWORD a, DWORD b);
typedef void(__fastcall* FoDrawFn)(u8* g, void* edx, DWORD i, DWORD ctx);
static FoFreeMapFn g_foFreeMap = (FoFreeMapFn)(uintptr_t)kFoFreeMap;
static FoReloadCallFn g_foReload = (FoReloadCallFn)(uintptr_t)kFoReloadFn;
static FoOneCallFn g_foOne = (FoOneCallFn)(uintptr_t)kFoOneFn;
static FoDrawFn g_foDraw = (FoDrawFn)(uintptr_t)kFoDraw;
static SRWLOCK g_foLock = SRWLOCK_INIT;

// [CrashForensics] FloorFreedDrawCheck, buffers: the +0x70 of every base owner a clear or the reload is about to free, taken
// before the original runs (there +0x70 is zeroed before the free the owner ring sees). The single delete's buffer is in
// the owner ring (VbGuard, 0xA891CA, before the dtor).
struct FfBufEnt { DWORD vb, site; LONGLONG qpc; };
static FfBufEnt g_ffBuf[2048];  // ring, power of two
static DWORD g_ffBufSeq;
static bool g_foFix = false, g_ffOn = false;  // the six call hooks serve the fix (scrub), the detector (record), or both
static void FfRelease(const u8* g, DWORD site);
// docs/51 I-1061-3: the draws and the scrub take no common lock and assume one thread. Each thread seen at a hook or a draw
// is logged once (installed only with the fix or the detector on). 0 known, 1 the first thread, 2 another one.
static volatile LONG g_foTid[8];  // past 8 threads nothing more is logged; the second one already failed the run
static int FoThread(const char* at) {
    const LONG t = (LONG)GetCurrentThreadId();
    for (int i = 0; i < (int)_countof(g_foTid); i++) {
        const LONG was = InterlockedCompareExchange(&g_foTid[i], t, 0);
        if (was == t) return 0;
        if (was) continue;
        Log(i ? "floor owner threads: SECOND THREAD %lu at %s (first %lu)" : "floor owner threads: thread %lu at %s", t, at, g_foTid[0]);
        if (i && g_log != INVALID_HANDLE_VALUE) FlushFileBuffers(g_log);
        return i ? 2 : 1;
    }
    return 0;
}
static void FoLog() {
    static volatile DWORD at;
    static volatile LONG seen;
    const FloorOwnerCounters& k = ts3native_floorowner;
    const LONG kinds = (k.clear ? 1 : 0) | (k.reload ? 2 : 0) | (k.single ? 4 : 0) | (k.staleDraws ? 8 : 0) | (k.pastDraws ? 16 : 0);
    const DWORD now = GetTickCount();
    if (kinds == seen && now - at < 2000) return;  // a kind's first is always logged: the harness reads these
    seen = kinds, at = now;
    Log("ea fix: floor owner scrub: map clear %ld, reload %ld, single %ld, stale draws skipped %ld (%ld scrubs, past count %ld, %ld other geometry), scrub time total %ld us, max %ld us",
        k.clear, k.reload, k.single, k.staleDraws, k.scrubs, k.pastDraws, k.other, k.us, k.maxUs);
}
static LONGLONG FoQpcUs() {
    static LARGE_INTEGER f;
    LARGE_INTEGER t;
    if (!f.QuadPart) QueryPerformanceFrequency(&f);
    QueryPerformanceCounter(&t);
    return t.QuadPart / f.QuadPart * 1000000 + t.QuadPart % f.QuadPart * 1000000 / f.QuadPart;
}
static LONGLONG (*g_foClock)() = FoQpcUs;  // selftest makes one scrub slow
static volatile LONG g_foSlow;
static void FoTime(LONGLONG from) {
    const LONG us = (LONG)(g_foClock() - from);
    InterlockedExchangeAdd(&ts3native_floorowner.us, us);
    if (us > ts3native_floorowner.maxUs) ts3native_floorowner.maxUs = us;
    if (us > 50000 && !InterlockedExchange(&g_foSlow, 1)) Log("ea fix: floor owner scrub: slow call %ld us (over 50 ms, logged once)", us);
}
static bool FoPush(DWORD v) {
    if (g_foN == g_foCap) {
        const DWORD cap = g_foCap ? g_foCap * 2 : 1024;
        DWORD* const p = (DWORD*)realloc(g_foLive, cap * sizeof(DWORD));
        if (!p) return false;
        g_foLive = p, g_foCap = cap;
    }
    if (v) g_foLive[g_foN++] = v;
    return true;
}
// EA's own walk (0xA88650): map +4 buckets, +8 bucket count, +0xC size; node +8 owner, +0x10 next
template <class F> static bool FoWalk(const u8* map, F f) {
    if (!*(const DWORD*)(map + 0xC)) return true;
    const u8* const* const b = *(const u8* const* const*)(map + 4);
    const DWORD nb = *(const DWORD*)(map + 8);
    for (DWORD i = 0; i < nb; i++)
        for (const u8* node = b[i]; node; node = *(const u8* const*)(node + 0x10))
            if (u8* const own = *(u8* const*)(node + 8))
                if (!f(own)) return false;
    return true;
}
static int __cdecl FoCmp(const void* a, const void* b) {
    const DWORD x = *(const DWORD*)a, y = *(const DWORD*)b;
    return x < y ? -1 : x > y;
}
static bool FoIsLive(DWORD own) { return g_foN && bsearch(&own, g_foLive, g_foN, sizeof(DWORD), FoCmp) != NULL; }
static void FoSort() {
    if (g_foN) qsort(g_foLive, g_foN, sizeof(DWORD), FoCmp);
}
static void FoScrub(u8* g, volatile LONG* removed, bool allFreed = false) {  // allFreed: every +0x278 owner is about to go
    if (*(const DWORD*)g != g_foVt) {
        InterlockedIncrement(&ts3native_floorowner.other);
        FoLog();
        return;
    }
    const LONGLONG t0 = g_foClock();
    AcquireSRWLockExclusive(&g_foLock);
    // no memory for the sets: nothing is live, the whole floor is blank until the next refill (never a freed owner)
    g_foN = 0;
    bool ok = allFreed || FoWalk(g + 0x278, [](u8* o) { return FoPush(*(const DWORD*)(o + 0x70)); });  // the live buffers
    if (!ok) g_foN = 0;
    FoSort();
    FoWalk(g + 0x298, [](u8* o) {  // an alias of a freed buffer draws nothing, also if a fill lists it again before the rebuild
        DWORD* const vb = (DWORD*)(o + 0x70);
        if (*vb && !FoIsLive(*vb)) *vb = 0, *(DWORD*)(o + 0x78) = 0;
        return true;
    });
    g_foN = 0;
    ok = ok && !allFreed && FoWalk(g + 0x278, [](u8* o) { return FoPush((DWORD)(uintptr_t)o); }) &&
         FoWalk(g + 0x298, [](u8* o) { return FoPush(*(const DWORD*)(o + 0x70) ? (DWORD)(uintptr_t)o : 0); });
    if (!ok) g_foN = 0;
    FoSort();
    if ((LONG)g_foN > ts3native_floorowner.liveHw) ts3native_floorowner.liveHw = (LONG)g_foN;
    LONG n = 0;
    const DWORD none = (DWORD)(uintptr_t)g_foNone;
    for (DWORD* p = *(DWORD**)(g + 0x2E0); p != *(DWORD**)(g + 0x2E4); p++)
        if (*p && *p != none && !FoIsLive(*p)) *p = none, n++;
    DWORD* w = *(DWORD**)(g + 0x268);
    for (const DWORD* p = w; p != *(DWORD**)(g + 0x26C); p++) {
        if (FoIsLive(*p)) *w++ = *p;
        else n++;
    }
    *(DWORD**)(g + 0x26C) = w;
    ReleaseSRWLockExclusive(&g_foLock);
    InterlockedIncrement(&ts3native_floorowner.scrubs);
    FoTime(t0);
    if (n) InterlockedExchangeAdd(removed, n);
    FoLog();  // also with nothing removed, so the times print (at most every 2 s)
}
static DWORD __cdecl FoOwnerMapHook(u8* map) {  // 0xA88A6F: map = geometry +0x278
    FoThread("owner clear");
    FfRelease(map - 0x278, (DWORD)(uintptr_t)_ReturnAddress() - 5);
    const DWORD r = g_foFreeMap(map);
    if (g_foFix) FoScrub(map - 0x278, &ts3native_floorowner.clear);
    return r;
}
static DWORD __cdecl FoAliasMapHook(u8* map) {  // 0xA89592, 0xA88A7B: map = geometry +0x298 (aliases own no buffer)
    FoThread("alias clear");
    const DWORD r = g_foFreeMap(map);
    if (g_foFix) FoScrub(map - 0x298, &ts3native_floorowner.clear);
    return r;
}
static DWORD __fastcall FoReloadHook(u8* g) {
    FoThread("reload");
    FfRelease(g, (DWORD)(uintptr_t)_ReturnAddress() - 5);
    // before the call: its new owners take the freed addresses
    if (g_foFix) FoScrub(g, &ts3native_floorowner.reload, true);
    return g_foReload(g);
}
static DWORD __fastcall FoOneHook(u8* g, void* edx, DWORD a, DWORD b) {
    FoThread("single delete");
    const DWORD n0 = *(const DWORD*)(g + 0x284);  // map +0x278 size: unchanged = nothing was deleted
    const DWORD r = g_foOne(g, edx, a, b);
    if (g_foFix && *(const DWORD*)(g + 0x284) != n0) FoScrub(g, &ts3native_floorowner.single);
    return r;
}
// 0xA851F0 reads (*(g+0x2E0))[i] with 4-byte entries (a85201) and no bounds test; the count is end +0x2E4 - begin
static DWORD FoCount(const u8* g) { return (DWORD)(*(const DWORD* const*)(g + 0x2E4) - *(const DWORD* const*)(g + 0x2E0)); }
// the list is a vector (begin +0x2E0, end +0x2E4, end of its block +0x2E8: BuildDrawList pushes while end != +0x2E8, else grows)
static DWORD FoCap(const u8* g) { return (DWORD)(*(const DWORD* const*)(g + 0x2E8) - *(const DWORD* const*)(g + 0x2E0)); }
static void __fastcall FoDrawHook(u8* g, void* edx, DWORD i, DWORD ctx) {
    FoThread("draw +0x2E0");
    if (g_foFix && i >= FoCount(g)) {  // the tail can hold an owner freed after the refill left it there
        InterlockedIncrement(&ts3native_floorowner.pastDraws), FoLog();
        return;
    }
    if (g_foFix && (*(const DWORD* const*)(g + 0x2E0))[i] == (DWORD)(uintptr_t)g_foNone) InterlockedIncrement(&ts3native_floorowner.staleDraws), FoLog();
    g_foDraw(g, edx, i, ctx);
}
static bool (*g_foWrite)(void*, const void*, size_t) = Write;  // selftest makes one write fail
// the draw's vtable slot and all six call sites are checked before anything is written; a failed write puts back every
// site already written, so the hooks are all in or all out
static bool FoPatch(const CallSite* s, int count, DWORD* slot, DWORD draw) {
    if (!Readable(slot, 4) || *slot != draw) {
        Log("SKIP ea fix floor owner scrub: vtable slot 0x%08lX is not 0x%08lX, nothing written", (DWORD)(uintptr_t)slot, draw);
        return false;
    }
    void* at[8];
    DWORD now[8], was[8];
    if (count >= (int)_countof(at)) return false;
    for (int i = 0; i < count; i++) {
        const u8* p = (const u8*)(uintptr_t)s[i].site;
        if (!Readable(p, 5) || p[0] != 0xE8 || (DWORD)(s[i].site + 5 + *(const LONG*)(p + 1)) != s[i].target) {
            Log("SKIP ea fix floor owner scrub: call at 0x%08lX is not a call to 0x%08lX, nothing written", s[i].site, s[i].target);
            return false;
        }
        at[i] = (void*)(uintptr_t)(s[i].site + 1), now[i] = (DWORD)((uintptr_t)s[i].hook - (s[i].site + 5));
        memcpy(&was[i], at[i], 4);
    }
    at[count] = slot, now[count] = (DWORD)(uintptr_t)FoDrawHook, was[count] = draw;
    for (int i = 0; i <= count; i++) {
        if (g_foWrite(at[i], &now[i], 4)) continue;
        const DWORD err = GetLastError();
        int left = 0;
        while (i--) left += !g_foWrite(at[i], &was[i], 4);
        Log("FAIL ea fix floor owner scrub: write failed (err %lu), earlier sites put back (%d could not be), not installed", err, left);
        return false;
    }
    return true;
}
// [CrashForensics] FloorFreedDrawCheck (default 0, log only, Steam 1.67 and EA 1.69; needs FloorDrawCheck=1 and VbGuard=1, whose
// owner free ring it reads): proof that a drawn owner was freed. Every owner about to be drawn (+0x2E0: vtable slot, before
// the owner is read; +0x268: the draw callback's item) is looked up in that ring by address. An entry whose address is in an
// owner map of the geometry again is a reuse: dropped, counted, no hit. Works with the scrub off (control) and on.
struct FloorFreedCounters { volatile LONG on, checked, hitIdx, hitSeq, reused, unsure, hitBuf, bufReused, bufUnsure, past, hitPast; };
extern "C" __declspec(dllexport) FloorFreedCounters ts3native_floorfreed = {};
static bool g_ffInIdx;
static FoDrawFn g_ffNext;
static void FfStatus() {
    static volatile DWORD at;
    const DWORD now = GetTickCount();
    if (at && now - at < 2000) return;
    at = now | 1;
    const FloorFreedCounters& k = ts3native_floorfreed;
    Log("crash forensics: floor freed draw check: hits %ld (idx %ld, seq %ld), reused %ld, reused? %ld, buffer released %ld, buffer reused %ld, buffer reused? %ld, checked %ld, owner frees %ld (ring %lu)",
        k.hitIdx + k.hitSeq, k.hitIdx, k.hitSeq, k.reused, k.unsure, k.hitBuf, k.bufReused, k.bufUnsure, k.checked, g_vbOwnSeq, kVbRing);
    if (k.hitPast) Log("crash forensics: floor freed draw check: past count hits %ld", k.hitPast);
}
static int FfInMaps(const u8* g, DWORD own) {  // 1 in a map, 0 in neither, -1 unreadable
    __try {
        for (int m = 0x278; m <= 0x298; m += 0x20) {
            const u8* map = g + m;
            if (!*(const DWORD*)(map + 0xC)) continue;
            const u8* const* const b = *(const u8* const* const*)(map + 4);
            for (DWORD i = 0, nb = *(const DWORD*)(map + 8); i < nb; i++)
                for (const u8* node = b[i]; node; node = *(const u8* const*)(node + 0x10))
                    if (*(const DWORD*)(node + 8) == own) return 1;
        }
        return 0;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return -1; }
}
static void FfRelease(const u8* g, DWORD site) {
    if (!g_ffOn) return;
    LARGE_INTEGER q;
    QueryPerformanceCounter(&q);
    __try {
        if (*(const DWORD*)g != g_foVt) return;
        FoWalk(g + 0x278, [site, &q](u8* o) {
            const DWORD vb = *(const DWORD*)(o + 0x70);
            if (!*o && vb) g_ffBuf[g_ffBufSeq++ & (_countof(g_ffBuf) - 1)] = {vb, site, q.QuadPart};
            return true;
        });
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
}
static int FfBaseHolds(const u8* g, DWORD vb) {  // 1 a live base owns the buffer, 0 none does, -1 unreadable
    __try {
        return FoWalk(g + 0x278, [vb](u8* o) { return *o || *(const DWORD*)(o + 0x70) != vb; }) ? 0 : 1;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return -1; }
}
// an owner that passed the freed-owner check: is the buffer it draws one a freed base released? Pointer compare only.
static void FfBufCheck(const u8* g, DWORD own, bool idx, bool past) {
    FloorFreedCounters& k = ts3native_floorfreed;
    DWORD vb = 0, site = 0;
    __try {
        const u8* const o = (const u8*)(uintptr_t)own;
        if (*(const DWORD*)(o + 0x78)) vb = *(const DWORD*)(o + 0x70);  // count 0 is not drawn
    } __except (EXCEPTION_EXECUTE_HANDLER) { return; }
    if (!vb) return;
    LONGLONG at = 0;
    for (const FfBufEnt& e : g_ffBuf)
        if (e.vb == vb && e.qpc >= at) site = e.site, at = e.qpc;
    for (const VbEnt& e : g_vbOwnRing)
        if (e.seq && e.vb == vb && e.qpc >= at) site = e.code[0], at = e.qpc;
    if (!at) return;
    const int live = FfBaseHolds(g, vb);
    if (live == 1) {
        InterlockedIncrement(&k.bufReused);
        return;
    }
    const LONG n = InterlockedIncrement(live < 0 ? &k.bufUnsure : &k.hitBuf);
    if (past && live >= 0) InterlockedIncrement(&k.hitPast);
    if (n <= 8 || n % 100 == 0) {
        LARGE_INTEGER q;
        QueryPerformanceCounter(&q);
        Log("crash forensics: floor alias draw, buffer %s #%ld: owner 0x%08lX, buffer 0x%08lX, freed at %08lX, %.1f ms ago, path %s, geometry 0x%08lX%s",
            live < 0 ? "reused?" : "released", n, own, vb, site, g_cfQpf ? (double)(q.QuadPart - at) * 1000.0 / (double)g_cfQpf : -1.0,
            idx ? "+0x2E0" : "+0x268", (DWORD)(uintptr_t)g, past ? ", past count" : "");
        if (g_log != INVALID_HANDLE_VALUE) FlushFileBuffers(g_log);
    }
}
static void FfCheck(const u8* g, DWORD own, bool idx, bool past = false) {
    FloorFreedCounters& k = ts3native_floorfreed;
    InterlockedIncrement(&k.checked);
    const LONG top = g_vbOwnSeq;
    bool freed = false;
    for (LONG s = top; s > 0 && top - s < (LONG)kVbRing; s--) {  // newest first
        const VbEnt& e = g_vbOwnRing[(DWORD)(s - 1) & (kVbRing - 1)];
        if (e.seq != s || e.w != own) continue;
        const int live = FfInMaps(g, own);
        if (live == 1) {
            for (VbEnt& d : g_vbOwnRing)
                if (d.w == own) d.w = 0;
            InterlockedIncrement(&k.reused);
        } else {
            freed = true;  // its block is not read below
            const LONG n = InterlockedIncrement(live < 0 ? &k.unsure : idx ? &k.hitIdx : &k.hitSeq);
            if (past && live == 0) InterlockedIncrement(&k.hitPast);
            if (n <= 8 || n % 100 == 0) {
                LARGE_INTEGER q;
                QueryPerformanceCounter(&q);
                Log("crash forensics: floor %s #%ld: owner 0x%08lX, freed at %08lX %08lX %08lX, %.1f ms ago, path %s, geometry 0x%08lX%s",
                    live < 0 ? "freed draw reused?" : "FREED DRAW", n, own, e.code[0], e.code[1], e.code[2],
                    g_cfQpf ? (double)(q.QuadPart - e.qpc) * 1000.0 / (double)g_cfQpf : -1.0, idx ? "+0x2E0" : "+0x268", (DWORD)(uintptr_t)g, past ? ", past count" : "");
                if (g_log != INVALID_HANDLE_VALUE) FlushFileBuffers(g_log);
            }
        }
        break;
    }
    if (!freed) FfBufCheck(g, own, idx, past);
    FfStatus();
}
// mutant: ["detector reads past the block", "i < FoCap(g)", "true"]
// mutant: ["detector skips the slot past the count", "(!g_foFix && i < FoCap(g))", "false"]
// mutant: ["detector checks past count with the fix on", "!g_foFix && i < FoCap", "i < FoCap"]
// mutant: ["fix off: stale-draw read past the count", "g_foFix && (*", "(*"]
static void __fastcall FfDrawHook(u8* g, void* edx, DWORD i, DWORD ctx) {
    const bool geom = *(const DWORD*)g == g_foVt, past = geom && i >= FoCount(g);
    // EA draws a slot past the count too (no bounds test), so with the fix off it is looked up like any other while it is
    // inside the vector's block; past the block the index is unbounded and nothing is read
    const bool read = geom && (!past || (!g_foFix && i < FoCap(g)));
    const DWORD own = read ? (*(const DWORD* const*)(g + 0x2E0))[i] : 0;
    if (past) {
        const LONG n = InterlockedIncrement(&ts3native_floorfreed.past);
        if (n <= 8 || n % 100 == 0) {
            Log("crash forensics: floor draw past count #%ld: index %lu, count %lu, block %lu, owner 0x%08lX%s, geometry 0x%08lX", n, i,
                FoCount(g), FoCap(g), own, read ? "" : " (not read)", (DWORD)(uintptr_t)g);
            if (g_log != INVALID_HANDLE_VALUE) FlushFileBuffers(g_log);
        }
    }
    if (own && own != (DWORD)(uintptr_t)g_foNone) FfCheck(g, own, true, past);
    g_ffInIdx = true;
    g_ffNext(g, edx, i, ctx);
    g_ffInIdx = false;
}
static void FfSeqTap(const DWORD* item) {  // item: geometry, owner; the +0x2E0 draws were checked in FfDrawHook
    if (g_ffInIdx) return;
    __try {
        const u8* g = (const u8*)(uintptr_t)item[0];
        if (*(const DWORD*)g == g_foVt) FoThread("draw +0x268"), FfCheck(g, item[1], false);
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
}
// the scrub and the detector know the geometry by its vtable, whose slot 6 is the patched draw: without it they see nothing
static bool FoMapped(const DWORD* need, int n, DWORD vt, DWORD slot) {
    for (int i = 0; i < n; i++)
        if (!need[i]) return false;
    return vt && slot == vt + 0x18;
}
// after the six call hooks: the draw slot then holds FoDrawHook, which is chained
static void FfInstall() {
    DWORD* const slot = (DWORD*)(uintptr_t)kFoSlot;
    const DWORD hook = (DWORD)(uintptr_t)FfDrawHook;
    g_ffNext = (FoDrawFn)(uintptr_t)*slot;
    if (!g_foWrite(slot, &hook, 4)) {
        Log("FAIL crash forensics floor freed draw check: draw slot not written (err %lu)", GetLastError());
        return;
    }
    g_fdDrawTap = FfSeqTap;
    g_ffOn = true;
    ts3native_floorfreed.on = 1;
    Log("OK   crash forensics floor freed draw check (FloorFreedDrawCheck=1): both floor draw paths against the owner free ring "
        "and the released buffers");
}
// [EaCrashFixes] FloorOwnerScrub without a row: 1 on Steam 1.67 (passed in game), 0 on EA 1.69 (gate only, not run in game)
static const int FO_DEF = TS3A_PICK(1, 0, 0);
static bool FoWanted(const wchar_t* ini) { return GetPrivateProfileIntW(L"EaCrashFixes", L"FloorOwnerScrub", FO_DEF, ini) != 0; }
static bool ApplyFloorOwnerScrub(const wchar_t* ini) {
    const bool fix = FoWanted(ini);
    bool det = GetPrivateProfileIntW(L"CrashForensics", L"FloorFreedDrawCheck", 0, ini) != 0;
    if (det && (!g_fdOn || !g_vbOn)) {
        Log("SKIP crash forensics floor freed draw check: needs Steam 1.67 or EA 1.69, FloorDrawCheck=1, VbGuard=1 and the draw slot as expected");
        det = false;
    }
    if (!fix && !det) return false;
    const DWORD need[] = {kFoClearA, kFoResetA, kFoResetB, kFoReload, kFoSingleA, kFoSingleB, kFoFreeMap, kFoReloadFn, kFoOneFn, kFoDraw, kFoSlot};
    if (!FoMapped(need, _countof(need), kFoGeomVt, kFoSlot)) {
        Log("SKIP ea fix floor owner scrub: sites not mapped on this exe build (Steam 1.67 and EA 1.69 only), switch inactive");
        return false;
    }
    const CallSite s[] = {{kFoClearA, kFoFreeMap, (void*)FoAliasMapHook}, {kFoResetA, kFoFreeMap, (void*)FoOwnerMapHook},
        {kFoResetB, kFoFreeMap, (void*)FoAliasMapHook}, {kFoReload, kFoReloadFn, (void*)FoReloadHook},
        {kFoSingleA, kFoOneFn, (void*)FoOneHook}, {kFoSingleB, kFoOneFn, (void*)FoOneHook}};
    g_foFix = fix;
    if (!FoPatch(s, _countof(s), (DWORD*)(uintptr_t)kFoSlot, kFoDraw)) return false;
    if (fix) {
        ts3native_floorowner.on = 1;
        Log("OK   ea fix floor owner scrub (FloorOwnerScrub=1): floor draw lists scrubbed after each owner free");
    }
    if (det) FfInstall();
    return fix || ts3native_floorfreed.on;
}
