// Crash S fix and writer watch (docs/67 §22.7, ts3native 0.36.100). Included by ts3native.cpp after watchpt.cpp (CrStack).
//
// 0.36.99 caught it: 184 stopped marks saw interpreter arena chunks whose last word (EA's GC descriptor, 0xE50DE0 puts it at
// chunk + 0x7FC) and the 3 words before were 0; a chunk marked by descriptor 0 scans none of its frames, so the GC frees
// what only those frames hold (the freed delegates of every Crash S). Each chunk's frame area ends at c[1] = chunk + 0x7FC,
// exactly at the descriptor, and both grant paths (method entry 0xE563B2, grow 0xD71900) give a frame that ends at c[1].
// A write a few bytes past a frame's declared size ([rm+0x38] = args + eval stack + vt stack + locals, 0xE63D0E) is harmless
// above top in mid-chunk (dead frames) but lands on the descriptor when that frame is the chunk's last.
//
// [ArenaGuard] TailPad=1: 64 bytes between every chunk's frame area and its descriptor. Six byte patches in EA's arena code,
// all or none [verified bytes]:
//   0xD718CC  lea edx,[eax+0x7FC]        -> +0x7BC   pool chunk end (refill 0xD718A0)
//   0xD71946  lea ecx,[ebp+0xC]          -> +0x4C    grow: frame + header + pad decides pool chunk (<= 0x7FC) vs own chunk
//   0xD719EA  own chunk of size+0xC+pad: end = chunk + size + 0xC (its descriptor sits >= 0x40 beyond, rounded up)
//   0xD71A4E / 0xD71AEA / 0xD71B88  "end - chunk == 0x7FC" (pool chunk: back to the pool, else GC_free) -> 0x7BC
// Every fast path compares against c[1], so no frame reaches the last 64 bytes. Applied at load, before MonoScriptHost_Init
// fills the pool; chunks that already exist keep end + 0x7FC and are GC_free'd instead of pooled when released (logged).
//
// [GcRootCheck] TailWatch=1 (needs Enabled=1, logging only): names the writer. The method-entry bump 0xE563B2 jumps to
// AtBump; a frame that leaves < 16 bytes before c[1] arms DR0-DR3 (4 x 4-byte write watch) on [c[1], c[1]+16) of that chunk
// on the sim thread (a RaiseException our vectored handler answers by setting the debug registers in the context). A
// write there is past every frame of that chunk: "arena tail watch: hit" with the writer's eip, value, the armed frame's
// method and its four area sizes, the interpreter frame now and the script stack. Re-armed only when another chunk's frame
// comes near its end.

static const DWORD AT_PAD = 0x40;
static const DWORD AT_ARM_CODE = 0xE0415441;  // RaiseException code our handler answers (XcptLog skips it)

struct AtPatch { DWORD at; u8 len; u8 old[15]; u8 neu[15]; };
static const AtPatch kAtPatches[6] = {
    {0x00D718CC, 6, {0x8D, 0x90, 0xFC, 0x07, 0x00, 0x00}, {0x8D, 0x90, 0xBC, 0x07, 0x00, 0x00}},
    {0x00D71946, 3, {0x8D, 0x4D, 0x0C}, {0x8D, 0x4D, 0x4C}},
    // mov edi,eax; add esp,8; lea edx,[edi+0xC]; add esi,edi; mov [edi],edx; mov [edi+4],esi  ->
    // xchg eax,edi; pop ecx; pop ecx; lea edx,[edi+0xC]; mov [edi],edx; lea esi,[esi+edi-0x40]; mov [edi+4],esi
    // (eax and ecx are reloaded at 0xD719F9 / 0xD719FD)
    {0x00D719EA, 15, {0x8B, 0xF8, 0x83, 0xC4, 0x08, 0x8D, 0x57, 0x0C, 0x03, 0xF7, 0x89, 0x17, 0x89, 0x77, 0x04},
     {0x97, 0x59, 0x59, 0x8D, 0x57, 0x0C, 0x89, 0x17, 0x8D, 0x74, 0x3E, 0xC0, 0x89, 0x77, 0x04}},
    {0x00D71A4E, 6, {0x81, 0xFA, 0xFC, 0x07, 0x00, 0x00}, {0x81, 0xFA, 0xBC, 0x07, 0x00, 0x00}},
    {0x00D71AEA, 5, {0x3D, 0xFC, 0x07, 0x00, 0x00}, {0x3D, 0xBC, 0x07, 0x00, 0x00}},
    {0x00D71B88, 6, {0x81, 0xF9, 0xFC, 0x07, 0x00, 0x00}, {0x81, 0xF9, 0xBC, 0x07, 0x00, 0x00}},
};
static int g_atPadOn;
static DWORD g_atPoolAtPatch;  // EA's pool sentinel when the pad went in (0 = before MonoScriptHost_Init, the normal case)

