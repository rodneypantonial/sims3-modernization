// Page writer WP1, frame part (docs/handoff/pw-wp1-1231.md): EA's lot save 0xC6F520 / 0xC6E890 (EA 1.69) cut into slices.
// Nothing calls it yet. The game side (EA stream, record call, sections) comes in through PwNatOps; the frame itself is ours.
struct PwNatOps {
    void* g;
    bool (*header)(void* g);  // version 0x14, key tables A and B, transform
    bool (*persist)(void* g);  // 0x7D3D10, 0x936E80, 0x936D40, 0x936E40: writes nothing, EA runs it after the size field
    uint32_t (*tell)(void* g);  // 0xFFFFFFFF = failed
    bool (*seek)(void* g, uint32_t pos);
    bool (*write)(void* g, const void* p, uint32_t n);
    uint32_t (*lotCount)(void* g);  // objects in the lot vector now
    void* (*find)(void* g, uint64_t id);  // NULL = gone
    bool (*record)(void* g, void* obj);  // EA 0x939220 / 0x9395E0
    bool (*ok)(void* g);  // stream context +0x14, sticky in EA's code
    bool (*sections)(void* g);  // 0x937450 / 0x937820
    bool (*handles)(void* g);  // 0x7D44E0 / 0x7D43F0
    void (*skipTask)(void* g, bool on);  // private script context +0x42: 1 = the record call does not end the object's task
    uint32_t (*us)(void* g);
    uint32_t (*guard)(void* g, void* obj);  // PwNatGuard bits: not 0 = the record call would change live state
};
enum { kPwNatMore = 1, kPwNatDone = 0, kPwNatState = -1, kPwNatLot = -2, kPwNatGone = -3, kPwNatStream = -4, kPwNatTail = -5, kPwNatPersist = -6, kPwNatGuard = -7, kPwNatDropped = -8, kPwNatThread = -9 };
// The take belongs to the thread that opened it (0 = none). Drop: it was aborted, nothing more runs until the next open.
static DWORD g_pwNatTid;
static volatile bool g_pwNatDrop, g_pwNatIn;  // in: EA's code runs on our context, an abort must not close it now
static bool PwNatMine() { return !g_pwNatTid || g_pwNatTid == GetCurrentThreadId(); }
// Why an object refuses the take, asked before its record call (design: pw-wp0-guards-re 3, 4a, 4b). fn = the save functions of
// Sim, Model, Animation (component vtable +0xC). Reads only; a fault refuses.
enum { kPwWhySim = 1, kPwWhyModel = 2, kPwWhyAnim = 4, kPwWhyNoRead = 8 };
static uint32_t PwNatGuard(const void* obj, uint32_t simBit, const uint32_t fn[3]) {
    __try {
        const uint8_t* o = (const uint8_t*)obj;
        const uint32_t mask = *(const uint32_t*)(o + 0x2C);
        uint32_t why = mask & simBit ? kPwWhySim : 0, rank = 0;
        for (uint32_t b = 0; b < 32; b++) {
            if (!(mask >> b & 1)) continue;
            const uint8_t* c = *(const uint8_t* const*)(o + 0x34 + rank++ * 4);
            if (!c) return why | kPwWhyNoRead;
            const uint32_t save = (*(const uint32_t* const*)c)[3];
            if (save == fn[0]) why |= kPwWhySim;  // adds to a live count
            else if (save == fn[1]) {  // a material without a key gets a random one
                const uint8_t* m = *(const uint8_t* const*)(c + 0x48);
                if (m && !*(const uint32_t*)(m + 0x10)) why |= kPwWhyModel;
            } else if (save == fn[2]) {  // a clock not 0 rebases the live task times; -0.0f counts as 0
                const uint8_t* l = *(const uint8_t* const*)(c + 0x28);
                if (l && (*(const uint32_t*)(l + 0x30) << 1)) why |= kPwWhyAnim;
            }
        }
        return why;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return kPwWhyNoRead; }
}
struct PwNat {
    PwNatOps o;
    const uint64_t* ids;  // lot vector order, the caller keeps it alive
    uint32_t n, next, written;
    uint32_t atHandles, atSize, atBlock, atCount;  // the four u32 fields patched at the seal
    uint32_t handles;  // where the handle table starts
    int phase;  // 0 closed, 1 records, 2 records done, 4 sections done, 3 sealed, < 0 ended with that code
};
static int PwNatEnd(PwNat* t, int rc) { return t->phase = rc; }
static bool PwNatU32(PwNat* t, uint32_t v, uint32_t* at) {
    if (at && (*at = t->o.tell(t->o.g)) == 0xFFFFFFFF) return false;
    return t->o.write(t->o.g, &v, 4);
}
static bool PwNatPatch(PwNat* t, uint32_t at, uint32_t v) {
    const uint32_t end = t->o.tell(t->o.g);
    return end != 0xFFFFFFFF && t->o.seek(t->o.g, at) && t->o.write(t->o.g, &v, 4) && t->o.seek(t->o.g, end);
}
static int PwNatStart(PwNat* t, const PwNatOps* o, const uint64_t* ids, uint32_t n) {
    if (!PwNatMine()) return kPwNatThread;  // t untouched
    memset(t, 0, sizeof *t);
    t->o = *o, t->ids = ids, t->n = n;
    if (g_pwNatDrop) return PwNatEnd(t, kPwNatDropped);
    if (!n || o->lotCount(o->g) != n) return PwNatEnd(t, kPwNatLot);
    // group index -1: a page is written with lot+0x75 = 0, so there is no script group record
    if (!o->header(o->g) || !PwNatU32(t, 0, &t->atHandles) || !PwNatU32(t, 0, &t->atSize)) return PwNatEnd(t, kPwNatStream);
    if (!o->persist(o->g)) return PwNatEnd(t, kPwNatPersist);
    if (!PwNatU32(t, 0xFFFFFFFF, NULL) || !PwNatU32(t, 0, &t->atBlock) || !PwNatU32(t, 0, &t->atCount) || !o->ok(o->g)) return PwNatEnd(t, kPwNatStream);
    return t->phase = 1;
}
static int PwNatOne(PwNat* t) {
    const uint64_t id = t->ids[t->next];
    void* obj = t->o.find(t->o.g, id);
    if (!obj) return kPwNatGone;
    if (t->o.guard(t->o.g, obj)) return kPwNatGuard;  // before the record call, which is what changes it
    const uint32_t at = t->o.tell(t->o.g);
    if (at == 0xFFFFFFFF || !t->o.write(t->o.g, &id, 8)) return kPwNatStream;
    const bool r = t->o.record(t->o.g, obj);
    if (!t->o.ok(t->o.g)) return kPwNatStream;  // a lost write: never a page
    if (r) t->written++;
    else if (!t->o.seek(t->o.g, at)) return kPwNatStream;  // as EA: the next record overwrites it, not counted
    t->next++;
    return kPwNatMore;
}
// 1 more, 0 objects done, < 0 ended. At least one object per call.
static int PwNatStep(PwNat* t, uint32_t budgetUs) {
    if (!PwNatMine()) return kPwNatThread;
    if (g_pwNatDrop && t->phase > 0) return PwNatEnd(t, kPwNatDropped);
    if (t->phase == 2) return kPwNatDone;
    if (t->phase != 1) return t->phase < 0 ? t->phase : kPwNatState;
    if (t->o.lotCount(t->o.g) != t->n) return PwNatEnd(t, kPwNatLot);
    const uint32_t t0 = t->o.us(t->o.g);
    int rc = kPwNatMore;
    t->o.skipTask(t->o.g, true);
    __try {
        g_pwNatIn = true;
        do rc = PwNatOne(t);
        while (rc == kPwNatMore && !g_pwNatDrop && t->next < t->n && t->o.us(t->o.g) - t0 < budgetUs);
    } __finally {
        g_pwNatIn = false;
        t->o.skipTask(t->o.g, false);  // EA's begin and end wrappers read the byte, also after a fault
    }
    if (g_pwNatDrop) rc = kPwNatDropped;
    if (rc < 0) return PwNatEnd(t, rc);
    if (t->next < t->n) return kPwNatMore;
    t->phase = 2;
    return kPwNatDone;
}
// Two calls: kPwNatMore after the sections, 0 after native handle table and patches = the lot resource is complete
static int PwNatFinish(PwNat* t) {
    if (!PwNatMine()) return kPwNatThread;
    if (g_pwNatDrop && t->phase > 0) return PwNatEnd(t, kPwNatDropped);
    if (t->phase != 2 && t->phase != 4) return t->phase < 0 ? t->phase : kPwNatState;
    PwNatOps& o = t->o;
    if (o.lotCount(o.g) != t->n) return PwNatEnd(t, kPwNatLot);
    if (t->phase == 2) {
        const uint32_t end = o.tell(o.g);
        if (end == 0xFFFFFFFF || !PwNatPatch(t, t->atCount, t->written) || !PwNatPatch(t, t->atBlock, end - t->atBlock - 4)) return PwNatEnd(t, kPwNatStream);
        if (!o.sections(o.g)) return PwNatEnd(t, kPwNatTail);
        const uint32_t at = o.tell(o.g);
        if (at == 0xFFFFFFFF || !PwNatPatch(t, t->atHandles, at)) return PwNatEnd(t, kPwNatStream);
        t->handles = at, t->phase = 4;
        return kPwNatMore;
    }
    if (!o.handles(o.g)) return PwNatEnd(t, kPwNatTail);
    const uint32_t he = o.tell(o.g);
    if (he == 0xFFFFFFFF || !PwNatPatch(t, t->atSize, he - t->handles) || !o.ok(o.g)) return PwNatEnd(t, kPwNatStream);
    t->phase = 3;
    return kPwNatDone;
}
// VisualState body (save 0x95F220 / 0x95F8C0): u16 flags, u32 geometry state, u32 colour, little endian. EA writes the live bit 0x10.
// A child whose parent is missing at load keeps a clear bit and stays invisible, so it is set. Only with a parent: without one a
// clear bit may hide the object on purpose, and no load step would work it out again.
static bool PwNatVisual(uint8_t* body, uint32_t n, bool hasParent) {
    if (!body || n != 10 || !hasParent || (body[0] & 0x10)) return false;
    body[0] |= 0x10;
    return true;
}
// Task contexts that exist now for these ids: 0 none, > 0 that many, -1 unknown (the caller counts it as a hit). Reads only, sim thread.
// The global holds the host object + 8 (EA 0xD7F73B adds it), and slot +0x12C (0xD803B0 / 0xD80770) finds the context in the map at
// its own `this` + 0xB80. That is +0xB88 of the object, not of this pointer. Map and node layout as in hostmapiter.cpp.
static const uint32_t* g_pwHostPP = (const uint32_t*)(uintptr_t)TS3A(0x011D4BBC);  // selftest: a fake host
static int PwNatTaskCtx(const uint64_t* ids, uint32_t n) {
    if (!ids || !n || !g_pwHostPP) return -1;
    __try {
        const uint8_t* host = (const uint8_t*)(uintptr_t)*g_pwHostPP;
        if (!host) return -1;
        const uint32_t* const* buckets = *(const uint32_t* const* const*)(host + 0xB84);
        const uint32_t cnt = *(const uint32_t*)(host + 0xB88);
        if (!buckets || !cnt) return -1;
        int hits = 0;
        for (uint32_t i = 0; i < n; i++) {
            uint32_t guard = 0;
            for (const uint32_t* e = buckets[(uint32_t)ids[i] % cnt]; e; e = (const uint32_t*)(uintptr_t)e[4]) {
                if (++guard > 65536) return -1;  // a chain that does not end
                if (e[0] == (uint32_t)ids[i] && e[1] == (uint32_t)(ids[i] >> 32)) { hits++; break; }
            }
        }
        return hits;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return -1; }
}

