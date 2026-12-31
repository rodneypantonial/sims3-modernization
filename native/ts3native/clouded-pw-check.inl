// Own page writer, work package 4: the final check before a page is swapped in. Included after clouded-writehash.inl and
// ClRwhGcRoom. Sim thread only; the hash threads run while the caller waits and have ended when a call returns.
// Everything unreadable, unknown or unsupported counts as changed. No Mono call, no write into a game object.
enum { kPwSame = 0, kPwChanged = 1, kPwStatus = 2, kPwOdd = 3, kPwArgs = 4, kPwNoRoom = 5, kPwFault = 6 };
static const int kPwFieldArray = -2, kPwFieldUnknown = -1;  // else: byte offset in the object of the one word that changed
struct ClPwLast { int why, status, field; unsigned first, changed; };
static ClPwLast g_clPwLast;

// "PWC1". CL_IC_VERSION is shared with other work, so it cannot show that the PwCheckNative rows are in this build, and a
// missing icall jumps to address 0. Raise the digit when one of their signatures or meanings changes.
static int ClPwCap() { return 0x50574331; }

// Two sums over the object's own words: they find a single changed word again without a copy of the object.
static ClRwhU64 ClPwLocate(const u8* obj, unsigned size) {
    unsigned sum = 0, weighted = 0;
    for (unsigned at = 4; at + 4 <= size; at += 4) {
        const unsigned w = *(const unsigned*)(obj + at);
        sum += w, weighted += w * (at / 4);
    }
    return (ClRwhU64)weighted << 32 | sum;
}
// Size of the object without its arrays; 0 = the record is an array itself.
static unsigned ClPwOwnSize(const u8* obj, int fmt) {
    const u8* k = *(const u8* const*)*(const u8* const*)obj;
    if (k[0x10]) return 0;
    return fmt == kRwhFmtString ? 8 + 2 * *(const unsigned*)(obj + 4) : *(const unsigned*)(k + 0x54);
}
static int ClPwField(ClRwhU64 was, ClRwhU64 now, unsigned size) {
    if (!size || was == now) return kPwFieldArray;
    const unsigned d = (unsigned)now - (unsigned)was, dw = (unsigned)(now >> 32) - (unsigned)(was >> 32);
    int found = kPwFieldUnknown;  // stays so when more than one word changed
    for (unsigned at = 4; d && at + 4 <= size; at += 4)
        if (d * (at / 4) == dw) {
            if (found != kPwFieldUnknown) return kPwFieldUnknown;  // two words fit (a sign bit alone): name none
            found = (int)at;
        }
    return found;
}
// The record hash does not cover the vtable, so a freed address reused by another class with equal bytes needs it here. A string
// hashed as a plain object covers its first characters only, so the format has to agree with the class (+0xA6: 0x0E = string).
static int ClPwStampOne(const u8* obj, int fmt, ClRwhOut& o) {
    if (o.status != kRwhOk) return o.status;
    const u8* vt = *(const u8* const*)obj;
    const u8* k = *(const u8* const*)vt;
    if ((k[0xA6] == 0x0E) != (fmt == kRwhFmtString)) return kRwhFormatter;
    o.hash = ClRwhMix(o.hash, (const u8*)&vt, 4);
    return kRwhOk;
}
static int ClPwFail(int why) {
    g_clPwLast.why = why;
    return -1;
}
// One batch over all records. was NULL: stamp into out (and loc when given); else compare with was.
// 0 = every record readable and equal, > 0 = number of records changed, -1 = no answer (counts as changed).
static int ClPwRun(void** objs, const u8* fmts, const ClRwhU64* was, const ClRwhU64* wasLoc, ClRwhU64* out, ClRwhU64* loc, unsigned n, unsigned threads) {
    const ClPwLast none = {kPwSame, 0, kPwFieldUnknown, 0, 0};
    g_clPwLast = none;
    if (!objs || !fmts || (!was && !out) || !n || n > 4000000) return ClPwFail(kPwArgs);
    if (!g_clRwhRoom) return ClPwFail(kPwNoRoom);  // without the GC block test the hash follows other words
    ClRwhOut* o = (ClRwhOut*)HeapAlloc(GetProcessHeap(), 0, (size_t)n * (sizeof(ClRwhOut) + sizeof(int)));
    if (!o) return ClPwFail(kPwArgs);
    int* wide = (int*)(o + n);
    int rc = 0;
    __try {
        for (unsigned i = 0; i < n; i++) wide[i] = fmts[i];
        g_clRwhOdd = 0;
        ClRwhHashAll((const u8* const*)objs, wide, (int)n, o, threads < 1 ? 1 : threads > 8 ? 8 : (int)threads);
        for (unsigned i = 0; i < n; i++) {
            const u8* obj = (const u8*)objs[i];
            const int st = ClPwStampOne(obj, wide[i], o[i]);
            if (out) out[i] = o[i].hash;
            if (loc) loc[i] = st == kRwhOk ? ClPwLocate(obj, ClPwOwnSize(obj, wide[i])) : 0;
            if (st == kRwhOk && (!was || o[i].hash == was[i])) continue;
            if (rc++) continue;
            g_clPwLast.first = i, g_clPwLast.status = st;
            g_clPwLast.why = st != kRwhOk ? kPwStatus : kPwChanged;
            if (st == kRwhOk && wasLoc) {
                const unsigned size = ClPwOwnSize(obj, wide[i]);
                g_clPwLast.field = ClPwField(wasLoc[i], ClPwLocate(obj, size), size);
            }
        }
        g_clPwLast.changed = (unsigned)rc;
        if (!rc && g_clRwhOdd) rc = ClPwFail(kPwOdd);  // a class whose rank and type disagree: arrays may have been missed
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        rc = ClPwFail(kPwFault);
    }
    HeapFree(GetProcessHeap(), 0, o);
    return rc;
}
// The hash PwCheckHash compares with, taken in the slice that wrote the record.
static int PwCheckStamp(void** objs, const uint8_t* fmts, uint64_t* out, uint64_t* loc, uint32_t n, uint32_t threads) {
    if (!out) return ClPwFail(kPwArgs);
    return ClPwRun(objs, fmts, NULL, NULL, out, loc, n, threads);
}
static int PwCheckHash(void** objs, const uint8_t* fmts, const uint64_t* was, uint32_t n, uint32_t threads, uint32_t* firstDiff) {
    if (!was) return ClPwFail(kPwArgs);
    const int rc = ClPwRun(objs, fmts, was, NULL, NULL, NULL, n, threads);
    if (firstDiff) *firstDiff = g_clPwLast.first;
    return rc;
}
// 0 = every slot still holds the same pointer, > 0 = 1 + the first slot that changed or cannot be read, -1 = no answer.
static int PwCheckStatics(void*** slots, void** was, uint32_t n) {
    if (!slots || !was || !n) return -1;
    volatile uint32_t i = 0;
    __try {
        for (; i < n; i++)
            if (!slots[i] || *slots[i] != was[i]) return (int)i + 1;
    } __except (EXCEPTION_EXECUTE_HANDLER) {
        return (int)i + 1;
    }
    return 0;
}

