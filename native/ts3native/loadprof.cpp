// [LoadProf] (docs/39 §10, 0.32.0, counters v59), measurement only: how much of a world load is the game building routing
// data (R load and routing world setup, G / water grid, lot table and lot quadtrees, lot graphs and room graphs, footprint
// inserts and polygon caches, lot routing updates) versus everything else. Nothing is changed or skipped: every stub
// times the call and runs the game's own code with the same registers, flags and stack. Included by ts3native.cpp after
// p4clone.cpp; installed after every other section except [Verify], so a site another section already owns is skipped
// (logged) and that section keeps it.
//
// Window: a WorldManager_LoadWorld 0xC6CF80 call (from 0xAABE33, the save load, or 0xC6D9E8) opens it and zeroes the timing
// rows; world event 7 (ScriptHost_PostWorldReady 0x769950, its World_FireEvent call 0x769993) closes it and writes the
// summary to the log. Row 0 = calls that started inside the window, row 1 = calls after it (lazy builds in play).
// Routing sites nest (RoomGraph_FirstUse -> LotGraph_Build -> QuadTreeBuild -> ApplyInsert ...): per-site times are
// inclusive, and lpRtUs / lpRtThrUs add only the outermost routing frame of each thread, so they never double count.
// Phase sites (LoadWorld, World_LotStreaming on main, lot creation and loading, World_PostLoadInit on main) give the coarse
// split; they do not count as routing.
// Stubs: the values.cpp pattern (pushad/pushfd, LpEnter(id, return slot), popfd/popad, jmp on; the leave swaps the return
// address for LpLeaveThunk and keeps the real one on a per-thread stack of 32; frames left by an exception unwind are dropped
// at the thread's next entry). Prologues and call edges verified on the Steam 1.67 exe (capstone + raw branch scan,
// 2026-10-19: whole instructions, no relative operand, no branch into the stolen bytes; every call site is E8 to the
// target); steerro-test re-checks every row on the image.
// shortcut: the zeroing at a LoadWorld entry races a routing frame still open on another thread (it adds into the new rows);
// at a load start that is the menu world's tail at most. Upgrade if a window ever shows a call that started before it.
// shortcut: *Us are LONG microseconds (wrap after ~35 min of summed time); a load is minutes at most.

