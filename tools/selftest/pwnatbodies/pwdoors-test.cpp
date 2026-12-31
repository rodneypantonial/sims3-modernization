// The door ids of clouded-pw-doors.inl over a fake routing world and lot table; LtFind is lotfd.cpp's own.
#include <windows.h>
#include <stdint.h>
#include <stdio.h>
#include <string.h>
typedef unsigned char u8;
#define TS3A(x) (x)
#define TS3A_PICK(steam, ea, retail) steam
static u8* g_wm;
static u8* const* g_srWmSlot = &g_wm;
static u8* g_rw;
static u8* g_srWorldGet() { return g_rw; }
static bool g_clLive = true, g_onSim = true;
static bool PwIcOnSim() { return g_onSim; }
#include "ltfind.inl"
#include "clouded-pw-doors.inl"
static int g_bad;
#define CHECK(c) do { if (!(c)) printf("FAIL line %d: %s\n", __LINE__, #c), g_bad = 1; } while (0)
static __declspec(align(16)) u8 world[0xA00], planner[0x100], node[0x200], wm[0x100], act[0x100], portal[2][0x20];
static DWORD buckets[4], vec[3];
static const DWORD LO = 8, HI = 7;
static int g_locks, g_unlocks, g_busy, g_deadline;
static int __fastcall fakeLock(void* l, void*, const DWORD* d) { g_deadline = (int)*d; if (l != world + 0x918 || g_busy) return g_busy; return ++g_locks; }
static void __fastcall fakeUnlock(void* l, void*) { if (l == world + 0x918) g_unlocks++; }
static u8* const E = node + 0x10;
static DWORD& at(u8* p, int off) { return *(DWORD*)(p + off); }
static void reset() {
    memset(world, 0, sizeof world), memset(planner, 0, sizeof planner), memset(node, 0, sizeof node), memset(act, 0, sizeof act), memset(portal, 0, sizeof portal);
    g_rw = world, g_wm = wm, g_clLive = g_onSim = true, g_busy = g_locks = g_unlocks = 0, g_deadline = -1;
    g_pwDoorLock = (PwLockFn)(void*)fakeLock, g_pwDoorUnlock = (PwUnlockFn)(void*)fakeUnlock;
    *(u8**)(wm + 0xB0) = act, at(act, 0x48) = 1;
    world[0x974] = 1, *(u8**)(world + 0x95C) = planner;
    buckets[LO % 2] = (DWORD)(uintptr_t)node, buckets[1 - LO % 2] = 0, buckets[2] = 0;
    at(planner, 0x4C) = (DWORD)(uintptr_t)buckets, at(planner, 0x50) = 2;
    at(node, 0) = at(E, 0) = LO, at(node, 4) = at(E, 4) = HI;
    for (int i = 0; i < 2; i++) at(portal[i], 8) = 0x100 + i, at(portal[i], 0xC) = 0x200 + i, vec[i] = (DWORD)(uintptr_t)portal[i];
    vec[2] = 0;
    at(E, 0x18) = 1, at(E, 0x1C) = 0, at(E, 0x44) = (DWORD)(uintptr_t)vec, at(E, 0x48) = (DWORD)(uintptr_t)(vec + 3);
}
struct Arr { DWORD head[2], len, pad; DWORD v[6]; };
static Arr a;
static int take(DWORD lo = LO, DWORD hi = HI) { memset(&a, 0xCD, sizeof a); a.len = 24; return ClIcPwDoors(lo, hi, &a); }
static bool rec(DWORD a0, DWORD a1, DWORD b0, DWORD b1) { return a.v[0] == 5 && a.v[1] == 2 && a.v[2] == a0 && a.v[3] == a1 && a.v[4] == b0 && a.v[5] == b1; }
static bool untouched() { return a.v[0] == 0xCDCDCDCD && a.v[5] == 0xCDCDCDCD; }
#define UNKNOWN(rc) do { const int r_ = take(); CHECK(r_ == (rc) && untouched() && g_locks == g_unlocks); } while (0)
int main() {
    reset(); CHECK(take() == 1 && rec(0x101, 0x201, 0x100, 0x200) && g_locks == 1 && g_unlocks == 1 && g_deadline == 0);
    reset(); at(E, 0x18) = at(E, 0x1C) = 0xFFFFFFFF; CHECK(take() == 1 && rec(0, 0, 0, 0));                       // no doors, from a real entry
    reset(); at(E, 0x44) = at(E, 0x48) = 0; CHECK(take() == 1 && rec(0, 0, 0, 0));                                // no portals
    reset(); at(E, 0x18) = 3, at(E, 0x1C) = 2; CHECK(take() == 1 && rec(0, 0, 0, 0));                             // past the end, a null portal
    reset(); CHECK(take(LO + 2) == kPwDoorEntry && untouched());                                                    // another lot
    reset(); buckets[0] = buckets[1] = 0; UNKNOWN(kPwDoorEntry);                                                   // no entry
    reset(); at(act, 0x48) = LO, at(act, 0x4C) = HI; UNKNOWN(kPwDoorEntry);                                        // the active lot
    reset(); at(planner, 0x50) = 0; UNKNOWN(kPwDoorEntry);
    reset(); g_wm = NULL; UNKNOWN(kPwDoorEntry);
    reset(); g_rw = NULL; UNKNOWN(kPwDoorWorld);
    reset(); world[0x974] = 0; UNKNOWN(kPwDoorWorld);
    reset(); *(u8**)(world + 0x95C) = NULL; UNKNOWN(kPwDoorWorld);
    reset(); g_busy = -2; UNKNOWN(kPwDoorBusy); CHECK(!g_unlocks);
    reset(); at(E, 0x20) = 1; UNKNOWN(kPwDoorShape);
    reset(); E[0x8D] = 1; UNKNOWN(kPwDoorShape);
    reset(); at(E, 0x48) = at(E, 0x44) - 4; UNKNOWN(kPwDoorShape);
    reset(); at(E, 0x48) = at(E, 0x44) + 6; UNKNOWN(kPwDoorShape);
    reset(); at(E, 0x18) = at(E, 0x1C) = 0xFFFFFFFF, at(E, 0x44) += 2, at(E, 0x48) += 2; UNKNOWN(kPwDoorShape);
    reset(); at(E, 0x44) = 0, at(E, 0x48) = 8; UNKNOWN(kPwDoorShape);
    reset(); at(E, 0x48) = at(E, 0x44) + 4 * (PW_DOOR_PORTALS + 1); UNKNOWN(kPwDoorShape);
    reset(); vec[0] += 1; UNKNOWN(kPwDoorShape);
    reset(); vec[0] = 0x10; UNKNOWN(kPwDoorFault);       // a bad pointer at the second id: nothing half written
    reset(); at(E, 0x44) = 0x10, at(E, 0x48) = 0x18; UNKNOWN(kPwDoorFault);
    reset(); g_clLive = false; UNKNOWN(kPwDoorOff);
    reset(); g_onSim = false; UNKNOWN(kPwDoorOff);
    reset(); memset(&a, 0xCD, sizeof a); a.len = 16; CHECK(ClIcPwDoors(LO, HI, &a) == kPwDoorOff && untouched() && !g_locks);
    CHECK(ClIcPwDoors(LO, HI, NULL) == kPwDoorOff);
    printf(g_bad ? "pwdoors FAILED\n" : "pwdoors ok\n");
    return g_bad;
}
