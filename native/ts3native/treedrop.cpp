// [Clouded] TreeDropDiag (docs/370 §103/§104, default 0): names which EA path drops a world-file tree twin across save and
// reload. Logging only, sim thread, no behaviour change. Steam 1.67 only (EA 1.69 / retail: SKIP line).
// Sites [verified, Capstone, TS3W 1.67]:
//   W  0xC6F9B4 `call 0x939220` inside the lot object-layer writer 0xC6F520: thiscall(ecx = object service from 0x938b50,
//      frame +0x5C; obj = edi, stream = esi, a3), ret 0xC; the lot is frame +0x58 (edi at 0xC6F531), read by TdWriteThunk. On a false return EA rolls the stream back at 0xC6F9C4 and drops the
//      record silently. Wrapper: calls it, logs a false return (lot, id, vtable, flags), and keeps the per-pass id set of the
//      watched lots (pass start = first element of lot+0x14, end = last element).
//   P  0xC7122A `call 0x939420` (DestroyById, thiscall(svc; idLo, idHi), ret 8), reached only from the placeholder branch at
//      0xC71215 (obj+0x28 bit 0x400000 set by a record whose keys did not resolve). Thunk: eax = the object, ebx = the lot
//      (this of the lot vcall +0x30 at 0xC71231); logs, then jumps to the call's target (rtsites / verify detours stay).
//   L  lot vtable +0x24 slot 0x0106528C (holds EA 0x00C70320 or the [Clouded] Born thunk): chained after ApplyClouded; after
//      the load returns, a watched lot with objects logs its id set against the last writer pass (vanilla reload and our
//      page-in both come through this slot; a clouded skip leaves the vector empty and logs nothing).
// Lines: events (W, P) up to MaxLines (default 64) a session, then counted only; summary lines (save / compare / total) per
// watched lot pass. Lots: [Clouded] TreeDropLots (hex ids, comma separated, max 4; empty = the two docs/370 §103 lots).
#ifndef TS3A_TABLE
struct Ts3nTreeDrop { LONG version, on, saveFails, placeholders, linesDropped, passes, compares, differs; };
extern "C" __declspec(dllexport) Ts3nTreeDrop ts3native_treedrop = {1, 0, 0, 0, 0, 0, 0, 0};

static const DWORD TD_WRITE_SITE = 0x00C6F9B4, TD_WRITE_FN = 0x00939220;
static const DWORD TD_PH_SITE = 0x00C7122A, TD_DESTROY_FN = 0x00939420;
static const DWORD TD_LOT_VT = 0x01065268;  // plain lot vtable (clouded.cpp CL_SLOT = +0x24)
static const int kTdLotMax = 4, kTdIdMax = 2048, kTdListMax = 8;
static const ClU64 kTdDefaultLots[2] = {0xF59000345CBEA780ull, 0xF5900033449658C0ull};

struct TdLot { ClU64 id; int n, cur; bool saved, inPass; int fails; ClU64 ids[kTdIdMax], pass[kTdIdMax]; };
static TdLot g_tdLot[kTdLotMax];
static int g_tdLotN;
static LONG g_tdMaxLines = 64, g_tdLines;
static DWORD g_tdPrevLoad;  // the slot's value before ours

// "0xA,0xB" -> ids; returns the count, -1 on a bad token or more than `max` ids (nothing used then)
static int TdParseLots(const wchar_t* s, ClU64* out, int max) {
    int n = 0;
    while (*s) {
        while (*s == L' ' || *s == L',' || *s == L'\t') s++;
        if (!*s) break;
        if (s[0] != L'0' || (s[1] != L'x' && s[1] != L'X')) return -1;
        s += 2;
        ClU64 v = 0;
        int d = 0;
        for (; iswxdigit(*s); s++, d++) v = v * 16 + (ClU64)(iswdigit(*s) ? *s - L'0' : (towlower(*s) - L'a' + 10));
        if (d < 1 || d > 16 || (*s && *s != L',' && *s != L' ' && *s != L'\t') || n >= max) return -1;
        out[n++] = v;
    }
    return n;
}

