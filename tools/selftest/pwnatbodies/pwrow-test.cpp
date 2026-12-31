// PwNatMetaPut and PwNatRowPut (clouded-pw-row.inl) over fakes of clouded.cpp and the pack job.
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
typedef unsigned char u8;
typedef uint64_t ClU64;
static const int CL_MAX = 4, CL_IDS_MAX = 8;
enum { PW_BUSY = 2, PW_DONE = 3 };
struct PwJob { uint32_t take; ClU64 lotId; DWORD gen; };
#include "pwmeta.inl"  // cut out of clouded-pw-pack.inl by run.ts
struct ClPageHdr { DWORD generation, objectCount, pkgLength; };
struct PwSlot { int state; PwJob job; ClPageHdr hdr; wchar_t page[MAX_PATH]; };
struct ClLot { ClU64 id; };
static struct { ClU64 id; DWORD gen; wchar_t eaPage[MAX_PATH]; } g_pwEa;
static PwMeta g_meta;
static const wchar_t* PwPairDir() { return L"pairs"; }
static ClLot g_clSet[CL_MAX];
static int g_clSetN, g_rck, g_omit, g_lot, g_n, g_dir, g_metas, g_packRow, g_rowAsks, g_pubs;
static ClU64 g_clGuid, g_clTicks, g_pwDoorsLot;
static u8 g_pwDoors[24];
static SRWLOCK g_pwLock = SRWLOCK_INIT;
static PwSlot g_slot;
static DWORD ClFindLotWalk(ClU64) { return g_lot; }
static int ClLotObjectsInto(DWORD, ClU64*, int) { return g_n; }
static bool ClDir(wchar_t* d) { d[0] = 0; return g_dir != 0; }
static DWORD ClWorldHash() { return 1; }
static DWORD ClStamp() { return 2; }
static bool PwPackMeta(const PwJob*, const PwMeta* m) { return g_meta = *m, g_metas++, true; }
static int ClRckCount(ClU64) { return g_rck; }
static int ClOmitCount(ClU64) { return g_omit; }
static PwSlot* PwFind(uint32_t take) { return take == g_slot.job.take ? &g_slot : NULL; }
static bool PwPackRow(uint32_t, bool keeps, ClLot* row) { g_rowAsks++; if (keeps || !g_packRow) return false; row->id = g_slot.job.lotId; return true; }
static void ClRowPublish(const wchar_t*, const ClPageHdr&) { g_pubs++, g_clSetN++; }
static void Log(const char*, ...) {}
#include "clouded-pw-row.inl"
static int g_bad;
#define CHECK(c) do { if (!(c)) printf("FAIL line %d: %s\n", __LINE__, #c), g_bad = 1; } while (0)
static void reset() {
    memset(g_clSet, 0, sizeof g_clSet);
    g_clSetN = g_rck = g_omit = g_metas = g_rowAsks = g_pubs = 0, g_lot = 1, g_n = 3, g_dir = g_packRow = 1;
    g_pwEa.id = 7, g_pwEa.gen = 1, g_pwEa.eaPage[0] = 0, g_pwDoorsLot = 99;
    g_slot.state = PW_DONE, g_slot.job.take = 4, g_slot.job.lotId = 7;
}
// refused: no row, nothing published
static bool no(uint32_t take, ClU64 id) { return !PwNatRowPut(take, id) && !g_pubs; }
int main() {
    reset(); CHECK(PwNatRowPut(4, 7) && g_pubs == 1 && g_clSetN == 1);
    CHECK(!PwNatRowPut(4, 7) && g_pubs == 1);  // the lot has a row
    reset(); g_clSetN = CL_MAX; CHECK(no(4, 7));
    reset(); g_rck = 1; CHECK(no(4, 7) && !g_rowAsks);  // kept objects
    reset(); g_omit = 1; CHECK(no(4, 7) && !g_rowAsks);  // omitted objects
    reset(); g_slot.state = PW_BUSY; CHECK(no(4, 7) && !g_rowAsks);  // the page is not in place
    reset(); CHECK(no(5, 7) && !g_rowAsks);  // no such take
    reset(); CHECK(no(4, 8) && !g_rowAsks);  // the take is another lot's
    reset(); g_packRow = 0; CHECK(no(4, 7) && g_rowAsks == 1);  // the files do not match

    u8 doors[24] = {5};
    reset(); CHECK(PwNatMetaPut(4, doors, 3, 9) && g_metas == 1 && g_pwDoorsLot == 7 && g_pwDoors[0] == 5);
    reset(); CHECK(PwNatMetaPut(4, NULL, 3, 9) && g_pwDoorsLot == 0);  // an earlier take's doors must not go along
    reset(); CHECK(PwNatMetaPut(4, doors, 3, 9) && !g_meta.ea);
    reset(); wcscpy_s(g_pwEa.eaPage, L"eapage"); CHECK(PwNatMetaPut(4, doors, 3, 9) && g_meta.ea == g_pwEa.eaPage && !wcscmp(g_meta.dir, L"pairs"));  // shadow
    reset(); g_lot = 0; CHECK(!PwNatMetaPut(4, doors, 3, 9) && !g_metas);
    reset(); g_n = 0; CHECK(!PwNatMetaPut(4, doors, 3, 9) && !g_metas);
    reset(); g_n = CL_IDS_MAX + 1; CHECK(!PwNatMetaPut(4, doors, 3, 9) && !g_metas);
    reset(); g_dir = 0; CHECK(!PwNatMetaPut(4, doors, 3, 9) && !g_metas);
    printf("pwrow: %s\n", g_bad ? "FAIL" : "ok");
    return g_bad;
}
