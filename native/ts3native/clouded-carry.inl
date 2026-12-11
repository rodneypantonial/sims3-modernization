// docs/1001 [Clouded] CarrySave (LAZY carry, docs/418 §9-10): pure parts, then the save-time writer. A save-load deferred lot's record (its lot resource as EA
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

// a resource's stored bytes unpacked into out (loc as ClDbpf gives it: [1] memory size, [2] 0 none / 0xFFFF RefPack): its length;
// -2 bigger than cap, -3 bad or unknown packing
static inline int ClCarryUnpack(const u8* stored, DWORD sz, const DWORD* loc, u8* out, DWORD cap) {
    if (loc[1] > cap || loc[1] > 0x7FFFFFFF) return -2;
    if (loc[2] == 0) {
        if (sz != loc[1]) return -3;
        memcpy(out, stored, sz);
        return (int)sz;
    }
    if (loc[2] != 0xFFFF) return -3;
    return RefpackRef(out, cap, stored, sz) == (int)loc[1] ? (int)loc[1] : -3;
}
// a resource of the held .nhd copy, unpacked into out: its length; -1 missing, else as ClCarryUnpack
static inline int ClCarryRes(const u8* pkg, size_t n, DWORD type, ClU64 inst, u8* out, DWORD cap) {
    DWORD sz = 0, loc[3] = {0, 0, 0};
    if (!pkg || !out || ClDbpf(pkg, n, type, inst, &sz, loc) <= 0 || !sz) return -1;
    return ClCarryUnpack(pkg + loc[0], sz, loc, out, cap);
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
    if (!rec || !ids || !t || !tabIds || n < 1 || n > CL_CARRY_MAXOBJ || size < 24) return -1;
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

enum { CL_CARRY_SCRIPT_TYPE = 0x23177498 };  // the script component's type id (V-827-5)
// an object header at p of a section ending at end: u64 id, u32 0xA, u32 nComp (1..64), nComp type ids with the script type exactly
// once, three u16 key handles, all inside the section
static bool ClCarryObjAt(const u8* rec, DWORD p, DWORD end) {
    if ((ClU64)p + 16 > end || ClCarryRd(rec + p + 8) != 0xA) return false;
    const DWORD nc = (DWORD)ClCarryRd(rec + p + 12);
    if (nc < 1 || nc > 64 || (ClU64)p + 16 + 4 * nc + 6 > end) return false;
    int s = 0;
    for (DWORD i = 0; i < nc; i++) s += ClCarryRd(rec + p + 16 + 4 * i) == CL_CARRY_SCRIPT_TYPE;
    return s == 1;
}
// The held object ids of a cached lot record, without a managed list (held objects have no proxy, so managed knows no id): the
// object section is the first object header (ClCarryObjAt) whose count field (4 bytes before) is >= 1 and whose size field (8 before)
// fits; every object header inside the section is one object. The count field must equal the headers found (a header-looking run
// inside a component body gives one more: refused). ids ascending into out. n; < 0 refused: -1 args, -2 no section, -3 count
// differs, -4 an id twice.
static inline int ClCarryIds(const u8* rec, DWORD size, ClU64* out, int cap) {
    if (!rec || !out || cap < 1 || size < 24) return -1;
    DWORD sec = 0, end = 0;
    for (DWORD p = 16; p + 16 <= size && !sec; p++) {
        const DWORD len = (DWORD)ClCarryRd(rec + p - 8);
        if (ClCarryRd(rec + p - 4) >= 1 && len >= 4 && (ClU64)p - 4 + len <= size && ClCarryObjAt(rec, p, p - 4 + len)) sec = p, end = p - 4 + len;
    }
    if (!sec) return -2;
    const int want = ClCarryRd(rec + sec - 4);
    if (want > cap) return -3;
    int n = 0;
    for (DWORD p = sec; p + 16 <= end; p++)
        if (ClCarryObjAt(rec, p, end)) {
            if (n >= want) return -3;
            out[n++] = ClCarryRd64(rec + p);
        }
    if (n != want) return -3;
    for (int i = 1; i < n; i++)  // insertion sort (a lot holds a few hundred objects)
        for (int j = i; j > 0 && out[j] < out[j - 1]; j--) { const ClU64 t = out[j]; out[j] = out[j - 1], out[j - 1] = t; }
    for (int i = 1; i < n; i++) if (out[i] == out[i - 1]) return -4;
    return n;
}

// The lot's resource-key table resource (type 0x05ED1226, group 0x00F0B54D, instance lot id; written by 0x7D6710 at 0xACBABD):
// u16 3, u8 flag, u32 n, n x {u32 type, u32 group, u32 inst lo, u32 inst hi, u16 handle}, u32 m, m x u16. keys[4 * h + 0..3] =
// type, group, inst lo, inst hi of handle h (0..n-1, each exactly once). n = the count; < 0 refused: -1 args / version, -2 short,
// -3 a handle out of range or twice. local (optional, n bytes): 1 for each handle the m-list names (the replay's "local" argument of
// 0x7D6E40, I-827-4), a list entry out of range is -3.
static inline int ClCarryKeys(const u8* r, DWORD size, DWORD* keys, int cap, u8* local = NULL) {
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
    if (local) {
        memset(local, 0, n);
        for (DWORD i = 0; i < m; i++) {
            const u8* e = r + 7 + 18 * n + 4 + 2 * i;
            const DWORD h = (DWORD)(e[0] | e[1] << 8);
            if (h >= n) return -3;
            local[h] = 1;
        }
    }
    return (int)n;
}

// What the 0xAB4A06 thunk does with one lot (pure, TestClCarry): 0 = write the carried record; 1 = EA's own write (not carried);
// 2 = EA's own write AND the save marked failed (ctx+0x14 = 0): a carried lot that cannot be written after the pick (the live lot
// is empty, EA's write would drop its objects: never a silent empty lot, docs/1001 §5).
static int ClCarryWritePlan(bool marked, bool prepared, bool emitOk, int patchRc) {
    if (!marked || !prepared) return 1;
    return emitOk && patchRc == 0 ? 0 : 2;
}
// MonoMethod name (Mono 2.x layout: u16 flags, u16 iflags, u32 token, klass, signature, name at +0x10) equals want
static bool ClCarryMethodIs(DWORD m, const char* want) {
    if (!m || !Readable((const void*)(uintptr_t)m, 0x14)) return false;
    const DWORD n = CL_RD(m + 0x10);
    const size_t l = strlen(want) + 1;
    return n && Readable((const void*)(uintptr_t)n, l) && !memcmp((const void*)(uintptr_t)n, want, l);
}

// [Clouded] CarrySave (needs SaveLoad). Before the pick (op 0) the lot's record and key table are read from the held .nhd copy, the
// ids found, the patch table built and the key table parsed; managed then checks the old -> held map (ops 7, CarryMapOk). The thunk
// at 0xAB4A06 (EA: `mov eax,[esi]; mov eax,[eax+0x28]` before `push ecx; push edx; push edi; mov ecx,esi; call eax`) becomes
// `mov eax, ClCarryWrite`: for a marked lot it re-emits through managed (CarryEmit, op 8), patches, replays the keys and writes.
static int g_clCarryOn, g_clCarryHook, g_clCarryArmed, g_clCarryFailTest;  // FailTest: [Clouded] CarryFailTest=1 (test only, default 0) fails every carried emit after the pick  // armed: [Clouded] CarrySaveArmed=1 (default 0 everywhere until the abort test passes)
static DWORD g_clCarryEmit;  // MonoMethod* of Fixes.CarryEmit (op 6, name checked)
enum { CL_CARRY_MARKS = CL_MAX, CL_CARRY_KEYS = 3 * CL_CARRY_MAXOBJ + 64 };  // keys: three per object plus the lot's own
static ClU64 g_clCarryMark[CL_CARRY_MARKS];
static int g_clCarryMarkN;
struct ClCarryLot {  // ~16 KB + the record + n and key sized arrays
    ClU64 id;
    u8* rec; DWORD size;
    int nKeys; DWORD* keys; u8* local;
    int *oldIdx, *newIdx, oldGroup, newGroup;
    ClCarryTab tab;
};
static ClU64 g_clCarryIds[CL_CARRY_MAXOBJ], g_clCarryTabIds[CL_CARRY_MAXOBJ];  // op 0 scratch (sim thread)
static ClCarryLot* g_clCarryLot[CL_CARRY_MARKS];  // prepared this save (freed at op 3)
static int g_clCarryLotN;
static ClCarryLot* g_clCarryCur;  // the lot ops 7 / 8 answer for (op 0 sets it, the thunk sets it)
static const DWORD CL_CARRY_SITE = TS3A(0x00AB4A06), CL_CARRY_OPEN = TS3A(0x007D8290), CL_CARRY_RAW = TS3A(0x004DDAB0),
                   CL_CARRY_CLOSE = TS3A(0x007D7840), CL_CARRY_ADDKEY = TS3A(0x007D6E40), CL_CARRY_INVOKE = TS3A(0x00EA1090);
static const u8 kClCarrySite[12] = {0x8B, 0x06, 0x8B, 0x40, 0x28, 0x51, 0x52, 0x57, 0x8B, 0xCE, 0xFF, 0xD0};

static bool ClSnapPath(wchar_t* out);  // clouded.cpp (lw\clouded\saveload-source.nhd)
// a resource of the held .nhd copy read from the file (header + index only, then the resource's bytes): malloc'd, *len its size
static u8* ClCarryFileRes(DWORD type, ClU64 inst, DWORD* len) {
    *len = 0;
    wchar_t path[MAX_PATH];
    if (!ClSnapPath(path)) return NULL;
    HANDLE f = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ, NULL, OPEN_EXISTING, 0, NULL);
    if (f == INVALID_HANDLE_VALUE) return NULL;
    u8 *idx = NULL, *stored = NULL, *out = NULL;
    DWORD got = 0, sz = 0, loc[3] = {0, 0, 0};
    const DWORD fsz = GetFileSize(f, NULL);
    u8 hdr[96];
    if (fsz != INVALID_FILE_SIZE && ReadFile(f, hdr, 96, &got, NULL) && got == 96) {
        const DWORD isize = *(const DWORD*)(hdr + 44), ioff = *(const DWORD*)(hdr + 64);
        if (isize >= 4 && isize < 0x4000000 && (ClU64)ioff + isize <= fsz && (idx = (u8*)malloc(96 + isize)) != NULL) {
            memcpy(idx, hdr, 96), *(DWORD*)(idx + 64) = 96;  // the index moved behind the header; ClDbpf reads nothing else
            if (SetFilePointer(f, (LONG)ioff, NULL, FILE_BEGIN) == ioff && ReadFile(f, idx + 96, isize, &got, NULL) && got == isize &&
                ClDbpf(idx, fsz, type, inst, &sz, loc) > 0 && sz && loc[1] && loc[1] < 0x4000000 && (stored = (u8*)malloc(sz)) != NULL &&
                SetFilePointer(f, (LONG)loc[0], NULL, FILE_BEGIN) == loc[0] && ReadFile(f, stored, sz, &got, NULL) && got == sz &&
                (out = (u8*)malloc(loc[1])) != NULL) {
                if (ClCarryUnpack(stored, sz, loc, out, loc[1]) == (int)loc[1]) *len = loc[1];
                else free(out), out = NULL;
            }
        }
    }
    free(idx), free(stored);
    CloseHandle(f);
    return out;
}
static void ClCarryDrop(ClCarryLot* c) {
    if (c) free(c->rec), free(c->keys), free(c->local), free(c->oldIdx), free(c);
}
static void ClCarryFree() {
    for (int i = 0; i < g_clCarryLotN; i++) ClCarryDrop(g_clCarryLot[i]);
    g_clCarryLotN = 0, g_clCarryCur = NULL;
}
static ClCarryLot* ClCarryGet(ClU64 id) {
    for (int i = 0; i < g_clCarryLotN; i++) if (g_clCarryLot[i]->id == id) return g_clCarryLot[i];
    return NULL;
}
// op 0: record, ids, patch table and key table of a deferred lot; 1 = ready (managed checks the map next), 0 = page in (logged)
static int ClCarryPrepare(ClU64 id) {
    g_clCarryCur = NULL;
    if (!g_clCarryArmed || !g_clCarryHook || !g_clCarryEmit) return 0;  // not armed: every deferred lot pages in (today's behaviour)
    ClCarryLot* c = ClCarryGet(id);
    if (c) return g_clCarryCur = c, 1;
    if (g_clCarryLotN >= CL_CARRY_MARKS) return 0;
    int why = 0;
    DWORD klen = 0;
    u8* kres = NULL;
    c = (ClCarryLot*)calloc(1, sizeof(ClCarryLot));
    if (!c) why = -10;
    else if (!(c->rec = ClCarryFileRes(0x4D1A5589, id, &c->size))) why = -11;
    else if (!(kres = ClCarryFileRes(0x05ED1226, id, &klen))) why = -12;
    if (!why) {  // why: -2x ids, -3x patch table, -4x key table, -5x memory
        const int n = ClCarryIds(c->rec, c->size, g_clCarryIds, CL_CARRY_MAXOBJ);
        why = n < 0 ? n - 20 : ClCarryBuild(c->rec, c->size, g_clCarryIds, n, &c->tab, g_clCarryTabIds);
        if (n >= 0 && why < 0) why -= 30;
        const DWORD kn = klen >= 7 ? (DWORD)ClCarryRd(kres + 3) : 0;
        if (!why && (kn > CL_CARRY_KEYS || !(c->keys = (DWORD*)malloc(16 * kn + 16)) || !(c->local = (u8*)malloc(kn + 1)) ||
                     !(c->oldIdx = (int*)malloc(8 * (size_t)n + 8))))
            why = -50;
        if (!why) why = (c->nKeys = ClCarryKeys(kres, klen, c->keys, CL_CARRY_KEYS, c->local)) < 0 ? c->nKeys - 40 : 0;
        if (!why) c->newIdx = c->oldIdx + n;
    }
    free(kres);
    if (why) {
        Log("clouded: carry lot=0x%016I64X not ready why=%d (page-in)", id, why);
        ClCarryDrop(c);
        return 0;
    }
    c->id = id, c->oldGroup = ClCarryRd(c->rec + c->tab.groupOff);
    for (int i = 0; i < c->tab.n; i++) c->oldIdx[i] = ClCarryRd(c->rec + c->tab.off[i]);
    g_clCarryLot[g_clCarryLotN++] = c, g_clCarryCur = c;
    Log("clouded: carry lot=0x%016I64X ready objects=%d keys=%d bytes=%lu", id, c->tab.n, c->nKeys, c->size);
    return 1;
}
static int ClCarryStacks(ClU64 id) {  // a held object with a task stack (stack index != -1): page in
    const ClCarryLot* c = ClCarryGet(id);
    if (!c) return 0;
    for (int i = 0; i < c->tab.n; i++) if (ClCarryRd(c->rec + c->tab.off[i] + 4) != -1) return 1;
    return 0;
}
static const int CL_CARRY_END = (int)0x80000000;  // managed int.MinValue
// op 7 / 8 on the current lot: i = object (0..n-1), hi = 1 the group; past the last object int.MinValue
static int ClCarryOld(const ClCarryLot* c, int i, bool group) {
    if (!c) return CL_CARRY_END;
    if (group) return c->oldGroup;
    return i >= 0 && i < c->tab.n ? c->oldIdx[i] : CL_CARRY_END;
}
static int ClCarrySetNew(ClCarryLot* c, DWORD i, int v) {
    if (!c || v < 0) return 0;
    if (i == 0x7FFFFFFF) return c->newGroup = v, 1;
    return i < (DWORD)c->tab.n ? (c->newIdx[i] = v, 1) : 0;
}