enum {
    // E: entries (routing)
    LP_RTDATA, LP_LOTINS, LP_QTBUILD, LP_LOTGRAPH, LP_ROOMFIRST, LP_APPLYLOT, LP_RESTORE, LP_FPLEVEL, LP_FPALL, LP_FLUSH,
    LP_FPCORE, LP_QTINS,
    // E: entries (phases)
    LP_STREAMING, LP_POSTLOAD,
    // C: call sites (routing)
    LP_WORLDINIT, LP_WATER0, LP_WATER1, LP_WATER2, LP_BWRD0, LP_BWRD1, LP_BWRD2, LP_FLOOR,
    // C: call sites (phases, window, event 7)
    LP_LOADWORLD0, LP_LOADWORLD1, LP_CREATELOTS, LP_LOADLOTS, LP_LOADLOTS2, LP_EV7,
    // [LoadProfile] only (docs/371): rows in lpfSite, not lpSite (the v59 layout keeps its 28 rows)
    LP_LOTLOAD, LP_ENDLOAD, LP_MONOINIT, LP_IMGOPEN, LP_DXDIAG, LP_STATE, LP_FRAME,
    // [LoadProfile] phases 2 (docs/371 "phases 2"): rows in g_lp2Row, timed only inside a load window (LoadWorld -> event 7)
    LP_BINDOBJ, LP_LOADSTACK, LP_PROXY,                                                       // script object load / binding
    LP_LL0, LP_LL1, LP_LL2, LP_LL3, LP_LL4, LP_LL5, LP_LL6, LP_LL7,                           // direct calls inside LoadLots
    LP_OUTFIT, LP_COMPOSE,                                                                    // Sim outfit build
    LP_OBJSTART,                                                                              // per-object script startup
    LP_N
};
enum { LP_V59 = LP_LOTLOAD, LP_P2 = LP_BINDOBJ, LP_P2N = LP_N - LP_BINDOBJ };
enum { LPK_ROUTING, LPK_PHASE, LPK_EVENT };
// how: 0 = entry prologue (target 0) or E8 call site (target set); 2 = vtable slot at `at` holding `target` (the function
// may carry another tool's detour on its body, docs/371 §2: a slot swap leaves that detour alone)
struct LpSite { DWORD at; u8 len; u8 pro[8]; DWORD target; u8 kind; const char* name; u8 how; };
static const LpSite kLpSites[LP_N] = {
    {TS3A(0x0066D110), 6, {0x83, 0xEC, 0x58, 0x53, 0x55, 0x56}, 0, LPK_ROUTING, "RTData_Load (R)"},
    {TS3A(0x0062E680), 8, {0x83, 0xEC, 0x08, 0x53, 0x8B, 0x5C, 0x24, 0x14}, 0, LPK_ROUTING, "LotTable_Insert"},
    {TS3A(0x0062F8A0), 7, {0x8B, 0x44, 0x24, 0x08, 0x83, 0xEC, 0x14}, 0, LPK_ROUTING, "LotRouting_QuadTreeBuild"},
    {TS3A(0x0063CB90), 8, {0x83, 0xEC, 0x5C, 0x53, 0x8B, 0x5C, 0x24, 0x64}, 0, LPK_ROUTING, "LotGraph_Build"},
    {TS3A(0x0063D2F0), 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8}, 0, LPK_ROUTING, "RoomGraph_FirstUse"},
    {TS3A(0x0082B590), 5, {0x83, 0xEC, 0x2C, 0x56, 0x57}, 0, LPK_ROUTING, "RoutingWorld_ApplyLotUpdate"},
    {TS3A(0x0082A190), 7, {0x8B, 0x44, 0x24, 0x04, 0x85, 0xC0, 0x56}, 0, LPK_ROUTING, "RoutingWorld_RestoreLotBlockedBits"},
    {TS3A(0x0080E5B0), 5, {0x53, 0x8B, 0x5C, 0x24, 0x08}, 0, LPK_ROUTING, "Footprint_EnsureLevelPolygons"},
    {TS3A(0x0080E610), 8, {0x51, 0x57, 0x8B, 0xF9, 0x83, 0x7F, 0x38, 0x00}, 0, LPK_ROUTING, "Footprint_EnsureAllPolygons"},
    {TS3A(0x00666A40), 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8}, 0, LPK_ROUTING, "LotQuadTree_FlushDeferred"},
    {TS3A(0x008321F0), 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, LPK_ROUTING, "RoutingWorld_UpdateObjectFootprintCore"},
    {TS3A(0x00665C50), 6, {0x81, 0xEC, 0x80, 0x00, 0x00, 0x00}, 0, LPK_ROUTING, "LotQuadTree_ApplyInsert"},
    {TS3A(0x00C622D0), 7, {0x83, 0xEC, 0x1C, 0x53, 0x55, 0x56, 0x57}, 0, LPK_PHASE, "World_LotStreaming (world init, main)"},
    {TS3A(0x00C6AEB0), 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, LPK_PHASE, "World_PostLoadInit (main)"},
    {TS3A(0x00C626F8), 5, {}, TS3A(0x00829410), LPK_ROUTING, "RoutingWorld_LockedOp_WorldInit (routing world setup)"},
    {TS3A(0x008352F1), 5, {}, TS3A(0x0082A030), LPK_ROUTING, "WaterGrid_BuildFromWorld from 0x8352F1"},
    {TS3A(0x00835390), 5, {}, TS3A(0x0082A030), LPK_ROUTING, "WaterGrid_BuildFromWorld from 0x835390 (load)"},
    {TS3A(0x008358B5), 5, {}, TS3A(0x0082A030), LPK_ROUTING, "WaterGrid_BuildFromWorld from 0x8358B5"},
    {TS3A(0x00C6BE53), 5, {}, TS3A(0x008349C0), LPK_ROUTING, "BuildWorldRoutingData from 0xC6BE53"},
    {TS3A(0x00C6CD02), 5, {}, TS3A(0x008349C0), LPK_ROUTING, "BuildWorldRoutingData from 0xC6CD02"},
    {TS3A(0x00835A27), 5, {}, TS3A(0x008349C0), LPK_ROUTING, "BuildWorldRoutingData from 0x835A27"},
    {TS3A(0x00ACF3CF), 5, {}, TS3A(0x00834DC0), LPK_ROUTING, "RoutingSystem_LotLoadFloorUpdate (Lot_FinishLoad)"},
    {TS3A(0x00AABE33), 5, {}, TS3A(0x00C6CF80), LPK_PHASE, "WorldManager_LoadWorld from 0xAABE33"},
    {TS3A(0x00C6D9E8), 5, {}, TS3A(0x00C6CF80), LPK_PHASE, "WorldManager_LoadWorld from 0xC6D9E8"},
    {TS3A(0x00C6D105), 5, {}, TS3A(0x00C65E00), LPK_PHASE, "WorldManager_CreateLotsFromLayer"},
    {TS3A(0x00C6D264), 5, {}, TS3A(0x00C678D0), LPK_PHASE, "WorldManager_LoadLots"},
    {TS3A(0x00C6D24E), 5, {}, TS3A(0x00C64630), LPK_PHASE, "WorldManager_LoadLots 0xC64630"},
    {TS3A(0x00769993), 5, {}, TS3A(0x0078F2B0), LPK_EVENT, "World_FireEvent 7 (load finished)"},
    // [LoadProfile] sites, Steam 1.67 [verified 2026-12-04, capstone + raw rel32 scan: whole instructions, no relative
    // operand in the stolen bytes, no rel32 branch into them, call sites E8 to the target, slot holds the target; docs/371 §2]
    {TS3A(0x00ACF520), 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF0}, 0, LPK_PHASE, "Lot_Load (per lot)"},
    {TS3A(0x00769470), 5, {0x83, 0xEC, 0x20, 0x8B, 0x01}, 0, LPK_PHASE, "ScriptHost_EndLoadObjects (post-loads)"},
    {TS3A(0x0108B6A0), 4, {}, TS3A(0x00D7E560), LPK_PHASE, "MonoScriptHost_Init (Mono + script host init)", 2},
    {TS3A(0x00E84140), 5, {0x53, 0x8B, 0x5C, 0x24, 0x08}, 0, LPK_PHASE, "mono_image_open_full (assembly images)"},
    {TS3A(0x00613EA6), 5, {}, TS3A(0x00612640), LPK_PHASE, "VRAM_DxDiag from DeviceCaps_Probe"},
    {TS3A(0x00EC6C52), 5, {}, TS3A(0x00EC6A80), LPK_PHASE, "LoadState_CreateState"},
    {TS3A(0x00ECAAFC), 5, {}, TS3A(0x00EC9F00), LPK_PHASE, "Frame_RenderAndPresent (MainLoop)"},
    // phases 2, Steam 1.67 [verified 2026-12-04, capstone + raw rel8/rel32 scan of .text: whole instructions, no relative
    // operand, no branch into the stolen bytes, call sites E8 to the target, slots hold the target; docs/371 "phases 2"].
    // Script slots: MonoScriptHost vtable 0x108B690; the managed method each calls is the name MonoScriptHost_Init looks up
    // into the host field it reads [verified]; what the game uses them for at load is [inferred] from those names.
    {TS3A(0x0108B780), 4, {}, TS3A(0x00D74390), LPK_PHASE, "ScriptHost BindLoadedObject (slot +0xF0)", 2},
    {TS3A(0x0108B794), 4, {}, TS3A(0x00D74540), LPK_PHASE, "ScriptHost LoadObjectStack (slot +0x104)", 2},
    {TS3A(0x0108B82C), 4, {}, TS3A(0x00D77920), LPK_PHASE, "ScriptHost proxy RefObj/set_ObjectId (slot +0x19C)", 2},
    {TS3A(0x00C67917), 5, {}, TS3A(0x00C66310), LPK_PHASE, "LoadLots call 0xC66310 (setup)"},
    {TS3A(0x00C67951), 5, {}, TS3A(0x00C6DF00), LPK_PHASE, "LoadLots call 0xC6DF00 (setup)"},
    {TS3A(0x00C679B7), 5, {}, TS3A(0x00C66600), LPK_PHASE, "LoadLots call 0xC66600 (setup)"},
    {TS3A(0x00C67A16), 5, {}, TS3A(0x00C66EC0), LPK_PHASE, "LoadLots call 0xC66EC0 (setup)"},
    {TS3A(0x00C67A67), 5, {}, TS3A(0x00AAA360), LPK_PHASE, "LoadLots call 0xAAA360 (first lot pass, per lot)"},
    {TS3A(0x00C67CFC), 5, {}, TS3A(0x00AA9050), LPK_PHASE, "LoadLots call 0xAA9050 (lot state 2, instead of Lot_Load)"},
    {TS3A(0x00C67D36), 5, {}, TS3A(0x008621C0), LPK_PHASE, "LoadLots call 0x8621C0 (failed-lot list)"},
    {TS3A(0x00C67D82), 5, {}, TS3A(0x00C65A20), LPK_PHASE, "LoadLots call 0xC65A20 (per failed lot)"},
    {TS3A(0x005E2A00), 5, {0x53, 0x56, 0x57, 0x6A, 0x00}, 0, LPK_PHASE, "CacheOutfit 0x5E2A00 (SimBuilder outfit build)"},
    {TS3A(0x005E2C10), 5, {0x83, 0xEC, 0x10, 0x53, 0x55}, 0, LPK_PHASE, "PartCompositor 0x5E2C10 (texture compositing)"},
    {TS3A(0x00D7FE80), 6, {0x55, 0x8B, 0xEC, 0x83, 0xE4, 0xF8}, 0, LPK_PHASE, "ScriptHost object startup 0xD7FE80 (CreateLogic/PostLoad)"},
};
// Lot_Load return addresses in WorldManager_LoadLots [verified: `call edx` at 0xC67D0F (lot loop over manager+0x9C) and
// 0xC67E14 (manager+0xB0 after the loop, the world lot [inferred: lot 0])]
static const DWORD LP_RET_LOTLOOP = TS3A(0x00C67D11), LP_RET_WORLDLOT = TS3A(0x00C67E16);
static LONG g_lp2Row[LP_P2N][2][3];  // [site][0 = before the EndLoadObjects leave, 1 = after it (post-load)]: calls, us, max us
static volatile LONG g_lpPost;        // 1 from the EndLoadObjects leave to the next LoadWorld entry
static LONG g_lp2Xf[3][3];            // mint transforms: [0] outside a window, [1] window before EndLoadObjects, [2] after: n, us, max
struct LpXfTop { BYTE* rm; LONG us; };
static LpXfTop g_lpXfTop[10];         // slowest transforms in the window
static volatile LONG g_lpXfLock;

