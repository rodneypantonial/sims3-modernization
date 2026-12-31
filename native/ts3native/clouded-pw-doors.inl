// Page writer: the two front door ids of resource 07CD07EC, read from the live lot entry. Never from the +0x878 record: that
// copy is refreshed only by load and save. Included by clouded.cpp after clouded-pw-ic.inl. Read only, sim thread.
// Entry offsets read in the exe: Steam 1.67 (0x6321A0, 0x631AF0), EA 1.69 (0x633790, 0x633090). Retail 1.67: not read.
static const bool PW_DOORS_KNOWN = TS3A_PICK(true, true, false);
typedef int(__thiscall* PwLockFn)(void* lock, const DWORD* deadline);
typedef void(__thiscall* PwUnlockFn)(void* lock);
static PwLockFn g_pwDoorLock = (PwLockFn)(uintptr_t)TS3A(0x004E16F0);        // tests point these two elsewhere
static PwUnlockFn g_pwDoorUnlock = (PwUnlockFn)(uintptr_t)TS3A(0x004E17B0);
static const DWORD PW_DOOR_PORTALS = 4096;  // far above any lot: a longer vector is not a portal list
enum { kPwDoorOff = -1, kPwDoorWorld = -2, kPwDoorBusy = -3, kPwDoorEntry = -4, kPwDoorShape = -5, kPwDoorFault = -19 };
// under the routing lock. No entry (unknown lot, the active lot) is unknown, never "no doors"
static int PwDoorsRead(const u8* rw, DWORD lo, DWORD hi, DWORD* rec) {
    const u8* p = rw[0x974] ? *(const u8* const*)(rw + 0x95C) : NULL;  // RoutingWorld_GetLotPlanner 0x829BC0
    if (!p) return kPwDoorWorld;
    const u8* e;
    if (LtFind(p, lo, hi, &e) != LT_OK || !e) return kPwDoorEntry;
    if (*(const DWORD*)(e + 0x20) || e[0x8D]) return kPwDoorShape;  // version 3 record, or an edit under way
    const DWORD begin = *(const DWORD*)(e + 0x44), end = *(const DWORD*)(e + 0x48);
    const DWORD n = (end - begin) / 4;  // end below begin wraps far past the bound
    if (((end - begin) & 3) || (begin & 3) || n > PW_DOOR_PORTALS || (n && !begin)) return kPwDoorShape;
    rec[0] = 5, rec[1] = 2;
    for (int k = 0; k < 2; k++) {
        const DWORD i = *(const DWORD*)(e + 0x18 + 4 * k);  // -1, out of range and a null portal: id 0, as EA
        const u8* pt = i < n ? (const u8*)(uintptr_t)((const DWORD*)(uintptr_t)begin)[i] : NULL;
        if ((uintptr_t)pt & 3) return kPwDoorShape;
        rec[2 + 2 * k] = pt ? *(const DWORD*)(pt + 8) : 0;
        rec[3 + 2 * k] = pt ? *(const DWORD*)(pt + 0xC) : 0;
    }
    return 1;
}
// into: byte[24]. 1 = written (both ids may be 0), below 0 = unknown and into is untouched
static int __cdecl ClIcPwDoors(DWORD lo, DWORD hi, void* into) {
    if (!PW_DOORS_KNOWN || !g_clLive || !into || !PwIcOnSim()) return kPwDoorOff;
    __try {
        if (*(const uint32_t*)((const u8*)into + 8) != 24) return kPwDoorOff;
        u8* rw = g_srWorldGet();
        if (!rw) return kPwDoorWorld;
        const DWORD now = 0;  // one try, never a wait (and no job pump: that is for a non-zero deadline)
        if (g_pwDoorLock(rw + 0x918, &now) <= 0) return kPwDoorBusy;
        DWORD rec[6];
        int rc = kPwDoorFault;
        __try {
            rc = PwDoorsRead(rw, lo, hi, rec);
        } __except (EXCEPTION_EXECUTE_HANDLER) {}
        g_pwDoorUnlock(rw + 0x918);
        if (rc == 1) memcpy((u8*)into + 16, rec, sizeof rec);
        return rc;
    } __except (EXCEPTION_EXECUTE_HANDLER) { return kPwDoorFault; }
}
