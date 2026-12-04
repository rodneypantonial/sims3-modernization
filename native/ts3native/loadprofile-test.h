// TestLoadProfile ([LoadProfile] loadprof.cpp, docs/371). Included by selftest.cpp: vtable-slot site, timeline marks and
// blocks, Lot_Load frame fields, lot top 10, first frame after event 7, mark overflow.
static void TestLoadProfile() {
    Ts3nCounters& k = ts3native_counters;
    memset(&k.lpReady, 0, sizeof(Ts3nCounters) - offsetof(Ts3nCounters, lpReady));
    if (!g_qpf.QuadPart) QueryPerformanceFrequency(&g_qpf);
    // slot site: a slot holding another value is skipped, one holding the target gets the stub and the stub jumps to it
    static DWORD slot[1];
    slot[0] = 0x12345678;
    assert(!LpInstallAt(LP_MONOINIT, (DWORD)(uintptr_t)slot, 0x12345679));
    assert(LpInstallAt(LP_MONOINIT, (DWORD)(uintptr_t)slot, 0x12345678));
    assert(slot[0] == (DWORD)(uintptr_t)kLpStubs[LP_MONOINIT] && g_lpJmp[LP_MONOINIT] == (void*)(uintptr_t)0x12345678);
    g_lpJmp[LP_MONOINIT] = NULL;
    // startup block: process created, ts3native init, a load state; the first LoadWorld prints and restarts the block
    k.lpfOn = 1;
    LpfInit();
    assert(g_lpProcT && g_lpProcT < LpNow() && k.lpfMarks == 2 && g_lpm[0].id == 0xFF && g_lpm[0].leave == 0 && g_lpm[1].leave == 2);
    DWORD st[3] = {0, 0x2222, 0x40};  // st[1] = return slot, st[2] = the state id argument
    LpEnter(LP_STATE, &st[1]);
    assert(k.lpfMarks == 3 && g_lpm[2].id == LP_STATE && g_lpm[2].arg == 0x40 && t_lp.n == 1);
    assert(LpLeave(&st[1]) == 0x2222 && t_lp.n == 0 && k.lpfMarks == 3 && k.lpfSite[LP_STATE - LP_V59][0] == 1);  // no leave mark
    DWORD stk[16] = {};  // one array, so slot order is fixed: LoadWorld slot stk[13], deeper frames below it
    stk[13] = 0x1111;
    LpEnter(LP_LOADWORLD0, &stk[13]);
    assert(g_lpStartupDone == 1 && g_lpLoadNo == 1 && k.lpfMarks == 1 && g_lpm[0].id == LP_LOADWORLD0 && k.lpfStartupMs >= 0);
    assert(g_lpSimTid == GetCurrentThreadId() && g_lpSimH && g_lpm[0].simCpu >= 0);
    // Lot_Load: ecx from pushad (8 bytes below the slot) and the sequence number go to the frame
    stk[2] = 0x10AD, stk[4] = 0x3333;  // stk[2] = pushad ecx, stk[4] = return slot
    LpEnter(LP_LOTLOAD, &stk[4]);
    assert(k.lpfLots == 1 && t_lp.n == 2 && t_lp.f[1].arg == 0x10AD && t_lp.f[1].seq == 1);
    assert(LpLeave(&stk[4]) == 0x3333 && k.lpfSite[LP_LOTLOAD - LP_V59][0] == 1 && g_lpTop[0].seq == 1 && g_lpTop[0].lot == 0x10AD);
    // top 10: longest first, the shortest fall off (values 1..13 spread over 12 lots)
    memset(g_lpTop, 0, sizeof(g_lpTop));
    LONG all[12];
    for (LONG i = 1; i <= 12; i++) {
        LpFrame f = {};
        f.seq = i, f.arg = 0x100 + i;
        all[i - 1] = (i * 7919) % 13 + 1;
        LpfLotLeave(f, all[i - 1]);
    }
    for (int i = 1; i < 10; i++) assert(g_lpTop[i - 1].us >= g_lpTop[i].us && g_lpTop[i].us);
    int bigger = 0;  // the 10th kept value: exactly 9 others are larger (values are distinct)
    for (int i = 0; i < 12; i++) bigger += all[i] > g_lpTop[9].us;
    assert(bigger == 9 && g_lpTop[0].us == 13 && all[g_lpTop[0].seq - 1] == 13);
    // event 7 closes the load block (and opens the next one at event 7); the first frame after it is logged once
    LpEnter(LP_EV7, &stk[0]);
    assert(g_lpOpen == 0 && g_lpEv7T && k.lpfMarks == 1 && g_lpm[0].id == 0xFF && g_lpm[0].leave == 1);
    stk[6] = 0x4444;
    LpEnter(LP_FRAME, &stk[6]);
    assert(!g_lpEv7T && k.lpfFirstFrameMs >= 0 && stk[6] == 0x4444 && t_lp.n == 1);  // nothing timed, slot untouched
    k.lpfFirstFrameMs = -5;
    LpEnter(LP_FRAME, &stk[6]);
    assert(k.lpfFirstFrameMs == -5);
    assert(LpLeave(&stk[13]) == 0x1111 && t_lp.n == 0 && k.lpfMarks == 2);  // the LoadWorld leave marks the next block
    // a second LoadWorld: the between block is printed, the per-load rows and the top 10 restart
    stk[13] = 0x1111;
    LpEnter(LP_LOADWORLD1, &stk[13]);
    assert(g_lpLoadNo == 2 && k.lpfMarks == 1 && k.lpfLots == 0 && k.lpfSite[LP_LOTLOAD - LP_V59][0] == 0 && !g_lpTop[0].us);
    assert(LpLeave(&stk[13]) == 0x1111 && k.lpfMarks == 2);  // LoadWorld enter + leave
    k.lpfMarks = 0;
    // more than 64 marks: counted, not written
    for (int i = 0; i < 70; i++) LpMarkAdd(LP_POSTLOAD, 0, 0, LpNow());
    assert(k.lpfMarks == 64 && k.lpfMarkFull == 6);
    LpMarksFlush("selftest");
    assert(k.lpfMarks == 0 && k.lpfMarkFull == 0);
    // routing phase (docs/373): the floor-update frame takes the lot from the first stack arg and numbers the call
    static u8 lot[0x80];
    *(WORD*)(lot + 0x78) = 0x3A;
    DWORD fs[2] = {0x5555, (DWORD)(uintptr_t)lot};  // fs[0] = return slot, fs[1] = the pushed lot
    g_lpFloorN = 0;
    LpEnter(LP_FLOOR, &fs[0]);
    assert(t_lp.n == 1 && t_lp.f[0].arg == (DWORD)(uintptr_t)lot && t_lp.f[0].seq == 1);
    assert(LpLeave(&fs[0]) == 0x5555 && t_lp.n == 0);
    char s[256], want[128];
    LpFloorLine(s, sizeof(s), 3, (DWORD)(uintptr_t)lot, 894538);
    _snprintf_s(want, sizeof(want), _TRUNCATE, "loadroute floor 3: lot 0x%08lX version 0x3A, 894.538 ms", (DWORD)(uintptr_t)lot);
    assert(!strcmp(s, want));
    LpFloorLine(s, sizeof(s), 1, 0, 5);
    assert(!strcmp(s, "loadroute floor 1: lot 0x00000000 version ?, 0.005 ms"));
    // summary: water sites not ours = skipped; ours = summed ms; postload tail from the PostLoadInit and LoadWorld leave marks
    k.lpSite[LP_RTDATA][0][1] = 3574, k.lpSite[LP_FLOOR][0][0] = 13, k.lpSite[LP_FLOOR][0][1] = 3254538, k.lpSite[LP_FLOOR][0][2] = 893992;
    LpRouteLine("load 1", s, sizeof(s));
    assert(!strcmp(s, "loadroute load 1: R 3.574 ms, water grid skipped (sites owned by another section), floor update 13 calls "
                      "3254.538 ms max 893.992 ms, postload tail -1 ms"));
    const LONGLONG t0 = LpNow();
    LpMarkAdd(LP_POSTLOAD, 1, 0, t0);
    LpMarkAdd(LP_LOADWORLD0, 1, 0, t0 + g_qpf.QuadPart * 1076 / 1000 + g_qpf.QuadPart / 2000);  // + 0.5 ms: any QPC rate truncates to 1076
    g_lpJmp[LP_WATER1] = (void*)1, k.lpSite[LP_WATER1][0][0] = 1, k.lpSite[LP_WATER1][0][1] = 1068412;
    LpRouteLine("load 2", s, sizeof(s));
    assert(!strcmp(s, "loadroute load 2: R 3.574 ms, water grid 1068.412 ms (1 builds), floor update 13 calls 3254.538 ms max "
                      "893.992 ms, postload tail 1076 ms"));
    g_lpJmp[LP_WATER1] = NULL, k.lpfMarks = 0, g_lpFloorN = 0;
    g_lpOpen = 0, g_lpStartupDone = 0, g_lpLoadNo = 0, g_lpEv7T = 0, g_lpProcT = 0;
    if (g_lpSimH) CloseHandle(g_lpSimH), g_lpSimH = NULL, g_lpSimTid = 0;
    if (g_lpMainH) CloseHandle(g_lpMainH), g_lpMainH = NULL;
    memset(&k.lpReady, 0, sizeof(Ts3nCounters) - offsetof(Ts3nCounters, lpReady));
    printf("load phase profile: slot site, marks, blocks, lot top 10, first frame, routing phase ok\n");
}