// saved vs loaded (both unsorted): ids missing after the reload / extra after the reload; returns missing + extra
static int TdDiff(const ClU64* saved, int ns, const ClU64* loaded, int nl, ClU64* miss, int* nm, ClU64* extra, int* ne) {
    *nm = *ne = 0;
    for (int i = 0; i < ns; i++) {
        bool f = false;
        for (int j = 0; j < nl && !f; j++) f = loaded[j] == saved[i];
        if (!f) miss[(*nm)++] = saved[i];
    }
    for (int j = 0; j < nl; j++) {
        bool f = false;
        for (int i = 0; i < ns && !f; i++) f = saved[i] == loaded[j];
        if (!f) extra[(*ne)++] = loaded[j];
    }
    return *nm + *ne;
}

// one event line (selftested): kind "save-fail" (W) or "placeholder-destroy" (P)
static void TdFmtEvent(char* out, size_t n, const char* kind, LONG nr, ClU64 lot, ClU64 id, DWORD vt, DWORD flags) {
    _snprintf_s(out, n, _TRUNCATE, "treedrop: %s #%ld lot=0x%016I64X id=0x%016I64X vt=0x%08X flags=0x%08X", kind, nr, lot, id, vt, flags);
}
// "a,b,c (+n more)" of up to kTdListMax ids, "-" when empty
static void TdFmtIds(char* out, size_t n, const ClU64* ids, int c) {
    size_t w = 0;
    out[0] = 0;
    if (!c) { strcpy_s(out, n, "-"); return; }
    for (int i = 0; i < c && i < kTdListMax && w < n; i++) {
        const int r = _snprintf_s(out + w, n - w, _TRUNCATE, "%s0x%016I64X", i ? "," : "", ids[i]);
        w = r < 0 ? n : w + (size_t)r;
    }
    if (c > kTdListMax && w < n) _snprintf_s(out + w, n - w, _TRUNCATE, " (+%d more)", c - kTdListMax);
}
static void TdFmtCompare(char* out, size_t n, ClU64 lot, int saved, int loaded, const ClU64* miss, int nm, const ClU64* extra, int ne) {
    char a[256], b[256];
    TdFmtIds(a, sizeof a, miss, nm), TdFmtIds(b, sizeof b, extra, ne);
    _snprintf_s(out, n, _TRUNCATE, "treedrop: compare lot=0x%016I64X saved=%d loaded=%d missing=%d extra=%d %s missing-ids %s extra-ids %s", lot,
                saved, loaded, nm, ne, nm || ne ? "differs" : "equal", a, b);
}

static TdLot* TdWatched(ClU64 id) {
    for (int i = 0; i < g_tdLotN; i++)
        if (g_tdLot[i].id == id) return &g_tdLot[i];
    return NULL;
}
static ClU64 TdId(DWORD o) { return o ? ((ClU64)CL_RD(o + 0xC) << 32) | CL_RD(o + 8) : 0; }
static bool TdLine() {
    if (InterlockedIncrement(&g_tdLines) <= g_tdMaxLines) return true;
    InterlockedIncrement(&ts3native_treedrop.linesDropped);
    return false;
}
static void TdTotal(const char* when) {
    const Ts3nTreeDrop& k = ts3native_treedrop;
    Log("treedrop: total when=%s save-fails=%ld placeholder-destroys=%ld lines-dropped=%ld passes=%ld compares=%ld differs=%ld", when, k.saveFails,
        k.placeholders, k.linesDropped, k.passes, k.compares, k.differs);
}