typedef DWORD(__cdecl* ClCarryInvokeFn)(DWORD method, DWORD obj, void** params, DWORD* exc);
// Fixes.CarryEmit(lo, hi) through mono_runtime_invoke (sim thread, inside EA's save session): 1 = every index re-emitted
static bool ClCarryEmitRun(ClU64 id) {
    int lo = (int)(DWORD)id, hi = (int)(DWORD)(id >> 32);
    void* args[2] = {&lo, &hi};
    DWORD exc = 0;
    const DWORD r = ((ClCarryInvokeFn)(uintptr_t)CL_CARRY_INVOKE)(g_clCarryEmit, 0, args, &exc);
    return !exc && r && Readable((const void*)(uintptr_t)r, 12) && CL_RD(r + 8) == 1;  // boxed int: MonoObject header 8 bytes
}

// the per-lot write (EA: lot vt +0x28, thiscall, 3 args, ret 0xC; ecx = lot, edi/edx/ecx pushed = ctx, key table, script io set)
static void __fastcall ClCarryWrite(DWORD lot, DWORD, DWORD ctx, DWORD keytab, DWORD ioset) {
    typedef void(__fastcall * Orig)(DWORD, DWORD, DWORD, DWORD, DWORD);
    ClU64 id = 0;
    bool marked = false;
    __try { id = CL_RD(lot + 0x48) | (ClU64)CL_RD(lot + 0x4C) << 32; } __except (EXCEPTION_EXECUTE_HANDLER) { id = 0; }
    for (int i = 0; id && i < g_clCarryMarkN; i++) if (g_clCarryMark[i] == id) marked = ClFind(g_clSet, g_clSetN, id) >= 0;  // paged in after the pick: EA writes the live lot
    ClCarryLot* c = marked ? ClCarryGet(id) : NULL;
    bool emit = false, keysOk = false;
    int rc = -1;
    if (c) {
        g_clCarryCur = c, c->newGroup = -1;
        for (int i = 0; i < c->tab.n; i++) c->newIdx[i] = -1;
        emit = !g_clCarryFailTest && ClCarryEmitRun(id);  // pairs oldIdx[i] -> newIdx[i]; ClCarryPatch looks each old index up (ClCarryFind)
        if (emit) rc = ClCarryPatch(c->rec, c->size, &c->tab, c->newGroup, c->oldIdx, c->newIdx, c->tab.n);
    }
    const int plan = ClCarryWritePlan(marked, c != NULL, emit, rc);
    if (plan == 0) {
        __try {
            keysOk = true;
            for (int h = 0; h < c->nKeys; h++) {  // handle order: the same handles as the cached table (I-827-1)
                DWORD key[4] = {c->keys[4 * h + 2], c->keys[4 * h + 3], c->keys[4 * h], c->keys[4 * h + 1]};  // {inst lo, inst hi, type, group}
                const DWORD got = ((DWORD(__fastcall*)(DWORD, DWORD, DWORD*, DWORD))(uintptr_t)CL_CARRY_ADDKEY)(keytab, 0, key, c->local[h]) & 0xFFFF;
                if (got != (DWORD)h) keysOk = false;
            }
            DWORD key[4] = {(DWORD)id, (DWORD)(id >> 32), 0x4D1A5589, 0};
            ((DWORD(__fastcall*)(DWORD, DWORD, DWORD*, DWORD))(uintptr_t)CL_CARRY_OPEN)(ctx, 0, key, 1);
            const u8 ok = (u8)((DWORD(__cdecl*)(DWORD, const void*, DWORD))(uintptr_t)CL_CARRY_RAW)(CL_RD(ctx + 8), c->rec, c->size);
            CL_RB(ctx + 0x14) &= ok;
            ((void(__fastcall*)(DWORD, DWORD))(uintptr_t)CL_CARRY_CLOSE)(ctx, 0);
        } __except (EXCEPTION_EXECUTE_HANDLER) { keysOk = false, CL_RB(ctx + 0x14) = 0; }
        Log("%s clouded: carry write lot=0x%016I64X objects=%d keys=%d bytes=%lu%s", keysOk ? "OK  " : "FAIL", id, c->tab.n, c->nKeys, c->size,
            keysOk ? "" : " (key handles differ or a fault: save marked failed)");
        if (!keysOk) CL_RB(ctx + 0x14) = 0;
        return;
    }
    ((Orig)(uintptr_t)CL_RD(CL_RD(lot) + 0x28))(lot, 0, ctx, keytab, ioset);
    if (plan == 2) {
        CL_RB(ctx + 0x14) = 0;
        Log("FAIL clouded: carry write lot=0x%016I64X emit=%d patch=%d: EA wrote the live (empty) lot, save marked failed", id, emit ? 1 : 0, rc);
    }
}
// the 5-byte site patch (B8 imm32); the call and the arg pushes stay EA's
static const char* ClCarryInstall() {
    const DWORD at = CL_CARRY_SITE;
    if (!Readable((const void*)(uintptr_t)at, sizeof kClCarrySite)) return "site not mapped";
    if (memcmp((const void*)(uintptr_t)at, kClCarrySite, sizeof kClCarrySite)) return "site bytes differ (another build or another module's patch)";
    u8 code[5] = {0xB8};
    const DWORD fn = (DWORD)(uintptr_t)&ClCarryWrite;
    memcpy(code + 1, &fn, 4);
    DWORD old = 0;
    if (!VirtualProtect((void*)(uintptr_t)at, 5, PAGE_EXECUTE_READWRITE, &old)) return "VirtualProtect failed";
    memcpy((void*)(uintptr_t)at, code, 5);
    VirtualProtect((void*)(uintptr_t)at, 5, old, &old);
    FlushInstructionCache(GetCurrentProcess(), (void*)(uintptr_t)at, 5);
    return memcmp((const void*)(uintptr_t)at, code, 5) ? "read-back differs" : NULL;
}