// TestLoadProfile2 ([LoadProfile] phases 2, docs/371 "phases 2"): one fixture per phase. Window gate, LoadLots split (Lot_Load
// by return address, script time inside / between lots), mint transform parts + top 10, Sim outfit rows, post-load rows.
static char g_lp2Cap[4096];  // the loadphase lines of TestLoadProfile2 (Log writes nowhere in the selftest; the tap sees them)
static void Lp2Tap(const char* line) {
    if (strstr(line, "loadphase ") && strlen(g_lp2Cap) + strlen(line) + 2 < sizeof(g_lp2Cap)) strcat_s(g_lp2Cap, line), strcat_s(g_lp2Cap, "\n");
}
static void TestLoadProfile2() {
    Ts3nCounters& k = ts3native_counters;
    memset(&k.lpReady, 0, sizeof(Ts3nCounters) - offsetof(Ts3nCounters, lpReady));
    if (!g_qpf.QuadPart) QueryPerformanceFrequency(&g_qpf);
    k.lpfOn = 1;
    LpfInit();
    // gate: a phases 2 site outside a load window is not timed (no frame, return slot untouched)
    DWORD stk[32] = {};
    stk[20] = 0x5151;
    LpEnter(LP_OUTFIT, &stk[20]);
    assert(t_lp.n == 0 && stk[20] == 0x5151 && !g_lp2Row[LP_OUTFIT - LP_P2][0][0]);
    // phase 3 + mint outside: CAS-like outfit time before a load stays out; a transform before a load is "outside"
    g_ilpTimed = LpXformTimed;
    LpXformTimed((BYTE*)0x700, LpNow());
    assert(g_lp2Xf[0][0] == 1 && !k.lpf2XfN);
    // LoadWorld opens the window: rows and the outside transform part restart
    stk[30] = 0x1111;
    LpEnter(LP_LOADWORLD0, &stk[30]);
    assert(g_lpOpen && !g_lpPost && g_lp2Xf[0][0] == 0);
    // phase 1: LoadLots frame, a script bind between lots, then Lot_Load from the lot loop with a nested bind, then the world lot
    stk[28] = 0x2222;
    LpEnter(LP_LOADLOTS, &stk[28]);
    stk[26] = 0x3333;
    LpEnter(LP_BINDOBJ, &stk[26]);
    Sleep(2);
    assert(LpLeave(&stk[26]) == 0x3333 && k.lpf2ScrOutUs > 0 && !k.lpf2ScrLotUs && g_lp2Row[LP_BINDOBJ - LP_P2][0][0] == 1);
    const LONG outUs = k.lpf2ScrOutUs;
    stk[24] = LP_RET_LOTLOOP;
    LpEnter(LP_LOTLOAD, &stk[24]);
    stk[22] = 0x4444;
    LpEnter(LP_LOADSTACK, &stk[22]);
    stk[20] = 0x4545;
    LpEnter(LP_PROXY, &stk[20]);  // nested script frame: counted on its row, not again in the inside-lots sum
    Sleep(1);
    assert(LpLeave(&stk[20]) == 0x4545 && !k.lpf2ScrLotUs && g_lp2Row[LP_PROXY - LP_P2][0][0] == 1);
    assert(LpLeave(&stk[22]) == 0x4444 && k.lpf2ScrLotUs > 0 && k.lpf2ScrOutUs == outUs);
    // phase 3: an outfit build inside the window lands on its load row
    stk[20] = 0x4646;
    LpEnter(LP_OUTFIT, &stk[20]);
    assert(LpLeave(&stk[20]) == 0x4646 && g_lp2Row[LP_OUTFIT - LP_P2][0][0] == 1 && !g_lp2Row[LP_OUTFIT - LP_P2][1][0]);
    assert(LpLeave(&stk[24]) == LP_RET_LOTLOOP && k.lpf2LotN[0] == 1 && !k.lpf2LotN[1] && !k.lpf2LotN[2]);
    stk[24] = LP_RET_WORLDLOT;
    LpEnter(LP_LOTLOAD, &stk[24]);
    assert(LpLeave(&stk[24]) == LP_RET_WORLDLOT && k.lpf2LotN[1] == 1);
    stk[24] = 0x7777;  // any other caller
    LpEnter(LP_LOTLOAD, &stk[24]);
    assert(LpLeave(&stk[24]) == 0x7777 && k.lpf2LotN[2] == 1 && k.lpfLots == 3);
    // a direct LoadLots call site row
    stk[24] = 0x8888;
    LpEnter(LP_LL4, &stk[24]);
    assert(LpLeave(&stk[24]) == 0x8888 && g_lp2Row[LP_LL4 - LP_P2][0][0] == 1);
    assert(LpLeave(&stk[28]) == 0x2222 && k.lpSite[LP_LOADLOTS][0][0] == 1);
    // phase 2: transforms in the window go to the load part, top 10 longest first
    for (LONG i = 1; i <= 12; i++) LpXformTimed((BYTE*)(uintptr_t)(0x1000 + i), LpNow() - (LONGLONG)((i * 7) % 13 + 1) * g_qpf.QuadPart / 1000);
    assert(g_lp2Xf[1][0] == 12 && k.lpf2XfN == 12 && !g_lp2Xf[2][0] && !g_lp2Xf[0][0]);
    for (int i = 1; i < 10; i++) assert(g_lpXfTop[i - 1].us >= g_lpXfTop[i].us && g_lpXfTop[i].rm);
    assert(g_lpXfTop[0].us >= 12000 && k.lpf2XfMaxUs == g_lpXfTop[0].us);
    // phase 4: EndLoadObjects leave switches the rows to post-load; per-object startup and transforms go there
    stk[24] = 0x9999;
    LpEnter(LP_ENDLOAD, &stk[24]);
    assert(LpLeave(&stk[24]) == 0x9999 && g_lpPost == 1);
    stk[24] = 0xAAAA;
    LpEnter(LP_OBJSTART, &stk[24]);
    assert(LpLeave(&stk[24]) == 0xAAAA && g_lp2Row[LP_OBJSTART - LP_P2][1][0] == 1 && !g_lp2Row[LP_OBJSTART - LP_P2][0][0]);
    LpXformTimed((BYTE*)0x2000, LpNow());
    assert(g_lp2Xf[2][0] == 1 && g_lp2Xf[1][0] == 12);
    // event 7 prints (no crash with fake method pointers: the name reads as "?") and closes the window
    k.lpf2XfOn = 1;
    g_lp2Cap[0] = 0, g_logTap = Lp2Tap;
    LpEnter(LP_EV7, &stk[0]);
    g_logTap = NULL;
    assert(!g_lpOpen);
    // the line formats load-profile-collect.ts parses (its fixture holds the same shapes)
    assert(strstr(g_lp2Cap, "loadphase load 1 site2 ScriptHost BindLoadedObject (slot +0xF0): load 1 calls, "));
    assert(strstr(g_lp2Cap, "loadphase load 1 site2 ScriptHost object startup 0xD7FE80 (CreateLogic/PostLoad): load 0 calls, 0 ms, max 0.000 ms; post 1 calls, "));
    assert(strstr(g_lp2Cap, "loadphase load 1 loadlots split: LoadLots ") && strstr(g_lp2Cap, " ms (1) + world lot ") && strstr(g_lp2Cap, "; script inside lots "));
    assert(strstr(g_lp2Cap, "loadphase load 1 mint: load 12 transforms, ") && strstr(g_lp2Cap, "; post 1 transforms, "));
    assert(strstr(g_lp2Cap, "loadphase load 1 mint top 1: 1") && strstr(g_lp2Cap, " ms ?\n") &&!strstr(g_lp2Cap, "mint top 11:"));
    if (GetEnvironmentVariableA("TS3N_LPF2_PRINT", NULL, 0)) printf("%s", g_lp2Cap);
    stk[20] = 0xBBBB;
    LpEnter(LP_OBJSTART, &stk[20]);  // after the window: not timed
    assert(stk[20] == 0xBBBB && g_lp2Row[LP_OBJSTART - LP_P2][1][0] == 1);
    assert(LpLeave(&stk[30]) == 0x1111 && t_lp.n == 0);
    // the next LoadWorld restarts every phases 2 row
    stk[30] = 0x1111;
    LpEnter(LP_LOADWORLD1, &stk[30]);
    assert(!g_lpPost && !g_lp2Row[LP_OBJSTART - LP_P2][1][0] && !k.lpf2LotN[0] && !k.lpf2XfN && !g_lpXfTop[0].rm && !g_lp2Xf[1][0]);
    assert(LpLeave(&stk[30]) == 0x1111);
    g_ilpTimed = NULL;
    g_lpOpen = 0, g_lpPost = 0, g_lpStartupDone = 0, g_lpLoadNo = 0, g_lpEv7T = 0, g_lpProcT = 0;
    if (g_lpSimH) CloseHandle(g_lpSimH), g_lpSimH = NULL, g_lpSimTid = 0;
    if (g_lpMainH) CloseHandle(g_lpMainH), g_lpMainH = NULL;
    memset(&k.lpReady, 0, sizeof(Ts3nCounters) - offsetof(Ts3nCounters, lpReady));
    printf("load phase profile 2: window gate, LoadLots split, mint parts + top 10, outfit rows, post-load rows ok\n");
}
