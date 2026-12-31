// Offline test and benchmark of clouded-pw-check.inl on a made-up GC heap; run.ts builds it. No game code runs here.
#define WIN32_LEAN_AND_MEAN
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
typedef BYTE u8;
#include "clouded-writehash.inl"
static u8 *g_heap, *g_meta;
static unsigned g_heapSize, g_top;
static u8* g_blockOf;  // per 16 bytes: log2 of the block size, blocks are aligned to their size
static unsigned ClRwhGcRoom(const void* p) {
    const size_t off = (const u8*)p - g_heap;
    if ((const u8*)p < g_heap || off >= g_heapSize || !g_blockOf[off / 16]) return 0;
    const unsigned size = 1u << g_blockOf[off / 16];
    return size - (unsigned)off % size;
}
#include "clouded-pw-check.inl"

static int g_bad;
#define CHECK(x) do { if (!(x)) { printf("FAIL line %d: %s\n", __LINE__, #x); g_bad++; } } while (0)
static u8* Alloc(unsigned size, const u8* vt) {
    unsigned log = 4;
    while ((1u << log) < size) log++;
    g_top = (g_top + (1u << log) - 1) & ~((1u << log) - 1);
    u8* p = g_heap + g_top;
    if (g_top + (1u << log) > g_heapSize) { printf("FAIL heap full\n"); exit(2); }
    memset(g_blockOf + g_top / 16, log, (1u << log) / 16);
    g_top += 1u << log;
    *(const u8**)p = vt;
    return p;
}
static unsigned g_classes;
static u8* Class(unsigned size, unsigned element, u8 type) {  // returns the vtable
    u8* m = g_meta + 0x200 * g_classes++;
    *(u8**)m = m + 0x100;
    u8* k = m + 0x100;
    *(unsigned*)(k + 0x54) = size, *(unsigned*)(k + 0x5C) = element, k[0xA6] = type, k[0x10] = element ? 1 : 0;
    return m;
}
static u8 *vtA, *vtB, *vtRefs, *vtBytes, *vtLongs, *vtStr;
static u8* Array(const u8* vt, unsigned el, unsigned len) {
    u8* a = Alloc(16 + el * len, vt);
    *(unsigned*)(a + 8) = len;
    return a;
}
static void Put(u8* o, unsigned at, const void* p) { *(const void**)(o + at) = p; }

static u8* g_objs[64];
static u8 g_fmts[64];
static uint64_t g_was[64], g_loc[64];
static const unsigned kN = 6;
static uint32_t g_first;
static int Now(unsigned threads = 8) {
    const int rc = ClPwRun((void**)g_objs, g_fmts, g_was, g_loc, NULL, NULL, kN, threads);
    const ClPwLast l = g_clPwLast;
    CHECK(PwCheckHash((void**)g_objs, g_fmts, g_was, kN, threads == 8 ? 1 : 8, &g_first) == rc && g_first == l.first && g_clPwLast.why == l.why);
    g_clPwLast = l;
    return rc;
}
#define FLIP(type, p, v, rec, fld) do { type& r_ = *(type*)(p); type old_ = r_; r_ = (type)(v); \
    CHECK(Now() == 1); CHECK(g_first == (rec)); CHECK(g_clPwLast.why == kPwChanged); CHECK(g_clPwLast.field == (fld)); r_ = old_; CHECK(Now() == 0); } while (0)