static int UdSavePeak(bool start);  // userdiag.cpp
static int ClCarryImpl(int op, ClU64 id) {
    if (op == 10) return UdSavePeak(!id);  // report only: the save-memory sampler, with CarrySave off too
    if (!g_clCarryOn || !g_clSaveLoad) return -1;
    switch (op) {
    case 0: return ClFind(g_clSet, g_clSetN, id) >= 0 ? ClCarryPrepare(id) : 0;
    case 1: return ClCarryStacks(id);
    case 2:
        for (int i = 0; i < g_clCarryMarkN; i++) if (g_clCarryMark[i] == id) return 1;
        if (g_clCarryMarkN >= CL_CARRY_MARKS) return -2;
        g_clCarryMark[g_clCarryMarkN++] = id;
        return 1;
    case 3: g_clCarryMarkN = 0, ClCarryFree(); return 0;
    case 6: g_clCarryEmit = ClCarryMethodIs((DWORD)id, "CarryEmit") ? (DWORD)id : 0; return g_clCarryEmit ? 1 : 0;
    case 7: return ClCarryOld(g_clCarryCur, (int)(DWORD)id, (id >> 32) != 0);
    case 8: return ClCarrySetNew(g_clCarryCur, (DWORD)id, (int)(DWORD)(id >> 32));
    case 9: { const ClCarryLot* c = ClCarryGet(id); return c ? (int)((c->size + 1023) / 1024) : 0; }
    }
    return -1;
}
static int __cdecl ClIcCarry(int op, DWORD lo, DWORD hi) { return ClCarryImpl(op, lo | (ClU64)hi << 32); }
