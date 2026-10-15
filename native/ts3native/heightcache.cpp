// Terrain height cache (docs/20 §4b, #7). Included by ts3native.cpp (one translation unit).
//
// 0xC2A570 (thiscall, ecx = world cell grid, float x, float z, ret 8, height in ST0) casts a ray down through the
// cell's terrain kd-tree (0x67EDE0 -> 0x67E2B0) for the terrain-only height. Its inputs are (x, z), the grid and the
// ray start [grid+0x34]; route search (A* edge test 0x627780, path-node pass 0x64C7C0) asks the same points again and
// again within one search. The only code that installs a new cell shape is 0xC2A840 (cell rebuild, from terrain update
// and world setup) [verified, H5], so a generation bumped there invalidates every entry.
//
// Direct-mapped table keyed on (grid, bits(x), bits(z), [grid+0x34], generation). Entries carry a check word written
// last, so a reader on another thread (route worker) that sees a half-written entry counts a miss, never a wrong height.
// Verify=1: every hit also runs the original and compares the bits (first 10 mismatches logged; a mismatch returns
// the original's answer). Runtime switch: ts3native_counters.heightMode (+0x1B4; 0 = the game's raycast, 1 = cache).

static const DWORD HC_FN = 0x00C2A570, HC_REBUILD = 0x00C2A840;
static const u8 kHcPrologue[6] = {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0};  // push ebp; mov ebp,esp; and esp,-16 (both functions)

typedef double(__fastcall* HcFn)(void* grid, void* edx, float x, float z);  // thiscall via fastcall + dummy edx
static HcFn g_hcOrig;
static void* g_hcRebuildOrig;
static volatile LONG g_hcGen = 1;
static bool g_hcVerify;

struct HcEntry { volatile DWORD grid, xb, zb, top, gen; volatile double h; volatile DWORD chk; DWORD pad; };
static HcEntry* g_hc;
static DWORD g_hcMask;

static DWORD HcMix(DWORD grid, DWORD xb, DWORD zb, DWORD top, DWORD gen, const double& h) {
    const DWORD* hw = (const DWORD*)&h;
    return ((grid * 0x9E3779B1u) ^ (xb * 0x85EBCA6Bu) ^ (zb * 0xC2B2AE35u) ^ top ^ (gen * 0x27D4EB2Fu) ^ hw[0] ^ (hw[1] * 31)) | 1;
}

static double __fastcall HcHook(void* gridp, void* edx, float x, float z) {
    Ts3nCounters& s = ts3native_counters;
    if (s.heightMode != 1) return g_hcOrig(gridp, edx, x, z);
    s.heightCalls++;  // shortcut: plain ++, a lost count from the route worker only skews the stats
    const DWORD grid = (DWORD)(uintptr_t)gridp, xb = *(const DWORD*)&x, zb = *(const DWORD*)&z;
    const DWORD top = *(const DWORD*)((const u8*)gridp + 0x34), gen = (DWORD)g_hcGen;
    HcEntry& e = g_hc[((xb * 0x9E3779B1u) ^ (zb * 0x85EBCA6Bu) ^ (grid >> 4)) >> 7 & g_hcMask];
    const DWORD chk = e.chk;
    if (chk && e.grid == grid && e.xb == xb && e.zb == zb && e.top == top && e.gen == gen) {
        const double h = e.h;
        if (chk == HcMix(grid, xb, zb, top, gen, h) && e.chk == chk) {
            s.heightHits++;
            if (!g_hcVerify) return h;
            const double real = g_hcOrig(gridp, edx, x, z);
            if (memcmp(&real, &h, sizeof(h)) == 0) return h;
            if (InterlockedIncrement(&s.heightMismatches) <= 10)
                Log("heightcache MISMATCH grid %08X x %.3f z %.3f cached %.6f real %.6f", grid, x, z, h, real);
            return real;
        }
    }
    s.heightMisses++;
    const double h = g_hcOrig(gridp, edx, x, z);
    e.chk = 0;
    e.grid = grid; e.xb = xb; e.zb = zb; e.top = top; e.gen = gen; e.h = h;
    e.chk = HcMix(grid, xb, zb, top, gen, h);
    return h;
}

// 0xC2A840 (cell rebuild): new generation, then the game's function with the same registers and stack.
static __declspec(naked) void HcRebuildThunk() {
    __asm {
        lock inc dword ptr [g_hcGen]
        lock inc dword ptr [ts3native_counters.heightRebuilds]
        jmp dword ptr [g_hcRebuildOrig]
    }
}

// [HeightCache] Enabled=1 hooks; Mode = start value of ts3native_counters.heightMode; Verify=1 checks every hit;
// Entries = table size (power of two, 1024..1M, 24-32 B each).
static bool ApplyHeightCache(const wchar_t* ini) {
    if (!GetPrivateProfileIntW(L"HeightCache", L"Enabled", 0, ini)) { Log("height cache disabled (Enabled=0)"); return false; }
    DWORD n = GetPrivateProfileIntW(L"HeightCache", L"Entries", 16384, ini);
    if (n < 1024) n = 1024;
    if (n > (1u << 20)) n = 1u << 20;
    while (n & (n - 1)) n &= n - 1;
    g_hc = (HcEntry*)calloc(n, sizeof(HcEntry));
    if (!g_hc) { Log("FAIL height cache: no memory for %lu entries", n); return false; }
    g_hcMask = n - 1;
    g_hcVerify = GetPrivateProfileIntW(L"HeightCache", L"Verify", 0, ini) != 0;
    ts3native_counters.heightMode = GetPrivateProfileIntW(L"HeightCache", L"Mode", 1, ini) == 0 ? 0 : 1;
    // the invalidation first: the cache never runs without it
    g_hcRebuildOrig = InstallDetour("cell rebuild (height cache)", HC_REBUILD, kHcPrologue, sizeof(kHcPrologue), (void*)HcRebuildThunk);
    if (!g_hcRebuildOrig) { free(g_hc); g_hc = NULL; return false; }
    g_hcOrig = (HcFn)InstallDetour("terrain height (height cache)", HC_FN, kHcPrologue, sizeof(kHcPrologue), (void*)HcHook);
    if (!g_hcOrig) return false;  // the rebuild detour stays: it only bumps a counter, then runs the game's code
    ts3native_counters.heightReady = 1;
    Log("OK   height cache: 0x%08X, 0x%08X (Mode=%ld Verify=%d Entries=%lu)", HC_FN, HC_REBUILD, ts3native_counters.heightMode,
        g_hcVerify ? 1 : 0, n);
    return true;
}