static void* g_lpJmp[LP_N];        // trampoline (E) or original callee (C)
static volatile LONG g_lpOpen;     // 1 between a LoadWorld entry and world event 7
static LONGLONG g_lpT0;            // QPC at the LoadWorld entry that opened the window

struct LpFrame { DWORD* slot; DWORD ret; u8 id; u8 row; u8 outer; LONGLONG t0; DWORD arg; LONG seq; };
struct LpThread { int n; LpFrame f[32]; };
static __declspec(thread) LpThread t_lp;

static void __cdecl LpLeaveThunk();
static LONGLONG LpNow() { LARGE_INTEGER q; QueryPerformanceCounter(&q); return q.QuadPart; }
static LONG LpUs(LONGLONG t0) { return (LONG)((LpNow() - t0) * 1000000 / g_qpf.QuadPart); }
static int LpThreadClass(DWORD tid) { return tid == g_mainTid ? 0 : RgIsSim(tid) ? 1 : 2; }  // main, sim, other

// a site's counter row: the v59 rows for the first 28 sites, lpfSite (one row, every call) for the [LoadProfile] ones
static LONG* LpRow(int id, int row) {
    Ts3nCounters& k = ts3native_counters;
    if (id >= LP_P2) return g_lp2Row[id - LP_P2][g_lpPost ? 1 : 0];  // phases 2: load or post-load part of the window
    return id < LP_V59 ? k.lpSite[id][row] : k.lpfSite[id - LP_V59];
}
static bool LpIsScript(int id) { return id == LP_BINDOBJ || id == LP_LOADSTACK || id == LP_PROXY || id == LP_OBJSTART; }

// --- phases 2: mint transform time (the IL transform detour's client, ilpatch.cpp g_ilpTimed) ---
static void LpXfAdd(LONG* r, LONG us) { r[0]++, r[1] += us; if (us > r[2]) r[2] = us; }
static void LpXformTimed(BYTE* rm, LONGLONG t0) {
    Ts3nCounters& k = ts3native_counters;
    const LONG us = LpUs(t0);
    while (InterlockedExchange(&g_lpXfLock, 1)) YieldProcessor();
    const int part = !g_lpOpen ? 0 : g_lpPost ? 2 : 1;
    LpXfAdd(g_lp2Xf[part], us);
    if (part) {
        k.lpf2XfN++, k.lpf2XfUs += us;
        if (us > k.lpf2XfMaxUs) k.lpf2XfMaxUs = us;
        int at = 10;
        while (at > 0 && (!g_lpXfTop[at - 1].rm || g_lpXfTop[at - 1].us < us)) at--;
        if (at < 10) {
            memmove(&g_lpXfTop[at + 1], &g_lpXfTop[at], (9 - at) * sizeof(LpXfTop));
            g_lpXfTop[at].rm = rm, g_lpXfTop[at].us = us;
        }
    }
    g_lpXfLock = 0;
}
static void LpXfName(BYTE* rm, char* out, int n) {  // print time only; a method freed since then reads as "?"
    if (!Readable(rm, 12)) { _snprintf_s(out, n, _TRUNCATE, "?"); return; }
    __try { JitMethodName(rm, out, n); } __except (EXCEPTION_EXECUTE_HANDLER) { _snprintf_s(out, n, _TRUNCATE, "?"); }
}
// "loadphase <block> mint outside: <n> transforms, <ms> ms, max <ms> ms" for startup / between blocks, then that part restarts
static void LpXfOutsideLine(const char* block) {
    while (InterlockedExchange(&g_lpXfLock, 1)) YieldProcessor();
    LONG r[3];
    memcpy(r, g_lp2Xf[0], sizeof(r));
    memset(g_lp2Xf[0], 0, sizeof(r));
    g_lpXfLock = 0;
    if (ts3native_counters.lpf2XfOn)
        Log("loadphase %s mint outside: %ld transforms, %ld ms, max %ld.%03ld ms", block, r[0], r[1] / 1000, r[2] / 1000, r[2] % 1000);
}