// ---- icalls of Ts3Fixes.PwCheckNative; managed arrays: +8 length, +16 data ----
static bool ClPwHolds(const u8* a, int n) { return a && n > 0 && (unsigned)n <= *(const unsigned*)(a + 8); }
// Records [from, from + n) into was and loc.
static int __cdecl ClIcPwStamp(const u8* objs, const u8* fmts, u8* was, u8* loc, int from, int n) {
    if (from < 0 || n <= 0 || n > 0x7FFFFFFF - from) return -1;
    const int end = from + n;
    if (!ClPwHolds(objs, end) || !ClPwHolds(fmts, end) || !ClPwHolds(was, end) || !ClPwHolds(loc, end)) return -1;
    g_clRwhRoom = ClRwhGcRoom;
    return PwCheckStamp((void**)(objs + 16) + from, fmts + 16 + from, (uint64_t*)(was + 16) + from, (uint64_t*)(loc + 16) + from, (uint32_t)n, 1);
}
// info: why, status, field, first record, changed records
static int __cdecl ClIcPwHash(const u8* objs, const u8* fmts, const u8* was, const u8* loc, int n, int threads, u8* info) {
    if (!ClPwHolds(objs, n) || !ClPwHolds(fmts, n) || !ClPwHolds(was, n) || !ClPwHolds(loc, n) || !ClPwHolds(info, 5)) return -1;
    g_clRwhRoom = ClRwhGcRoom;
    const int rc = ClPwRun((void**)(objs + 16), fmts + 16, (const ClRwhU64*)(was + 16), (const ClRwhU64*)(loc + 16), NULL, NULL, (unsigned)n, threads < 1 ? 1u : (unsigned)threads);
    int* at = (int*)(info + 16);
    at[0] = g_clPwLast.why, at[1] = g_clPwLast.status, at[2] = g_clPwLast.field, at[3] = (int)g_clPwLast.first, at[4] = (int)g_clPwLast.changed;
    return rc;
}
static int __cdecl ClIcPwStatics(const u8* slots, const u8* was, int n) {
    if (!ClPwHolds(slots, n) || !ClPwHolds(was, n)) return -1;
    const int r = PwCheckStatics((void***)(slots + 16), (void**)(was + 16), (uint32_t)n);
    return r == 0 ? n : r > 0 ? -r : 0;  // n = all equal, -(1 + slot) = changed, 0 = no answer (as a stub)
}
