// ReplayCloneProvider: P4 part B (docs/94 §16.5, §21; 0.29.0). The P4CloneProvider of p4.cpp on top of replay.cpp's clone
// (Lots=replay) and snap.cpp's P3 version of the same cut. Included by ts3native.cpp after p4.cpp; registered by
// PcRegister when P4 (Mode=1) and the replay clone are both on.
//
// cut (sim, the async START, before the job is queued; AsyncBusy() must be false so +0x918 is free):
//   +0x918 taken; §8.5 steps 2-4: ApplyPendingUpdates 0x82C420 when P+0x10E, the deferred quadtree flush 0x666A40 on every
//   lot Q with +0x4C set, first use (RoomGraph_FirstUse 0x63D2F0) of every unbuilt lot LotTable_Contains accepts; then a
//   forced P3 cut (SpCut: images + the replay's RpCut, which publishes the ring position); then the snapshot of what the
//   clone does not hold: the routing world's bytes, P's bytes, the A* stamp word, the active lot id (I-94-87), a private
//   copy of P's footprint grid (+0xDC, when P3's grid image changed), the lock-key sets (fp+0x20, when a lock-key IC ran),
//   the live high-cost map headers and the blockedNodeMap sentinel. The consumer is held at that position (g_rpHoldAt).
// acquire (worker): waits (bounded) until the consumer reached the position and is idle, then takes g_rpUse (exclusive:
//   the consumer cannot drain while the clone run reads the clone) and builds the working copy: the world bytes with an
//   unlocked private +0x918, +0x95C = the clone's P (its own fields over the cut's P bytes: the map, the lot table), P's
//   grid -> the private copy, P+0xBC and every clone Q's +0x28 -> a private A* search object (0x61BF60), R (+0x54) from
//   the P3 R image, the 10 high-cost maps from the P3 tiles, blockedNodeMap rebuilt from the P3 image, every clone
//   footprint's fp+0x20 -> the private lock-key set. Refusals: P4_AB_EPOCH (an older cut, the epoch or active lot moved,
//   the consumer passed the position), P4_AB_MAT (no clone, timeout, a copy failed).
// release (worker): the lots the clone run wrote (or every lot) are rebased at the next cut; DISCARD (fault) rebuilds the
//   clone and drops the A* object; WRAP drops the A* object (fresh stamps next time); the hold and g_rpUse are released.
// Left live (read-only in a search, load-time state; docs/94 §21): G cells, passability maps, shoreline trees and body
// table (rebuilt only at a G build), the water planner +0x960, lot-edge data, the non-routing roots of docs/101.

static const DWORD kPcWorldSz = 0xA00;   // the routing world object reaches past +0x994 (docs/101); 0xA00 covers it
static const DWORD kPcGridRec = 0x50;    // footprint grid record (chain +0x48) [size inferred, I-94-131]
static const DWORD kPcHoldMs = 3000;
static const DWORD kPcWaitMs = 50;
static const DWORD kPcKeyMagic = 0x4B455953;  // "SEYK" in the 16-byte header of our lock-key set copies

struct PcBlocks { void* p[4096]; int n; PcBlocks* next; };
struct PcGrid { volatile LONG refs; u8* cells; DWORD nCells; PcBlocks* blk; const SpImg* img; };
struct PcKeys { volatile LONG refs; RpTab map; PcBlocks* blk; };  // live set -> private set (16-byte header: origin)
struct PcCut {
    DWORD ver; LONG epoch; LONG ok;
    SpVer* v;
    u8 world[kPcWorldSz];
    u8 p[0x110];
    DWORD stamp;
    u64 active;
    PcGrid* grid;
    PcKeys* keys;
    DWORD hcHdr[16 * 4]; DWORD nHc;  // live high-cost map vector entries (16 bytes each)
    DWORD bnmSentinel;
};
static PcCut g_pcCut;                 // the latest armed cut (sim writes it at cut, the worker reads it after the hold)
static SRWLOCK g_pcCutLock = SRWLOCK_INIT;
static PcGrid* g_pcGridLast;          // sim: the last grid copy (shared while P3's grid image is unchanged)
static PcKeys* g_pcKeysLast;

// game entry points (thiscall as fastcall; the selftest points them at fakes or NULL = skipped)
typedef void(__fastcall* PcThisFn)(const u8* self, void*);
static PcThisFn g_pcApplyPending = (PcThisFn)(uintptr_t)0x0082C420;   // RoutingWorld_ApplyPendingUpdates (world)
static PcThisFn g_pcFlushDeferred = (PcThisFn)(uintptr_t)0x00666A40;  // LotQuadTree_FlushDeferred (Q)
typedef void*(__fastcall* PcCtorFn)(void* self, void*);
static PcCtorFn g_pcAstarCtor = (PcCtorFn)(uintptr_t)0x0061BF60;     // cAStarSearch ctor (0x9C90 bytes, docs/18)