// Session around the frame: what has to be open before PwNatStart, and how it goes away again. The EA calls come in through PwNatEa.
enum { kPwOpenPkg, kPwOpenSet, kPwOpenCtx, kPwOpenTable, kPwOpenScript, kPwOpenRes, kPwSteps };
struct PwNatEa {
    void* g;
    const uint32_t* rows;  // every EA address the calls use; a 0 (no row for this exe) refuses
    uint32_t nRows;
    bool (*busy)(void* g);  // another writer owns the managed script session
    struct {
        bool (*open)(void* g, uint32_t lot, uint64_t id);  // false = nothing is left open (script: close checks for itself)
        void (*close)(void* g);
    } step[kPwSteps];
    bool (*scriptOpen)(void* g);  // our script context +0x41
    void (*scriptBegin)(void* g);  // 0x94ED90, only at the seal: the session is never open across slices
    bool (*scriptLeft)(void* g);  // the handle at +0x3C outlived the end: released here, true = there was one
    void (*scriptEnd)(void* g);  // 0x94F3D0: all managed data in one call
    bool (*finish)(void* g);  // close the lot resource, save the resource table
    bool (*commit)(void* g);  // close the private package with commit
    bool (*objectsOk)(void* g);  // the closed temp queued no object into EA's script writer; unknown = false
    void (*note)(void* g, const char* what, uint32_t us);
    void (*discard)(void* g);  // deletes the temp file of the last good seal; this writer made it
    // the pack job (clouded-pw-seal.inl). post: the script buffer (malloc, NULL = there is none) is its own from here on. 1 = posted, < 0 = refused
    int (*post)(void* g, uint32_t take, uint8_t* script, uint32_t len);
    int (*poll)(void* g, uint32_t take);  // 1 = still running, 0 = the page is in place, < 0 = failed or lost
    void (*cancel)(void* g, uint32_t take);  // from every state of the take; a running job frees its own buffers
};
// Open: -10 no address row, -11 busy, -(12 + step) that step failed. Open and Seal: -19 fault. Seal: -20 script session did not end.
enum { kPwNatRow = -10, kPwNatBusy = -11, kPwNatOpenBase = -12, kPwNatFault = -19, kPwNatScript = -20, kPwNatOff = -21, kPwNatCount = -22,
       kPwNatTemp = -23, kPwNatLotRes = -24, kPwNatKeys = -25, kPwNatMeta = -26, kPwNatNoScript = -27, kPwNatPack = -28,
       kPwNatShadowRow = -29, kPwNatShadowStop = -30 };  // the third seal step
