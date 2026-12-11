// docs/1001 [Clouded] CarrySave (LAZY carry, docs/418 §9-10): pure part. A save-load deferred lot's record (its lot resource as EA
// The writer pieces are "static inline" until the 0xAB4A06 thunk uses them (C4505 under /WX in the .asi build).
// wrote it into the save it was loaded from, read from the held .nhd copy) is written into the new save unchanged except the
// per-save fields docs/418 §9.4 names: the lot's script group index (u32) and per object the script index and stack index (the
// last 8 bytes of its script component record, 0x94F280). The new indexes come from ts3fixes (PersistWriter.AddObject during the
// save, ClCarryMap), keyed by the old index the record holds. All-or-nothing: the record is checked whole before one byte changes.
// Included by clouded.cpp.

enum { CL_CARRY_MAXOBJ = 4096 };
// a lot's patch table: positions inside its resource (resource-relative) of the group index and of each object's script index
struct ClCarryTab { int groupOff; int n; int off[CL_CARRY_MAXOBJ]; };

// old -> new index; -1 = no new index (the object was not re-emitted)
static int ClCarryFind(const int* oldIdx, const int* newIdx, int n, int old) {
    for (int i = 0; i < n; i++) if (oldIdx[i] == old) return newIdx[i];
    return -1;
}
static int ClCarryRd(const u8* p) { return (int)(p[0] | p[1] << 8 | p[2] << 16 | (DWORD)p[3] << 24); }
static void ClCarryWr(u8* p, int v) { p[0] = (u8)v, p[1] = (u8)(v >> 8), p[2] = (u8)(v >> 16), p[3] = (u8)((DWORD)v >> 24); }

// 0 = patched. < 0 = refused, rec untouched: -1 bad args, -2 a field outside the record, -3 two fields overlap, -4 an object with
// a task stack (stack index != -1: held objects have no proxy, SaveObjectStack would give -1), -5 an old index with no new one,
// -6 no new group index. A negative old script index (EA wrote -1: no script object) stays -1.
static inline int ClCarryPatch(u8* rec, DWORD size, const ClCarryTab* t, int newGroup, const int* oldIdx, const int* newIdx, int nMap) {
    if (!rec || !t || t->n < 0 || t->n > CL_CARRY_MAXOBJ || nMap < 0) return -1;
    if (t->groupOff < 0 || (DWORD)t->groupOff + 4 > size) return -2;
    if (newGroup < 0) return -6;
    for (int i = 0; i < t->n; i++) {
        const int o = t->off[i];
        if (o < 0 || (DWORD)o + 8 > size) return -2;
        if (o < t->groupOff + 4 && t->groupOff < o + 8) return -3;
        if (i > 0 && o < t->off[i - 1] + 8) return -3;  // ascending, one 8-byte pair each
        if (ClCarryRd(rec + o + 4) != -1) return -4;
        const int old = ClCarryRd(rec + o);
        if (old >= 0 && ClCarryFind(oldIdx, newIdx, nMap, old) < 0) return -5;
    }
    ClCarryWr(rec + t->groupOff, newGroup);
    for (int i = 0; i < t->n; i++) {
        const int old = ClCarryRd(rec + t->off[i]);
        if (old >= 0) ClCarryWr(rec + t->off[i], ClCarryFind(oldIdx, newIdx, nMap, old));
    }
    return 0;
}

// defer row t0 column (docs/1001 §3): a carried lot keeps the clock its state froze at; 0 = none (the load's save clock)
static ClU64 ClCarryRowT0(bool carried, ClU64 lotT0) { return carried ? lotT0 : 0; }

// a resource of the held .nhd copy, unpacked into out: its length; -1 missing, -2 bigger than cap, -3 bad or unknown packing
static inline int ClCarryRes(const u8* pkg, size_t n, DWORD type, ClU64 inst, u8* out, DWORD cap) {
    DWORD sz = 0, loc[3] = {0, 0, 0};
    if (!pkg || !out || ClDbpf(pkg, n, type, inst, &sz, loc) <= 0 || !sz) return -1;
    if (loc[1] > cap || loc[1] > 0x7FFFFFFF) return -2;
    if (loc[2] == 0) {
        if (sz != loc[1]) return -3;
        memcpy(out, pkg + loc[0], sz);
        return (int)sz;
    }
    if (loc[2] != 0xFFFF) return -3;
    return RefpackRef(out, cap, pkg + loc[0], sz) == (int)loc[1] ? (int)loc[1] : -3;
}

