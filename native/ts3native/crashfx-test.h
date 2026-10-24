// [CrashForensics] (crashfx.h / crashfx.cpp, docs/157 §11.7): selftest. Included by selftest.cpp. Every guarded path runs on
// dummies (probe safety rule): ring wraparound, address-in-block lookup, the heap check on a fake EA chunk pair, the map erase
// guard on a dummy node whose object has vtable 0 (and on one with a good vtable), the array clear guard on a decommitted
// array, the hand-built 0x7B0A00 trampoline's encoding, and the crash dump on a fake access violation.
static int g_cfFakeErase, g_cfFakeClr;
static DWORD* __fastcall CfFakeErase(void*, void*, DWORD* it, u8*, DWORD*) { g_cfFakeErase++; return it; }
static void __fastcall CfFakeClr(u8*, void*) { g_cfFakeClr++; }

static void TestCrashForensics() {
    static_assert(offsetof(Ts3nCounters, cfReady) == 0x4770 && offsetof(Ts3nCounters, cfCalls) == 0x4778 && offsetof(Ts3nCounters, cfBad) == 0x4780 &&
                      offsetof(Ts3nCounters, cfRingHit) == 0x4788 && offsetof(Ts3nCounters, cfHeapBad) == 0x478C &&
                      offsetof(Ts3nCounters, cfDumps) == 0x4790,
                  "counters v114 layout after v113 (docs/registry.md)");
    static_assert(offsetof(Ts3nCounters, cdReady) == 0x4794 && offsetof(Ts3nCounters, cdBad) == 0x4798 &&
                      offsetof(Ts3nCounters, ceRecs) == 0x47A8 && sizeof(Ts3nCounters) == 4587 * 4,
                  "counters v115 layout after v114 (docs/registry.md)");
    Ts3nCounters& k = ts3native_counters;
    assert(k.version == 115);
    // off: nothing recorded
    const LONG s0 = g_cfSeq;
    CfRec(CF_COPY_NEW, (void*)0x1000, 64);
    CfFree(CF_COPY_FREE, (void*)0x1000);
    CfUse(true);
    assert(g_cfSeq == s0 && !g_cfUseTid);
    g_cfOn = 1;
    LARGE_INTEGER f;
    QueryPerformanceFrequency(&f);
    g_cfQpf = f.QuadPart;

    // ring wraparound: 4096 + 100 events, the first 100 are gone, the newest 4096 are found
    const LONG base = g_cfSeq;
    for (DWORD i = 0; i < kCfRing + 100; i++) CfRec(CF_LEAF_NEW, (void*)(uintptr_t)(0x10000000 + i * 32), 32);
    assert(g_cfSeq == base + (LONG)kCfRing + 100 && k.cfRecs == g_cfSeq);
    CfEnt e;
    assert(!CfFind(0x10000000 + 50 * 32, &e));                            // overwritten
    assert(CfFind(0x10000000 + 100 * 32 + 8, &e) && e.addr == 0x10000000 + 100 * 32 && e.tag == CF_LEAF_NEW);  // oldest kept
    assert(CfFind(0x10000000 + (kCfRing + 99) * 32 + 31, &e) && e.seq == g_cfSeq && e.tid == GetCurrentThreadId());

    // address in block: newest entry wins (a free after the new), end exclusive, 16-byte minimum for unknown sizes
    static u8 blk[256];
    CfRec(CF_VEC_NEW, blk, 100);
    assert(CfFind((DWORD)(uintptr_t)(blk + 99), &e) && e.tag == CF_VEC_NEW && e.size == 100);
    assert(!CfFind((DWORD)(uintptr_t)(blk + 100), &e));
    CfRec(CF_ROOM_FREE, blk, 0);
    assert(CfFind((DWORD)(uintptr_t)(blk + 15), &e) && e.tag == CF_ROOM_FREE && CfIsFree(e.tag));
    assert(CfFind((DWORD)(uintptr_t)(blk + 50), &e) && e.tag == CF_VEC_NEW);  // beyond the free's 16 bytes: the older new
    char d[200];
    CfDescribe((DWORD)(uintptr_t)(blk + 4), d, sizeof(d));
    assert(strstr(d, "FREED by room-free") && strstr(d, "+0x4"));
    CfDescribe(0x7FFF0000, d, sizeof(d));
    assert(strstr(d, "not in the ring"));

    // g_rpUse holder
    CfUse(true);
    assert(g_cfUseTid == GetCurrentThreadId() && CfFind(0, &e) == false);
    CfUse(false);
    assert(!g_cfUseTid);

    // heap check on a fake chunk pair (EA layout, alloc.cpp): chunk at c, user pointer c + 0x10, size 0x40, next chunk's size
    // word at c + 0x44 holds "previous in use" in bit 0
    static DWORD heap[64];
    u8* c = (u8*)heap;
    heap[1] = 0x40 | 1, heap[0x44 / 4] = 0x20 | 1;
    g_cfHeap = 1;
    const LONG hb0 = k.cfHeapBad;
    CfFree(CF_COPY_FREE, c + 0x10);
    assert(k.cfHeapBad == hb0 && CfFind((DWORD)(uintptr_t)(c + 0x10 + 0x33), &e) && e.size == 0x40 - 0xC && e.tag == CF_COPY_FREE);
    heap[0x44 / 4] = 0x20;  // the chunk is free now: a second free is a double free
    CfFree(CF_COPY_FREE, c + 0x10);
    assert(k.cfHeapBad == hb0 + 1);
    heap[1] = 0x40 | 1 | 4;  // fastbin / debug-tagged: not checked, size unknown
    CfFree(CF_HASH_FREE, c + 0x10);
    assert(k.cfHeapBad == hb0 + 1 && CfFind((DWORD)(uintptr_t)(c + 0x10), &e) && e.size == 0);
    g_cfHeap = 0;

    // map erase guard on dummies: node +0x10 = object; vtable 0 = bad (logged, ring hit when the object is a freed ring block),
    // vtable in the .rdata range = fine; the game's erase (here a fake) runs either way, with the same arguments
    static DWORD obj[4], node[8], vtab[4];
    g_cfVtLo = (DWORD)(uintptr_t)vtab, g_cfVtHi = g_cfVtLo + sizeof(vtab);
    g_cfEraseOrig = CfFakeErase;
    node[4] = (DWORD)(uintptr_t)obj;
    obj[0] = (DWORD)(uintptr_t)vtab;
    DWORD it[2] = {};
    const LONG b0 = k.cfBad[0], c0 = k.cfCalls[0], rh0 = k.cfRingHit;
    assert(CfEraseHook((void*)0x1234, NULL, it, (u8*)node, NULL) == it && g_cfFakeErase == 1 && k.cfBad[0] == b0 && k.cfCalls[0] == c0 + 1);
    obj[0] = 0;
    CfRec(CF_COPY_FREE, obj, 16);
    CfEraseHook((void*)0x1234, NULL, it, (u8*)node, NULL);
    assert(g_cfFakeErase == 2 && k.cfBad[0] == b0 + 1 && k.cfRingHit == rh0 + 1);
    node[4] = 0;  // empty slot: the game skips the release, so do we
    CfEraseHook((void*)0x1234, NULL, it, (u8*)node, NULL);
    assert(g_cfFakeErase == 3 && k.cfBad[0] == b0 + 1);
    obj[0] = 0x123;  // not 4-aligned / outside .rdata
    node[4] = (DWORD)(uintptr_t)obj;
    CfEraseHook((void*)0x1234, NULL, it, (u8*)node, NULL);
    assert(k.cfBad[0] == b0 + 2);

    // array clear guard: a readable array passes; an array on a decommitted page is caught before the (fake) game code
    g_cfClrOrig = CfFakeClr;
    static u8 arr[0x60 * 3];
    static DWORD self[16];
    self[0x30 / 4] = (DWORD)(uintptr_t)arr, self[0x2C / 4] = 3;
    const LONG b1 = k.cfBad[1];
    CfClrHook((u8*)self, NULL);
    assert(g_cfFakeClr == 1 && k.cfBad[1] == b1);
    u8* pg = (u8*)VirtualAlloc(NULL, 0x10000, MEM_RESERVE, PAGE_NOACCESS);
    assert(pg);
    self[0x30 / 4] = (DWORD)(uintptr_t)pg;
    CfClrHook((u8*)self, NULL);
    assert(g_cfFakeClr == 2 && k.cfBad[1] == b1 + 1);
    self[0x30 / 4] = 0;  // no array: the game's je, no check
    CfClrHook((u8*)self, NULL);
    assert(g_cfFakeClr == 3 && k.cfBad[1] == b1 + 1);

    // 0x7B0A00 trampoline: cmp [ecx+30h],0 ; je 0x7B0A24 (rel32) ; jmp 0x7B0A06
    const u8* t = (const u8*)CfClrTramp();
    assert(t && !memcmp(t, kCfClrPro, 4) && t[4] == 0x0F && t[5] == 0x84 && t[10] == 0xE9);
    assert((DWORD)(uintptr_t)t + 10 + *(const LONG*)(t + 6) == 0x007B0A24 && (DWORD)(uintptr_t)t + 15 + *(const LONG*)(t + 11) == 0x007B0A06);
    VirtualFree((void*)t, 0, MEM_RELEASE);

    // crash dump on a fake access violation whose address and ecx lie in a freed ring block
    EXCEPTION_RECORD r = {};
    CONTEXT cx = {};
    r.ExceptionCode = EXCEPTION_ACCESS_VIOLATION, r.NumberParameters = 2, r.ExceptionInformation[1] = (ULONG_PTR)(uintptr_t)(obj + 1);
    cx.Ecx = (DWORD)(uintptr_t)obj, cx.Eip = 0x5EE23C;
    EXCEPTION_POINTERS xp = {&r, &cx};
    const LONG dm0 = k.cfDumps, rh1 = k.cfRingHit;
    cx.Eip = 0x6F5E672C;  // a start-up AV in another module: no dump
    CfOnFault(&xp);
    assert(k.cfDumps == dm0 && k.cfRingHit == rh1);
    cx.Eip = 0x5EE23C;
    CfOnFault(&xp);
    assert(k.cfDumps == dm0 + 1 && k.cfRingHit == rh1 + 2);  // ecx and the fault address

    VirtualFree(pg, 0, MEM_RELEASE);
    g_cfOn = 0, g_cfEraseOrig = NULL, g_cfClrOrig = NULL, g_cfVtLo = g_cfVtHi = 0, g_cfDumpN = 0, g_cfBadLogs[0] = g_cfBadLogs[1] = 0, g_cfHeapLogs = 0;
    printf("crash forensics: ring wraparound, block lookup, heap check, erase/clear guards on dummies, trampoline, dump ok\n");
}