// ecx of 0x939220 is the object service (0x938b50's return, frame +0x5C), not the lot: the lot is frame +0x58, stored at
// 0xC6F531 (V-691-1 corrected, docs/370 §107). TdWriteThunk takes it from the caller's frame: [esp+0x68] at the call.
static DWORD g_tdWriteLot, g_tdWriteFn = TD_WRITE_FN;
typedef bool(__fastcall* TdWriteFn)(void* svc, void* edx, void* obj, void* stream, DWORD a3);
static bool __fastcall TdWrite(void* svcP, void*, void* objP, void* stream, DWORD a3) {
    const bool r = ((TdWriteFn)(uintptr_t)g_tdWriteFn)(svcP, NULL, objP, stream, a3);
    const DWORD lot = g_tdWriteLot, obj = (DWORD)(uintptr_t)objP;
    __try {
        const ClU64 lotId = lot ? ((ClU64)CL_RD(lot + 0x4C) << 32) | CL_RD(lot + 0x48) : 0;
        const ClU64 id = TdId(obj);
        if (!r) {
            const LONG nr = InterlockedIncrement(&ts3native_treedrop.saveFails);
            if (TdLine()) {
                char line[256];
                TdFmtEvent(line, sizeof line, "save-fail", nr, lotId, id, obj ? CL_RD(obj) : 0, obj ? CL_RD(obj + 0x28) : 0);
                Log("%s", line);
            }
        }
        TdLot* w = TdWatched(lotId);
        const DWORD b = CL_RD(lot + 0x14), e = CL_RD(lot + 0x18);
        if (!w || !b || e <= b) return r;
        if (CL_RD(b) == obj) w->inPass = true, w->cur = 0, w->fails = 0;  // the writer's first record of this lot
        if (!w->inPass) return r;
        if (r && w->cur < kTdIdMax) w->pass[w->cur++] = id;
        if (!r) w->fails++;
        if (CL_RD(e - 4) == obj) {  // its last record: the pass is the lot's saved set
            memcpy(w->ids, w->pass, (size_t)w->cur * sizeof(ClU64));
            w->n = w->cur, w->saved = true, w->inPass = false;
            InterlockedIncrement(&ts3native_treedrop.passes);
            const DWORD wm = ClWorld();
            Log("treedrop: save lot=0x%016I64X objects=%d written=%d failed=%d saving=%d", lotId, (int)((e - b) / 4), w->n, w->fails,
                wm && Readable((const void*)(uintptr_t)wm, 0x48) ? CL_RB(wm + 0x45) : -1);
            TdTotal("save");
        }
    } __except (EXCEPTION_EXECUTE_HANDLER) {
    }
    return r;
}
// at 0xC6F9B4: stack = ret, obj, stream, a3, then the writer's frame base (3 pushes + ret = 0x10), lot at base +0x58
static __declspec(naked) void TdWriteThunk() {
    __asm {
        mov eax, dword ptr [esp + 0x68]
        mov g_tdWriteLot, eax
        jmp TdWrite
    }
}

static void __cdecl TdOnPlaceholder(DWORD obj, DWORD lot) {
    __try {
        const LONG nr = InterlockedIncrement(&ts3native_treedrop.placeholders);
        if (!TdLine()) return;
        const ClU64 lotId = lot && CL_RD(lot) == TD_LOT_VT ? ((ClU64)CL_RD(lot + 0x4C) << 32) | CL_RD(lot + 0x48) : 0;
        char line[256];
        TdFmtEvent(line, sizeof line, "placeholder-destroy", nr, lotId, TdId(obj), obj ? CL_RD(obj) : 0, obj ? CL_RD(obj + 0x28) : 0);
        Log("%s", line);
    } __except (EXCEPTION_EXECUTE_HANDLER) {
    }
}
static DWORD g_tdDestroy = TD_DESTROY_FN;
static __declspec(naked) void TdPlaceholderThunk() {  // at 0xC7122A: eax = object, ebx = lot, stack = ret, idLo, idHi
    __asm {
        pushad
        push ebx
        push eax
        call TdOnPlaceholder
        add esp, 8
        popad
        jmp dword ptr [g_tdDestroy]
    }
}

