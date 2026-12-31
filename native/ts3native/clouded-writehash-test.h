// clouded-writehash.inl: the GC-room pre-filter. A word outside the GC heap is not followed, even when it looks like an array.
static BYTE* g_rwhTestHeap;  // one 4 KB page of 64-byte "GC blocks"
static unsigned RwhTestRoom(const void* p) {
    const size_t off = (const BYTE*)p - g_rwhTestHeap;
    return (const BYTE*)p >= g_rwhTestHeap && off < 0x1000 ? 64 - (unsigned)off % 64 : 0;
}
static void TestClRwh() {
    BYTE* mem = (BYTE*)VirtualAlloc(NULL, 0x3000, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE);
    assert(mem);
    BYTE* out = mem + 0x1000;   // outside the heap: a readable look-alike
    BYTE* meta = mem + 0x2000;  // vtables and classes
    g_rwhTestHeap = mem;
    BYTE *objClass = meta, *arrClass = meta + 0x200, *objVt = meta + 0x400, *arrVt = meta + 0x408;
    *(unsigned*)(objClass + 0x54) = 16, objClass[0xA6] = 0x12;
    arrClass[0x10] = 1, arrClass[0xA6] = 0x1D, *(unsigned*)(arrClass + 0x5C) = 4;
    *(BYTE**)objVt = objClass, *(BYTE**)arrVt = arrClass;
    BYTE *rec = mem, *real = mem + 64, *fake = out;
    *(BYTE**)rec = objVt;
    *(BYTE**)real = *(BYTE**)fake = arrVt;
    *(unsigned*)(real + 8) = *(unsigned*)(fake + 8) = 2;
    *(BYTE**)(rec + 8) = real, *(BYTE**)(rec + 12) = fake;
    const auto was = g_clRwhRoom;
    g_clRwhRoom = RwhTestRoom;
    ClRwhOut o;
    ClRwhPages pages = {};
    ClRwhHashOne(rec, kRwhFmtNone, o, pages);
    assert(o.status == kRwhOk && o.bytes == 12 + 8);  // the record from +4 and the one heap array
    const ClRwhU64 h = o.hash;
    *(unsigned*)(fake + 16) = 7;
    ClRwhHashOne(rec, kRwhFmtNone, o, pages);
    assert(o.hash == h);
    *(unsigned*)(real + 16) = 7;
    ClRwhHashOne(rec, kRwhFmtNone, o, pages);
    assert(o.hash != h && o.status == kRwhOk);
    // 1, 2 and 8 threads give the same answer for every record, also when some are unreadable
    static const u8* objs[3000];
    static int fmts[3000];
    static ClRwhOut one[3000], many[3000];
    for (int i = 0; i < 3000; i++) objs[i] = i % 7 == 3 ? NULL : i % 2 ? rec : real, fmts[i] = kRwhFmtNone;
    ClRwhHashAll(objs, fmts, 3000, one, 1);
    assert(one[1].hash == o.hash && one[3].status == kRwhUnreadable && one[0].hash != one[1].hash);
    for (int threads : {2, 8}) {
        memset(many, 0xCC, sizeof(many));
        ClRwhHashAll(objs, fmts, 3000, many, threads);
        for (int i = 0; i < 3000; i++)
            assert(many[i].hash == one[i].hash && many[i].status == one[i].status && many[i].bytes == one[i].bytes && many[i].arrlen == one[i].arrlen);
    }
    g_clRwhRoom = was;
    VirtualFree(mem, 0, MEM_RELEASE);
}