// --- [LoadProfile] timeline (docs/371): marks at phase entries / leaves with wall time and main / sim thread CPU ---
// A block of marks runs from one print to the next: startup (process creation -> first LoadWorld entry), then each load
// (LoadWorld entry -> world event 7), then the gap to the next LoadWorld (play, menu, the next load's managed setup).
// Marks: LoadWorld and the v59 phase sites, EndLoadObjects, Mono init, DxDiag (enter + leave); load states (enter, with id).
struct LpMark { LONGLONG t, mainCpu, simCpu; DWORD arg; u8 id, leave; };
static LpMark g_lpm[64];
static LONGLONG g_lpProcT;        // QPC estimate of the process creation (GetProcessTimes)
static LONGLONG g_lpLoadT;        // QPC at the LoadWorld entry of the current / last load
static LONGLONG g_lpEv7T;         // QPC at the last event 7; 0 once its first frame is logged
static HANDLE g_lpMainH, g_lpSimH;  // OpenThread handles for GetThreadTimes; the sim one follows LoadWorld's thread
static DWORD g_lpSimTid;
static LONG g_lpLoadNo, g_lpStartupDone;
struct LpLot { LONG us, seq; DWORD lot; };
static LpLot g_lpTop[10];
static volatile LONG g_lpTopLock;
static LONG g_lpFloorN;  // routing phase (docs/373): floor-update calls of this load, numbered from 1