struct PwNatSess {
    PwNatEa ea;
    int depth;  // steps that are open
    PwNat* sealing;
    bool (*sections)(void*);
    uint32_t endUs;
    bool ended, off;  // off: a session did not end cleanly, no more takes until restart
    bool sealed;  // the last take's temp file is there and nothing has asked for it to go
    uint8_t* script;  // our packed script resource, collected chunk by chunk
    uint32_t total, got, take;
    int part;  // parts of the running seal step done: > 0 = the seal waits for its next call inside a step
    int stage;  // seal steps done: 1 = script session over, 2 = temp complete, 3 = pack job posted
};
static const int PW_SCRIPT_CHUNK = 1 << 18;  // largest chunk the managed side sends
static const int PW_SCRIPT_MAX = 0x1000000;  // as PW_PAGE_MAX: ClReadAll reads below this only
static void PwNatFree(PwNatSess* s) {
    free(s->script);
    s->script = NULL, s->total = s->got = s->take = 0;
}
// Safe from every state and when called twice. Each step is taken off before its call, so a fault cannot free it again.
static void PwNatPop(PwNatSess* s, int keep) {
    while (s->depth > keep) {
        const int i = --s->depth;
        __try {
            s->ea.step[i].close(s->ea.g);
        } __except (EXCEPTION_EXECUTE_HANDLER) {}
    }
}
static void PwNatClose(PwNatSess* s) {
    PwNatPop(s, 0);
    if (s->take && s->ea.cancel) s->ea.cancel(s->ea.g, s->take);  // its PwPackMeta or its job
    PwNatFree(s), s->stage = s->part = 0;
}  // without commit: the package is thrown away; the PwNat of this session is dead
static void PwNatDiscard(PwNatSess* s) {
    PwNatFree(s);
    if (!s->sealed) return;
    s->sealed = false;
    s->ea.discard(s->ea.g);
}
// Abort, from any state: a world load, a page-in, a save, quit, or the page is not wanted. From another thread or from inside EA's
// code on our context it only marks the take; the owner's next call returns kPwNatDropped and its abort then closes.
static void PwNatDrop(PwNatSess* s) {
    g_pwNatDrop = true;
    if (g_pwNatIn || !PwNatMine()) return;
    PwNatClose(s);
    PwNatDiscard(s);
    g_pwNatTid = 0;
}
static int PwNatOpen(PwNatSess* s, const PwNatEa* ea, uint32_t lot, uint64_t id) {
    if (s->off) return kPwNatOff;
    if (s->depth || s->stage) return kPwNatBusy;
    for (uint32_t i = 0; i < ea->nRows; i++)
        if (!ea->rows[i]) return kPwNatRow;
    if (ea->busy(ea->g)) return kPwNatBusy;
    s->ea = *ea, s->sealed = false;
    PwNatFree(s);  // a sealed take nobody collected
    g_pwNatTid = 0, g_pwNatDrop = false;
    for (int i = 0; i < kPwSteps; i++) {
        int rc = 0;
        __try {
            if (!s->ea.step[i].open(s->ea.g, lot, id)) rc = kPwNatOpenBase - i;
        } __except (EXCEPTION_EXECUTE_HANDLER) { rc = kPwNatFault; }
        if (!rc) s->depth = i + 1;
        if (rc) {
            PwNatClose(s);
            return rc;
        }
    }
    g_pwNatTid = GetCurrentThreadId();
    return 0;
}
// One chunk of the packed script resource, in order. The first one fixes take and total. A refusal (false) ends the take.
static bool PwPackScript(PwNatSess* s, uint32_t take, const uint8_t* p, int n, int total) {
    if (!PwNatMine()) return false;
    if (s->depth == kPwSteps && !s->stage && !s->part && p && n > 0 && n <= PW_SCRIPT_CHUNK && total > 0 && total < PW_SCRIPT_MAX) {
        if (!s->script && (s->script = (uint8_t*)malloc(total))) s->take = take, s->total = total;
        if (s->script && s->take == take && s->total == (uint32_t)total && (uint32_t)n <= s->total - s->got) {
            memcpy(s->script + s->got, p, n), s->got += n;
            return true;
        }
    }
    PwNatDrop(s);
    return false;
}
// The complete buffer of a sealed take, once: the caller frees it (it becomes a PwJob.res[]). NULL = none.
static uint8_t* PwNatTakeScript(PwNatSess* s, uint32_t* len) {
    if (!s->sealed || !s->script || s->got != s->total) return NULL;
    uint8_t* p = s->script;
    *len = s->total, s->script = NULL;
    PwNatFree(s);
    return p;
}
static PwNatSess* g_pwSealing;
static bool PwNatSections(void* g) {  // EA's section writer ends the script session itself while +0x42 is 0: time it there
    PwNatSess* s = g_pwSealing;
    const bool was = s->ea.scriptOpen(s->ea.g);
    const uint32_t t0 = s->sealing->o.us(g);
    const bool r = s->sections(g);
    if (was && !s->ea.scriptOpen(s->ea.g)) s->endUs = s->sealing->o.us(g) - t0, s->ended = true;  // upper bound: includes the other sections
    return r;
}
static int PwNatPackStep(PwNatSess* s, PwNat* t) {
    const uint32_t take = s->take;
    int rc = kPwNatFault;
    g_pwNatIn = true;
    __try {
        if (s->stage == 3) rc = s->ea.poll(s->ea.g, take);
        else {
            uint32_t len = 0;
            uint8_t* p = PwNatTakeScript(s, &len);
            s->take = take, s->stage = 3;  // PwNatTakeScript forgot the take, the cancel needs it
            rc = s->ea.post ? s->ea.post(s->ea.g, take, p, len) : (free(p), kPwNatPack);
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) { rc = kPwNatFault; }
    g_pwNatIn = false;
    if (rc >= 0 && g_pwNatDrop) rc = kPwNatDropped;
    if (rc > 0) return kPwNatMore;
    if (rc < 0) PwNatClose(s), t->phase = rc;
    else s->stage = 0;
    PwNatDiscard(s);  // forgets the take too: a finished page is not ours to cancel any more
    return rc;
}
// EA's own script resource in the closed temp: NULL = EA's script writer held nothing but its own record, else why not. *n: -1 = not read.
// N == 1 for an empty session (the task collection itself) comes from reading EA's code, not yet measured in game.
static const char* PwObjectsWhy(const u8* p, DWORD len, long* n) {
    DWORD h[7], first, keys;  // version, magic, classes, N, class table, record table, key table
    if (len < sizeof h) return "shorter than its header";
    memcpy(h, p, sizeof h);
    if (h[0] != 1280) return "another version";
    if (h[1] != 0x534A424F) return "another magic";
    *n = (long)h[3];
    if (h[3] != 1) return "not exactly one record";
    if (h[5] < sizeof h || h[5] > len - 4) return "record table outside the resource";
    if (h[4] != h[5] + 4 * h[3]) return "class table not behind the record table";
    memcpy(&first, p + h[5], 4);
    if (first != sizeof h) return "first record not behind the header";
    if (h[6] < sizeof h || h[6] > len - 4) return "key table outside the resource";
    memcpy(&keys, p + h[6], 4);
    return h[6] + 4 + 16ull * keys != len ? "key table does not end the resource" : NULL;
}
// PwNatEa.objectsOk: everything but a whole resource with one record refuses
static bool PwObjectsOk(const wchar_t* temp, ClU64 id) {
    DWORD len = 0, err = 0, size = 0, loc[3] = {0, 0, 0};
    long n = -1;
    const char* why;
    u8 *p = ClReadAll(temp, &len, &err), *out = NULL;
    if (!p) why = "temp not readable";
    else if (ClDbpf(p, len, CL_T_SCRIPT, 1, &size, loc) <= 0) why = "no package or an empty one";
    else if (!size) why = "script resource missing or empty";
    else if (!loc[1] || loc[1] >= (DWORD)PW_SCRIPT_MAX) why = "bad memory size";
    else if (!loc[2]) why = size != loc[1] ? "stored and memory size differ" : PwObjectsWhy(p + loc[0], size, &n);
    else if (loc[2] != 0xFFFF) why = "unknown compression word";
    else if ((out = (u8*)malloc(loc[1])) == NULL) why = "no memory";
    else why = RefpackFast(out, loc[1], p + loc[0], size) != (int)loc[1] ? "bad packing" : PwObjectsWhy(out, loc[1], &n);
    free(out), free(p);
    Log("clouded: pwnat script objects=%ld lot=0x%016I64X size=%lu mem=%lu comp=%04lX error=%lu: %s", n, id, size, loc[1], loc[2], err, why ? why : "ok");
    return !why;
}
static const uint32_t PW_SEAL_US = 50000;  // a seal call starts no further part after this; a longer part is logged by name
static const char* const kPwPart[2][3] = {{"seal-sections", "seal-handles", ""}, {"seal-table", "seal-commit", "seal-check"}};
// The parts of seal step 1: kPwNatMore = the next part may wait for another call, 0 = the step is complete, < 0 failed.
static int PwNatTail(PwNatSess* s, PwNat* t) {
    if (s->part) {  // the section writer ended the session itself: the handle table ran after the first part's checks
        const int rc = PwNatFinish(t);
        return rc >= 0 && (s->ea.scriptOpen(s->ea.g) || s->ea.scriptLeft(s->ea.g)) ? kPwNatScript : rc;
    }
    s->ea.scriptBegin(s->ea.g);
    int rc = s->ea.scriptOpen(s->ea.g) ? PwNatFinish(t) : kPwNatScript;
    if (rc == kPwNatMore && s->ea.scriptOpen(s->ea.g)) {  // the section writer did not end it: no cut while it is open
        rc = PwNatFinish(t);
        if (!rc) {
            const uint32_t t0 = t->o.us(t->o.g);
            s->ea.scriptEnd(s->ea.g);
            s->endUs = t->o.us(t->o.g) - t0, s->ended = true;
        }
    }
    if (rc >= 0 && s->ea.scriptOpen(s->ea.g)) rc = kPwNatScript;
    if (rc >= 0 && s->ea.scriptLeft(s->ea.g)) rc = kPwNatScript;
    return rc;
}
// The parts of seal step 2, as PwNatTail. Until the last one is done the package step stays counted: its close deletes the temp.
static int PwNatPackage(PwNatSess* s) {
    if (s->part == 0) return s->ea.finish(s->ea.g) ? kPwNatMore : kPwNatStream;
    if (s->part == 2) return s->ea.objectsOk(s->ea.g) ? kPwNatDone : kPwNatCount;
    PwNatPop(s, kPwOpenPkg + 1);
    return s->ea.commit(s->ea.g) ? kPwNatMore : kPwNatStream;
}
// After PwNatStep returned 0, at most one step per call, and a step stops between two parts after PW_SEAL_US: kPwNatMore = call
// again. 1: script session begin to end and the sections,
// 2: resource table and commit. The temp file is then complete, NOT a page: it holds EA's own script resource, so it never gets
// the page name; only the pack job makes a page. 3: temp and our script go to the pack job, the calls after it only ask for its
// end. 0 = the page is in place and the temp is gone: PwPackRow or PwPackCancel is the caller's. < 0 = everything is closed and
// thrown away (-1 = wrong phase, nothing touched). A take without a script chunk has no number here: its PwPackMeta is the caller's
// to cancel.
// shortcut: EA writes all sections and all managed data in one call (seal-sections), replace it when the logged time goes over 200 ms
static int PwNatSeal(PwNatSess* s, PwNat* t) {
    if (!PwNatMine()) return kPwNatThread;
    if (g_pwNatDrop && t->phase > 0) return PwNatClose(s), PwNatDiscard(s), t->phase = kPwNatDropped;
    if (!s->stage ? s->depth != kPwSteps || t->phase != (s->part ? 4 : 2) || s->got != s->total : t->phase != 3) return kPwNatState;
    if (s->stage >= 2) return PwNatPackStep(s, t);
    const uint32_t t0 = t->o.us(t->o.g);
    for (;;) {
        const bool script = !s->stage && !s->part;
        const uint32_t at = t->o.us(t->o.g);
        int rc = kPwNatFault;
        if (script) {
            s->sealing = t, s->sections = t->o.sections, s->ended = false, s->endUs = 0;
            g_pwSealing = s, t->o.sections = PwNatSections;
        }
        g_pwNatIn = true;
        __try {
            rc = s->stage ? PwNatPackage(s) : PwNatTail(s, t);
        } __except (EXCEPTION_EXECUTE_HANDLER) { rc = kPwNatFault; }
        g_pwNatIn = false;
        const uint32_t now = t->o.us(t->o.g);
        if (script) {
            t->o.sections = s->sections;
            if (s->ended) s->ea.note(s->ea.g, "script-end", s->endUs);
        }
        if (now - at > PW_SEAL_US) s->ea.note(s->ea.g, kPwPart[s->stage][s->part], now - at);
        if (rc >= 0 && g_pwNatDrop) rc = kPwNatDropped;  // the pkg step is still counted, its close deletes the file
        if (rc == kPwNatScript || rc == kPwNatFault) s->off = true;
        if (rc < 0) return PwNatClose(s), t->phase = rc;
        if (rc == kPwNatDone) break;
        s->part++;
        if (now - t0 >= PW_SEAL_US) return kPwNatMore;
    }
    if (s->stage == 1) s->depth = 0, s->sealed = true;  // the commit closed the package
    s->stage++, s->part = 0;
    return kPwNatMore;
}