// all six or none; base = where the image's 0xD71000 page sits (the game: 0, so absolute; selftest: a copy)
static bool AtApplyPad(u8* (*at)(DWORD va)) {
    for (const AtPatch& p : kAtPatches)
        if (!Matches(at(p.at), p.old, p.len)) return false;
    for (const AtPatch& p : kAtPatches)
        if (!Write(at(p.at), p.neu, p.len)) return false;  // shortcut: a failed write after the first leaves a partial patch; VirtualProtect on .text does not fail in practice
    return true;
}
static u8* AtGameVa(DWORD va) { return (u8*)(uintptr_t)va; }

// --- TailWatch ---
static volatile LONG g_atNear, g_atArms, g_atHits, g_atHitLines;
static DWORD g_atArmChunk, g_atArmAddr, g_atArmRm, g_atArmBase, g_atArmEnd;
static DWORD g_atLastEip, g_atLastAddr;  // selftest
static PVOID g_atVeh;
static DWORD g_atBack = 0x00E563BF, g_atSlow = 0x00E563D5;
static const DWORD AT_DR7 = 0xDDDD0055;  // L0-L3, each R/W 01 (write) LEN 11 (4 bytes)

static void AtArm(DWORD addr) {  // DR0-DR3 = [addr, addr+16) on this thread, 0 = disarm
    g_atArmAddr = addr;
    RaiseException(AT_ARM_CODE, 0, 0, NULL);
}

static bool AtOwnsXcpt(const EXCEPTION_POINTERS* e) {  // XcptLog: ours, not a crash
    const DWORD code = e->ExceptionRecord->ExceptionCode;
    if (code == AT_ARM_CODE) return true;
    const CONTEXT* c = e->ContextRecord;
    return code == EXCEPTION_SINGLE_STEP && g_atArmAddr && (c->Dr6 & 0xF) && c->Dr0 == g_atArmAddr;
}

static void AtHitLine(const CONTEXT* c, DWORD addr) {
    char armed[120] = "?", st[700] = "unreadable", cur[120] = "-";
    DWORD a[5] = {};
    __try {
        FbName(armed, sizeof(armed), *(const DWORD*)(uintptr_t)(g_atArmRm + 8));
        const DWORD rm = g_atArmRm;
        a[0] = *(const WORD*)(uintptr_t)(rm + 0x3E), a[1] = *(const WORD*)(uintptr_t)(rm + 0x34), a[2] = *(const WORD*)(uintptr_t)(rm + 0x36),
        a[3] = *(const WORD*)(uintptr_t)(rm + 0x3C), a[4] = *(const WORD*)(uintptr_t)(rm + 0x38);
    } __except (EXCEPTION_EXECUTE_HANDLER) {}
    DWORD irm = 0;  // inside ves_exec (0xE53EB0, helpers keep ebp): the running RuntimeMethod at [ebp-0x10] (MonoFaultText)
    if (c->Eip >= 0x00E51000 && c->Eip < 0x00E5A600) {
        __try {
            irm = *(const DWORD*)(uintptr_t)(c->Ebp - 0x10);
            if (irm) FbName(cur, sizeof(cur), *(const DWORD*)(uintptr_t)(irm + 8));
        } __except (EXCEPTION_EXECUTE_HANDLER) {}
    }
    if (FbStackText(st, sizeof(st), 12) <= 0) strcpy_s(st, "unreadable");
    DWORD v = 0, f[6] = {};
    __try { v = *(const DWORD*)(uintptr_t)addr; } __except (EXCEPTION_EXECUTE_HANDLER) {}
    const int nf = CrStack(c->Esp, f, 6);
    Log("arena tail watch: hit %ld: %08lX (end %08lX + %lu) written by eip %08lX (value now %08lX); armed for %s (rm %08lX base %08lX, args %lX "
        "stack %lX vt %lX locals %lX = %lX) in chunk %08lX end %08lX; interpreter now %s (rm %08lX); script stack: %s; native stack (%d) %08lX %08lX "
        "%08lX %08lX %08lX %08lX",
        g_atHits, addr, g_atArmEnd, addr - g_atArmEnd, c->Eip, v, armed, g_atArmRm, g_atArmBase, a[0], a[1], a[2], a[3], a[4], g_atArmChunk,
        g_atArmEnd, cur, irm, st, nf, f[0], f[1], f[2], f[3], f[4], f[5]);
}

static LONG CALLBACK AtVeh(EXCEPTION_POINTERS* e) {
    CONTEXT* c = e->ContextRecord;
    const DWORD code = e->ExceptionRecord->ExceptionCode;
    if (code == AT_ARM_CODE) {
        const DWORD a = g_atArmAddr;
        c->Dr0 = a, c->Dr1 = a ? a + 4 : 0, c->Dr2 = a ? a + 8 : 0, c->Dr3 = a ? a + 12 : 0;
        c->Dr6 = 0;
        c->Dr7 = (c->Dr7 & 0x0000FF00) | (a ? AT_DR7 : 0);
        c->ContextFlags |= CONTEXT_DEBUG_REGISTERS;
        return EXCEPTION_CONTINUE_EXECUTION;
    }
    if (code != EXCEPTION_SINGLE_STEP || !g_atArmAddr || !(c->Dr6 & 0xF) || c->Dr0 != g_atArmAddr) return EXCEPTION_CONTINUE_SEARCH;
    const DWORD dr[4] = {c->Dr0, c->Dr1, c->Dr2, c->Dr3};
    for (int i = 0; i < 4; i++) {
        if (!(c->Dr6 & (1u << i))) continue;
        InterlockedIncrement(&g_atHits);
        g_atLastEip = c->Eip, g_atLastAddr = dr[i];
        if (InterlockedIncrement(&g_atHitLines) <= 16) AtHitLine(c, dr[i]);
    }
    c->Dr6 = 0;  // stays armed: data breakpoints are traps (no RF needed)
    return EXCEPTION_CONTINUE_EXECUTION;
}