static int LpMarkBits(int id) {  // 1 = mark the entry, 2 = mark the leave
    switch (id) {
        case LP_LOADWORLD0: case LP_LOADWORLD1: case LP_STREAMING: case LP_POSTLOAD: case LP_CREATELOTS: case LP_LOADLOTS:
        case LP_LOADLOTS2: case LP_ENDLOAD: case LP_MONOINIT: case LP_DXDIAG: return 3;
        case LP_STATE: return 1;
        default: return 0;
    }
}
static LONGLONG LpCpu(HANDLE h) {  // 100 ns units, kernel + user; -1 = no thread known
    FILETIME c, e, kt, ut;
    if (!h || !GetThreadTimes(h, &c, &e, &kt, &ut)) return -1;
    return (LONGLONG)(((ULONGLONG)kt.dwHighDateTime << 32 | kt.dwLowDateTime) + ((ULONGLONG)ut.dwHighDateTime << 32 | ut.dwLowDateTime));
}
static void LpMarkAdd(int id, int leave, DWORD arg, LONGLONG t) {
    Ts3nCounters& k = ts3native_counters;
    const LONG i = InterlockedIncrement(&k.lpfMarks) - 1;
    if (i >= 64) { InterlockedDecrement(&k.lpfMarks); InterlockedIncrement(&k.lpfMarkFull); return; }
    LpMark& m = g_lpm[i];
    m.t = t, m.mainCpu = LpCpu(g_lpMainH), m.simCpu = LpCpu(g_lpSimH), m.arg = arg, m.id = (u8)id, m.leave = (u8)leave;
}
static LONG LpMs(LONGLONG a, LONGLONG b) { return (LONG)((b - a) * 1000 / g_qpf.QuadPart); }
static void LpMarkName(const LpMark& m, char* out, size_t n) {
    if (m.id == 0xFF) { _snprintf_s(out, n, _TRUNCATE, "%s", m.leave == 2 ? "ts3native init" : m.leave ? "event 7" : "process created"); return; }
    if (m.id == LP_STATE) { _snprintf_s(out, n, _TRUNCATE, "load state 0x%lX", m.arg); return; }
    _snprintf_s(out, n, _TRUNCATE, "%s %s", kLpSites[m.id].name, m.leave ? "leave" : "enter");
}
static void LpCpuTxt(LONGLONG a, LONGLONG b, char* out, size_t n) {
    if (a < 0 || b < 0) _snprintf_s(out, n, _TRUNCATE, "-");
    else _snprintf_s(out, n, _TRUNCATE, "%ld", (LONG)((b - a) / 10000));
}
// one line per consecutive mark pair, then the block resets. Format (load-profile-report.ts and the queue regexes read it):
// "loadphase <block> <i>: <from> -> <to>: wall <ms> ms, main <ms|-> ms, sim <ms|-> ms"
static void LpMarksFlush(const char* block) {
    Ts3nCounters& k = ts3native_counters;
    const LONG n = k.lpfMarks < 64 ? k.lpfMarks : 64;
    for (LONG i = 1; i < n; i++) {
        char a[96], b[96], mc[16], sc[16];
        LpMarkName(g_lpm[i - 1], a, sizeof(a)), LpMarkName(g_lpm[i], b, sizeof(b));
        LpCpuTxt(g_lpm[i - 1].mainCpu, g_lpm[i].mainCpu, mc, sizeof(mc)), LpCpuTxt(g_lpm[i - 1].simCpu, g_lpm[i].simCpu, sc, sizeof(sc));
        Log("loadphase %s %ld: %s -> %s: wall %ld ms, main %s ms, sim %s ms", block, i, a, b, LpMs(g_lpm[i - 1].t, g_lpm[i].t), mc, sc);
    }
    if (k.lpfMarkFull) Log("loadphase %s: %ld marks dropped past 64", block, k.lpfMarkFull);
    k.lpfMarks = 0, k.lpfMarkFull = 0;
}
static void LpSiteLine(const char* block, int id) {
    const LONG* r = LpRow(id, 0);
    if (r[0]) Log("loadphase %s site %s: %ld calls, %ld ms, max %ld.%03ld ms", block, kLpSites[id].name, r[0], r[1] / 1000, r[2] / 1000, r[2] % 1000);
}
// LoadWorld entry (sim thread): print the block before it (startup on the first load), start the load's block
static void LpfLoadStart(int id, LONGLONG now) {
    Ts3nCounters& k = ts3native_counters;
    const DWORD tid = GetCurrentThreadId();
    if (!g_lpLoadNo) {  // the IL transform detour is installed after [LoadProfile]: report once whether it times for us
        k.lpf2XfOn = g_ilpNext && g_ilpTimed ? 1 : 0;
        Log("%s load phase profile 2: %ld of %d sites hooked (%ld skipped), mint transform timing %s", k.lpf2Skipped ? "PART" : "OK  ",
            k.lpf2Hooks, (int)LP_P2N, k.lpf2Skipped, k.lpf2XfOn ? "on" : "OFF (no IL transform detour: [IlPatch] HeaderGuard=0 or another owner of 0xE643B0)");
    }
    if (tid != g_lpSimTid) {  // the sim thread runs LoadWorld (docs/94 §9.1); keep one handle, swap it if the thread changes
        HANDLE h = OpenThread(THREAD_QUERY_LIMITED_INFORMATION, FALSE, tid);
        HANDLE old = (HANDLE)InterlockedExchangePointer(&g_lpSimH, h);
        if (old) CloseHandle(old);
        g_lpSimTid = tid;
    }
    LpMarkAdd(id, 0, 0, now);  // closes the block before
    if (!InterlockedExchange(&g_lpStartupDone, 1)) {
        k.lpfStartupMs = g_lpProcT ? LpMs(g_lpProcT, now) : -1;
        LpMarksFlush("startup");
        static const int kStartupRows[] = {LP_MONOINIT, LP_IMGOPEN, LP_DXDIAG, LP_STATE};
        for (int r : kStartupRows) LpSiteLine("startup", r);
        LpXfOutsideLine("startup");
        Log("loadphase startup total: process created -> first LoadWorld entry %ld ms (includes the main menu and the harness's own wait)", k.lpfStartupMs);
    } else {
        char b[24];
        _snprintf_s(b, sizeof(b), _TRUNCATE, "between %ld", g_lpLoadNo);
        LpMarksFlush(b);
        LpXfOutsideLine(b);
    }
    // phases 2 rows restart with the window (calls outside a window are not timed)
    g_lpPost = 0;
    memset(g_lp2Row, 0, sizeof(g_lp2Row));
    k.lpf2XfN = 0, k.lpf2XfUs = 0, k.lpf2XfMaxUs = 0, k.lpf2ScrOutUs = 0, k.lpf2ScrLotUs = 0;
    memset((void*)k.lpf2LotUs, 0, sizeof(k.lpf2LotUs)), memset((void*)k.lpf2LotN, 0, sizeof(k.lpf2LotN));
    while (InterlockedExchange(&g_lpXfLock, 1)) YieldProcessor();
    memset(g_lp2Xf[1], 0, 2 * sizeof(g_lp2Xf[1])), memset(g_lpXfTop, 0, sizeof(g_lpXfTop));
    g_lpXfLock = 0;
    g_lpLoadNo++, g_lpLoadT = now, g_lpEv7T = 0;
    LpMarkAdd(id, 0, 0, now);  // opens this load's block
    k.lpfLots = 0, g_lpFloorN = 0;
    memset(k.lpfSite[LP_LOTLOAD - LP_V59], 0, sizeof(k.lpfSite[0]));
    memset(k.lpfSite[LP_ENDLOAD - LP_V59], 0, sizeof(k.lpfSite[0]));
    while (InterlockedExchange(&g_lpTopLock, 1)) YieldProcessor();
    memset(g_lpTop, 0, sizeof(g_lpTop));
    g_lpTopLock = 0;
}
// routing phase (docs/373): one line per floor update (Lot_FinishLoad call 0xACF3CF, lot files older than 0x45); the
// version word lot+0x78 is the gate's input
static void LpFloorLine(char* out, size_t n, LONG seq, DWORD lot, LONG us) {
    const u8* v = (const u8*)(uintptr_t)(lot + 0x78);
    char ver[16];
    if (lot && Readable(v, 2)) _snprintf_s(ver, sizeof(ver), _TRUNCATE, "0x%X", *(const WORD*)v); else SCpy(ver, "?");
    _snprintf_s(out, n, _TRUNCATE, "loadroute floor %ld: lot 0x%08lX version %s, %ld.%03ld ms", seq, lot, ver, us / 1000, us % 1000);
}
// routing phase summary of the load: R load, the water grid build (its call sites may belong to [RouteSnap]: then
// "skipped" and the postload tail = World_PostLoadInit leave -> LoadWorld leave, which holds the load-time build), floor
// updates. Reads the marks, so it runs before the block is flushed.
static void LpRouteLine(const char* b, char* out, size_t n) {
    Ts3nCounters& k = ts3native_counters;
    LONG wc = 0, wu = 0;
    bool wOn = false;
    for (int i = LP_WATER0; i <= LP_WATER2; i++) wOn |= g_lpJmp[i] != NULL, wc += k.lpSite[i][0][0], wu += k.lpSite[i][0][1];
    LONGLONG post = 0;
    LONG tail = -1;
    for (LONG i = 0; i < k.lpfMarks && i < 64; i++) {
        const LpMark& m = g_lpm[i];
        if (m.id == LP_POSTLOAD && m.leave == 1) post = m.t;
        else if ((m.id == LP_LOADWORLD0 || m.id == LP_LOADWORLD1) && m.leave == 1 && post) tail = LpMs(post, m.t);
    }
    char w[64];
    if (wOn) _snprintf_s(w, sizeof(w), _TRUNCATE, "%ld.%03ld ms (%ld builds)", wu / 1000, wu % 1000, wc);
    else SCpy(w, "skipped (sites owned by another section)");
    const LONG* r = k.lpSite[LP_RTDATA][0];
    const LONG* f = k.lpSite[LP_FLOOR][0];
    _snprintf_s(out, n, _TRUNCATE, "loadroute %s: R %ld.%03ld ms, water grid %s, floor update %ld calls %ld.%03ld ms max %ld.%03ld ms, postload tail %ld ms",
        b, r[1] / 1000, r[1] % 1000, w, f[0], f[1] / 1000, f[1] % 1000, f[2] / 1000, f[2] % 1000, tail);
}
// phases 2 lines at event 7 (formats read by load-profile-collect.ts and the queue regexes):
// "loadphase <block> site2 <name>: load <n> calls, <ms> ms, max <ms> ms; post <n> calls, <ms> ms, max <ms> ms"
// "loadphase <block> loadlots split: LoadLots <ms> ms = lot loop <ms> ms (<n>) + world lot <ms> ms (<n>) + other Lot_Load <ms> ms (<n>)
//   + script outside lots <ms> ms + rest <ms> ms; script inside lots <ms> ms"
// "loadphase <block> mint: load <n> transforms, <ms> ms, max <ms> ms; post <n> transforms, <ms> ms, max <ms> ms"
// "loadphase <block> mint top <i>: <ms> ms <method>"
static void LpfPhases2Lines(const char* b) {
    Ts3nCounters& k = ts3native_counters;
    for (int i = 0; i < LP_P2N; i++) {
        const LONG* a = g_lp2Row[i][0];
        const LONG* p = g_lp2Row[i][1];
        if (a[0] || p[0])
            Log("loadphase %s site2 %s: load %ld calls, %ld ms, max %ld.%03ld ms; post %ld calls, %ld ms, max %ld.%03ld ms", b,
                kLpSites[LP_P2 + i].name, a[0], a[1] / 1000, a[2] / 1000, a[2] % 1000, p[0], p[1] / 1000, p[2] / 1000, p[2] % 1000);
    }
    const LONG ll = (k.lpSite[LP_LOADLOTS][0][1] + k.lpSite[LP_LOADLOTS2][0][1]) / 1000;
    const LONG l0 = k.lpf2LotUs[0] / 1000, l1 = k.lpf2LotUs[1] / 1000, l2 = k.lpf2LotUs[2] / 1000, so = k.lpf2ScrOutUs / 1000;
    if (ll)  // inclusive times: rest = LoadLots minus every Lot_Load and the script time between lots
        Log("loadphase %s loadlots split: LoadLots %ld ms = lot loop %ld ms (%ld) + world lot %ld ms (%ld) + other Lot_Load %ld ms (%ld)"
            " + script outside lots %ld ms + rest %ld ms; script inside lots %ld ms", b, ll, l0, k.lpf2LotN[0], l1, k.lpf2LotN[1], l2,
            k.lpf2LotN[2], so, ll - l0 - l1 - l2 - so, k.lpf2ScrLotUs / 1000);
    if (!k.lpf2XfOn) return;
    while (InterlockedExchange(&g_lpXfLock, 1)) YieldProcessor();
    LONG x[2][3];
    LpXfTop top[10];
    memcpy(x, g_lp2Xf[1], sizeof(x)), memcpy(top, g_lpXfTop, sizeof(top));
    g_lpXfLock = 0;
    Log("loadphase %s mint: load %ld transforms, %ld ms, max %ld.%03ld ms; post %ld transforms, %ld ms, max %ld.%03ld ms", b, x[0][0],
        x[0][1] / 1000, x[0][2] / 1000, x[0][2] % 1000, x[1][0], x[1][1] / 1000, x[1][2] / 1000, x[1][2] % 1000);
    for (int i = 0; i < 10 && top[i].rm; i++) {
        char name[160];
        LpXfName(top[i].rm, name, sizeof(name));
        Log("loadphase %s mint top %d: %ld.%03ld ms %s", b, i + 1, top[i].us / 1000, top[i].us % 1000, name);
    }
}
// world event 7 (sim thread): the load's block, lots and their top 10
static void LpfLoadEnd(LONGLONG now) {
    char b[24];
    _snprintf_s(b, sizeof(b), _TRUNCATE, "load %ld", g_lpLoadNo);
    char rl[256];
    LpRouteLine(b, rl, sizeof(rl));
    Log("%s", rl);
    LpMarkAdd(0xFF, 1, 0, now);
    LpMarksFlush(b);
    const LONG* lot = LpRow(LP_LOTLOAD, 0);
    Log("loadphase %s lots: %ld lots, %ld ms in Lot_Load, max %ld.%03ld ms", b, lot[0], lot[1] / 1000, lot[2] / 1000, lot[2] % 1000);
    while (InterlockedExchange(&g_lpTopLock, 1)) YieldProcessor();
    LpLot top[10];
    memcpy(top, g_lpTop, sizeof(top));
    g_lpTopLock = 0;
    for (int i = 0; i < 10 && top[i].seq; i++)
        Log("loadphase %s lot top %d: lot #%ld (Lot 0x%08lX) %ld.%03ld ms", b, i + 1, top[i].seq, top[i].lot, top[i].us / 1000, top[i].us % 1000);
    LpSiteLine(b, LP_ENDLOAD);
    LpfPhases2Lines(b);
    Log("loadphase %s window: LoadWorld entry -> event 7 %ld ms", b, LpMs(g_lpLoadT, now));
    g_lpEv7T = now;
    LpMarkAdd(0xFF, 1, 0, now);  // the next block (to the next LoadWorld) starts at event 7
}
// first frame after event 7 (main thread)
static void LpfFirstFrame(LONGLONG now) {
    Ts3nCounters& k = ts3native_counters;
    const LONGLONG ev7 = InterlockedExchange64(&g_lpEv7T, 0);
    if (!ev7) return;
    k.lpfFirstFrameMs = LpMs(g_lpLoadT, now);
    Log("loadphase load %ld first frame: event 7 -> first frame %ld ms; total LoadWorld entry -> first frame %ld ms", g_lpLoadNo,
        LpMs(ev7, now), k.lpfFirstFrameMs);
    if (g_lpLoadNo == 1 && g_lpProcT) Log("loadphase load 1 from start: process created -> first frame %ld ms", LpMs(g_lpProcT, now));
}
static void LpfLotLeave(const LpFrame& f, LONG us) {
    while (InterlockedExchange(&g_lpTopLock, 1)) YieldProcessor();
    int at = 10;
    while (at > 0 && (!g_lpTop[at - 1].seq || g_lpTop[at - 1].us < us)) at--;  // seq 0 = empty row
    if (at < 10) {
        memmove(&g_lpTop[at + 1], &g_lpTop[at], (9 - at) * sizeof(LpLot));
        g_lpTop[at].us = us, g_lpTop[at].seq = f.seq, g_lpTop[at].lot = f.arg;
    }
    g_lpTopLock = 0;
}