static void Tests() {
    g_clRwhRoom = ClRwhGcRoom;
    u8* a = Alloc(40, vtA);  // +4 int, +8 bool, +12 float, +16 long, +24 ref, +28 int[], +32 ref[], +36 struct word
    u8 *bytes = Array(vtBytes, 1, 13), *refs = Array(vtRefs, 4, 5), *longs = Array(vtLongs, 8, 3), *other = Alloc(40, vtA);
    *(int*)(a + 4) = 5, a[8] = 1, *(float*)(a + 12) = 1.5f, *(__int64*)(a + 16) = 0x1122334455667788;
    Put(a, 24, other), Put(a, 28, bytes), Put(a, 32, refs), Put(refs, 16 + 8, longs);
    u8* s = Alloc(8 + 2 * 20, vtStr);
    *(unsigned*)(s + 4) = 20;
    for (int i = 0; i < 20; i++) ((wchar_t*)(s + 8))[i] = (wchar_t)(L'a' + i);
    u8* root = Array(vtRefs, 4, 3);
    Put(root, 16, a);
    u8* objs[kN] = {other, a, s, root, bytes, Alloc(40, vtB)};
    const u8 fmts[kN] = {kRwhFmtNone, kRwhFmtNone, kRwhFmtString, kRwhFmtNone, kRwhFmtNone, kRwhFmtChecked};
    memcpy(g_objs, objs, sizeof(objs)), memcpy(g_fmts, fmts, sizeof(fmts));
    CHECK(PwCheckStamp((void**)g_objs, g_fmts, g_was, g_loc, kN, 1) == 0);
    CHECK(Now() == 0 && Now(1) == 0);
    // each kind of field
    FLIP(int, a + 4, 6, 1, 4);
    FLIP(u8, a + 8, 0, 1, 8);
    FLIP(float, a + 12, 2.5f, 1, 12);
    FLIP(float, a + 12, -1.5f, 1, kPwFieldUnknown);
    FLIP(unsigned, a + 16, 1, 1, 16);
    FLIP(unsigned, a + 20, 1, 1, 20);
    FLIP(u8*, a + 24, a, 1, 24);
    FLIP(u8*, a + 32, NULL, 1, 32);
    FLIP(int, a + 36, 9, 1, 36);
    { __int64& l = *(__int64*)(a + 16); const __int64 old = l; l = 1; CHECK(Now() == 1 && g_clPwLast.field == kPwFieldUnknown); l = old; }
    // array element behind a field, behind an array, of a root array; the byte array is a record too, so two records change
    FLIP(u8*, refs + 16, a, 1, kPwFieldArray);
    FLIP(__int64, longs + 16 + 16, 1, 1, kPwFieldArray);
    FLIP(u8*, root + 16 + 8, a, 3, kPwFieldArray);
    FLIP(unsigned, refs + 8, 4, 1, kPwFieldArray);  // length
    FLIP(unsigned, refs + 4, 1, 1, kPwFieldArray);  // bounds
    bytes[16 + 12] = 1; CHECK(Now() == 2 && g_first == 1); bytes[16 + 12] = 0;
    // string: last character, length
    FLIP(wchar_t, s + 8 + 38, L'!', 2, 44);
    *(unsigned*)(s + 4) = 19; CHECK(Now() == 1 && g_first == 2); *(unsigned*)(s + 4) = 20;
    CHECK(Now() == 0);
    // two changes: the first record is named, the same for every thread count
    *(int*)(other + 4) = 1, *(int*)(g_objs[5] + 4) = 1;
    for (unsigned t = 0; t <= 9; t++) CHECK(Now(t) == 2 && g_first == 0 && g_clPwLast.changed == 2);
    *(int*)(other + 4) = *(int*)(g_objs[5] + 4) = 0;
    // freed and reused at the same address: another class with equal bytes; freed: the first word is a free list link
    Put(g_objs[5], 0, vtA); CHECK(Now() == 1 && g_first == 5);
    Put(g_objs[5], 0, other); CHECK(Now() == 1 && g_first == 5 && g_clPwLast.why == kPwStatus);
    Put(g_objs[5], 0, NULL); CHECK(Now() == 1 && g_clPwLast.why == kPwStatus && g_clPwLast.status == kRwhUnreadable);
    Put(g_objs[5], 0, vtB); CHECK(Now() == 0);
    // unreadable, unknown, unsupported
    g_objs[4] = NULL; CHECK(Now() == 1 && g_first == 4 && g_clPwLast.why == kPwStatus); g_objs[4] = bytes;
    {   // type and method records (EA's tags 26 and 24): what the runtime handle points to counts too
        u8 *vtType = Class(8, 0, 0x12), *vtMethod = Class(16, 0, 0x12), *vtShort = Class(12, 0, 0x12);
        static unsigned klass[4], sig[4], type[2] = {(unsigned)(uintptr_t)klass, 0x120000}, method[10] = {0x60086, 0x06000001, (unsigned)(uintptr_t)klass, (unsigned)(uintptr_t)sig};
        static char name[] = "OnAlarm";
        method[6] = (unsigned)(uintptr_t)name;
        u8 *ty = Alloc(8, vtType), *me = Alloc(16, vtMethod), *str = Alloc(12, vtStr);
        Put(ty, 4, type), Put(me, 4, method), Put(me, 12, ty);
        void* recs[] = {ty, me};
        u8 f[] = {kRwhFmtType, kRwhFmtMethod};
        uint64_t was[2], loc[2];
        uint32_t first = 9;
        auto same = [&] { return PwCheckHash(recs, f, was, 2, 1, &first); };
        CHECK(PwCheckStamp(recs, f, was, loc, 2, 1) == 0 && same() == 0);
        name[2] = 'B'; CHECK(same() == 1 && first == 1 && g_clPwLast.why == kPwChanged); name[2] = 'A';
        name[6] = 0; CHECK(same() == 1); name[6] = 'm';
        method[2] += 4; CHECK(same() == 1 && first == 1); method[2] -= 4;
        method[1]++; CHECK(same() == 1 && first == 1); method[1]--;  // the token alone tells
        method[3] = 0; CHECK(PwCheckStamp(recs, f, was, loc, 2, 1) == 0 && same() == 0);  // no signature before first use
        method[3] = (unsigned)(uintptr_t)sig; CHECK(same() == 0);  // filled in later
        {   // an overload (other token), and a second instance of one generic method (only the handle address differs)
            static unsigned over[10], inst[10];
            memcpy(over, method, sizeof(over)), memcpy(inst, method, sizeof(inst)), over[1]++;
            u8 *meOver = Alloc(16, vtMethod), *meInst = Alloc(16, vtMethod);
            Put(meOver, 4, over), Put(meOver, 12, ty), Put(meInst, 4, inst), Put(meInst, 12, ty);
            void* three[] = {me, meOver, meInst};
            u8 fm[] = {kRwhFmtMethod, kRwhFmtMethod, kRwhFmtMethod};
            uint64_t h[3], l3[3];
            CHECK(PwCheckStamp(three, fm, h, l3, 3, 1) == 0 && h[0] != h[1] && h[0] != h[2] && h[1] != h[2]);
        }
        method[5] = 77; CHECK(same() == 0);  // the interpreter's cache is no content
        type[0] += 4; CHECK(same() == 1 && first == 0 && g_clPwLast.why == kPwChanged); type[0] -= 4;
        type[1] ^= 0x10000; CHECK(same() == 1 && first == 0); type[1] ^= 0x10000;
        *(unsigned*)(str + 4) = 2, Put(me, 8, str); CHECK(PwCheckStamp(recs, f, was, loc, 2, 1) == 0 && same() == 0);
        str[8]++; CHECK(same() == 1 && first == 1); str[8]--;
        *(unsigned*)(str + 4) = 40; CHECK(same() == 1 && g_clPwLast.status == kRwhUnreadable); *(unsigned*)(str + 4) = 2;
        // cut short: the object, the handle, the name
        Put(me, 0, vtShort); CHECK(same() == 1 && g_clPwLast.status == kRwhType); Put(me, 0, vtMethod);
        recs[1] = Alloc(32, vtMethod) + 24, memcpy(recs[1], me, 8); CHECK(same() == 1 && g_clPwLast.status == kRwhUnreadable); recs[1] = me;
        Put(me, 4, NULL); CHECK(same() == 1 && g_clPwLast.status == kRwhUnreadable);
        u8* page = (u8*)VirtualAlloc(NULL, 0x2000, MEM_RESERVE, PAGE_NOACCESS);
        VirtualAlloc(page, 0x1000, MEM_COMMIT, PAGE_READWRITE);
        memcpy(page + 0xFF0, method, 16), Put(me, 4, page + 0xFF0); CHECK(same() == 1 && g_clPwLast.status == kRwhUnreadable); Put(me, 4, method);
        memcpy(page + 0xFFC, "OnAl", 4), method[6] = (unsigned)(uintptr_t)(page + 0xFFC); CHECK(same() == 1 && g_clPwLast.status == kRwhUnreadable);
        method[6] = (unsigned)(uintptr_t)name; CHECK(same() == 0);
        for (int bad = 3; bad < 256; bad += bad == 3 ? 3 : 1) { f[1] = (u8)bad; CHECK(PwCheckStamp(recs, f, was, loc, 2, 1) == 1 && g_clPwLast.status == kRwhFormatter); }
    }
    g_fmts[5] = 3; CHECK(Now() == 1 && g_first == 5 && g_clPwLast.status == kRwhFormatter); g_fmts[5] = kRwhFmtChecked;
    g_fmts[2] = kRwhFmtNone; CHECK(Now() == 1 && g_first == 2 && g_clPwLast.status == kRwhFormatter);
    uint64_t w, l;
    CHECK(PwCheckStamp((void**)g_objs + 2, g_fmts + 2, &w, &l, 1, 1) == 1);  // a string stamped as a plain object is refused at once
    g_fmts[2] = kRwhFmtString;
    u8* k = *(u8**)vtBytes; k[0xA6] = 0x12; CHECK(Now() != 0); k[0xA6] = 0x1D;
    u8* odd = *(u8**)vtLongs; odd[0x10] = 0; CHECK(Now() != 0); odd[0x10] = 1;
    // an odd class whose words are not reached by any hash difference
    CHECK(PwCheckStamp((void**)g_objs, g_fmts, g_was, g_loc, kN, 8) == 0 && Now() == 0);
    odd[0x10] = 0; CHECK(PwCheckStamp((void**)g_objs, g_fmts, g_was, g_loc, kN, 8) == -1 && g_clPwLast.why == kPwOdd);
    CHECK(Now() == -1); odd[0x10] = 1;
    CHECK(PwCheckStamp((void**)g_objs, g_fmts, g_was, g_loc, kN, 8) == 0 && Now() == 0);
    // arguments
    CHECK(PwCheckHash((void**)g_objs, g_fmts, g_was, 0, 8, &g_first) == -1);
    CHECK(PwCheckHash(NULL, g_fmts, g_was, kN, 8, &g_first) == -1 && PwCheckHash((void**)g_objs, NULL, g_was, kN, 8, NULL) == -1);
    CHECK(PwCheckHash((void**)g_objs, g_fmts, NULL, kN, 8, &g_first) == -1 && PwCheckStamp((void**)g_objs, g_fmts, NULL, NULL, kN, 8) == -1);
    CHECK(PwCheckHash((void**)VirtualAlloc(NULL, 0x1000, MEM_COMMIT | MEM_RESERVE, PAGE_NOACCESS), g_fmts, g_was, kN, 1, NULL) == -1 && g_clPwLast.why == kPwFault);
    g_clRwhRoom = NULL; CHECK(PwCheckHash((void**)g_objs, g_fmts, g_was, kN, 8, NULL) == -1 && g_clPwLast.why == kPwNoRoom);
    g_clRwhRoom = ClRwhGcRoom;
    // statics
    void *stat[3] = {a, NULL, s}, *was[3] = {a, NULL, s};
    void** slots[3] = {&stat[0], &stat[1], &stat[2]};
    CHECK(PwCheckStatics(slots, was, 3) == 0);
    stat[2] = a; CHECK(PwCheckStatics(slots, was, 3) == 3); stat[2] = s;
    stat[1] = a; CHECK(PwCheckStatics(slots, was, 3) == 2); stat[1] = NULL;
    slots[1] = NULL; CHECK(PwCheckStatics(slots, was, 3) == 2);
    slots[1] = (void**)0x10; CHECK(PwCheckStatics(slots, was, 3) == 2);
    CHECK(PwCheckStatics(slots, was, 0) == -1 && PwCheckStatics(NULL, was, 3) == -1 && PwCheckStatics(slots, NULL, 3) == -1);
    // icalls: managed array bounds, the slice offset, the info words
    static __declspec(align(8)) u8 mo[16 + 64], mf[16 + 64], mw[16 + 256], ml[16 + 256], mi[16 + 20];
    *(int*)(mo + 8) = *(int*)(mf + 8) = *(int*)(mw + 8) = *(int*)(ml + 8) = kN, *(int*)(mi + 8) = 5;
    memcpy(mo + 16, g_objs, 4 * kN), memcpy(mf + 16, g_fmts, kN);
    g_clRwhRoom = NULL;
    CHECK(ClIcPwStamp(mo, mf, mw, ml, 0, 2) == 0 && ClIcPwStamp(mo, mf, mw, ml, 2, kN - 2) == 0);
    CHECK(!memcmp(mw + 16, g_was, 8 * kN) && !memcmp(ml + 16, g_loc, 8 * kN));
    CHECK(ClIcPwStamp(mo, mf, mw, ml, 2, kN - 1) == -1 && ClIcPwStamp(mo, mf, mw, ml, -1, 2) == -1 && ClIcPwStamp(mo, mf, mw, ml, 1, 0x7FFFFFFF) == -1);
    g_clRwhRoom = NULL;
    CHECK(ClIcPwHash(mo, mf, mw, ml, kN, 8, mi) == 0);
    *(int*)(a + 4) = 6; CHECK(ClIcPwHash(mo, mf, mw, ml, kN, 8, mi) == 1);
    const int* info = (const int*)(mi + 16);
    CHECK(info[0] == kPwChanged && info[1] == 0 && info[2] == 4 && info[3] == 1 && info[4] == 1);
    *(int*)(a + 4) = 5;
    CHECK(ClIcPwHash(mo, mf, mw, ml, kN + 1, 8, mi) == -1);
    *(int*)(mw + 8) = kN - 1; CHECK(ClIcPwHash(mo, mf, mw, ml, kN, 8, mi) == -1);
    static __declspec(align(8)) u8 sl[16 + 12], sw[16 + 12];
    *(int*)(sl + 8) = *(int*)(sw + 8) = 3;
    slots[1] = &stat[1];
    memcpy(sl + 16, slots, 12), memcpy(sw + 16, was, 12);
    CHECK(ClIcPwStatics(sl, sw, 3) == 3 && ClIcPwStatics(sl, sw, 4) == -1 && ClIcPwStatics(NULL, sw, 3) == -1);
    stat[0] = s; CHECK(ClIcPwStatics(sl, sw, 3) == -1);
}
static double Ms() {
    static LARGE_INTEGER f; LARGE_INTEGER c;
    if (!f.QuadPart) QueryPerformanceFrequency(&f);
    QueryPerformanceCounter(&c);
    return c.QuadPart * 1000.0 / f.QuadPart;
}
// n records: 70% objects of 24-120 bytes, 15% strings of 8-40 chars, 15% objects with a list array (4-64 references)
static void Bench(unsigned n) {
    const unsigned kMax = 40000;
    static u8* objs[kMax]; static u8 fmts[kMax]; static uint64_t was[kMax], loc[kMax];
    static u8* cold;  // walked before each run: a page's records are not in the cache after play
    const size_t kCold = 64u << 20;
    if (!cold) cold = (u8*)VirtualAlloc(NULL, kCold, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    if (n > kMax) return;
    static u8* vts[24];
    for (unsigned i = 0; i < 24; i++) vts[i] = Class(24 + 4 * i, 0, 0x12);
    srand(1);
    unsigned __int64 bytes = 0;
    for (unsigned i = 0; i < n; i++) {
        const unsigned kind = rand() % 100;
        if (kind < 15) {
            const unsigned len = 8 + rand() % 33;
            objs[i] = Alloc(8 + 2 * len, vtStr), fmts[i] = kRwhFmtString, *(unsigned*)(objs[i] + 4) = len, bytes += 2 * len;
            for (unsigned c = 0; c < len; c++) ((wchar_t*)(objs[i] + 8))[c] = (wchar_t)(L'a' + rand() % 26);
        } else {
            const unsigned c = rand() % 24, size = 24 + 4 * c;
            objs[i] = Alloc(size, vts[c]), bytes += size;
            for (unsigned at = 4; at + 4 <= size; at += 4)  // half references to earlier records, half values
                *(unsigned*)(objs[i] + at) = i && rand() % 2 ? (unsigned)(uintptr_t)objs[(rand() * 32768u + rand()) % i] : rand() % 1000;
            if (kind >= 85) {
                const unsigned len = 4 + rand() % 61;
                u8* arr = Array(vtRefs, 4, len);
                bytes += 4 * len;
                for (unsigned e = 0; e < len; e++) Put(arr, 16 + 4 * e, objs[(rand() * 32768u + rand()) % (i + 1)]);
                Put(objs[i], 8, arr);
            }
        }
    }
    CHECK(PwCheckStamp((void**)objs, fmts, was, loc, n, 1) == 0);
    printf("BENCH records=%u bytes=%.1f MB cores=%u (made-up heap, warm cache, not a game measurement)\n", n, bytes / 1048576.0, (unsigned)GetActiveProcessorCount(ALL_PROCESSOR_GROUPS));
    static double t[4][15];
    for (int r = 0; r < 15; r++)
        for (int k = 0; k < 4; k++) {  // interleaved, so a busy moment does not hit one thread count only
            uint32_t first;
            for (size_t at = 0; at < kCold; at += 64) cold[at]++;
            const double t0 = Ms();
            const int rc = PwCheckHash((void**)objs, fmts, was, n, 1u << k, &first);
            t[k][r] = Ms() - t0;
            CHECK(rc == 0);
        }
    for (int k = 0; k < 4; k++) {
        qsort(t[k], 15, 8, [](const void* x, const void* y) { return *(const double*)x < *(const double*)y ? -1 : *(const double*)x > *(const double*)y; });
        if (n == 9400 && k == 3) CHECK(t[k][0] < 50);  // the step target, at the 8 threads the check uses
        printf("BENCH records=%u threads=%d ms min=%.2f median=%.2f max=%.2f\n", n, 1 << k, t[k][0], t[k][7], t[k][14]);
    }
}
int main(int argc, char** argv) {
    g_heapSize = 32u << 20;
    g_heap = (u8*)VirtualAlloc(NULL, g_heapSize, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    g_meta = (u8*)VirtualAlloc(NULL, 0x10000, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    g_blockOf = (u8*)calloc(g_heapSize / 16, 1);
    vtA = Class(40, 0, 0x12), vtB = Class(40, 0, 0x12), vtRefs = Class(0, 4, 0x1D), vtBytes = Class(0, 1, 0x1D), vtLongs = Class(0, 8, 0x1D), vtStr = Class(14, 0, 0x0E);
    Tests();
    if (argc > 1 && !strcmp(argv[1], "--bench"))
        { const unsigned sizes[] = {3200, 9400, 19200, 40000}; for (int i = 0; i < 4; i++) Bench(sizes[i]); }
    printf(g_bad ? "pwcheck native: %d FAILED\n" : "pwcheck native: ok\n", g_bad);
    return g_bad ? 1 : 0;
}