// docs/186 §8: our-events ring (off = nothing, wraparound, spans per tag) and the four draw guards on dummies: the model and
// resource thunks (ecx), the effect stub (its two moved instructions, then the check) and the binding thunk (cdecl stack
// arguments); a bad pointer is counted and logged, the good path is not, and the game's code (a fake) runs either way.
static DWORD g_cdFakeEcx;
static int g_cdFakeN;
static const u8* g_cdTEntry;
static u8* g_cdTOwner;
static u8 __fastcall CdFakeGetter(void* t) { g_cdFakeEcx = (DWORD)(uintptr_t)t, g_cdFakeN++; return 7; }
static DWORD __cdecl CdFakeBind(DWORD key, DWORD table, DWORD count) { g_cdFakeN++; return key ? 0 : count ? table : 0; }
static __declspec(naked) void CdTestRet() { __asm ret }
static __declspec(naked) void CdCallFx() {  // edi = g_cdTEntry, esi = g_cdTOwner, through the stub, back via CdTestRet
    __asm {
        push esi
        push edi
        mov edi, g_cdTEntry
        mov esi, g_cdTOwner
        call CdFxStub
        pop edi
        pop esi
        ret
    }
}

static void TestCrashForensicsDraw() {
    Ts3nCounters& k = ts3native_counters;
    // off: nothing recorded
    const LONG s0 = g_ceSeq;
    CeRec(CE_DECOMP, 0x1000, 64, 64);
    assert(g_ceSeq == s0);
    g_ceOn = 1;
    // wraparound: 8192 + 10 events, the first 10 are gone
    const LONG base = g_ceSeq;
    for (DWORD i = 0; i < kCeRing + 10; i++) CeRec(CE_RC_HOLD, 0x20000000 + i * 16, i, 1);
    assert(g_ceSeq == base + (LONG)kCeRing + 10 && k.ceRecs == g_ceSeq);
    CeEnt e;
    assert(!CeFind(0x20000000 + 5 * 16, &e));
    assert(CeFind(0x20000000 + 10 * 16 + 15, &e) && e.tag == CE_RC_HOLD && e.x == 10 && e.tid == GetCurrentThreadId());
    // spans: a decode covers its output, a destroyed object 0x400, other tags 16; draw-bad entries are never a match
    CeRec(CE_DECOMP, 0x30000000, 0x5000, 0x6000);
    assert(CeFind(0x30004FFF, &e) && e.tag == CE_DECOMP && !CeFind(0x30005000, &e));
    CeRec(CE_DESTROY_OUT, 0x31000000);
    assert(CeFind(0x310003FF, &e) && e.tag == CE_DESTROY_OUT && !CeFind(0x31000400, &e));
    CeRec(CE_DRAW_BAD, 0x32000000, 1, 0);
    assert(!CeFind(0x32000000, &e));
    char d[220];
    CeDescribe(0x31000010, d, sizeof(d));
    assert(strstr(d, "destroy-out a 0x31000000 (+0x10)"));
    CeDescribe(0x7FFF0000, d, sizeof(d));
    assert(strstr(d, "not in our-events ring"));

    // model / resource thunks: ecx 0x20 and 0 are bad (counted, a draw-bad ring entry), a real pointer passes silently;
    // the getter (here a fake) gets the same ecx every time
    typedef u8(__fastcall * GetterFn)(void*);
    g_cdModelFn = g_cdResFn = (DWORD)(uintptr_t)CdFakeGetter;
    static DWORD obj[8];
    const LONG b0 = k.cdBad[0], b1 = k.cdBad[1];
    assert(((GetterFn)(void*)CdModelThunk)(obj) == 7 && g_cdFakeEcx == (DWORD)(uintptr_t)obj && g_cdFakeN == 1 && k.cdBad[0] == b0);
    assert(((GetterFn)(void*)CdModelThunk)((void*)0x20) == 7 && g_cdFakeEcx == 0x20 && g_cdFakeN == 2 && k.cdBad[0] == b0 + 1);
    const CeEnt& last = g_ceRing[(DWORD)(g_ceSeq - 1) & (kCeRing - 1)];
    assert(last.tag == CE_DRAW_BAD && last.a == 0x20 && last.x == 0);
    assert(((GetterFn)(void*)CdResThunk)(NULL) == 7 && g_cdFakeEcx == 0 && k.cdBad[1] == b1 + 1);
    assert(((GetterFn)(void*)CdResThunk)((void*)0xFFFFFFF0) == 7 && k.cdBad[1] == b1 + 2);
    assert(((GetterFn)(void*)CdResThunk)(obj) == 7 && k.cdBad[1] == b1 + 2);

    // effect stub: the moved instructions still store the instance into the list (+0x3130); instance 0 is bad
    static u8 owner[0x3200];
    static DWORD entry[20];
    g_cdFxBack = (DWORD)(uintptr_t)CdTestRet;
    g_cdTEntry = (const u8*)entry, g_cdTOwner = owner;
    entry[1] = (DWORD)(uintptr_t)obj;
    const LONG b2 = k.cdBad[2];
    CdCallFx();
    assert(*(const DWORD*)(owner + 0x3130) == (DWORD)(uintptr_t)obj && k.cdBad[2] == b2);
    entry[1] = 0;
    CdCallFx();
    assert(*(const DWORD*)(owner + 0x3130) == 0 && k.cdBad[2] == b2 + 1);

    // binding thunk (cdecl key, table, count): table 0xFFFFFFFF, a low table and a huge count are bad; a real table or an
    // empty one passes; the lookup (a fake) answers as 0x68E8F0 would
    typedef DWORD(__cdecl * BindFn)(DWORD, DWORD, DWORD);
    const BindFn bind = (BindFn)(void*)CdBindThunk;
    g_cdBindFn = (DWORD)(uintptr_t)CdFakeBind;
    const LONG b3 = k.cdBad[3];
    const int n0 = g_cdFakeN;
    assert(bind(0, (DWORD)(uintptr_t)obj, 2) == (DWORD)(uintptr_t)obj && bind(5, 0, 0) == 0 && k.cdBad[3] == b3);
    assert(bind(0, 0xFFFFFFFF, 3) == 0xFFFFFFFF && k.cdBad[3] == b3 + 1);
    assert(bind(1, 0x40, 3) == 0 && k.cdBad[3] == b3 + 2);
    assert(bind(1, (DWORD)(uintptr_t)obj, 0x200000) == 0 && k.cdBad[3] == b3 + 3 && g_cdFakeN == n0 + 5);

    // the dump: a fake access violation whose ecx lies in a destroyed object of the ring (log only; the P5 dump counts)
    CeRec(CE_DESTROY_OUT, (DWORD)(uintptr_t)obj);
    EXCEPTION_RECORD r = {};
    CONTEXT cx = {};
    r.ExceptionCode = EXCEPTION_ACCESS_VIOLATION, r.NumberParameters = 2, r.ExceptionInformation[1] = 0x44;
    cx.Ecx = (DWORD)(uintptr_t)(obj + 1), cx.Eip = 0x6C93D0;
    EXCEPTION_POINTERS xp = {&r, &cx};
    g_cfOn = 1;
    const LONG dm0 = k.cfDumps;
    CfOnFault(&xp);
    assert(k.cfDumps == dm0 + 1);

    g_cfOn = 0, g_ceOn = 0, g_cfDumpN = 0;
    g_cdModelFn = 0x0068EEF0, g_cdResFn = 0x006C93D0, g_cdFxBack = 0x0071D56B, g_cdBindFn = 0x0068E8F0;
    for (int i = 0; i < 4; i++) g_cdLogs[i] = 0;
    printf("crash forensics draw: our-events ring, spans, model/resource/effect/binding guards on dummies, dump ok\n");
}