// [LoadProfile] On=1 at install (main thread, before any site): process creation, the main thread handle, the first marks
static void LpfInit() {
    Ts3nCounters& k = ts3native_counters;
    FILETIME c, e, kt, ut, now;
    const LONGLONG q = LpNow();
    GetSystemTimeAsFileTime(&now);
    if (GetProcessTimes(GetCurrentProcess(), &c, &e, &kt, &ut)) {
        const LONGLONG age = (LONGLONG)(((ULONGLONG)now.dwHighDateTime << 32 | now.dwLowDateTime) - ((ULONGLONG)c.dwHighDateTime << 32 | c.dwLowDateTime));
        g_lpProcT = q - age * g_qpf.QuadPart / 10000000;  // shortcut: system clock vs QPC drift over seconds is far under 1 ms
    }
    if (!g_lpMainH && g_mainTid) g_lpMainH = OpenThread(THREAD_QUERY_LIMITED_INFORMATION, FALSE, g_mainTid);
    k.lpfMarks = 0, k.lpfMarkFull = 0;
    if (g_lpProcT) {  // the process starts with no CPU on any thread; the sim thread does not exist yet [inferred]
        LpMark& m = g_lpm[k.lpfMarks++];
        m.t = g_lpProcT, m.mainCpu = g_lpMainH ? 0 : -1, m.simCpu = -1, m.arg = 0, m.id = 0xFF, m.leave = 0;
    }
    LpMarkAdd(0xFF, 2, 0, q);
}