// --- small arena (our heap; freed as a whole) ---
static void* PcAlloc(PcBlocks*& b, DWORD n) {
    if (!b || b->n == 4096) {
        PcBlocks* nb = (PcBlocks*)RpAlloc(sizeof(PcBlocks));
        if (!nb) return NULL;
        nb->n = 0, nb->next = b, b = nb;
    }
    void* p = RpAlloc(n ? n : 4);
    if (p) b->p[b->n++] = p;
    return p;
}
static void PcFreeBlocks(PcBlocks* b) {
    while (b) { for (int i = 0; i < b->n; i++) RpFree(b->p[i]); PcBlocks* nx = b->next; RpFree(b); b = nx; }
}
static void PcGridRel(PcGrid* g) { if (g && !InterlockedDecrement(&g->refs)) { PcFreeBlocks(g->blk); RpFree(g); } }
static void PcKeysRel(PcKeys* k) { if (k && !InterlockedDecrement(&k->refs)) { PcFreeBlocks(k->blk); RpTabFree(k->map); RpFree(k); } }

// P's footprint grid +0xDC (32-byte cells: buckets +4, count +8, records chained at +0x48), deep-copied in chain order
static PcGrid* PcGridCopy(const u8* P) {
    PcGrid* g = (PcGrid*)RpAlloc(sizeof(PcGrid));
    if (!g) return NULL;
    memset(g, 0, sizeof(*g));
    g->refs = 1;
    bool ok = true;
    __try {
        const u8* cb = RpP(P + 0xDC);
        const u8* ce = RpP(P + 0xE0);
        const DWORD n = cb && ce > cb ? (DWORD)(ce - cb) / 32 : 0;
        if (n > (1u << 20)) ok = false;
        g->nCells = n;
        g->cells = n && ok ? (u8*)PcAlloc(g->blk, n * 32) : NULL;
        if (n && !g->cells) ok = false;
        for (DWORD c = 0; ok && c < n; c++) {
            const u8* lc = cb + c * 32;
            u8* pc = g->cells + c * 32;
            memcpy(pc, lc, 32);
            const DWORD* bk = (const DWORD*)RpP(lc + 4);
            const DWORD nb = RpD(lc + 8);
            if (!bk || !nb || nb > (1u << 20)) continue;
            DWORD* nbk = (DWORD*)PcAlloc(g->blk, (nb + 1) * 4);
            if (!nbk) { ok = false; break; }
            nbk[nb] = bk[nb];  // the end bucket keeps its value
            for (DWORD i = 0; i < nb && ok; i++) {
                DWORD* link = &nbk[i];
                *link = 0;
                for (const u8* r = (const u8*)(uintptr_t)bk[i]; r; r = RpP(r + 0x48)) {
                    u8* nr = (u8*)PcAlloc(g->blk, kPcGridRec);
                    if (!nr) { ok = false; break; }
                    memcpy(nr, r, kPcGridRec);
                    *(DWORD*)(nr + 0x48) = 0;
                    *link = (DWORD)(uintptr_t)nr;
                    link = (DWORD*)(nr + 0x48);
                }
            }
            *(DWORD**)(pc + 4) = nbk;
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) { ok = false; }
    if (!ok) { PcGridRel(g); return NULL; }
    return g;
}

// lock-key sets (docs/101 §6: object 0x30, vtable 0x1043918, ref +4, id vectors +8..+0x10 and +0x1C..+0x24 of u64)
// reached through every live footprint in the planner's map; one private copy per set
static u8* PcKeyCopy(PcKeys* k, const u8* set) {
    if (DWORD* v = RpTabFind(k->map, (DWORD)(uintptr_t)set)) return (u8*)(uintptr_t)*v;
    u8* h = (u8*)PcAlloc(k->blk, 16 + 0x30);
    if (!h) return NULL;
    *(const u8**)h = set, *(DWORD*)(h + 4) = kPcKeyMagic, *(DWORD*)(h + 8) = *(DWORD*)(h + 12) = 0;
    u8* c = h + 16;
    memcpy(c, set, 0x30);
    *(LONG*)(c + 4) = RP_BIAS;  // nobody's release deletes it
    for (DWORD off = 8; off <= 0x1C; off += 0x14) {
        const u8* b = RpP(set + off);
        const u8* e = RpP(set + off + 4);
        const DWORD n = b && e > b && (DWORD)(e - b) <= (1u << 16) * 8 ? (DWORD)(e - b) : 0;
        u8* d = (u8*)PcAlloc(k->blk, n);
        if (!d) return NULL;
        if (n) memcpy(d, b, n);
        *(u8**)(c + off) = d, *(u8**)(c + off + 4) = d + n, *(u8**)(c + off + 8) = d + n;
    }
    if (!RpTabPut(k->map, (DWORD)(uintptr_t)set, (DWORD)(uintptr_t)c)) return NULL;
    return c;
}
static PcKeys* PcKeysCopy(const u8* P) {
    PcKeys* k = (PcKeys*)RpAlloc(sizeof(PcKeys));
    if (!k) return NULL;
    memset(k, 0, sizeof(*k));
    k->refs = 1;
    bool ok = true;
    __try {
        const u8* M = RpP(P + 0x24);
        const DWORD mb = M ? RpD(M + 8) : 0;
        const DWORD* lb = M ? (const DWORD*)RpP(M + 4) : NULL;
        for (DWORD i = 0; ok && mb > 1 && i < mb; i++)
            for (const u8* nd = (const u8*)(uintptr_t)lb[i]; nd && ok; nd = RpP(nd + 0x10)) {
                const u8* fp = RpP(nd + 8) ? RpP(RpP(nd + 8) + 8) : NULL;
                const RpCls* c = fp ? RpClass(RpD(fp)) : NULL;
                if (!c || c->child) continue;  // the child class has no +0x20 set
                const u8* set = RpP(fp + 0x20);
                if (set && !PcKeyCopy(k, set)) ok = false;
            }
    } __except (EXCEPTION_EXECUTE_HANDLER) { ok = false; }
    if (!ok) { PcKeysRel(k); return NULL; }
    return k;
}

static u64 PcActiveLot() {
    __try {
        const u8* wm = *g_spWmSlot;
        const u8* a = wm ? RpP(wm + 0xB0) : NULL;
        return a ? ((u64)RpD(a + 0x4C) << 32) | RpD(a + 0x48) : 0;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return 0; }
}

// H20c (docs/109 §8.9, 0.30.0): a lot graph whose pending portal adds +0x54 or pending removes +0x64 (8-byte ids) are not
// empty. A clone run's quadtree unpin (0x639A80, H13) would move +0x54 into +0x44 through the game's grow 0x8B70E0, which
// EA-frees the old buffer (ours, from RpAlloc: heap corruption), and apply +0x64 through 0x635EE0. Filled only while a plan
// has the lot pinned (LotRouting_AddPortal 0x6379E0 branch at 0x637BAF on P+0xC8) [verified disassembly]; expected never at
// a START (I-109-37), so such a cut or clone is refused, not rebased
static bool PcPortalPending(const u8* g) { return RpD(g + 0x58) != RpD(g + 0x54) || RpD(g + 0x68) != RpD(g + 0x64); }

// §8.5 steps 2-4 at the async START (sim, +0x918 held): the game's own writers, so P1's leaves record them for the clone.
// Returns the lots left with pending portal changes (H20c: the cut is refused)
static int PcPrepare(const u8* world, const u8* P) {
    Ts3nCounters& k = ts3native_counters;
    int pend = 0;
    __try {
        if (P[0x10E] && g_pcApplyPending) { g_pcApplyPending(world, NULL); k.snPcPending++; }
        const int n = RpLiveLots(P, g_rpLive, kRpMaxLots);
        for (int i = 0; i < n; i++) {
            u8* g = g_rpLive[i].node + 0x10;
            for (u8* const* qp = *(u8* const* const*)(g + 0x74); qp && qp < *(u8* const* const*)(g + 0x78); qp++)
                if (*qp && (*qp)[0x4C] && g_pcFlushDeferred) { g_pcFlushDeferred(*qp, NULL); k.snPcFlushed++; }
            if (!g[0x8C] && g_rpContains(P, NULL, (DWORD)g_rpLive[i].key, (DWORD)(g_rpLive[i].key >> 32)) &&
                g_rpFirstUse(P, NULL, g, *(const WORD*)(g + 0x16C)))
                k.snPcFirstUse++;
            if (PcPortalPending(g)) pend++;
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) { k.snPcFaults++; }
    return pend;
}

static DWORD PcCutFn() {
    Ts3nCounters& k = ts3native_counters;
    if (!g_rpOn || !g_spOn || AsyncBusy()) { k.snPcRefused[0]++; return 0; }
    const u8* world = *g_spWorldSlot;
    const u8* P = world ? RpP(world + 0x95C) : NULL;
    if (!P) { k.snPcRefused[0]++; return 0; }
    static const DWORD kInf = 0xFFFFFFFF;
    void* lk = (void*)(world + 0x918);
    if (g_spAcq(lk, NULL, &kInf) <= 0) { k.snPcRefused[0]++; return 0; }
    LARGE_INTEGER t0;
    QueryPerformanceCounter(&t0);
    const int pend = PcPrepare(world, P);
    if (pend) k.snPcPortalPend[0]++;
    g_spLastCut = GetTickCount64();
    const bool cut = SpCut(world, true) && SpTilesAll(g_spCur);  // P3 images (every tile: PcHighCost reads them all) + RpCut
    AcquireSRWLockExclusive(&g_pcCutLock);
    PcCut& c = g_pcCut;
    SpVerRel(c.v);
    c.v = NULL, c.ok = 0, c.ver = 0;
    if (cut && !pend && g_spCur && g_rpHave && !g_rpNeedEpoch && g_rpPub) {
        __try {
            memcpy(c.world, world, kPcWorldSz);
            memcpy(c.p, P, sizeof(c.p));
            c.stamp = *g_p4StampLive;
            c.nHc = 0;
            const DWORD nh = RpD(world + 0x8C + 0x7AC);
            const u8* hv = RpP(world + 0x8C + 0x7C0);
            if (hv && nh <= 16) { memcpy(c.hcHdr, hv, nh * 16); c.nHc = nh; }
            const DWORD* bk = (const DWORD*)RpP(world + 0x8C + 0x360);
            c.bnmSentinel = bk ? bk[RpD(world + 0x8C + 0x364)] : 0;
            c.ok = 1;
        } __except (EXCEPTION_EXECUTE_HANDLER) { c.ok = 0; }
        c.active = PcActiveLot();
        c.epoch = g_spEpoch;
        // grid: a new copy only when P3's grid image changed (else shared)
        const SpImg* gi = g_spCur->w[SP_GRID];
        if (!g_pcGridLast || g_pcGridLast->img != gi) {
            PcGrid* ng = PcGridCopy(P);
            if (ng) { ng->img = gi; PcGridRel(g_pcGridLast); g_pcGridLast = ng; } else c.ok = 0;
        }
        if (g_spKeysDirty || !g_pcKeysLast) {
            PcKeys* nk = PcKeysCopy(P);
            if (nk) { PcKeysRel(g_pcKeysLast); g_pcKeysLast = nk; g_spKeysDirty = 0; } else c.ok = 0;
        }
        PcGridRel(c.grid), PcKeysRel(c.keys);
        c.grid = g_pcGridLast, c.keys = g_pcKeysLast;
        if (c.grid) InterlockedIncrement(&c.grid->refs);
        if (c.keys) InterlockedIncrement(&c.keys->refs);
        if (c.ok) {
            c.v = SpVerRef(g_spCur);
            c.ver = g_rpPub;
            g_rpHoldUntil = GetTickCount64() + kPcHoldMs;
            g_rpHoldAt = c.ver;
        }
    }
    const DWORD ver = c.ok ? c.ver : 0;
    ReleaseSRWLockExclusive(&g_pcCutLock);
    g_spRel(lk, NULL);
    const LONG us = UsSince(t0);
    InterlockedExchangeAdd(&k.snPcCutUs, us);
    Max(&k.snPcCutMaxUs, us);
    if (!ver) k.snPcRefused[1]++; else k.snPcCuts++;
    if (g_rpThreaded) SetEvent(g_rpEvent);
    return ver;
}

// --- the working copy (worker only) ---
struct PcWork {
    u8* world;           // kPcWorldSz, 16-aligned
    CRITICAL_SECTION cs; bool csInit;
    u8* astar;           // private cAStarSearch (NULL: none made, e.g. offline tests)
    LONG fresh;
    const SpImg* rImg; u8* r;  DWORD rCap;   // R: table + records from the P3 image
    u8* hc[16]; DWORD hcCap; const SpImg** tileImg; int nTiles, tw, th;  // high-cost maps from the P3 tiles
    DWORD hcVec[16 * 4];
    const SpImg* bnmImg; u8* bnm; DWORD bnmCap;  // blockedNodeMap buckets + nodes
    PcGrid* grid;        // held for the run
    PcKeys* keysAll[64]; int nKeys; const RpClone* clone;  // every lock-key table this clone's footprints may point into
    SpVer* v;
    DWORD ver;
    bool held;           // g_rpUse taken
};
static PcWork g_pcWork;

static u8* PcGrow(u8*& buf, DWORD& cap, DWORD need) {
    if (need <= cap && buf) return buf;
    RpFree(buf);
    buf = (u8*)RpAlloc(need);
    cap = buf ? need : 0;
    return buf;
}

static bool PcAstar(PcWork& w) {
    if (w.astar || !g_pcAstarCtor) return true;
    u8* a = (u8*)g_rpNew(0x9C90, 0x00FEC594, 0, 0, 0, 0);  // as the P init 0x62E9F1
    if (!a) return false;
    __try { g_pcAstarCtor(a, NULL); } __except (EXCEPTION_EXECUTE_HANDLER) { return false; }
    *(LONG*)(a + 4) = RP_BIAS;  // ours: no game release deletes it
    w.astar = a;
    w.fresh = 1;
    return true;
}
static void PcAstarDrop(PcWork& w) {
    u8* a = w.astar;
    w.astar = NULL;
    if (!a) return;
    __try { *(LONG*)(a + 4) = 1; ((RpDtorFn)(uintptr_t)RpD(RpP(a)))(a, NULL, 1); }  // deleting dtor 0x61EB20: nodes back to the pools
    __except (EXCEPTION_EXECUTE_HANDLER) { ts3native_counters.snPcFaults++; }
}

// R (+0x54: w, h, table +8, records +0xC, size +0x10) from the P3 image [w, h, size][table w*h*4][records]
static bool PcR(PcWork& w, const SpImg* img) {
    u8* r = w.world + 0x54;
    if (!img || img->size < 12) return true;  // no image (no routing world data): the copy keeps the cut's words
    const DWORD rw = *(const DWORD*)img->data, rh = *(const DWORD*)(img->data + 4), size = *(const DWORD*)(img->data + 8);
    if (!rw || !rh) return true;
    const DWORD n = img->size - 12;
    if (n != rw * rh * 4 + size) return false;
    if (w.rImg != img) {
        if (!PcGrow(w.r, w.rCap, n)) return false;
        memcpy(w.r, img->data + 12, n);
        w.rImg = img;
    }
    *(u8**)(r + 8) = w.r, *(u8**)(r + 0xC) = w.r + rw * rh * 4;
    return true;
}

// the 10 high-cost maps from the P3 tiles (only tiles whose image changed are copied)
static bool PcHighCost(PcWork& w, const PcCut& c, const SpVer* v) {
    u8* g = w.world + 0x8C;
    const DWORD gw = RpD(g + 0x7A0), gh = RpD(g + 0x7A4), nh = c.nHc;
    if (!v->tiles || !nh || !gw || !gh) return true;
    if (gw > 65536 || gh > 65536 || nh > 16) return false;
    const DWORD cells = gw * gh;
    if (w.tw != v->tw || w.th != v->th || w.hcCap != cells) {  // shape changed: everything again
        for (int m = 0; m < 16; m++) { RpFree(w.hc[m]); w.hc[m] = NULL; }
        RpFree((void*)w.tileImg);
        w.tileImg = (const SpImg**)RpAlloc(sizeof(SpImg*) * v->tw * v->th);
        if (!w.tileImg) return false;
        memset((void*)w.tileImg, 0, sizeof(SpImg*) * v->tw * v->th);
        w.tw = v->tw, w.th = v->th, w.hcCap = cells;
        for (DWORD m = 0; m < nh; m++) if (!(w.hc[m] = (u8*)RpAlloc(cells))) return false; else memset(w.hc[m], 0, cells);
    }
    for (int t = 0; t < v->tw * v->th; t++) {
        const SpImg* ti = v->tiles[t];
        if (!ti || w.tileImg[t] == ti) continue;
        const DWORD tx = t % v->tw, tz = t / v->tw;
        const DWORD x0 = tx * kSpTile, z0 = tz * kSpTile;
        const DWORD x1 = x0 + kSpTile < gw ? x0 + kSpTile : gw, z1 = z0 + kSpTile < gh ? z0 + kSpTile : gh;
        const u8* p = ti->data;
        const u8* e = ti->data + ti->size;
        for (DWORD m = 0; m < nh; m++) {
            if (p + 4 > e) return false;
            const DWORD has = *(const DWORD*)p;
            p += 4;
            if (!has) continue;
            for (DWORD z = z0; z < z1; z++) {
                if (p + (x1 - x0) > e) return false;
                memcpy(w.hc[m] + z * gw + x0, p, x1 - x0);
                p += x1 - x0;
            }
        }
        w.tileImg[t] = ti;
    }
    memcpy(w.hcVec, c.hcHdr, nh * 16);
    for (DWORD m = 0; m < nh; m++) {
        DWORD* hv = w.hcVec + m * 4;
        if (!hv[0]) continue;  // the live map is empty: so is ours
        hv[0] = (DWORD)(uintptr_t)w.hc[m], hv[1] = hv[2] = (DWORD)(uintptr_t)(w.hc[m] + cells);
    }
    *(DWORD**)(g + 0x7C0) = w.hcVec, *(DWORD**)(g + 0x7C4) = w.hcVec + nh * 4, *(DWORD**)(g + 0x7C8) = w.hcVec + nh * 4;
    return true;
}

// blockedNodeMap (G+0x35C: buckets +0x360, count +0x364, size +0x368; node {key, byte, next}; bucket key % count) from the
// P3 image (sorted (key << 32 | byte) pairs)
static bool PcBnm(PcWork& w, const PcCut& c, const SpImg* img) {
    u8* g = w.world + 0x8C;
    const DWORD nb = RpD(g + 0x364);
    if (!img || !nb || nb > (1u << 24)) return true;
    const DWORD n = img->size / 8;
    const DWORD need = (nb + 1) * 4 + n * 12;
    if (w.bnmImg != img || RpD(g + 0x360) != (DWORD)(uintptr_t)w.bnm) {
        if (!PcGrow(w.bnm, w.bnmCap, need)) return false;
        DWORD* bk = (DWORD*)w.bnm;
        memset(bk, 0, nb * 4);
        bk[nb] = c.bnmSentinel;
        u8* nodes = w.bnm + (nb + 1) * 4;
        const u64* e = (const u64*)img->data;
        for (DWORD i = 0; i < n; i++) {
            u8* nd = nodes + i * 12;
            const DWORD key = (DWORD)(e[i] >> 32);
            *(DWORD*)nd = key, *(DWORD*)(nd + 4) = (DWORD)e[i] & 0xFF, *(DWORD*)(nd + 8) = bk[key % nb];
            bk[key % nb] = (DWORD)(uintptr_t)nd;
        }
        w.bnmImg = img;
    }
    *(u8**)(g + 0x360) = w.bnm;
    *(DWORD*)(g + 0x368) = n;
    return true;
}

// every clone footprint's fp+0x20 -> the private set of the live set it stood for. A footprint copied from live holds the
// live set; one re-pointed at an earlier acquire holds our copy, whose 16-byte header names the live set (origin, magic).
// The tables of earlier cuts stay alive while this clone lives (PcWork.keysAll), so those headers can be read.

static bool PcKeysApply(const PcKeys* k, const RpTab& t) {
    if (!k) return true;  // no table (no lock-key set anywhere at the cut)
    for (DWORD i = 0; i < t.cap; i++) {
        if (t.k[i] <= 1) continue;
        u8* fp = (u8*)(uintptr_t)t.v[i];
        const RpCls* c = RpClass(*(const DWORD*)fp);
        if (!c || c->child) continue;
        const u8* set = *(u8**)(fp + 0x20);
        if (!set) continue;
        const u8* origin = *(const DWORD*)(set - 12) == kPcKeyMagic ? *(const u8* const*)(set - 16) : set;
        const DWORD* v = RpTabFind(k->map, (DWORD)(uintptr_t)origin);
        if (!v) return false;  // a set the cut did not see (a lock-key IC after the cut): refused, never the live one
        *(u8**)(fp + 0x20) = (u8*)(uintptr_t)*v;
    }
    return true;
}

static int PcAcquire(DWORD ver, P4Clone* out) {
    Ts3nCounters& k = ts3native_counters;
    PcWork& w = g_pcWork;
    if (!g_rpOn || !g_rpHave) { k.snPcRefused[2]++; return P4_AB_MAT; }
    // the consumer reaches the position (it stops there) and is idle; offline tests drain here
    const ULONGLONG until = GetTickCount64() + kPcWaitMs;
    for (;;) {
        if (!g_rpThreaded) RpDrain(false);
        if (g_rpTail == ver) break;
        if ((DWORD)(ver - g_rpTail) > (DWORD)(g_rpHead - g_rpTail)) { k.snPcRefused[3]++; return P4_AB_EPOCH; }  // passed it
        if (GetTickCount64() > until) { k.snPcRefused[4]++; return P4_AB_MAT; }
        if (g_rpThreaded) SetEvent(g_rpEvent);
        Sleep(0);
    }
    AcquireSRWLockExclusive(&g_rpUse);
    w.held = true;
    AcquireSRWLockShared(&g_pcCutLock);
    const PcCut& c = g_pcCut;
    int why = -1;
    if (g_rpTail != ver || c.ver != ver || !c.ok) why = P4_AB_EPOCH, k.snPcRefused[3]++;
    else if (c.epoch != g_spEpoch || PcActiveLot() != c.active) why = P4_AB_EPOCH, k.snPcRefused[5]++;  // I-94-87: refuse
    else if (!g_rpClone || g_rpNeedEpoch) why = P4_AB_MAT, k.snPcRefused[2]++;
    else
        for (int i = 0; i < g_rpClone->nLots; i++)  // H20c on the clone itself (what the run reads)
            if (g_rpClone->lots[i].node && PcPortalPending(RpGraph(g_rpClone->lots[i].node))) { why = P4_AB_MAT, k.snPcPortalPend[1]++; break; }
    if (why < 0) {
        LARGE_INTEGER t0;
        QueryPerformanceCounter(&t0);
        bool ok = true;
        __try {
            if (!w.world) w.world = (u8*)RpAlloc(kPcWorldSz);
            if (!w.world) ok = false;
            else {
                memcpy(w.world, c.world, kPcWorldSz);
                // +0x918: our own unlocked lock (CRITICAL_SECTION at +0, count +0x20, flag +0x24 = CS kind; 0x4E16F0)
                if (!w.csInit) { InitializeCriticalSection(&w.cs); w.csInit = true; }
                memcpy(w.world + 0x918, &w.cs, sizeof(w.cs));
                *(LONG*)(w.world + 0x918 + 0x20) = 0, w.world[0x918 + 0x24] = 1;
                // the clone's P: the cut's P bytes under the fields the clone owns (map +0x24, lot table +0x48..+0x67)
                u8* cp = g_rpClone->p;
                u8 own[0x48];
                memcpy(own, cp + 0x24, 4), memcpy(own + 4, cp + 0x48, 0x20);
                memcpy(cp, c.p, 0x110);
                memcpy(cp + 0x24, own, 4), memcpy(cp + 0x48, own + 4, 0x20);
                if (c.grid) *(u8**)(cp + 0xDC) = c.grid->cells, *(u8**)(cp + 0xE0) = *(u8**)(cp + 0xE4) = c.grid->cells + c.grid->nCells * 32;
                if (!PcAstar(w)) ok = false;
                const DWORD liveA = RpD(c.p + 0xBC);
                if (w.astar) {
                    *(u8**)(cp + 0xBC) = w.astar;
                    for (int i = 0; i < g_rpClone->nLots; i++)
                        for (int j = 0; j < g_rpClone->lots[i].nQ; j++) {
                            u8* q = g_rpClone->lots[i].q[j];
                            if (q && (RpD(q + 0x28) == liveA || RpD(q + 0x28) == (DWORD)(uintptr_t)w.astar)) *(u8**)(q + 0x28) = w.astar;
                            else if (q && RpD(q + 0x28)) k.snPcOddQ++;
                        }
                }
                *(u8**)(w.world + 0x95C) = cp;
                ok = ok && PcR(w, c.v->w[SP_R]) && PcHighCost(w, c, c.v) && PcBnm(w, c, c.v->w[SP_BNM]);
                if (w.clone != g_rpClone) {  // a new clone: its footprints hold live sets only
                    for (int i = 0; i < w.nKeys; i++) PcKeysRel(w.keysAll[i]);
                    w.nKeys = 0, w.clone = g_rpClone;
                }
                if (c.keys && (!w.nKeys || w.keysAll[w.nKeys - 1] != c.keys)) {
                    if (w.nKeys == 64) ok = false;  // shortcut: 64 lock-key tables in one clone's life: refused until the next epoch
                    else { InterlockedIncrement(&c.keys->refs); w.keysAll[w.nKeys++] = c.keys; }
                }
                ok = ok && PcKeysApply(c.keys, g_rpClone->fps) && PcKeysApply(c.keys, g_rpClone->kids);
            }
        } __except (EXCEPTION_EXECUTE_HANDLER) { ok = false; k.snPcFaults++; }
        InterlockedExchangeAdd(&k.snPcMatUs, UsSince(t0));
        if (!ok) why = P4_AB_MAT, k.snPcRefused[6]++;
    }
    if (why < 0) {
        PcGridRel(w.grid), SpVerRel(w.v);
        w.grid = c.grid, w.v = c.v;
        if (w.grid) InterlockedIncrement(&w.grid->refs);
        SpVerRef(w.v);
        w.ver = ver;
        out->world = w.world, out->ver = ver, out->epoch = (DWORD)c.epoch, out->fresh = w.fresh;
        if (w.fresh) g_p4Work.stamp = c.stamp;  // a new A* object has no node with any stamp: start where the game is
        w.fresh = 0;
        k.snPcAcquired++;
    }
    ReleaseSRWLockShared(&g_pcCutLock);
    if (why >= 0) {
        w.held = false;
        ReleaseSRWLockExclusive(&g_rpUse);
        if (g_rpHoldAt == ver) g_rpHoldAt = 0;
        if (g_rpThreaded) SetEvent(g_rpEvent);
    }
    return why;
}

static void PcRelease(const P4Clone* cl, LONG flags, const unsigned __int64* dirty, int nDirty) {
    Ts3nCounters& k = ts3native_counters;
    PcWork& w = g_pcWork;
    if (!w.held) return;
    // lots the clone run wrote: rebased from live at the next cut (their clone copy is no longer the live one)
    if (nDirty || (flags & P4REL_DISCARD)) {
        while (InterlockedExchange(&g_rpRingLock, 1)) YieldProcessor();
        if (nDirty < 0 || (flags & P4REL_DISCARD)) g_rpForceAll = 1;
        else for (int i = 0; i < nDirty; i++) {
            int j = 0;
            while (j < g_rpNForce && g_rpForce[j] != dirty[i]) j++;
            if (j == g_rpNForce) { if (g_rpNForce < 64) g_rpForce[g_rpNForce++] = dirty[i]; else g_rpForceAll = 1; }
        }
        InterlockedExchange(&g_rpRingLock, 0);
        k.snPcDirtyLots += nDirty < 0 ? 1 : nDirty;
    }
    if (flags & P4REL_DISCARD) { g_rpEpochWhy = -__LINE__, g_rpNeedEpoch = 1; PcAstarDrop(w); k.snPcDiscard++; }  // the clone may hold half-done writes
    else if (flags & P4REL_WRAP) { PcAstarDrop(w); w.fresh = 1; }  // stamps wrapped: a new A* object, fresh stamps
    if (g_rpHoldAt == cl->ver) g_rpHoldAt = 0;
    w.held = false;
    ReleaseSRWLockExclusive(&g_rpUse);
    if (g_rpThreaded) SetEvent(g_rpEvent);
}

// 0.31.4 (docs/94 §21.11): the clone's P is a copy of the live P, so its pending-insert / pending-remove maps P+0x30 / P+0x3C
// (and their node allocators) are the LIVE ones. A quadtree insert 0x666C50 or remove 0x666E30 on a clone Q while that Q is
// being iterated (+0x48 > 0) would defer into them from the worker, and a later flush 0x666A40 of the clone Q would erase live
// nodes there, unlocked against the sim [verified disassembly 0x666C84..0x666D6D, 0x666E5D..0x666EBF, 0x666A59..0x666B50;
// the clone P copy: replay.cpp RpBuild, PcAcquire]. Every other path of the two wrappers writes only the Q itself. So a clone run
// stops (D4 lazy stop, the clone is discarded) before such a deferral. Live calls pass through untouched.
typedef DWORD(__fastcall* PcQInsFn)(void* q, void* edx, void* fp);            // thiscall(Q; footprint), ret 4
typedef DWORD(__fastcall* PcQRemFn)(void* q, void* edx, DWORD lo, DWORD hi);  // thiscall(Q; id lo, id hi), ret 8
static PcQInsFn g_pcQIns;
static PcQRemFn g_pcQRem;
static void PcDeferStop(const void* q) {
    if (!t_snapRun || !q || *(const LONG*)((const u8*)q + 0x48) <= 0) return;
    if (InterlockedIncrement(&ts3native_counters.pcDeferStop) <= 8)
        Log("P4: quadtree deferral on clone Q %p in a clone run (would write the live pending maps): run stopped", q);
    P4Lazy();
}
static DWORD __fastcall PcQInsHook(void* q, void* edx, void* fp) { PcDeferStop(q); return g_pcQIns(q, edx, fp); }
static DWORD __fastcall PcQRemHook(void* q, void* edx, DWORD lo, DWORD hi) { PcDeferStop(q); return g_pcQRem(q, edx, lo, hi); }

static const P4CloneProvider kPcProvider = {PcCutFn, PcAcquire, PcRelease};
static void PcRegister() {
    if (!g_p4On) return;
    if (!g_rpOn) { Log("route snapshot P4: no clone provider (needs [RouteSnap] Lots=replay): every shadow refused \"clone\""); return; }
    static const u8 kIns[] = {0x83, 0xEC, 0x18, 0x53, 0x55}, kRem[] = {0x83, 0xEC, 0x10, 0x53, 0x56};  // sub esp,n; push x2
    g_pcQIns = (PcQInsFn)InstallDetour("LotQuadTree_Insert (P4 deferral stop)", 0x00666C50, kIns, sizeof(kIns), (void*)PcQInsHook);
    g_pcQRem = g_pcQIns ? (PcQRemFn)InstallDetour("LotQuadTree_Remove (P4 deferral stop)", 0x00666E30, kRem, sizeof(kRem),
                                                 (void*)PcQRemHook) : NULL;
    if (!g_pcQRem) { Log("FAIL route snapshot P4: deferral stop not installed: no clone provider (every shadow refused \"clone\")"); return; }
    P4SetCloneProvider(&kPcProvider);
    ts3native_counters.snPcReady = 1;
    Log("OK   route snapshot P4 clone provider: replay clone + P3 images (docs/94 §21)");
}
