// TestClCarry (docs/1001 [Clouded] CarrySave pure part, clouded-carry.inl). Included by clouded-test.h.
static void TcPut(u8* r, int o, int v) { ClCarryWr(r + o, v); }
static void TestClCarry() {
    static ClCarryTab t;
    u8 rec[64], keep[64];
    const int oldI[3] = {7, 9, 12}, newI[3] = {101, 102, 103};
    memset(rec, 0xAB, sizeof rec);
    t.groupOff = 4, t.n = 3, t.off[0] = 16, t.off[1] = 30, t.off[2] = 50;
    TcPut(rec, 4, 33);
    TcPut(rec, 16, 9), TcPut(rec, 20, -1), TcPut(rec, 30, 7), TcPut(rec, 34, -1), TcPut(rec, 50, -1), TcPut(rec, 54, -1);
    memcpy(keep, rec, sizeof rec);
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == 0);
    assert(ClCarryRd(rec + 4) == 77 && ClCarryRd(rec + 16) == 102 && ClCarryRd(rec + 30) == 101);
    assert(ClCarryRd(rec + 50) == -1);                                  // no script object: stays -1
    assert(ClCarryRd(rec + 20) == -1 && ClCarryRd(rec + 34) == -1);     // stack indexes unchanged
    for (int i = 0; i < 64; i++) if (i < 4 || (i >= 8 && i < 16) || (i >= 24 && i < 30) || (i >= 38 && i < 50) || i >= 58) assert(rec[i] == keep[i]);  // nothing else moves
    // refusals leave the record untouched
    memcpy(rec, keep, sizeof rec), TcPut(rec, 34, 5), memcpy(keep, rec, sizeof rec);
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -4 && !memcmp(rec, keep, sizeof rec));  // a task stack: page in
    TcPut(rec, 34, -1), memcpy(keep, rec, sizeof rec);
    TcPut(rec, 16, 12), memcpy(keep, rec, sizeof rec);
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 2) == -5 && !memcmp(rec, keep, sizeof rec));  // an old index not re-emitted
    assert(ClCarryPatch(rec, sizeof rec, &t, -1, oldI, newI, 3) == -6 && !memcmp(rec, keep, sizeof rec));  // no new group index
    assert(ClCarryPatch(rec, 57, &t, 77, oldI, newI, 3) == -2 && !memcmp(rec, keep, sizeof rec));          // last pair past the end
    assert(ClCarryPatch(rec, 58, &t, 77, oldI, newI, 3) == 0);                                              // exactly fits
    memcpy(rec, keep, sizeof rec), t.off[1] = 20;
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -3 && !memcmp(rec, keep, sizeof rec));  // pairs overlap
    t.off[1] = 30, t.off[0] = 2;
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -3);                                     // overlaps the group field
    t.off[0] = 16, t.groupOff = 61;
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -2);                                     // group past the end
    t.groupOff = 4, t.n = CL_CARRY_MAXOBJ + 1;
    assert(ClCarryPatch(rec, sizeof rec, &t, 77, oldI, newI, 3) == -1 && ClCarryPatch(NULL, 64, &t, 77, oldI, newI, 3) == -1);
    t.n = 0;
    assert(ClCarryPatch(rec, sizeof rec, &t, 5, oldI, newI, 0) == 0 && ClCarryRd(rec + 4) == 5);           // a lot with no script objects
    assert(ClCarryFind(oldI, newI, 3, 12) == 103 && ClCarryFind(oldI, newI, 3, 8) == -1);
    assert(ClCarryRowT0(true, 0x1234) == 0x1234 && ClCarryRowT0(false, 0x1234) == 0);
    {   // the defer row's t0 column: written only for a carried row, read back exact; a row without it reads 0 (the load's clock)
        static char buf[1024];
        ClLot l[2] = {{0x55, 9, 0xC0FFEE, 3, 0}, {0x56, 4, 1, 0, CL_VACANT}};
        l[0].t0 = 0x00000ABC12345678ull;
        const int k = ClDeferFormat(buf, sizeof buf, 1, 2, l, 2);
        ClLot b[2];
        assert(k > 0 && ClParseList(buf, k, b, 2) == 2 && b[0].t0 == 0x00000ABC12345678ull && b[1].t0 == 0);
        assert(b[0].count == 9 && b[0].census == 0xC0FFEE && b[0].ext == 0 && b[0].gen == 0 && b[1].flags == CL_VACANT);
        assert(strstr(buf, "0000000000000056 4 00000001 0 2\n") != NULL);  // an uncarried row keeps the 5-column form
    }
}