static void LpSummary(LONG windowMs) {
    Ts3nCounters& k = ts3native_counters;
    const LONG rt = k.lpRtUs[0] / 1000;
    Log("loadprof window %ld ms (LoadWorld entry -> world event 7): routing %ld ms = %ld.%ld%% (main %ld, sim %ld, other %ld ms)",
        windowMs, rt, windowMs ? rt * 100 / windowMs : 0, windowMs ? rt * 1000 / windowMs % 10 : 0, k.lpRtThrUs[0] / 1000,
        k.lpRtThrUs[1] / 1000, k.lpRtThrUs[2] / 1000);
    for (int i = 0; i < LP_V59; i++)
        if (k.lpSite[i][0][0])
            Log("loadprof   %-8s %s: %ld calls, %ld.%03ld ms, max %ld.%03ld ms", kLpSites[i].kind == LPK_ROUTING ? "routing" : "phase",
                kLpSites[i].name, k.lpSite[i][0][0], k.lpSite[i][0][1] / 1000, k.lpSite[i][0][1] % 1000, k.lpSite[i][0][2] / 1000,
                k.lpSite[i][0][2] % 1000);
}

// slot = the return-address slot at the hooked instruction ([esp] at a function entry or at the call)
static void __cdecl LpEnter(int id, DWORD* slot) {
    Ts3nCounters& k = ts3native_counters;
    LpThread& t = t_lp;
    while (t.n && t.f[t.n - 1].slot <= slot) t.n--;  // frames whose return slot is gone (unwound)
    if (id == LP_FRAME) {  // every frame on main: only the first one after event 7 does anything, nothing is timed
        if (g_lpEv7T) LpfFirstFrame(LpNow());
        return;
    }
    if (id == LP_EV7) {
        if (InterlockedExchange(&g_lpOpen, 0)) {
            k.lpWindowMs = LpUs(g_lpT0) / 1000;
            k.lpEv7++;
            LpSummary(k.lpWindowMs);
            if (k.lpfOn) LpfLoadEnd(LpNow());
        }
        return;
    }
    if (id == LP_LOADWORLD0 || id == LP_LOADWORLD1) {
        // only the [LoadProf] rows: the old size (to the end of Ts3nCounters) also zeroed every later section's counters
        memset(&k.lpWindowMs, 0, offsetof(Ts3nCounters, lpSite) + sizeof(k.lpSite) - offsetof(Ts3nCounters, lpWindowMs));
        g_lpT0 = LpNow();
        InterlockedExchange(&g_lpOpen, 1);
        k.lpLoads++;
        if (k.lpfOn) LpfLoadStart(id, g_lpT0);
    } else if (k.lpfOn && (LpMarkBits(id) & 1)) LpMarkAdd(id, 0, id == LP_STATE ? slot[1] : 0, LpNow());
    if (id >= LP_P2 && !g_lpOpen) return;  // phases 2 sites run in play too (scripts, CAS): only a load window is timed
    if (t.n == 32) { InterlockedIncrement(&k.lpFrameFull); return; }
    LpFrame& f = t.f[t.n++];
    f.slot = slot;
    f.ret = *slot;
    f.id = (u8)id;
    f.row = g_lpOpen ? 0 : 1;
    f.outer = kLpSites[id].kind == LPK_ROUTING;
    for (int i = 0; f.outer && i < t.n - 1; i++) f.outer = kLpSites[t.f[i].id].kind != LPK_ROUTING;  // no routing frame below
    // Lot_Load: ecx (this = the lot [inferred]), pushad's ecx 8 bytes below the slot; floor update: first stack arg = the lot
    // (`push esi` at 0xACF3CE [verified])
    f.arg = id == LP_LOTLOAD ? slot[-2] : id == LP_FLOOR ? slot[1] : 0;
    f.seq = id == LP_LOTLOAD ? InterlockedIncrement(&k.lpfLots) : id == LP_FLOOR ? InterlockedIncrement(&g_lpFloorN) : 0;
    f.t0 = LpNow();
    *slot = (DWORD)(uintptr_t)LpLeaveThunk;
}

// at = the slot the swapped return address was popped from (+4 = the caller's esp). Returns the real return address.
static DWORD __cdecl LpLeave(DWORD* at) {
    Ts3nCounters& k = ts3native_counters;
    LpThread& t = t_lp;
    int i = 0;
    while (i < t.n - 1 && t.f[i].slot > at) i++;  // only frames we swapped return here, so one is at or below `at`
    const LpFrame f = t.f[i];
    t.n = i;
    const LONG us = LpUs(f.t0);
    LONG* row = LpRow(f.id, f.row);
    InterlockedIncrement(&row[0]);
    InterlockedExchangeAdd(&row[1], us);
    Max(&row[2], us);
    if (f.outer) {
        InterlockedExchangeAdd(&k.lpRtUs[f.row], us);
        if (f.row == 0) InterlockedExchangeAdd(&k.lpRtThrUs[LpThreadClass(GetCurrentThreadId())], us);
    }
    if (k.lpfOn) {
        if (f.id == LP_LOTLOAD) {
            LpfLotLeave(f, us);
            const int c = f.ret == LP_RET_LOTLOOP ? 0 : f.ret == LP_RET_WORLDLOT ? 1 : 2;
            InterlockedExchangeAdd(&k.lpf2LotUs[c], us), InterlockedIncrement(&k.lpf2LotN[c]);
        }
        if (f.id == LP_ENDLOAD && g_lpOpen) g_lpPost = 1;
        if (LpIsScript(f.id)) {  // outermost script frame of this thread: inside a Lot_Load, or between lots inside LoadLots
            bool script = false, lot = false, lots = false;
            for (int j = 0; j < i; j++) {
                const u8 b = t.f[j].id;
                script |= LpIsScript(b), lot |= b == LP_LOTLOAD, lots |= b == LP_LOADLOTS || b == LP_LOADLOTS2;
            }
            if (!script && lot) InterlockedExchangeAdd(&k.lpf2ScrLotUs, us);
            else if (!script && lots) InterlockedExchangeAdd(&k.lpf2ScrOutUs, us);
        }
        if (f.id == LP_FLOOR && f.row == 0) {
            char s[160];
            LpFloorLine(s, sizeof(s), f.seq, f.arg, us);
            Log("%s", s);
        }
        if (LpMarkBits(f.id) & 2) LpMarkAdd(f.id, 1, 0, LpNow());
    }
    return f.ret;
}

static __declspec(naked) void __cdecl LpLeaveThunk() {
    __asm {
        push eax  // becomes the return address
        pushad
        pushfd
        lea eax, [esp + 36]
        push eax
        call LpLeave
        add esp, 4
        mov [esp + 36], eax
        popfd
        popad
        ret
    }
}