// sim thread, from AtBump: a frame that ends < 16 bytes before its chunk's c[1] (top is still the frame's base here)
static void __cdecl AtNear(DWORD rm, DWORD chunk) {
    g_atNear++;
    if (chunk == g_atArmChunk) return;
    const DWORD* k = (const DWORD*)(uintptr_t)chunk;
    g_atArmChunk = chunk, g_atArmRm = rm, g_atArmBase = k[0], g_atArmEnd = k[1];
    g_atArms++;
    AtArm(k[1]);
}

// 0xE563B2..0xE563BE (13 bytes, jmp + 8 nop): eax = state's current chunk, edi = callee RuntimeMethod. Same test as EA's
// (end - top < [rm+0x38] -> 0xE563D5 grow), then AtNear when the frame leaves < 16 bytes; back at 0xE563BF (ecx, edx and
// the flags are dead there: 0xE563BF reloads eax, 0xE563C1 ecx, 0xE563C7 edx)
static __declspec(naked) void AtBump() {
    __asm {
        mov ecx, dword ptr [eax + 4]
        movzx edx, word ptr [edi + 0x38]
        sub ecx, dword ptr [eax]
        cmp ecx, edx
        jl grow
        sub ecx, edx
        cmp ecx, 16
        jb nearend
        jmp dword ptr [g_atBack]
    nearend:
        pushad
        push eax
        push edi
        call AtNear
        add esp, 8
        popad
        jmp dword ptr [g_atBack]
    grow:
        jmp dword ptr [g_atSlow]
    }
}
static const u8 kAtBumpOld[13] = {0x8B, 0x48, 0x04, 0x0F, 0xB7, 0x57, 0x38, 0x2B, 0x08, 0x3B, 0xCA, 0x7C, 0x16};

static bool ApplyArenaTailWatch(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"GcRootCheck", L"Enabled", 0, ini) || !GetPrivateProfileIntW(L"GcRootCheck", L"TailWatch", 0, ini)) return false;
    if (GetPrivateProfileIntW(L"Watchpoint", L"Enabled", 0, ini)) { Log("SKIP arena tail watch: [Watchpoint] owns the debug registers"); return false; }
    u8* site = (u8*)(uintptr_t)0x00E563B2;
    if (!Matches(site, kAtBumpOld, sizeof(kAtBumpOld))) { Log("SKIP arena tail watch: 0xE563B2 bytes differ"); return false; }
    if (!(g_atVeh = AddVectoredExceptionHandler(1, AtVeh))) { Log("FAIL arena tail watch: AddVectoredExceptionHandler"); return false; }
    u8 j[13];
    j[0] = 0xE9;
    *(DWORD*)(j + 1) = (DWORD)(uintptr_t)AtBump - (0x00E563B2 + 5);
    memset(j + 5, 0x90, 8);
    if (!Write(site, j, sizeof(j))) { Log("FAIL arena tail watch: write 0xE563B2"); return false; }
    Log("OK   arena tail watch: method-entry bump 0xE563B2 -> AtBump; DR0-DR3 on [end, end+16) of a chunk whose new frame leaves < 16 bytes (sim thread)");
    return true;
}

static bool ApplyArenaTail(const wchar_t* ini) {
    bool any = false;
    if (GetPrivateProfileIntW(L"ArenaGuard", L"TailPad", 0, ini)) {
        __try { g_atPoolAtPatch = *(const DWORD*)(uintptr_t)0x011EE508; } __except (EXCEPTION_EXECUTE_HANDLER) {}
        if (AtApplyPad(AtGameVa)) {
            g_atPadOn = 1, any = true;
            Log("OK   arena tail pad: 6 sites, %lu bytes kept free before every frame-arena chunk's descriptor%s", AT_PAD,
                g_atPoolAtPatch ? " (pool already existed: its chunks keep the old end and are GC_free'd when released)" : "");
        } else Log("SKIP arena tail pad: EA arena bytes differ, nothing written");
    } else Log("arena tail pad disabled (TailPad=0)");
    any = ApplyArenaTailWatch(ini) || any;
    return any;
}

static void AtLogCounters() {
    if (!g_atPadOn && !g_atVeh) return;
    Log("arena tail: pad %s; watch near-end frames %ld, arms %ld, hits %ld", g_atPadOn ? "on" : "off", g_atNear, g_atArms, g_atHits);
}
