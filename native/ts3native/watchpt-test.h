// [Watchpoint] (watchpt.cpp, docs/157 §8): selftest. Included by selftest.cpp. A test thread arms DR on its own local,
// writes it (caught), reads it (not caught: write-only), lets the main thread write it (caught: every thread is armed),
// disarms and writes again (not caught).
static volatile DWORD* g_wpTv;
static HANDLE g_wpEvArmed, g_wpEvMain;
static int g_wpTSlot = -1;

static DWORD WINAPI WpTestProc(LPVOID) {
    volatile DWORD v = 0;
    g_wpTv = &v;
    const int s = g_wpTSlot = WpArm((const void*)&v, 4, true);
    assert(s >= 0);
    const LONG h0 = g_wpHits[s];
    const DWORD r = v;  // a read: no hit
    assert(r == 0 && g_wpHits[s] == h0);
    v = 1;
    assert(g_wpHits[s] == h0 + 1 && g_wpLastEip[s] != 0);
    SetEvent(g_wpEvArmed);
    WaitForSingleObject(g_wpEvMain, INFINITE);  // the main thread wrote v = 2
    assert(v == 2 && g_wpHits[s] == h0 + 2);
    WpDisarm(s);
    v = 3;
    assert(g_wpHits[s] == h0 + 2);
    return 0;
}

static void TestWatchpoint() {
    assert(WpArm((const void*)&g_wpHits[0], 4, true) == -1);  // off: no handler, nothing armed
    WpInstall();
    DWORD d[2] = {};
    assert(WpArm((const u8*)d + 1, 4, true) == -1 && WpArm(d, 3, true) == -1);  // unaligned, bad length
    g_wpEvArmed = CreateEventW(NULL, FALSE, FALSE, NULL), g_wpEvMain = CreateEventW(NULL, FALSE, FALSE, NULL);
    HANDLE t = CreateThread(NULL, 0, WpTestProc, NULL, 0, NULL);
    assert(t && WaitForSingleObject(g_wpEvArmed, 10000) == WAIT_OBJECT_0);
    *g_wpTv = 2;  // another thread's write is caught too
    assert(g_wpHits[g_wpTSlot] >= 2);
    SetEvent(g_wpEvMain);
    assert(WaitForSingleObject(t, 10000) == WAIT_OBJECT_0);
    DWORD code = 1;
    GetExitCodeThread(t, &code);
    assert(code == 0 && !g_wp[g_wpTSlot].addr);
    CloseHandle(t), CloseHandle(g_wpEvArmed), CloseHandle(g_wpEvMain);
    WpUninstall();
    printf("watchpoint: %ld hits on the test local (write-only DR%d, 2 threads), 0 after disarm, %ld thread(s) not set\n",
           g_wpHits[g_wpTSlot], g_wpTSlot, g_wpSetFail);
}