#define LP_STUB(i) static __declspec(naked) void LpStub##i() { __asm pushad __asm pushfd __asm lea eax, [esp + 36] \
    __asm push eax __asm push i __asm call LpEnter __asm add esp, 8 __asm popfd __asm popad __asm jmp dword ptr [g_lpJmp + i * 4] }
LP_STUB(0) LP_STUB(1) LP_STUB(2) LP_STUB(3) LP_STUB(4) LP_STUB(5) LP_STUB(6) LP_STUB(7) LP_STUB(8) LP_STUB(9) LP_STUB(10)
LP_STUB(11) LP_STUB(12) LP_STUB(13) LP_STUB(14) LP_STUB(15) LP_STUB(16) LP_STUB(17) LP_STUB(18) LP_STUB(19) LP_STUB(20)
LP_STUB(21) LP_STUB(22) LP_STUB(23) LP_STUB(24) LP_STUB(25) LP_STUB(26) LP_STUB(27)
LP_STUB(28) LP_STUB(29) LP_STUB(30) LP_STUB(31) LP_STUB(32) LP_STUB(33) LP_STUB(34)
LP_STUB(35) LP_STUB(36) LP_STUB(37) LP_STUB(38) LP_STUB(39) LP_STUB(40) LP_STUB(41) LP_STUB(42) LP_STUB(43) LP_STUB(44)
LP_STUB(45) LP_STUB(46) LP_STUB(47) LP_STUB(48)
static void (*const kLpStubs[LP_N])() = {
    LpStub0, LpStub1, LpStub2, LpStub3, LpStub4, LpStub5, LpStub6, LpStub7, LpStub8, LpStub9, LpStub10, LpStub11, LpStub12,
    LpStub13, LpStub14, LpStub15, LpStub16, LpStub17, LpStub18, LpStub19, LpStub20, LpStub21, LpStub22, LpStub23, LpStub24,
    LpStub25, LpStub26, LpStub27, LpStub28, LpStub29, LpStub30, LpStub31, LpStub32, LpStub33, LpStub34, LpStub35, LpStub36,
    LpStub37, LpStub38, LpStub39, LpStub40, LpStub41, LpStub42, LpStub43, LpStub44, LpStub45, LpStub46, LpStub47, LpStub48};
static_assert(LP_N == 49, "one stub per site");

// the expected bytes of a site: the prologue (E, target 0) or E8 rel32 to the target (C)
static void LpExpect(const LpSite& s, DWORD at, DWORD target, u8* out) {
    if (!target) { memcpy(out, s.pro, s.len); return; }
    if (s.how == 2) { memcpy(out, &target, 4); return; }  // a vtable slot holding the target
    out[0] = 0xE8;
    const LONG rel = (LONG)(target - (at + 5));
    memcpy(out + 1, &rel, 4);
}

// one site at `at` calling `target` (0 = an entry): the game's, or a selftest dummy of the same shape. True = hooked
static bool LpInstallAt(int id, DWORD at, DWORD target) {
    const LpSite& s = kLpSites[id];
    u8 want[8];
    LpExpect(s, at, target, want);
    const u8* p = (const u8*)(uintptr_t)at;
    if (!Matches(p, want, s.len)) {
        char hex[64];
        if (Readable(p, s.len)) Hex(p, s.len, hex, sizeof(hex)); else SCpy(hex, "<unreadable>");
        Log("SKIP loadprof %s: bytes at 0x%08lX differ (found %s; another section owns it?)", s.name, at, hex);
        return false;
    }
    if (!target) {
        char name[80];
        SFmt(name, "%s (loadprof)", s.name);
        return (g_lpJmp[id] = InstallDetour(name, at, s.pro, s.len, (void*)kLpStubs[id], &g_lpJmp[id])) != NULL;
    }
    g_lpJmp[id] = (void*)(uintptr_t)target;
    if (s.how == 2) { const DWORD stub = (DWORD)(uintptr_t)kLpStubs[id]; return Write((void*)p, &stub, 4); }
    const LONG rel = (LONG)((DWORD)(uintptr_t)kLpStubs[id] - (at + 5));
    return Write((void*)(p + 1), &rel, 4);
}

static bool ApplyLoadProf(const wchar_t* ini) {
    // [LoadProfile] On=1 (docs/371) implies the [LoadProf] sites and adds the phase timeline sites past LP_V59
    const bool phases = GetPrivateProfileIntW(L"LoadProfile", L"On", 0, ini) != 0;
    if (!phases && !GetPrivateProfileIntW(L"LoadProf", L"Enabled", 0, ini)) { Log("load profile off (Enabled=0, [LoadProfile] On=0)"); return false; }
    Ts3nCounters& k = ts3native_counters;
    if (!g_qpf.QuadPart) QueryPerformanceFrequency(&g_qpf);
    if (phases) LpfInit();
    for (int i = 0; i < (phases ? (int)LP_N : (int)LP_V59); i++) {
        const bool ok = LpInstallAt(i, kLpSites[i].at, kLpSites[i].target);
        if (i < LP_V59) ok ? k.lpHooks++ : k.lpSkipped++;
        if (i >= LP_P2) ok ? k.lpf2Hooks++ : k.lpf2Skipped++;
        ok ? k.lpfHooks++ : k.lpfSkipped++;
    }
    if (phases) {
        k.lpfOn = 1, k.lpf2On = 1;
        g_ilpTimed = LpXformTimed;  // takes effect only if the IL transform detour goes in (ApplyIlpGuard / [IlPatch], after this)
        Log("%s load phase profile: %ld of %d sites hooked (%ld skipped); process created %ld ms ago", k.lpfSkipped ? "PART" : "OK  ",
            k.lpfHooks, (int)LP_N, k.lpfSkipped, g_lpProcT ? LpMs(g_lpProcT, LpNow()) : -1L);
    }
    // the window needs both ends: no LoadWorld or no event-7 stub = no window, only totals
    k.lpReady = (g_lpJmp[LP_LOADWORLD0] || g_lpJmp[LP_LOADWORLD1]) && g_lpJmp[LP_EV7] ? 1 : 0;
    Log("%s load profile: %ld of %d sites hooked (%ld skipped), window %s", k.lpSkipped ? "PART" : "OK  ", k.lpHooks, LP_N,
        k.lpSkipped, k.lpReady ? "on" : "OFF (LoadWorld or event-7 site skipped)");
    return true;
}
