// The page writer's native frame on a made-up lot, against a straight-line writer in EA's order.
#include <windows.h>
#include <stdint.h>
#include <emmintrin.h>
#include <stdio.h>
#include <string.h>
#include <stdarg.h>
#include <string>
#include <vector>
#define TS3A(a) (a)
#define TS3A_PICK(steam, ea, retail) (steam)
typedef uint8_t u8;
static std::string g_log;
static void Log(const char* f, ...) { char b[1024]; va_list v; va_start(v, f), vsnprintf(b, sizeof b, f, v), va_end(v); g_log += b, g_log += '\n'; }
static HANDLE g_coThread = (HANDLE)1;
static volatile LONG g_coPruneLeft;
#include "pwnative-deps.inl"  // cut out of the real sources by run.ts: package reader, unpacker, page header, held file moves
enum { CO_PACK = 5 };
static CoJob* g_job;
static void CoPost(CoJob* j) { g_job = j; }  // the worker runs when the test says so
static ClLot g_clSet[1];  // clouded.cpp's rows: the shadow open reads the seal of EA's
static int g_clSetN;
#include "clouded-pw-pack.inl"
#include "clouded-pw-native.inl"
#include "clouded-pw-seal.inl"
static int g_bad;
#define CHECK(c) do { if (!(c)) g_bad++, printf("FAIL line %d: %s\n", __LINE__, #c); } while (0)
struct Game {
    std::vector<uint8_t> b; uint32_t pos = 0, count = 5, clock = 0; bool ok = true, flag = false;
    int sim = -1, refuse = -1, lose = -1, gone = -1, fault = -1, unsafe = 0, calls = 0; bool noSect = false, noHand = false, badEnd = false, noPersist = false; uint32_t persistAt = 0;
};
static uint64_t g_ids[5] = {0x1111222233334444ull, 7, 0xFFFFFFFF00000001ull, 9, 12};
#define G ((Game*)g)
static bool Wr(void* g, const void* p, uint32_t n) {
    if (G->pos + n > G->b.size()) G->b.resize(G->pos + n);
    memcpy(&G->b[G->pos], p, n), G->pos += n;
    return true;
}
static bool Rep(void* g, uint8_t v, int n) { while (n--) Wr(g, &v, 1); return true; }
static bool Rec(void* g, void* o) {
    const int i = (int)(uintptr_t)o - 1;
    G->calls++, G->unsafe += !G->flag, G->clock += 10;
    if (i == G->fault) RaiseException(0xE0000001, 0, 0, NULL);
    Rep(g, (uint8_t)(0xA0 + i), i == G->refuse ? 3 : 20 + i);  // a refused record leaves a part behind
    if (i == G->lose) G->ok = false;
    return i != G->refuse;
}
static PwNatOps Ops(Game* g) {
    PwNatOps o = {g, [](void* g) { return Rep(g, 0x14, 33); }, [](void* g) { G->persistAt = G->pos; return !G->noPersist; }, [](void* g) { return G->pos; },
        [](void* g, uint32_t p) { return p <= G->b.size() ? (G->pos = p, true) : false; }, Wr, [](void* g) { return G->count; },
        [](void* g, uint64_t id) -> void* { for (int i = 0; i < 5; i++) if (g_ids[i] == id && i != G->gone) return (void*)(uintptr_t)(i + 1); return NULL; },
        Rec, [](void* g) { return G->ok; }, [](void* g) { G->unsafe += G->flag; Rep(g, 0x51, 17); if (G->badEnd) G->ok = false; return !G->noSect; },
        [](void* g) { G->unsafe += G->flag; Rep(g, 0x4A, 29); return !G->noHand; }, [](void* g, bool on) { G->flag = on; }, [](void* g) { return G->clock; },
        [](void* g, void* o) { return (uint32_t)((int)(uintptr_t)o - 1 == G->sim); }};
    return o;
}
static std::vector<uint8_t> Want(int refuse) {
    Game w; void* g = &w; uint32_t rec = 0, n = 0;
    for (int i = 0; i < 5; i++) if (i != refuse) rec += 8 + 20 + i, n++;
    const uint32_t start = 33 + 20 + rec + 17, f[5] = {start, 29, 0xFFFFFFFF, 4 + rec, n};
    Rep(g, 0x14, 33), Wr(g, f, 20);
    for (int i = 0; i < 5; i++) if (i != refuse) Wr(g, &g_ids[i], 8), Rep(g, (uint8_t)(0xA0 + i), 20 + i);
    Rep(g, 0x51, 17), Rep(g, 0x4A, 29);
    return w.b;
}
static int Run(Game* g, PwNat* t, uint32_t budget, int* steps) {
    PwNatOps o = Ops(g);
    int r = PwNatStart(t, &o, g_ids, 5);
    for (*steps = 0; r == kPwNatMore && *steps < 50; ++*steps) r = PwNatStep(t, budget);
    if (r) return r;
    r = PwNatFinish(t);
    return r == kPwNatMore ? PwNatFinish(t) : r;
}
static int Fault(PwNat* t) { __try { return PwNatStep(t, 1000); } __except (EXCEPTION_EXECUTE_HANDLER) { return 77; } }
static void Ends(int want, void (*set)(Game*)) {
    Game g; PwNat t; int s; set(&g);
    CHECK(Run(&g, &t, 0, &s) == want); CHECK(!g.flag);
    const int calls = g.calls;
    CHECK(PwNatStep(&t, 0) == want && PwNatFinish(&t) == want && g.calls == calls);  // an ended take stays ended
}
static void Tasks() {
    static uint8_t host[0x1000];
    uint32_t at = (uint32_t)(uintptr_t)host, node[3][5] = {}, *bucket[4] = {};
    const uint64_t ids[3] = {0x500000001ull, 0x600000004ull, 0x700000002ull};  // the first two share bucket 1 of 3
    g_pwHostPP = &at;
    CHECK(PwNatTaskCtx(ids, 3) == -1);  // no map yet
    *(uint32_t***)(host + 0xB84) = bucket, *(uint32_t*)(host + 0xB88) = 3;
    CHECK(PwNatTaskCtx(ids, 3) == 0);
    for (int i = 0; i < 2; i++) memcpy(node[i], &ids[i], 8);
    bucket[1] = node[0], node[0][4] = (uint32_t)(uintptr_t)node[1];
    CHECK(PwNatTaskCtx(ids, 3) == 2 && PwNatTaskCtx(ids + 1, 1) == 1 && PwNatTaskCtx(ids + 2, 1) == 0);
    const uint64_t other = 0x900000001ull;  // same low half only
    CHECK(PwNatTaskCtx(&other, 1) == 0);
    node[1][4] = (uint32_t)(uintptr_t)node[0];
    CHECK(PwNatTaskCtx(&other, 1) == -1);  // a ring
    bucket[1] = (uint32_t*)(uintptr_t)16;
    CHECK(PwNatTaskCtx(ids, 3) == -1);  // unreadable
    CHECK(PwNatTaskCtx(NULL, 3) == -1 && PwNatTaskCtx(ids, 0) == -1);
    at = 0; CHECK(PwNatTaskCtx(ids, 3) == -1);
    g_pwHostPP = NULL; CHECK(PwNatTaskCtx(ids, 3) == -1);
}
// The session around the frame, on fake EA calls. log: opened steps as 'A'+i, closed as 'a'+i.
struct Ea {
 bool needScript = false; int cancels = 0;
    char log[64] = {}; int len = 0, fail = -1, boom = -1, closeBoom = -1;
    bool busy = false, script = false, left = false, noBegin = false, stuck = false, noFinish = false, noCommit = false, lost = false, endBoom = false, secEnds = false;
    Game* game = NULL; int ends = 0, notes = 0; uint32_t noteUs = 0, slow = 0; std::string longs;  // slow: each EA part of the seal takes this long
};
static Ea* E;
static void Say(char c) { if (E->len < 63) E->log[E->len++] = c; }
template <int I> static bool EaOpen(void*, uint32_t, uint64_t) {
    if (I == E->boom) RaiseException(0xE0000002, 0, 0, NULL);
    if (I == E->fail) return false;
    return Say((char)('A' + I)), true;
}
template <int I> static void EaClose(void*) {
    Say((char)('a' + I));
    if (I == kPwOpenScript) E->script = false;
    if (I == E->closeBoom) RaiseException(0xE0000003, 0, 0, NULL);
}
#define STEP(i) {EaOpen<i>, EaClose<i>}
static const uint32_t g_rows[3] = {1, 2, 3}, g_noRow[3] = {1, 0, 3};
static PwNatEa Fake(const uint32_t* rows) {
    PwNatEa e = {NULL, rows, 3, [](void*) { return E->busy; }, {STEP(0), STEP(1), STEP(2), STEP(3), STEP(4), STEP(5)},
        [](void*) { return E->script; },
        [](void*) { Say('S'), E->script = !E->noBegin; },
        [](void*) { const bool was = E->left; E->left = false; return was; },
        [](void*) { E->ends++, E->game->clock += 7, Say('!'); if (E->endBoom) RaiseException(0xE0000004, 0, 0, NULL); E->script = E->stuck; },
        [](void*) { return Say('F'), E->game->clock += E->slow, !E->noFinish; }, [](void*) { return Say('M'), E->game->clock += E->slow, !E->noCommit; }, [](void*) { return E->game->clock += E->slow, !E->lost; },
        [](void*, const char* what, uint32_t us) { if (!strcmp(what, "script-end")) E->notes++, E->noteUs = us; else E->longs += what, E->longs += ' '; }, [](void*) { Say('X'); },
        [](void*, uint32_t, uint8_t* p, uint32_t) { Say('P'); const bool no = E->needScript && !p; free(p); return no ? (int)kPwNatNoScript : 1; },
        [](void*, uint32_t) { Say('p'); return 0; }, [](void*, uint32_t) { E->cancels++; }};
    return e;
}
static const char* kAll = "ABCDEF";
static bool Log_(const char* want) { return !strcmp(E->log, want); }
static int SealAll(PwNatSess* s, PwNat* t) {
    int rc = kPwNatMore;
    for (int i = 0; rc == kPwNatMore && i < 9; i++) rc = PwNatSeal(s, t);
    return rc;
}
// opens, records every object, seals
static int Seal(Ea* ea, Game* g, PwNatSess* s, PwNat* t, bool secEnds = false) {
    E = ea, ea->game = g, ea->secEnds = secEnds;
    const PwNatEa e = Fake(g_rows);
    CHECK(PwNatOpen(s, &e, 1, 2) == 0);
    PwNatOps o = Ops(g);
    if (secEnds) o.sections = [](void* g) { Rep(g, 0x51, 17), G->clock += 300, E->script = false; return true; };
    PwNatStart(t, &o, g_ids, 5);
    while (PwNatStep(t, 0) == kPwNatMore) {}
    return SealAll(s, t);
}
static void Sessions() {
    for (int i = 0; i < kPwSteps; i++)
        for (int how = 0; how < 2; how++) {  // the step says no, or faults
            Ea ea; PwNatSess s = {}; E = &ea, (how ? ea.boom : ea.fail) = i;
            const PwNatEa e = Fake(g_rows);
            CHECK(PwNatOpen(&s, &e, 1, 2) == (how ? kPwNatFault : kPwNatOpenBase - i));
            char want[32] = {}; int n = 0;
            for (int k = 0; k < i; k++) want[n++] = (char)('A' + k);
            for (int k = i - 1; k >= 0; k--) want[n++] = (char)('a' + k);
            CHECK(Log_(want) && !s.depth && !ea.script);
        }
    { Ea ea; PwNatSess s = {}; E = &ea; const PwNatEa e = Fake(g_noRow); CHECK(PwNatOpen(&s, &e, 1, 2) == kPwNatRow && !ea.len); }
    { Ea ea; PwNatSess s = {}; E = &ea, ea.busy = true; const PwNatEa e = Fake(g_rows); CHECK(PwNatOpen(&s, &e, 1, 2) == kPwNatBusy && !ea.len); }
    { Ea ea; PwNatSess s = {}; E = &ea; PwNatClose(&s); CHECK(!ea.len);  // never opened
      const PwNatEa e = Fake(g_rows); CHECK(PwNatOpen(&s, &e, 1, 2) == 0 && Log_(kAll) && s.depth == kPwSteps);
      CHECK(PwNatOpen(&s, &e, 1, 2) == kPwNatBusy && Log_(kAll));
      PwNatClose(&s); PwNatClose(&s); CHECK(Log_("ABCDEFfedcba")); }
    { Ea ea; PwNatSess s = {}; E = &ea, ea.closeBoom = 3; const PwNatEa e = Fake(g_rows); PwNatOpen(&s, &e, 1, 2); PwNatClose(&s); PwNatClose(&s);
      CHECK(Log_("ABCDEFfedcba") && !s.depth); }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; E = &ea; const PwNatEa e = Fake(g_rows); PwNatOpen(&s, &e, 1, 2);  // cancel in the middle
      PwNatOps o = Ops(&g); PwNatStart(&t, &o, g_ids, 5); PwNatStep(&t, 0);
      CHECK(PwNatSeal(&s, &t) == kPwNatState && s.depth == kPwSteps);
      PwNatClose(&s); CHECK(Log_("ABCDEFfedcba") && !g.flag && !ea.ends && !ea.notes); }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; CHECK(Seal(&ea, &g, &s, &t) == 0);
      CHECK(Log_("ABCDEFS!FfedcbMPpX") && !s.depth && !s.stage && g.b == Want(-1));
      CHECK(ea.ends == 1 && ea.notes == 1 && ea.noteUs == 7);
      PwNatClose(&s); CHECK(Log_("ABCDEFS!FfedcbMPpX") && !ea.cancels); }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; CHECK(Seal(&ea, &g, &s, &t, true) == 0);  // EA's section writer ended it
      CHECK(!ea.ends && ea.notes == 1 && ea.noteUs == 300 && Log_("ABCDEFSFfedcbMPpX")); }
    const struct { void (*set)(Ea*, Game*); int rc; const char* log; int notes; } bad[] = {
        {[](Ea*, Game* g) { g->noSect = true; }, kPwNatTail, "ABCDEFSfedcba", 0},  // close ends the script session
        {[](Ea* e, Game*) { e->stuck = true; }, kPwNatScript, "ABCDEFS!fedcba", 1},
        {[](Ea* e, Game*) { e->endBoom = true; }, kPwNatFault, "ABCDEFS!fedcba", 0},
        {[](Ea* e, Game*) { e->noFinish = true; }, kPwNatStream, "ABCDEFS!Ffedcba", 1},
        {[](Ea* e, Game*) { e->noCommit = true; }, kPwNatStream, "ABCDEFS!FfedcbMa", 1},
        {[](Ea* e, Game*) { e->lost = true; }, kPwNatCount, "ABCDEFS!FfedcbMa", 1},
        {[](Ea* e, Game*) { e->noBegin = true; }, kPwNatScript, "ABCDEFSfedcba", 0},
        {[](Ea* e, Game*) { e->left = true; }, kPwNatScript, "ABCDEFS!fedcba", 1},
    };
    for (const auto& c : bad) {
        Ea ea; Game g; PwNatSess s = {}; PwNat t; c.set(&ea, &g);
        CHECK(Seal(&ea, &g, &s, &t) == c.rc && Log_(c.log) && !s.depth && t.phase == c.rc);
        CHECK(ea.notes == c.notes);
        const PwNatEa again = Fake(g_rows);
        const bool off = c.rc == kPwNatScript || c.rc == kPwNatFault;
        CHECK(PwNatOpen(&s, &again, 1, 2) == (off ? kPwNatOff : 0));
    }
}
// the script chunks of a take: 256 KB each, the first one fixes take and total
static uint8_t g_chunk[(1 << 18) + 1];
static void Chunks() {
    const int K = 1 << 18;
    for (int i = 0; i <= K; i++) g_chunk[i] = (uint8_t)(i * 7 + (i >> 18));  // the byte at 256 KB differs from the first
    const PwNatEa e = Fake(g_rows);
    { Ea ea; PwNatSess s = {}; E = &ea; uint32_t len = 0; s.ea = e; CHECK(!PwPackScript(&s, 1, g_chunk, 4, 4) && !ea.len);  // no session
      CHECK(PwNatOpen(&s, &e, 1, 2) == 0 && PwPackScript(&s, 1, g_chunk, K, K) && !PwNatTakeScript(&s, &len));  // not sealed yet
      s.sealed = true; uint8_t* p = PwNatTakeScript(&s, &len);
      CHECK(p && len == (uint32_t)K && !memcmp(p, g_chunk, K) && !PwNatTakeScript(&s, &len)); free(p); PwNatClose(&s); }
    { Ea ea; PwNatSess s = {}; E = &ea; PwNatOpen(&s, &e, 1, 2); uint32_t len = 0;
      CHECK(PwPackScript(&s, 1, g_chunk, K, K + 1) && s.got == (uint32_t)K); s.sealed = true; CHECK(!PwNatTakeScript(&s, &len)); s.sealed = false;  // partial
      CHECK(PwPackScript(&s, 1, g_chunk + K, 1, K + 1) && s.got == (uint32_t)K + 1 && !memcmp(s.script, g_chunk, K + 1)); PwNatClose(&s); CHECK(!s.script && !s.got); }
    const struct { uint32_t take; int n, total; } no[] = {{1, 0, 8}, {1, 4, 0}, {1, K + 1, K + 1}, {1, 4, 9}, {2, 4, 8}, {1, 5, 8}, {1, -1, 8}, {1, 4, -1}};
    for (const auto& c : no) {  // after a good first chunk of take 1, total 8: each ends the take
        Ea ea; PwNatSess s = {}; E = &ea; PwNatOpen(&s, &e, 1, 2);
        CHECK(PwPackScript(&s, 1, g_chunk, 4, 8));
        if (PwPackScript(&s, c.take, g_chunk, c.n, c.total)) { CHECK(!"a bad chunk was taken"); fflush(stdout), TerminateProcess(GetCurrentProcess(), 1); }  // no CRT shutdown: the heap may be gone
        CHECK(!s.depth && !s.script && ea.cancels == 1 && Log_("ABCDEFfedcba"));
    }
    { Ea ea; PwNatSess s = {}; E = &ea; PwNatOpen(&s, &e, 1, 2); CHECK(!PwPackScript(&s, 1, g_chunk, K + 1, K + 1) && !s.depth); }  // one byte too long
    for (int total : {0, 0x1000000}) { Ea ea; PwNatSess s = {}; E = &ea; PwNatOpen(&s, &e, 1, 2); CHECK(!PwPackScript(&s, 1, g_chunk, 4, total) && !s.depth); }
    { Ea ea; PwNatSess s = {}; E = &ea; PwNatOpen(&s, &e, 1, 2); CHECK(PwPackScript(&s, 1, g_chunk, 4, 0xFFFFFF)); PwNatClose(&s); }
    { Ea ea; PwNatSess s = {}; E = &ea; PwNatOpen(&s, &e, 1, 2); g_pwNatTid ^= 1;  // off thread: nothing happens
      CHECK(!PwPackScript(&s, 1, g_chunk, 4, 4) && s.depth == kPwSteps && !g_pwNatDrop); g_pwNatTid ^= 1; PwNatClose(&s); }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; E = &ea, ea.game = &g; PwNatOpen(&s, &e, 1, 2); PwNatOps o = Ops(&g);  // a partial buffer is not sealed
      PwNatStart(&t, &o, g_ids, 5); while (PwNatStep(&t, 0) == kPwNatMore) {}
      CHECK(PwPackScript(&s, 1, g_chunk, 4, 8) && PwNatSeal(&s, &t) == kPwNatState && s.depth == kPwSteps && !ea.ends); PwNatClose(&s); }
}
// between the seal steps: the script session is never open, an abort deletes the temp and nothing else
static void Steps() {
    const PwNatEa e = Fake(g_rows);
    for (int at = 1; at <= 3; at++) {
        static const char* const open[] = {"", "ABCDEFS!", "ABCDEFS!FfedcbM", "ABCDEFS!FfedcbMP"}, *const gone[] = {"", "ABCDEFS!fedcba", "ABCDEFS!FfedcbMX", "ABCDEFS!FfedcbMPX"};
        for (int other = 0; other < 2; other++) {  // other: the abort comes from another thread, it only marks
            Ea ea; Game g; PwNatSess s = {}; PwNat t; E = &ea, ea.game = &g; PwNatOpen(&s, &e, 1, 2); PwNatOps o = Ops(&g);
            PwNatStart(&t, &o, g_ids, 5); while (PwNatStep(&t, 0) == kPwNatMore) {}
            for (int i = 0; i < at; i++) CHECK(PwNatSeal(&s, &t) == kPwNatMore);
            CHECK(Log_(open[at]) && !ea.script && s.stage == at && PwNatOpen(&s, &e, 1, 2) == kPwNatBusy);
            if (other) g_pwNatDrop = true; else PwNatDrop(&s);
            CHECK(PwNatSeal(&s, &t) == kPwNatDropped && t.phase == kPwNatDropped && !s.depth && !s.stage && Log_(gone[at]));
            CHECK(PwNatSeal(&s, &t) == kPwNatState || other);
        }
    }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; CHECK(Seal(&ea, &g, &s, &t) == 0 && !s.sealed);  // marked from another thread after the last step
      g_pwNatDrop = true; CHECK(PwNatSeal(&s, &t) == kPwNatDropped && !s.sealed && Log_("ABCDEFS!FfedcbMPpX")); }
    {  // no chunk between the steps, and the buffer is not handed out before the last one
        Ea ea; Game g; PwNatSess s = {}; PwNat t; E = &ea, ea.game = &g; PwNatOpen(&s, &e, 1, 2); PwNatOps o = Ops(&g); uint32_t len = 0;
        PwNatStart(&t, &o, g_ids, 5); while (PwNatStep(&t, 0) == kPwNatMore) {}
        CHECK(PwPackScript(&s, 1, g_chunk, 4, 4));
        PwNatSeal(&s, &t);
        CHECK(!PwNatTakeScript(&s, &len));
        CHECK(!PwPackScript(&s, 1, g_chunk, 4, 4) && !s.stage && !s.depth);
    }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; E = &ea, ea.game = &g; PwNatOpen(&s, &e, 1, 2); PwNatOps o = Ops(&g);  // no first chunk between the steps either
      PwNatStart(&t, &o, g_ids, 5); while (PwNatStep(&t, 0) == kPwNatMore) {}
      PwNatSeal(&s, &t); CHECK(!PwPackScript(&s, 1, g_chunk, 4, 4) && !s.script && !s.stage); }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; uint32_t len = 0; E = &ea, ea.game = &g; PwNatOpen(&s, &e, 1, 2); PwNatOps o = Ops(&g);
      PwNatStart(&t, &o, g_ids, 5); while (PwNatStep(&t, 0) == kPwNatMore) {}
      CHECK(PwPackScript(&s, 1, g_chunk, 4, 4) && PwNatSeal(&s, &t) == kPwNatMore && PwNatSeal(&s, &t) == kPwNatMore);
      uint8_t* p = PwNatTakeScript(&s, &len); CHECK(p && len == 4); free(p); PwNatDrop(&s); }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; E = &ea, ea.game = &g; PwNatOpen(&s, &e, 1, 2); PwNatOps o = Ops(&g);  // the temp was taken away between the steps
      PwNatStart(&t, &o, g_ids, 5); while (PwNatStep(&t, 0) == kPwNatMore) {}
      ea.needScript = true, PwNatSeal(&s, &t); PwNatSeal(&s, &t); PwNatDiscard(&s);
      CHECK(PwNatSeal(&s, &t) == kPwNatNoScript && !s.stage && Log_("ABCDEFS!FfedcbMXP")); }
}
// the seal stops between two parts when its 50 ms are used, goes on there, and an abort in between leaves nothing
static void SlowBegin(Ea* ea, Game* g, PwNatSess* s, PwNat* t, uint32_t slow, bool secEnds = true) {
    E = ea, ea->game = g, ea->slow = slow;
    const PwNatEa e = Fake(g_rows);
    PwNatOpen(s, &e, 1, 2);
    PwNatOps o = Ops(g);
    if (secEnds) o.sections = [](void* g) { Say('s'), Rep(g, 0x51, 17), G->clock += E->slow, E->script = false; return true; };
    o.handles = [](void* g) { Say('h'), Rep(g, 0x4A, 29), G->clock += E->slow; return true; };
    PwNatStart(t, &o, g_ids, 5);
    while (PwNatStep(t, 0) == kPwNatMore) {}
}
static void Parts() {
    static const char* const log[] = {"ABCDEF", "ABCDEFSs", "ABCDEFSsh", "ABCDEFSshF", "ABCDEFSshFfedcbM", "ABCDEFSshFfedcbM"};
    static const char* const gone[] = {"fedcba", "fedcba", "fedcba", "fedcba", "a", "X"};
    for (uint32_t slow : {50000u, 50001u}) {  // both use up the budget, only the longer one is logged
        Ea ea; Game g; PwNatSess s = {}; PwNat t; SlowBegin(&ea, &g, &s, &t, slow);
        for (int i = 1; i <= 5; i++) CHECK(PwNatSeal(&s, &t) == kPwNatMore && Log_(log[i]) && !ea.script && s.sealed == (i == 5) && s.stage == (i < 2 ? 0 : i < 5 ? 1 : 2));
        CHECK(g.b == Want(-1) && ea.notes == 1 && ea.longs == (slow == 50000 ? "" : "seal-sections seal-handles seal-table seal-commit seal-check "));
        CHECK(SealAll(&s, &t) == 0 && Log_("ABCDEFSshFfedcbMPpX"));
    }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; SlowBegin(&ea, &g, &s, &t, 49999);  // below the budget: one more part, then the stop
      CHECK(PwNatSeal(&s, &t) == kPwNatMore && s.stage == 1 && !s.part && PwNatSeal(&s, &t) == kPwNatMore && s.stage == 1 && s.part == 2 && ea.longs.empty());
      CHECK(SealAll(&s, &t) == 0 && g.b == Want(-1)); }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; SlowBegin(&ea, &g, &s, &t, 60000, false);  // the session is still open after the sections: no stop there
      CHECK(PwNatSeal(&s, &t) == kPwNatMore && !ea.script && s.stage == 1 && Log_("ABCDEFSh!") && g.b == Want(-1)); PwNatClose(&s); }
    for (int c = 0; c < 2; c++) {  // the handle table part leaves a session open or a handle behind: no page
        Ea ea; Game g; PwNatSess s = {}; PwNat t; SlowBegin(&ea, &g, &s, &t, 60000);
        CHECK(PwNatSeal(&s, &t) == kPwNatMore && s.part == 1);
        if (c) t.o.handles = [](void* g) { Say('h'), Rep(g, 0x4A, 29), E->left = true; return true; };
        else t.o.handles = [](void* g) { Say('h'), Rep(g, 0x4A, 29), E->script = true; return true; };
        CHECK(PwNatSeal(&s, &t) == kPwNatScript && t.phase == kPwNatScript && !s.depth && !s.stage && s.off);
    }
    for (int at = 1; at <= 5; at++)
        for (int other = 0; other < 2; other++) {  // other: only marked, the next call closes
            Ea ea; Game g; PwNatSess s = {}; PwNat t; SlowBegin(&ea, &g, &s, &t, 60000);
            for (int i = 0; i < at; i++) PwNatSeal(&s, &t);
            if (other) g_pwNatDrop = true; else PwNatDrop(&s);
            CHECK(PwNatSeal(&s, &t) == kPwNatDropped && !s.depth && !s.stage && !s.part && !s.sealed && !ea.script);
            CHECK(Log_((std::string(log[at]) + gone[at]).c_str()));
            const PwNatEa e = Fake(g_rows); CHECK(PwNatOpen(&s, &e, 1, 2) == 0 && !s.part); PwNatClose(&s);  // the next take starts clean
        }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; SlowBegin(&ea, &g, &s, &t, 60000); PwNatSeal(&s, &t); g.count = 4;  // the lot changed in between
      CHECK(PwNatSeal(&s, &t) == kPwNatLot && !s.depth && Log_("ABCDEFSsfedcba")); }
    { Ea ea; Game g; PwNatSess s = {}; PwNat t; SlowBegin(&ea, &g, &s, &t, 60000); PwNatSeal(&s, &t);  // no script chunk once the seal has begun
      CHECK(!PwPackScript(&s, 1, g_chunk, 4, 4) && !s.depth && !s.part); }
}
static uint32_t g_vtSim[4] = {0, 0, 0, 100}, g_vtModel[4] = {0, 0, 0, 200}, g_vtAnim[4] = {0, 0, 0, 300}, g_vtOther[4] = {0, 0, 0, 400};
static void Guards() {
    const uint32_t fn[3] = {100, 200, 300};
    uint32_t mat[8] = {}, clk[16] = {}, comp[2][20] = {}, obj[16] = {};
    auto U = [](const void* p) { return (uint32_t)(uintptr_t)p; };
    auto One = [&](uint32_t* vt) {  // a registry of two components: bits 1 and 4, the second is the one under test
        memset(comp, 0, sizeof comp), comp[0][0] = U(g_vtOther), comp[1][0] = U(vt), comp[1][0x48 / 4] = U(mat), comp[1][0x28 / 4] = U(clk);
        obj[0x2C / 4] = 0x12, obj[13] = U(comp[0]), obj[14] = U(comp[1]);
    };
    auto Why = [&]() { return PwNatGuard(obj, 0x80, fn); };
    One(g_vtOther); CHECK(Why() == 0);
    One(g_vtSim); CHECK(Why() == kPwWhySim);
    One(g_vtOther); obj[0x2C / 4] = 0x92, obj[15] = U(comp[0]); CHECK(Why() == kPwWhySim);  // the Sim bit alone
    One(g_vtModel); CHECK(Why() == kPwWhyModel); mat[4] = 1; CHECK(Why() == 0); comp[1][0x48 / 4] = 0; mat[4] = 0; CHECK(Why() == 0);
    One(g_vtAnim); CHECK(Why() == 0); clk[12] = 0x80000000; CHECK(Why() == 0); clk[12] = 1; CHECK(Why() == kPwWhyAnim);
    comp[1][0x28 / 4] = 0; CHECK(Why() == 0); clk[12] = 0;
    One(g_vtOther); obj[14] = 0; CHECK(Why() == kPwWhyNoRead);
    One(g_vtOther); comp[1][0] = 8; CHECK(Why() == kPwWhyNoRead);
}
static DWORD WINAPI Other(void* p) { (*(void (**)())p)(); return 0; }
static void OnOther(void (*f)()) { HANDLE h = CreateThread(NULL, 0, Other, &f, 0, NULL); WaitForSingleObject(h, 5000), CloseHandle(h); }
static PwNatSess g_s; static PwNat g_t; static Game g_g; static Ea g_ea;
static void Fresh() {
    PwNatClose(&g_s); g_s = PwNatSess(), g_t = PwNat(), g_g = Game(), g_ea = Ea(), E = &g_ea, g_ea.game = &g_g;
    const PwNatEa e = Fake(g_rows);
    CHECK(PwNatOpen(&g_s, &e, 1, 2) == 0);
    PwNatOps o = Ops(&g_g);
    CHECK(PwNatStart(&g_t, &o, g_ids, 5) == kPwNatMore);
}
static void Guarded() {
    { Game g; PwNat t; int s; g.sim = 2; CHECK(Run(&g, &t, 0, &s) == kPwNatGuard && g.calls == 2); }  // never recorded
    // another thread: every entry refuses and changes nothing
    Fresh();
    OnOther([] {
        PwNatOps o = Ops(&g_g);
        CHECK(PwNatStep(&g_t, 0) == kPwNatThread && PwNatFinish(&g_t) == kPwNatThread && PwNatSeal(&g_s, &g_t) == kPwNatThread);
        CHECK(PwNatStart(&g_t, &o, g_ids, 5) == kPwNatThread);
    });
    CHECK(g_t.phase == 1 && g_g.calls == 0 && g_s.depth == kPwSteps && PwNatStep(&g_t, 0) == kPwNatMore);
    OnOther([] { PwNatDrop(&g_s); });  // only marked
    CHECK(g_s.depth == kPwSteps && PwNatStep(&g_t, 0) == kPwNatDropped && g_g.calls == 1);
    PwNatDrop(&g_s); CHECK(!g_s.depth && Log_("ABCDEFfedcba"));
    // abort, then every entry refuses
    Fresh(); PwNatStep(&g_t, 0); PwNatDrop(&g_s);
    CHECK(!g_s.depth && PwNatStep(&g_t, 0) == kPwNatDropped && PwNatFinish(&g_t) == kPwNatDropped && g_g.calls == 1);
    { PwNatOps o = Ops(&g_g); CHECK(PwNatStart(&g_t, &o, g_ids, 5) == kPwNatDropped); }
    // abort while EA's code runs: closed only after it came back
    Fresh(); g_t.o.record = [](void* g, void* o) { PwNatDrop(&g_s); CHECK(g_s.depth == kPwSteps); return Rec(g, o); };
    CHECK(PwNatStep(&g_t, 100000) == kPwNatDropped && g_g.calls == 1 && !g_g.flag);
    PwNatDrop(&g_s); CHECK(!g_s.depth);
    Fresh(); while (PwNatStep(&g_t, 0) == kPwNatMore) {}
    g_t.o.handles = [](void*) { PwNatDrop(&g_s); return true; };
    CHECK(PwNatSeal(&g_s, &g_t) == kPwNatDropped && !g_s.depth && !strchr(g_ea.log, 'X'));
    // marked between slices and the seal
    Fresh(); while (PwNatStep(&g_t, 0) == kPwNatMore) {}
    OnOther([] { PwNatDrop(&g_s); });
    CHECK(PwNatSeal(&g_s, &g_t) == kPwNatDropped && !g_s.depth && !strchr(g_ea.log, 'S'));
    // a sealed page that is not wanted: deleted once, never a later or an unsealed one
    Fresh(); PwNatDrop(&g_s); CHECK(!strchr(g_ea.log, 'X'));
    Fresh(); while (PwNatStep(&g_t, 0) == kPwNatMore) {}
    CHECK(PwNatSeal(&g_s, &g_t) == kPwNatMore && PwNatSeal(&g_s, &g_t) == kPwNatMore && g_s.sealed && !strchr(g_ea.log, 'X'));
    OnOther([] { PwNatDrop(&g_s); }); CHECK(g_s.sealed);
    PwNatDrop(&g_s); PwNatDrop(&g_s); CHECK(!g_s.sealed && Log_("ABCDEFS!FfedcbMX"));
    g_pwNatDrop = false, g_pwNatTid = 0;  // the frame tests run without a session
}
// --- the third seal step with the real pack job on made-up files ---
struct Res { DWORD type, group; ClU64 inst; std::string data; DWORD mem, comp; };
static const ClU64 J_LOT = 0x0123456789ABCDEFull;
static const DWORD J_GEN = 7, J_TAKE = 3;
static wchar_t g_dir[MAX_PATH], g_temp[MAX_PATH], g_page[MAX_PATH], g_old[MAX_PATH];
static const char kLot[] = "LOTRECORD-16-BYT", kKeys[] = "KEYS", kOurs[] = "OURSCRIPT";
static std::string Slurp(const std::wstring& f) {
    std::string r; HANDLE h = CreateFileW(f.c_str(), GENERIC_READ, 7, NULL, OPEN_EXISTING, 0, NULL); DWORD n = 0;
    if (h == INVALID_HANDLE_VALUE) return "<none>";
    r.resize(GetFileSize(h, NULL)); if (r.size()) ReadFile(h, &r[0], (DWORD)r.size(), &n, NULL);
    CloseHandle(h); return r;
}
static void Spit(const std::wstring& f, const std::string& d) {
    HANDLE h = CreateFileW(f.c_str(), GENERIC_WRITE, 0, NULL, CREATE_ALWAYS, 0, NULL); DWORD n = 0;
    // not a CHECK: a file the test could not make is no verdict on the code, so it must never count as a killed mutant (exit 3)
    if (h == INVALID_HANDLE_VALUE || !WriteFile(h, d.data(), (DWORD)d.size(), &n, NULL))
        printf("HARNESS: cannot write %ls, error %lu\n", f.c_str(), GetLastError()), fflush(stdout), TerminateProcess(GetCurrentProcess(), 3);
    CloseHandle(h);
}
// A temp name is written once: something outside the test (scanner, indexer) may still hold the file under the last name.
static void SpitTemp(const std::string& d) {
    static unsigned n;
    DeleteFileW(g_temp), swprintf_s(g_temp, L"%s.temp%u", g_page, ++n), Spit(g_temp, d);
}
static bool There(const wchar_t* f, const wchar_t* ext = L"") { return GetFileAttributesW((std::wstring(f) + ext).c_str()) != INVALID_FILE_ATTRIBUTES; }
static std::string Packed(const std::string& d) {  // RefPack, literals only; d is a multiple of 4
    std::string r = {0x10, '\xFB', (char)(d.size() >> 16), (char)(d.size() >> 8), (char)d.size()};
    for (size_t o = 0; o < d.size();) { const size_t n = min((size_t)112, d.size() - o); r += (char)(0xE0 + n / 4 - 1), r.append(d, o, n), o += n; }
    return r += '\xFC';
}
static std::string Dbpf(const std::vector<Res>& v) {
    DWORD head[24] = {0x46504244, 2}; std::vector<DWORD> ix(1, 0); std::string body;
    for (const Res& r : v) {
        for (DWORD x : {r.type, r.group, (DWORD)(r.inst >> 32), (DWORD)r.inst, (DWORD)(96 + body.size()), (DWORD)r.data.size() | 0x80000000, r.mem, r.comp | 0x10000}) ix.push_back(x);
        body += r.data;
    }
    head[9] = (DWORD)v.size(), head[11] = (DWORD)ix.size() * 4, head[15] = 3, head[16] = (DWORD)(96 + body.size());
    return std::string((char*)head, 96) + body + std::string((char*)ix.data(), ix.size() * 4);
}
static std::vector<Res> Good() {  // as EA leaves the temp: its own script resource is in there, the lot resource is packed
    return {{CL_T_SCRIPT, 0, 1, "EASCRIPT", 8, 0}, {CL_T_OBJECTS, 0, J_LOT, Packed(std::string(kLot, 16)), 16, 0xFFFF}, {0x05ED1226, CL_TABLE_GROUP, J_LOT, kKeys, 4, 0}};
}
struct Join { Ea ea; Game g; PwNatSess s = {}; PwNat t; };
static Join* J;
static bool g_realCount;  // the seal reads the count from g_temp
static PwNatEa JoinEa() {
    PwNatEa e = Fake(g_rows);
    if (g_realCount) e.objectsOk = [](void*) { return PwObjectsOk(g_temp, J_LOT); };
    e.discard = [](void*) { Say('X'), DeleteFileW(g_temp); };
    e.post = [](void*, uint32_t take, uint8_t* p, uint32_t n) { return PwSealPost(g_temp, J_LOT, J_GEN, take, p, n); };
    e.poll = [](void*, uint32_t take) { return PwSealPoll(take); };
    e.cancel = [](void*, uint32_t take) { PwPackCancel(take); };
    return e;
}
static bool Meta(uint32_t take, ClU64 id, DWORD gen) {
    static const ClU64 ids[2] = {5, 6};
    PwJob j = {}; j.take = take, j.lotId = id, j.gen = gen;
    const PwMeta m = {g_dir, 11, 12, 13, 14, 2, 15, ids, 2};
    return PwPackMeta(&j, &m);
}
// open, meta, record, script, the first `steps` seal calls
static void Begin(Join* j, const std::string& temp, int steps, bool meta = true, bool script = true) {
    J = j, E = &j->ea, j->ea.game = &j->g, g_log.clear(), g_job = NULL;
    const PwNatEa e = JoinEa();
    CHECK(PwNatOpen(&j->s, &e, 1, 2) == 0 && (!meta || Meta(J_TAKE, J_LOT, J_GEN)));
    PwNatOps o = Ops(&j->g);
    PwNatStart(&j->t, &o, g_ids, 5); while (PwNatStep(&j->t, 0) == kPwNatMore) {}
    if (script) CHECK(PwPackScript(&j->s, J_TAKE, (const uint8_t*)kOurs, 9, 9));
    if (!temp.empty()) SpitTemp(temp);
    for (int i = 0; i < steps; i++) CHECK(PwNatSeal(&j->s, &j->t) == kPwNatMore);
}
static void RunJob() { CHECK(g_job != NULL); if (g_job) PwRunJob(g_job), free(g_job), g_job = NULL; }
// nothing of the take is left, the old page is as it was, no row comes out
static void Clean(Join* j, int line) {
    bool idle = true;
    for (const PwSlot& s : g_pw) idle &= s.state == PW_FREE && !s.job.n && !s.ids;
    ClLot row, same; memset(&row, 0xCC, sizeof row), same = row;
    const bool ok = idle && !j->s.depth && !j->s.stage && !j->s.script && !j->s.sealed && !There(g_temp) && Slurp(g_old) == "OLD" && Slurp(std::wstring(g_old) + L".hdr") == "OLDHDR" &&
                    !PwPackRow(J_TAKE, false, &row) && !memcmp(&row, &same, sizeof row);
    if (!ok) g_bad++, printf("FAIL line %d: something is left (idle %d)\n", line, idle);
}
static bool NoPage() {
    bool any = false;
    for (const wchar_t* x : {L"", L".ids", L".hdr", L".tmp", L".ids.tmp", L".hdr.tmp"}) any |= There(g_page, x);
    return !any;
}
#define CLEAN(j) Clean(&j, __LINE__)
// EA's script resource as PersistWriter leaves it: header, records, record table, class table, key table
static std::string Obj(DWORD n, DWORD keys = 2) {
    std::vector<DWORD> d = {1280, 0x534A424F, 1, n, 36 + 4 * n, 36, 40 + 4 * n, 0xAAAAAAAA, 0xBBBBBBBB};
    for (DWORD i = 0; i < n; i++) d.push_back(28 + 4 * i);
    d.push_back(0xCCCCCCCC), d.push_back(keys), d.resize(d.size() + 4 * keys, 0xDDDDDDDD);
    return std::string((char*)d.data(), d.size() * 4);
}
static std::string Put(std::string d, size_t at, DWORD v) { memcpy(&d[at], &v, 4); return d; }
static int Why(const std::string& d, long* n) {  // 1 = accepted, 0 = refused, 77 = read past the end (a guard page is there)
    static char* page;
    DWORD old;
    if (!page) page = (char*)VirtualAlloc(NULL, 8192, MEM_COMMIT | MEM_RESERVE, PAGE_READWRITE), VirtualProtect(page + 4096, 4096, PAGE_NOACCESS, &old);
    char* p = page + 4096 - d.size();
    memcpy(p, d.data(), d.size()), *n = -1;
    __try { return PwObjectsWhy((const u8*)p, (DWORD)d.size(), n) == NULL; } __except (EXCEPTION_EXECUTE_HANDLER) { return 77; }
}
static bool CountOf(const std::string& temp, const char* log) {
    g_log.clear(), SpitTemp(temp);
    const bool ok = PwObjectsOk(g_temp, J_LOT);
    if (g_log.find(log) == std::string::npos) g_bad++, printf("FAIL line %d: no \"%s\" in %s", __LINE__, log, g_log.c_str());
    return ok;
}
static std::string One(const std::string& d, DWORD mem, DWORD comp, DWORD type = CL_T_SCRIPT, ClU64 inst = 1) {
    std::vector<Res> v = Good();
    v[0] = {type, 0, inst, d, mem, comp};
    return Dbpf(v);
}
static void Counts() {
    const std::string one = Obj(1);
    const DWORD len = (DWORD)one.size();
    long n;
    CHECK(Why(one, &n) == 1 && n == 1 && Why(Obj(1, 0), &n) == 1);
    CHECK(Why(Obj(0), &n) == 0 && n == 0 && Why(Obj(2), &n) == 0 && n == 2);
    CHECK(Why(Put(Obj(0), 36, 28), &n) == 0 && n == 0);  // only N is wrong: the word at the record table reads 28
    for (size_t at : {0, 4, 12, 16, 20, 24, 36, 44})  // the checked header fields, the first record's offset, the key count
        for (DWORD add : {1u, 4u, 0x10000000u, 0x80000000u, 0xFFFFFFFCu, 0xFFFFFFFFu}) {
            DWORD v; memcpy(&v, &one[at], 4);
            CHECK(Why(Put(one, at, v + add), &n) == 0);
        }
    for (DWORD v : {(DWORD)0, (DWORD)24, len - 3, len, (DWORD)0xFFFFFFFC, (DWORD)0xFFFFFFFF}) {
        CHECK(Why(Put(Put(one, 20, v), 16, v + 4), &n) == 0);  // the class table follows, so only the bounds are wrong
        CHECK(Why(Put(one, 24, v), &n) == 0);
    }
    for (DWORD k = 0; k < len; k++) CHECK(Why(one.substr(0, k), &n) == 0);
    CHECK(Why(one + "1234", &n) == 0);

    CHECK(CountOf(One(one, len, 0), "objects=1 ") && CountOf(One(Packed(one), len, 0xFFFF), "objects=1 "));
    for (DWORD c : {0u, 2u}) {
        const std::string d = Obj(c), log = "objects=" + std::to_string(c) + " ";
        CHECK(!CountOf(One(d, (DWORD)d.size(), 0), log.c_str()) && !CountOf(One(Packed(d), (DWORD)d.size(), 0xFFFF), log.c_str()));
    }
    for (DWORD k = 4; k < len; k += 4) CHECK(!CountOf(One(Packed(one.substr(0, k)), k, 0xFFFF), "objects="));
    CHECK(!CountOf(One(one, len, 0, 0x12345678), "missing") && !CountOf(One(one, len, 0, CL_T_SCRIPT, 2), "missing") && !CountOf(One("", 0, 0), "missing"));
    CHECK(!CountOf(One(one, len, 0x5A42), "compression word") && !CountOf(One(one, len + 4, 0), "size differ"));
    for (DWORD mem : {0u, 0x1000000u, 0x7FFFFFFFu, 0xFFFFFFFFu})
        CHECK(!CountOf(One(Packed(one), mem, 0xFFFF), "bad memory size") && !CountOf(One(one, mem, 0), "bad memory size"));
    CHECK(!CountOf(One(Packed(one), len + 4, 0xFFFF), "bad packing") && !CountOf(One(Packed(one), len - 4, 0xFFFF), "bad packing"));
    CHECK(!CountOf(One(Packed(one).substr(0, 40), len, 0xFFFF), "bad packing") && !CountOf(One(one, len, 0xFFFF), "bad packing"));
    const std::string file = One(one, len, 0);
    CHECK(!CountOf("", "not readable") && !CountOf(Dbpf({}), "no package") && !CountOf(file.substr(0, file.size() - 4), "no package"));
    DeleteFileW(g_temp), g_log.clear();
    CHECK(!PwObjectsOk(g_temp, J_LOT) && g_log.find("not readable") != std::string::npos);

    g_realCount = true;  // and through the seal
    for (DWORD c : {1u, 2u}) {
        const std::string d = Obj(c);
        Join j;
        Begin(&j, One(d, (DWORD)d.size(), 0), 1);
        CHECK(PwNatSeal(&j.s, &j.t) == (c == 1 ? kPwNatMore : kPwNatCount) && NoPage() && !g_job);
        CHECK(c == 1 ? j.s.stage == 2 : !j.s.stage && !j.s.depth);
        PwNatDrop(&j.s), DeleteFileW(g_temp);
    }
    g_realCount = false;
}
// PwPackMeta of a shadow take: the seal is the one of the lot's row, of the same generation; else 0, which no header has
static void ShadowRow() {
    static const struct { int n; ClU64 id; DWORD gen, want; } c[] = {
        {0, J_LOT, J_GEN, 0}, {1, J_LOT, J_GEN, 0x5EA1}, {1, J_LOT + 1, J_GEN, 0}, {1, J_LOT, J_GEN + 1, 0}};
    for (const auto& x : c) {
        g_clSet[0] = {}, g_clSet[0].id = x.id, g_clSet[0].gen = x.gen, g_clSet[0].seal = 0x5EA1, g_clSetN = x.n;
        PwJob j = {}; j.take = J_TAKE, j.lotId = J_LOT, j.gen = J_GEN;
        const PwMeta m = {L"pairs", 11, 12, 13, 14, 2, 15, NULL, 0, L"eapage"};
        CHECK(PwPackMeta(&j, &m));
        const PwSlot* s = PwFind(J_TAKE);
        CHECK(s && s->eaSeal == x.want && !wcscmp(s->eaSrc, L"eapage") && wcsstr(s->page, L".own.pwpage") && wcsstr(s->eaTo, L".ea.pwpage"));
        PwPackCancel(J_TAKE);
    }
    g_clSetN = 0;
}
static int g_dropAt;
static void Joins() {
    static_assert(sizeof(ClPageHdr) == 64, "page header");
    wchar_t tmp[MAX_PATH], name[40];
    GetTempPathW(MAX_PATH, tmp), swprintf_s(g_dir, L"%spwnative%lu", tmp, GetCurrentProcessId());
    CreateDirectoryW(g_dir, NULL);
    ClPageName(name, 40, J_LOT, J_GEN), swprintf_s(g_page, L"%s\\%s", g_dir, name), swprintf_s(g_temp, L"%s.temp", g_page);
    ClPageName(name, 40, J_LOT, J_GEN - 1), swprintf_s(g_old, L"%s\\%s", g_dir, name);
    Spit(g_old, "OLD"), Spit(std::wstring(g_old) + L".hdr", "OLDHDR");
    const std::string good = Dbpf(Good());
    {  // in order: post, wait as long as the job takes, done
        Join j; Begin(&j, good, 3);
        CHECK(g_job && PwNatSeal(&j.s, &j.t) == kPwNatMore && PwNatSeal(&j.s, &j.t) == kPwNatMore && NoPage() && There(g_temp));
        RunJob(); CHECK(PwNatSeal(&j.s, &j.t) == 0 && !There(g_temp) && !j.s.stage && !j.s.sealed);
        PwNatDrop(&j.s);  // the page is the caller's now
        const std::string p = Slurp(g_page); DWORD n = 0, loc[3] = {};
        const u8* b = (const u8*)p.data();
        CHECK(ClDbpf(b, p.size(), CL_T_SCRIPT, 1, &n, loc) == 3 && p.substr(loc[0], n) == kOurs);
        CHECK(ClDbpf(b, p.size(), CL_T_OBJECTS, J_LOT, &n, loc) == 3 && p.substr(loc[0], n) == kLot && !loc[2]);
        CHECK(ClDbpf(b, p.size(), 0x05ED1226, J_LOT, &n, loc) == 3 && p.substr(loc[0], n) == kKeys);
        CHECK(There(g_page, L".ids") && There(g_page, L".hdr") && !There(g_page, L".tmp") && Slurp(g_old) == "OLD");
        ClLot row = {}; CHECK(PwPackRow(J_TAKE, false, &row) && row.id == J_LOT && row.gen == J_GEN);
        for (const wchar_t* x : {L"", L".ids", L".hdr"}) DeleteFileW((std::wstring(g_page) + x).c_str());
        CLEAN(j);
    }
    // each refusal of the step; the reason is in the log
    auto Without = [](int i) { std::vector<Res> v = Good(); v.erase(v.begin() + i); return Dbpf(v); };
    auto With = [](int i, void (*f)(Res*)) { std::vector<Res> v = Good(); f(&v[i]); return Dbpf(v); };
    const struct { std::string temp; int rc; const char* says; } no[] = {
        {"", kPwNatTemp, "temp not"}, {"no package at all", kPwNatTemp, "temp not"}, {good.substr(0, good.size() - 8), kPwNatTemp, "temp not"},
        {Without(1), kPwNatLotRes, "lot resource"}, {With(1, [](Res* r) { r->data = "", r->mem = 0; }), kPwNatLotRes, "lot resource"},
        {With(1, [](Res* r) { r->inst++; }), kPwNatLotRes, "lot resource"}, {With(1, [](Res* r) { r->group = 9; }), kPwNatLotRes, "4D1A5589:00000009"},
        {With(1, [](Res* r) { r->mem = 17; }), kPwNatLotRes, "lot resource"}, {With(1, [](Res* r) { r->mem = 0x1000000; }), kPwNatLotRes, "lot resource"},
        {Without(2), kPwNatKeys, "found 06B981ED:00000000 4D1A5589:00000000"}, {With(2, [](Res* r) { r->data = "", r->mem = 0; }), kPwNatKeys, "key table"},
        {With(2, [](Res* r) { r->type = 0xABCD; }), kPwNatKeys, "0000ABCD:00F0B54D"}, {With(2, [](Res* r) { r->group = 0; }), kPwNatKeys, "05ED1226:00000000"},
        {With(2, [](Res* r) { r->inst++; }), kPwNatKeys, "key table"}};
    for (const auto& c : no) {
        Join j; Begin(&j, c.temp, 2);
        const int rc = PwNatSeal(&j.s, &j.t);
        CHECK(rc == c.rc && j.t.phase == c.rc && g_log.find(c.says) != std::string::npos && !g_job && NoPage());
        if (g_job) RunJob(), PwPackCancel(J_TAKE);
        CLEAN(j);
    }
    for (int i = 0; i < 4; i++) {  // PwPackMeta: none, of another take, lot, generation
        Join j; Begin(&j, good, 2, false);
        if (i) CHECK(Meta(i == 1 ? J_TAKE + 1 : J_TAKE, i == 2 ? J_LOT + 1 : J_LOT, i == 3 ? J_GEN + 1 : J_GEN));
        CHECK(PwNatSeal(&j.s, &j.t) == kPwNatMeta && g_log.find(i < 2 ? "no PwPackMeta" : i == 2 ? "another lot" : "another generation") != std::string::npos && !g_job && NoPage());
        if (i == 1) { bool kept = false; for (const PwSlot& s : g_pw) kept |= s.state == PW_META; CHECK(kept); PwPackCancel(J_TAKE + 1); }  // not ours to cancel
        CLEAN(j);
    }
    { Join j; Begin(&j, good, 2, true, false); CHECK(PwNatSeal(&j.s, &j.t) == kPwNatNoScript && g_log.find("no script part") != std::string::npos && !g_job && NoPage());
      PwPackCancel(J_TAKE); CLEAN(j); }  // no chunk came: the session has no number to cancel
    { Join j; Begin(&j, good, 2); g_coThread = NULL; CHECK(PwNatSeal(&j.s, &j.t) == kPwNatPack && !g_job && NoPage()); g_coThread = (HANDLE)1; CLEAN(j); }
    { Join j; Begin(&j, good, 2); j.s.ea.post = NULL; CHECK(PwNatSeal(&j.s, &j.t) == kPwNatPack && NoPage()); CLEAN(j); }  // the build without the packer
    { Join j; Begin(&j, good, 2); j.s.ea.post = [](void*, uint32_t, uint8_t* p, uint32_t) -> int { free(p); RaiseException(0xE0000005, 0, 0, NULL); return 1; };
      CHECK(PwNatSeal(&j.s, &j.t) == kPwNatFault && NoPage()); CLEAN(j); }
    // abort in each step and while the job waits, then with the job done and nobody told
    for (int at = 0; at <= 4; at++) {
        Join j; Begin(&j, good, at < 4 ? at : 3);
        if (at == 4) RunJob();
        CHECK(There(g_page) == (at == 4));
        PwNatDrop(&j.s);
        CHECK(!There(g_temp) || at < 2); DeleteFileW(g_temp);  // before step 2 it is the package's own close that deletes it, a fake here
        if (at == 3) { CHECK(g_job && g_pw[g_job->n].job.res[0]); RunJob(); }
        CHECK(NoPage()); CLEAN(j);
    }
    for (int i = 0; i < 2; i++) {  // aborted from inside the call: post, poll
        Join j; Begin(&j, good, i ? 3 : 2);
        if (i) RunJob(), j.s.ea.poll = [](void*, uint32_t take) { PwNatDrop(&J->s); CHECK(J->s.stage == 3); return PwSealPoll(take); };
        else j.s.ea.post = [](void*, uint32_t take, uint8_t* p, uint32_t n) { PwNatDrop(&J->s); return PwSealPost(g_temp, J_LOT, J_GEN, take, p, n); };
        CHECK(PwNatSeal(&j.s, &j.t) == kPwNatDropped);
        if (!i) RunJob();
        CHECK(NoPage()); CLEAN(j);
    }
    for (g_dropAt = 0; g_dropAt < 12; g_dropAt++) {  // while the job runs, at each of its steps: its buffers stay until it is out
        Join j; Begin(&j, good, 3);
        g_pwAt = [](int at) {
            if (at != g_dropAt) return;
            PwNatDrop(&J->s);
            const PwJob& w = g_pw[g_job->n].job;
            CHECK(w.n == 3 && w.res[0] && !memcmp(w.res[0], kOurs, 9) && w.res[1] && !memcmp(w.res[1], kLot, 16) && w.res[2] && !memcmp(w.res[2], kKeys, 4));
        };
        RunJob(); g_pwAt = NULL;
        CHECK(PwNatSeal(&j.s, &j.t) == kPwNatDropped && NoPage()); CLEAN(j);
    }
    { Join j; Begin(&j, good, 3);  // the disk is full
      g_pwWrite = [](HANDLE, LPCVOID, DWORD, LPDWORD, LPOVERLAPPED) -> BOOL { return SetLastError(ERROR_DISK_FULL), FALSE; };
      RunJob(); g_pwWrite = WriteFile;
      CHECK(PwNatSeal(&j.s, &j.t) == kPwNatPack && g_log.find("pack failed") != std::string::npos && NoPage()); CLEAN(j); }
    { Join j; Begin(&j, good, 3); PwPackCancel(J_TAKE);  // the take is gone behind our back
      CHECK(PwNatSeal(&j.s, &j.t) == kPwNatPack); RunJob(); CHECK(NoPage()); CLEAN(j); }
    { Spit(g_page, "THERE"), Spit(std::wstring(g_page) + L".hdr", "THEREHDR");  // a page of that name is not replaced and not deleted
      Join j; Begin(&j, good, 3); RunJob();
      CHECK(PwNatSeal(&j.s, &j.t) == kPwNatPack && Slurp(g_page) == "THERE" && Slurp(std::wstring(g_page) + L".hdr") == "THEREHDR"); CLEAN(j);
      DeleteFileW(g_page), DeleteFileW((std::wstring(g_page) + L".hdr").c_str()); }
    {  // how long the post takes with a big lot; printed, not checked
        std::vector<Res> v = Good(); std::string big(12u << 20, 0);
        for (size_t i = 0; i < big.size(); i++) big[i] = (char)(i * 31 >> 3);
        v[1].data = Packed(big), v[1].mem = (DWORD)big.size();
        Join j; Begin(&j, Dbpf(v), 2); const LONGLONG q = ClQpc();
        CHECK(PwNatSeal(&j.s, &j.t) == kPwNatMore); printf("post step with a 12 MB lot: %lu us\n", ClUs(ClQpc() - q));
        PwNatDrop(&j.s); RunJob(); CHECK(NoPage()); CLEAN(j);
    }
    Counts();
    DeleteFileW(g_old), DeleteFileW((std::wstring(g_old) + L".hdr").c_str());
    CHECK(RemoveDirectoryW(g_dir));  // no file we do not know of
    g_pwNatDrop = false, g_pwNatTid = 0;
}
int main() {
    setvbuf(stdout, NULL, _IONBF, 0);  // a check still prints when a mutant broke the heap
    Tasks();
    Sessions();
    Guards();
    Guarded();
    ShadowRow();
    int s;
    for (uint32_t budget : {0u, 15u, 100000u}) {
        Game g; PwNat t;
        CHECK(Run(&g, &t, budget, &s) == 0); CHECK(s == (budget == 0 ? 5 : budget == 15 ? 3 : 1));
        CHECK(g.b == Want(-1)); CHECK(!g.unsafe && !g.flag && g.persistAt == 33 + 8);  // EA: between the size field and the group index
        CHECK(PwNatFinish(&t) == kPwNatState && PwNatStep(&t, 0) == kPwNatState && g.b == Want(-1));  // sealed once
    }
    for (int i = 0; i < 4; i++) { Game g; PwNat t; g.refuse = i; CHECK(Run(&g, &t, 0, &s) == 0); CHECK(g.b == Want(i)); }
    Ends(kPwNatStream, [](Game* g) { g->lose = 2; }); Ends(kPwNatGone, [](Game* g) { g->gone = 3; });
    Ends(kPwNatLot, [](Game* g) { g->count = 6; }); Ends(kPwNatTail, [](Game* g) { g->noSect = true; });
    Ends(kPwNatPersist, [](Game* g) { g->noPersist = true; });
    Ends(kPwNatTail, [](Game* g) { g->noHand = true; }); Ends(kPwNatStream, [](Game* g) { g->badEnd = true; });
    { Game g; PwNat t; PwNatOps o = Ops(&g); PwNatStart(&t, &o, g_ids, 5); CHECK(PwNatFinish(&t) == kPwNatState); PwNatStep(&t, 0); g.count = 4; CHECK(PwNatStep(&t, 0) == kPwNatLot && g.calls == 1); }
    { Game g; PwNat t; PwNatOps o = Ops(&g); PwNatStart(&t, &o, g_ids, 5); while (PwNatStep(&t, 0) == 1); g.count = 4; CHECK(PwNatFinish(&t) == kPwNatLot); }
    { Game g; PwNat t; PwNatOps o = Ops(&g); g.fault = 1; PwNatStart(&t, &o, g_ids, 5); CHECK(Fault(&t) == 77 && !g.flag); }
    { Game g; PwNat t; g.lose = 2; CHECK(Run(&g, &t, 0, &s) == kPwNatStream && g.calls == 3); }  // ends at the lost write, not at the seal
    uint8_t v[10] = {0x29, 0xFF, 1, 2, 3, 4, 5, 6, 7, 8}, w[10]; memcpy(w, v, 10);
    CHECK(!PwNatVisual(v, 10, false) && !PwNatVisual(v, 9, true) && !memcmp(v, w, 10));
    w[0] = 0x39; CHECK(PwNatVisual(v, 10, true) && !memcmp(v, w, 10)); CHECK(!PwNatVisual(v, 10, true));
    v[0] = 0x28; CHECK(PwNatVisual(v, 10, true) && v[0] == 0x38);  // a hidden object stays hidden: bit 0x1 is not touched
    Chunks();
    Steps(); Parts();
    Joins();
    printf("pwnative: %d failed\n", g_bad);
    return g_bad != 0;
}
