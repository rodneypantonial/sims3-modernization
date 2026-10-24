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
                      offsetof(Ts3nCounters, cfDumps) == 0x4790 && sizeof(Ts3nCounters) == 4581 * 4,
                  "counters v114 layout after v113 (docs/registry.md)");
    Ts3nCounters& k = ts3native_counters;
    assert(k.version == 114);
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
