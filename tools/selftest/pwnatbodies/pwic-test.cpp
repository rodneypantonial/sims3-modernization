// The PwNat icalls (clouded-pw-ic.inl) over fakes of the frame they call.
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
typedef unsigned char u8;
typedef uint64_t ClU64;
static ClU64 ClU(DWORD lo, DWORD hi) { return (ClU64)hi << 32 | lo; }
enum { kPwNatState = -1, kPwNatLot = -2, kPwNatFault = -19, kPwNatPack = -28 };
struct PwNat { int phase; };
struct PwNatOps { int x; };
// fake session and pack slot: stage as PwNatSeal's, the job ends when the test says so
static const int PW_SCRIPT_CHUNK = 4;
static struct { int stage; } g_pwSess;
static int g_scriptGot, g_meta, g_metaOk, g_posted, g_cancels, g_job, g_slot, g_rows, g_rowOk, g_sealRc, g_doorByte;
static bool PwPackScript(uint32_t, const u8*, int n, int) { g_scriptGot += n; return true; }
static bool PwNatMetaPut(uint32_t, const u8* doors, DWORD, DWORD) { g_meta++; g_doorByte = doors ? doors[0] : -1; return g_metaOk != 0; }
static int PwNatSeal(PwNat*) {
    if (g_sealRc < 0) return g_sealRc;
    if (g_pwSess.stage < 2) return g_pwSess.stage++, 1;
    if (g_pwSess.stage == 2) return g_pwSess.stage = 3, g_posted++, g_slot = 1, 1;
    if (!g_job) return 1;
    return g_job < 0 ? g_job : (g_pwSess.stage = 0, 0);
}
static int PwPackPoll(uint32_t, uint32_t*, uint32_t* bytes) { return g_slot ? (*bytes = 77, 1) : -1; }
static void PwPackCancel(uint32_t) { g_cancels++, g_slot = 0; }
static bool PwNatRowPut(uint32_t, ClU64) { if (!g_rowOk) return false; g_rows++; return true; }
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
static void PwNatAbort() { g_aborts++; g_open = false; g_pwSess.stage = 0; }
#include "clouded-pw-ic.inl"
static int g_bad;
#define CHECK(c) do { if (!(c)) printf("FAIL line %d: %s\n", __LINE__, #c), g_bad = 1; } while (0)
struct Arr { uint32_t head[2], len, pad; uint64_t v[3]; };
static void reset() { g_tid = GetCurrentThreadId(), g_tidP = &g_tid, g_clLive = true, g_open = g_fault = false, g_calls = g_aborts = g_openRc = 0, g_stepRc = 1; memset(&g_pwIcNat, 0, sizeof g_pwIcNat); g_pwIcTake = g_pwIcDone = 0, g_pwSess.stage = g_scriptGot = g_meta = g_posted = g_cancels = g_job = g_slot = g_rows = g_sealRc = 0, g_metaOk = g_rowOk = 1; }
struct Bytes { uint32_t head[2], len, pad; u8 v[24]; };
static Bytes g_script = {{0, 0}, 10, 0, {1}}, g_doors = {{0, 0}, 24, 0, {5}};
static int hand(int take) { return ClIcPwHand(take, &g_script, &g_doors, 3, 9); }
// to: 0 handed, 1 sealed, 2 posted, 3 page in place
static void upTo(int to) {
    int b;
    reset(); ClIcPwOpen(1, 0); CHECK(hand(4) == 1);
    if (to > 0) CHECK(ClIcPwSeal(4) == 1 && ClIcPwSeal(4) == 0);
    if (to > 1) CHECK(ClIcPwPost(4) == 1);
    if (to > 2) { g_job = 1; CHECK(ClIcPwPoll(4, &b) == 1 && b == 77); }
}
static void order() {
    int b;
    upTo(0); CHECK(g_scriptGot == 10 && g_meta == 1 && g_doorByte == 5 && hand(4) == 0 && hand(5) == 0 && g_meta == 1);
    CHECK(ClIcPwPost(4) == 0 && ClIcPwPoll(4, &b) < 0 && ClIcPwRow(4, 1, 0) == 0 && !g_posted);
    CHECK(ClIcPwSeal(5) < 0 && g_pwSess.stage == 0);
    upTo(1); CHECK(ClIcPwSeal(4) == 0 && !g_posted);  // a second seal is harmless
    CHECK(ClIcPwPoll(4, &b) < 0 && ClIcPwRow(4, 1, 0) == 0 && !g_posted && ClIcPwPost(5) == 0);
    upTo(2); CHECK(ClIcPwPost(4) == 0 && g_posted == 1 && ClIcPwPoll(4, &b) == 0 && ClIcPwRow(4, 1, 0) == 0 && !g_rows);
    upTo(3); CHECK(ClIcPwPoll(4, &b) == 1 && ClIcPwRow(5, 1, 0) == 0 && ClIcPwRow(4, 1, 0) == 1 && ClIcPwRow(4, 1, 0) == 0 && g_rows == 1);
    upTo(3); g_rowOk = 0; CHECK(ClIcPwRow(4, 1, 0) == 0); ClIcPwCancel(4); CHECK(!g_slot && !g_rows);
    for (int at = 0; at <= 3; at++) {  // cancel, and abort, in every state: twice is harmless, nothing goes on
        upTo(at); ClIcPwCancel(4); ClIcPwCancel(4); CHECK(g_pwSess.stage == 0 && g_aborts == 1); ClIcPwAbort();
        g_job = 1;  // the worker ends after the cancel
        CHECK(g_pwSess.stage == 0 && !g_slot && g_cancels == 2 && ClIcPwSeal(4) < 0 && ClIcPwPost(4) == 0 && ClIcPwPoll(4, &b) < 0 && ClIcPwRow(4, 1, 0) == 0 && !g_rows);
        upTo(at); ClIcPwAbort(); CHECK(ClIcPwSeal(4) < 0 && ClIcPwRow(4, 1, 0) == 0);
    }
    upTo(2); g_job = -28; CHECK(ClIcPwPoll(4, &b) == -28 && ClIcPwRow(4, 1, 0) == 0);
    upTo(0); g_sealRc = -6; CHECK(ClIcPwSeal(4) == -6 && !g_posted);
    reset(); ClIcPwOpen(1, 0); g_metaOk = 0; CHECK(hand(4) == 0 && g_aborts == 1);
    reset(); ClIcPwOpen(1, 0); { Bytes d = g_doors; d.len = 16; CHECK(ClIcPwHand(4, &g_script, &d, 3, 9) == 0 && !g_meta); }
    reset(); ClIcPwOpen(1, 0); CHECK(ClIcPwHand(4, &g_script, NULL, 3, 9) == 1 && g_doorByte == -1);
}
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
    order();
    printf("pwic: %s\n", g_bad ? "FAIL" : "ok");
    return g_bad;
}
