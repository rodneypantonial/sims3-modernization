// The PwNat icalls (clouded-pw-ic.inl) over fakes of the frame they call.
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
typedef unsigned char u8;
typedef uint64_t ClU64;
static ClU64 ClU(DWORD lo, DWORD hi) { return (ClU64)hi << 32 | lo; }
enum { kPwNatState = -1, kPwNatLot = -2, kPwNatFault = -19 };
struct PwNat { int phase; };
struct PwNatOps { int x; };
static PwNatOps g_pwOps;
static DWORD g_tid, *g_tidP;
#define PW_SIM_TID g_tidP
static bool g_clLive, g_open, g_fault;
static int g_calls, g_openRc, g_stepRc, g_aborts;
static uint64_t g_seen; static uint32_t g_n, g_budget; static const uint64_t* g_ids;
static void boom() { if (g_fault) *(volatile int*)0 = 0; }
static int PwNatTaskCtx(const uint64_t* ids, uint32_t n) { g_calls++; boom(); g_seen = n ? ids[n - 1] : 0, g_n = n; return 3; }
static int PwNatOpen(ClU64 id) { g_calls++; boom(); g_seen = id; if (!g_openRc) g_open = true; return g_openRc; }
static bool PwNatOpenNow() { return g_open; }
static int PwNatStart(PwNat* t, const PwNatOps*, const uint64_t* ids, uint32_t n) { g_calls++; boom(); g_ids = ids, g_n = n; return t->phase = g_stepRc; }
static int PwNatStep(PwNat* t, uint32_t us) { g_calls++; boom(); g_budget = us; return t->phase == 1 ? 1 : kPwNatState; }
static void PwNatAbort() { g_aborts++; g_open = false; }
#include "clouded-pw-ic.inl"
static int g_bad;
#define CHECK(c) do { if (!(c)) printf("FAIL line %d: %s\n", __LINE__, #c), g_bad = 1; } while (0)
struct Arr { uint32_t head[2], len, pad; uint64_t v[3]; };
static void reset() { g_tid = GetCurrentThreadId(), g_tidP = &g_tid, g_clLive = true, g_open = g_fault = false, g_calls = g_aborts = g_openRc = 0, g_stepRc = 1; memset(&g_pwIcNat, 0, sizeof g_pwIcNat); }
int main() {
    Arr a = {{0, 0}, 3, 0, {1, 2, 0x500000007ull}};
    reset(); CHECK(ClIcPwTaskCtx(&a) == 3 && g_n == 3 && g_seen == 0x500000007ull);
    reset(); CHECK(ClIcPwTaskCtx(NULL) == -1 && !g_calls);
    reset(); CHECK(ClIcPwTaskCtx((const void*)16) == -1);  // unreadable array
    reset(); g_fault = true; CHECK(ClIcPwTaskCtx(&a) == -1);
    reset(); CHECK(ClIcPwOpen(7, 5) == 0 && g_seen == 0x500000007ull);
    reset(); g_openRc = -10; CHECK(ClIcPwOpen(7, 5) == -10);  // a missing row
    reset(); g_fault = true; CHECK(ClIcPwOpen(7, 5) == kPwNatFault);
    reset(); CHECK(ClIcPwStart(&a) == kPwNatState && ClIcPwSlice(100) == kPwNatState && !g_calls);  // nothing open
    reset(); ClIcPwOpen(1, 0); CHECK(ClIcPwStart(&a) == 0 && g_n == 3 && g_ids != a.v && g_ids[2] == a.v[2]);
    CHECK(ClIcPwSlice(100) == 1 && g_budget == 100);
    CHECK(ClIcPwSlice(-5) == 1 && g_budget == 0);
    CHECK(ClIcPwSlice(1ll << 40) == 1 && g_budget == 1000000);
    g_open = false; ClIcPwOpen(2, 0); CHECK(ClIcPwSlice(100) == kPwNatState);  // the next open starts clean
    ClIcPwStart(&a); ClIcPwAbort(); g_open = true; CHECK(g_aborts == 1 && ClIcPwSlice(100) == kPwNatState);
    reset(); ClIcPwOpen(1, 0); g_stepRc = -6; CHECK(ClIcPwStart(&a) == -6);
    reset(); ClIcPwOpen(1, 0); CHECK(ClIcPwStart(NULL) == kPwNatState);
    { Arr e = a; e.len = 0; CHECK(ClIcPwStart(&e) == kPwNatLot); e.len = PW_IC_IDS + 1; CHECK(ClIcPwStart(&e) == kPwNatLot); }
    reset(); ClIcPwOpen(1, 0); g_fault = true; CHECK(ClIcPwStart(&a) == kPwNatFault && ClIcPwSlice(1) == kPwNatFault);
    for (int why = 0; why < 3; why++) {  // off the sim thread, no thread row, clouding not live: unknown, nothing called
        reset(); g_open = true; g_pwIcNat.phase = 1;
        if (why == 0) g_tid++; else if (why == 1) g_tidP = NULL; else g_clLive = false;
        CHECK(ClIcPwTaskCtx(&a) == -1 && ClIcPwOpen(1, 0) == -1 && ClIcPwStart(&a) == kPwNatState && ClIcPwSlice(1) == kPwNatState && !g_calls);
        ClIcPwAbort(); CHECK(g_pwIcNat.phase == 1 && g_aborts == (why == 2 ? 0 : 1));
    }
    printf("pwic: %s\n", g_bad ? "FAIL" : "ok");
    return g_bad;
}