static ClU64 ClCarryRd64(const u8* p) { return (DWORD)ClCarryRd(p) | (ClU64)(DWORD)ClCarryRd(p + 4) << 32; }
static int ClCarryIdAt(const ClU64* sorted, int n, ClU64 id) {  // index in the ascending id list, -1 = not there
    int lo = 0, hi = n - 1;
    while (lo <= hi) {
        const int m = (lo + hi) / 2;
        if (sorted[m] == id) return m;
        if (sorted[m] < id) lo = m + 1; else hi = m - 1;
    }
    return -1;
}
// The patch table of a cached lot record (layout docs/51 §827; the record has no per-component sizes, so no full walk). The
// object section is found at its first object (u64 id of the lot's held objects + u32 0xA) whose count field (4 bytes before)
// equals n; the group index sits 12 bytes before it, the section ends at count field + section size (8 bytes before). Every object
// (each id exactly once, in the section) must hold exactly one script component chain: u32 6, u32 len, len bytes, u8, then the
// script index and stack index. ids ascending, unique. 0 = built (tabIds[i] = the object of t->off[i]); < 0 refused, nothing kept:
// -1 args, -2 no object section, -3 an id missing, twice or outside the section, -4 an object with no or two script chains.
static inline int ClCarryBuild(const u8* rec, DWORD size, const ClU64* ids, int n, ClCarryTab* t, ClU64* tabIds) {
    if (!rec || !ids || !t || !tabIds || n <= 1 || n > CL_CARRY_MAXOBJ || size < 24) return -1;
    for (int i = 1; i < n; i++) if (ids[i] <= ids[i - 1]) return -1;
    DWORD sec = 0, end = 0;
    for (DWORD p = 16; p + 12 <= size && !sec; p++)
        if (ClCarryRd(rec + p + 8) == 0xA && ClCarryIdAt(ids, n, ClCarryRd64(rec + p)) >= 0 && ClCarryRd(rec + p - 4) == n) {
            const DWORD len = (DWORD)ClCarryRd(rec + p - 8);
            if (len >= 4 && (ClU64)p - 4 + len <= size) sec = p, end = p - 4 + len;
        }
    if (!sec) return -2;
    t->groupOff = (int)sec - 12, t->n = 0;
    int k = 0;
    DWORD at[CL_CARRY_MAXOBJ + 1];
    for (DWORD p = sec; p + 12 <= end; p++)
        if (ClCarryRd(rec + p + 8) == 0xA && ClCarryIdAt(ids, n, ClCarryRd64(rec + p)) >= 0) {
            if (k >= n) return -3;
            at[k++] = p;
        }
    if (k != n || at[0] != sec) return -3;
    at[n] = end;
    for (int i = 0; i < n; i++) {
        const ClU64 id = ClCarryRd64(rec + at[i]);
        for (int j = 0; j < i; j++) if (tabIds[j] == id) return -3;  // twice
        int chains = 0, off = -1;
        for (DWORD q = at[i] + 12; q + 17 <= at[i + 1]; q++) {
            if (ClCarryRd(rec + q) != 6) continue;
            const DWORD len = (DWORD)ClCarryRd(rec + q + 4);
            if ((ClU64)q + 8 + len + 9 > at[i + 1]) continue;
            chains++, off = (int)(q + 8 + len + 1);
        }
        if (chains != 1) return -4;
        t->off[i] = off, tabIds[i] = id;
    }
    t->n = n;
    return 0;
}

// The lot's resource-key table resource (type 0x05ED1226, group 0x00F0B54D, instance lot id; written by 0x7D6710 at 0xACBABD):
// u16 3, u8 flag, u32 n, n x {u32 type, u32 group, u32 inst lo, u32 inst hi, u16 handle}, u32 m, m x u16. keys[4 * h + 0..3] =
// type, group, inst lo, inst hi of handle h (0..n-1, each exactly once). n = the count; < 0 refused: -1 args / version, -2 short,
// -3 a handle out of range or twice.
static inline int ClCarryKeys(const u8* r, DWORD size, DWORD* keys, int cap) {
    if (!r || !keys || size < 7 || (r[0] | r[1] << 8) != 3) return -1;
    const DWORD n = (DWORD)ClCarryRd(r + 3);
    if (n > (DWORD)cap) return -1;
    if ((ClU64)7 + 18ull * n + 4 > size) return -2;
    for (DWORD i = 0; i < n; i++) keys[4 * i] = 0xFFFFFFFF, keys[4 * i + 1] = 0xFFFFFFFF;
    for (DWORD i = 0; i < n; i++) {
        const u8* e = r + 7 + 18 * i;
        const DWORD h = (DWORD)(e[16] | e[17] << 8);
        if (h >= n || keys[4 * h + 1] != 0xFFFFFFFF || keys[4 * h] != 0xFFFFFFFF) return -3;
        for (int j = 0; j < 4; j++) keys[4 * h + j] = (DWORD)ClCarryRd(e + 4 * j);
    }
    const DWORD m = (DWORD)ClCarryRd(r + 7 + 18 * n);
    if ((ClU64)7 + 18ull * n + 4 + 2ull * m > size) return -2;
    return (int)n;
}

// [Clouded] CarrySave (needs SaveLoad). The save-time writer (thunk at the lot slot +0x28 call 0xAB4A06 in 0xAB49C0, docs/1001 §7)
// and the per-lot patch table are not built yet: ready (op 0) answers 0, so every deferred lot falls back to today's page-in.
static int g_clCarryOn;
enum { CL_CARRY_MARKS = CL_MAX };
static ClU64 g_clCarryMark[CL_CARRY_MARKS];
static int g_clCarryMarkN;
static int ClCarryTabReady(ClU64 id) { (void)id; return 0; }  // shortcut: no table builder yet (docs/1001 §7 handoff), every lot pages in; upgrade with the 0xAB4A06 writer
static int ClCarryStacks(ClU64 id) { (void)id; return 0; }   // from the table builder (stack index != -1 in the record)
static int ClCarryImpl(int op, ClU64 id) {
    if (!g_clCarryOn || !g_clSaveLoad) return -1;
    switch (op) {
    case 0: return ClFind(g_clSet, g_clSetN, id) >= 0 ? ClCarryTabReady(id) : 0;
    case 1: return ClCarryStacks(id);
    case 2:
        for (int i = 0; i < g_clCarryMarkN; i++) if (g_clCarryMark[i] == id) return 1;
        if (g_clCarryMarkN >= CL_CARRY_MARKS) return -2;
        g_clCarryMark[g_clCarryMarkN++] = id;
        return 1;
    case 3: g_clCarryMarkN = 0; return 0;
    }
    return -1;
}
static int __cdecl ClIcCarry(int op, DWORD lo, DWORD hi) { return ClCarryImpl(op, lo | (ClU64)hi << 32); }