static void TdAfterLoad(DWORD lot) {
    __try {
        const ClU64 lotId = ((ClU64)CL_RD(lot + 0x4C) << 32) | CL_RD(lot + 0x48);
        TdLot* w = TdWatched(lotId);
        const DWORD b = CL_RD(lot + 0x14), e = CL_RD(lot + 0x18);
        if (!w || !b || e <= b) return;  // not watched, or skipped (clouded): nothing loaded
        static ClU64 now[kTdIdMax], miss[kTdIdMax], extra[kTdIdMax];
        int nl = 0;
        for (DWORD p = b; p < e && nl < kTdIdMax; p += 4) now[nl++] = TdId(CL_RD(p));
        if (!w->saved) {
            Log("treedrop: load lot=0x%016I64X objects=%d (no writer pass yet)", lotId, nl);
            return;
        }
        int nm, ne;
        InterlockedIncrement(&ts3native_treedrop.compares);
        if (TdDiff(w->ids, w->n, now, nl, miss, &nm, extra, &ne)) InterlockedIncrement(&ts3native_treedrop.differs);
        char line[1024];
        TdFmtCompare(line, sizeof line, lotId, w->n, nl, miss, nm, extra, ne);
        Log("%s", line);
        TdTotal("load");
    } __except (EXCEPTION_EXECUTE_HANDLER) {
    }
}
static DWORD __fastcall TdLoad(ClP lot, ClP, DWORD ctx, DWORD table, DWORD set, u8* flag) {
    const DWORD r = CL_T4(g_tdPrevLoad, lot, ctx, table, set, flag);
    TdAfterLoad((DWORD)(uintptr_t)lot);
    return r;
}

static const CallSite kTdWriteSite[] = {{TD_WRITE_SITE, TD_WRITE_FN, (void*)TdWriteThunk}};
static const CallSite kTdPhSite[] = {{TD_PH_SITE, TD_DESTROY_FN, (void*)TdPlaceholderThunk}};

static bool ApplyTreeDropDiag(const wchar_t* ini) {  // after ApplyClouded (the load slot may hold its thunk)
    if (GetPrivateProfileIntW(L"Clouded", L"TreeDropDiag", 0, ini) != 1) return false;
    g_tdMaxLines = Clamp(GetPrivateProfileIntW(L"Clouded", L"TreeDropMaxLines", 64, ini), 0, 10000);
    wchar_t lots[256] = L"";
    GetPrivateProfileStringW(L"Clouded", L"TreeDropLots", L"", lots, 256, ini);
    ClU64 ids[kTdLotMax];
    int n = TdParseLots(lots, ids, kTdLotMax);
    if (n < 0) Log("treedrop: TreeDropLots \"%S\" not a list of up to %d hex ids: the two docs/370 §103 lots", lots, kTdLotMax);
    if (n <= 0) n = 2, ids[0] = kTdDefaultLots[0], ids[1] = kTdDefaultLots[1];
    g_tdLotN = n;
    for (int i = 0; i < n; i++) g_tdLot[i].id = ids[i];
    const bool w = PatchCalls("treedrop: save writer fail (0x939220 at 0xC6F9B4)", kTdWriteSite, 1);
    const bool p = PatchCalls("treedrop: placeholder destroy (0x939420 at 0xC7122A)", kTdPhSite, 1);
    const DWORD cur = Readable((const void*)(uintptr_t)CL_SLOT, 4) ? CL_RD(CL_SLOT) : 0;
    const char* why = cur != CL_EA_LOAD && cur != (DWORD)(uintptr_t)ClThunk ? "slot holds another module's function" : NULL;
    if (!why) g_tdPrevLoad = cur, why = ClSwap(CL_SLOT, cur, (DWORD)(uintptr_t)TdLoad);
    ts3native_treedrop.on = (w ? 1 : 0) | (p ? 2 : 0) | (why ? 0 : 4);
    char lotsA[160];
    TdFmtIds(lotsA, sizeof lotsA, ids, n);
    Log("%s treedrop: diag version %ld TreeDropDiag=1 sites=%ld lots %s MaxLines %ld; load slot 0x%08X %s", w && p && !why ? "OK  " : "SKIP",
        ts3native_treedrop.version, ts3native_treedrop.on, lotsA, g_tdMaxLines, CL_SLOT, why ? why : cur == CL_EA_LOAD ? "chained to EA" : "chained to clouded born");
    return true;
}
#else
static bool ApplyTreeDropDiag(const wchar_t* ini) {
    if (GetPrivateProfileIntW(L"Clouded", L"TreeDropDiag", 0, ini) == 1) Log("SKIP treedrop: Steam 1.67 only (no rows for this build)");
    return false;
}
#endif
