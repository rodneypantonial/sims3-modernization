// docs/1001 [Clouded] CarrySave (LAZY carry, docs/418 §9-10): pure part. A save-load deferred lot's record (its lot resource as EA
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
static int ClCarryPatch(u8* rec, DWORD size, const ClCarryTab* t, int newGroup, const int* oldIdx, const int* newIdx, int nMap) {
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
