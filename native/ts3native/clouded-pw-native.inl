// Page writer WP1, frame part (docs/handoff/pw-wp1-1231.md): EA's lot save 0xC6F520 / 0xC6E890 (EA 1.69) cut into slices.
// Nothing calls it yet. The game side (EA stream, record call, sections) comes in through PwNatOps; the frame itself is ours.
struct PwNatOps {
    void* g;
    bool (*header)(void* g);  // version 0x14, key tables A and B, transform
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
};
enum { kPwNatMore = 1, kPwNatDone = 0, kPwNatState = -1, kPwNatLot = -2, kPwNatGone = -3, kPwNatStream = -4, kPwNatTail = -5 };
struct PwNat {
    PwNatOps o;
    const uint64_t* ids;  // lot vector order, the caller keeps it alive
    uint32_t n, next, written;
    uint32_t atHandles, atSize, atBlock, atCount;  // the four u32 fields patched at the seal
    int phase;  // 0 closed, 1 records, 2 records done, 3 sealed, < 0 ended with that code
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
    memset(t, 0, sizeof *t);
    t->o = *o, t->ids = ids, t->n = n;
    if (!n || o->lotCount(o->g) != n) return PwNatEnd(t, kPwNatLot);
    // group index -1: a page is written with lot+0x75 = 0, so there is no script group record
    if (!o->header(o->g) || !PwNatU32(t, 0, &t->atHandles) || !PwNatU32(t, 0, &t->atSize) || !PwNatU32(t, 0xFFFFFFFF, NULL) ||
        !PwNatU32(t, 0, &t->atBlock) || !PwNatU32(t, 0, &t->atCount) || !o->ok(o->g)) return PwNatEnd(t, kPwNatStream);
    return t->phase = 1;
}
static int PwNatOne(PwNat* t) {
    const uint64_t id = t->ids[t->next];
    void* obj = t->o.find(t->o.g, id);
    if (!obj) return kPwNatGone;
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
    if (t->phase == 2) return kPwNatDone;
    if (t->phase != 1) return t->phase < 0 ? t->phase : kPwNatState;
    if (t->o.lotCount(t->o.g) != t->n) return PwNatEnd(t, kPwNatLot);
    const uint32_t t0 = t->o.us(t->o.g);
    int rc = kPwNatMore;
    t->o.skipTask(t->o.g, true);
    __try {
        do rc = PwNatOne(t);
        while (rc == kPwNatMore && t->next < t->n && t->o.us(t->o.g) - t0 < budgetUs);
    } __finally {
        t->o.skipTask(t->o.g, false);  // EA's begin and end wrappers read the byte, also after a fault
    }
    if (rc < 0) return PwNatEnd(t, rc);
    if (t->next < t->n) return kPwNatMore;
    t->phase = 2;
    return kPwNatDone;
}
static int PwNatFinish(PwNat* t) {  // sections, native handle table, patches; 0 = the lot resource is complete
    if (t->phase != 2) return t->phase < 0 ? t->phase : kPwNatState;
    PwNatOps& o = t->o;
    if (o.lotCount(o.g) != t->n) return PwNatEnd(t, kPwNatLot);
    const uint32_t end = o.tell(o.g);
    if (end == 0xFFFFFFFF || !PwNatPatch(t, t->atCount, t->written) || !PwNatPatch(t, t->atBlock, end - t->atBlock - 4)) return PwNatEnd(t, kPwNatStream);
    if (!o.sections(o.g)) return PwNatEnd(t, kPwNatTail);
    const uint32_t h = o.tell(o.g);
    if (h == 0xFFFFFFFF || !PwNatPatch(t, t->atHandles, h)) return PwNatEnd(t, kPwNatStream);
    if (!o.handles(o.g)) return PwNatEnd(t, kPwNatTail);
    const uint32_t he = o.tell(o.g);
    if (he == 0xFFFFFFFF || !PwNatPatch(t, t->atSize, he - h) || !o.ok(o.g)) return PwNatEnd(t, kPwNatStream);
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
