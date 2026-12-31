// Page writer WP1, third seal step: EA's lot resource and key table out of the finished temp, with our script to the pack job.
// Needs clouded-pw-pack.inl, clouded-carry.inl and clouded-pw-native.inl before it. Sim thread; the file work is the pack job's.
static const DWORD PW_T_DOORS = 0x07CD07EC;  // the lot's two front door ids, group 0, instance = lot (docs/1060)
static uint8_t g_pwDoors[24];
static ClU64 g_pwDoorsLot;  // the lot g_pwDoors belongs to, 0 = this take has none
static const DWORD PW_T_KEYS = 0x05ED1226;  // the lot's key table; not checked in a real temp yet, so a miss logs what is there

// The group of the (type, inst) ClDbpf picks (the last match), which does not compare it; ~0 = none. types: every type:group.
// p passed ClDbpf with a count above 0, so its index is whole.
static DWORD PwSealIndex(const u8* p, DWORD type, ClU64 inst, char* types, size_t cap) {
    const DWORD count = *(const DWORD*)(p + 36), *q = (const DWORD*)(p + *(const DWORD*)(p + 64)), flags = *q++;
    DWORD k[4] = {0, 0, 0, 0}, group = ~0u;
    size_t at = 0;
    for (int i = 0; i < 4; i++)
        if (flags & (1u << i)) k[i] = *q++;
    for (DWORD e = 0; e < count; e++, q += 4) {
        for (int i = 0; i < 4; i++)
            if (!(flags & (1u << i))) k[i] = *q++;
        if (k[0] == type && ((ClU64)k[2] << 32 | k[3]) == inst) group = k[1];
        if (types && at + 20 < cap) at += sprintf_s(types + at, cap - at, " %08lX:%08lX", k[0], k[1]);
    }
    return group;
}
// One resource unpacked (malloc); NULL = missing, empty, too big or bad packing
static u8* PwSealRes(const u8* p, DWORD n, DWORD type, DWORD group, ClU64 inst, uint32_t* len) {
    DWORD size = 0, loc[3] = {0, 0, 0};
    if (ClDbpf(p, n, type, inst, &size, loc) <= 0 || !size || !loc[1] || loc[1] >= PW_PAGE_MAX || PwSealIndex(p, type, inst, NULL, 0) != group) return NULL;
    u8* out = (u8*)malloc(loc[1]);
    const int r = out ? ClCarryUnpack(p + loc[0], size, loc, out, loc[1]) : 0;
    if (r <= 0) return free(out), (u8*)NULL;
    *len = (uint32_t)r;
    return out;
}
static const char* PwSealMeta(uint32_t take, ClU64 id, DWORD gen) {  // NULL = PwPackMeta was called for exactly this take
    AcquireSRWLockShared(&g_pwLock);
    const PwSlot* s = PwFind(take);
    const char* why = !s || s->state != PW_META ? "no PwPackMeta of this take" : NULL;
    if (!why && s->job.lotId != id) why = "PwPackMeta names another lot";
    if (!why && s->job.gen != gen) why = "PwPackMeta names another generation";
    ReleaseSRWLockShared(&g_pwLock);
    return why;
}
// PwNatEa.post. shortcut: read (below 16 MB) and unpack are one call, split them when the logged us nears 200 ms
static int PwSealPost(const wchar_t* temp, ClU64 id, DWORD gen, uint32_t take, uint8_t* script, uint32_t len) {
    const LONGLONG q0 = ClQpc();
    PwJob j = {take, id, gen, {script}, {len}, {CL_T_SCRIPT, CL_T_OBJECTS, PW_T_KEYS}, {0, 0, CL_TABLE_GROUP}, {1, id, id}, 3};
    char types[256] = "";
    DWORD n = 0, err = 0, size = 0;
    const bool have = script && len;
    const char* why = have ? PwSealMeta(take, id, gen) : "no script part";
    int rc = !have ? kPwNatNoScript : why ? kPwNatMeta : 0;
    u8* p = rc ? NULL : ClReadAll(temp, &n, &err);
    if (!rc && (!p || ClDbpf(p, n, 0, 0, &size) <= 0)) rc = kPwNatTemp, why = "temp not readable or no package";
    if (!rc) j.res[1] = PwSealRes(p, n, j.type[1], j.group[1], id, &j.len[1]);
    if (!rc && !j.res[1]) rc = kPwNatLotRes, why = "lot resource missing, empty or bad, found";
    if (!rc) j.res[2] = PwSealRes(p, n, j.type[2], j.group[2], id, &j.len[2]);
    if (!rc && !j.res[2]) rc = kPwNatKeys, why = "key table missing, empty or bad, found";
    if (rc == kPwNatLotRes || rc == kPwNatKeys) PwSealIndex(p, 0, 0, types, sizeof types);
    free(p);
    if (!rc && g_pwDoorsLot == id) {
        u8* d = (u8*)malloc(sizeof g_pwDoors);
        if (d) memcpy(d, g_pwDoors, sizeof g_pwDoors), j.res[3] = d, j.len[3] = sizeof g_pwDoors, j.type[3] = PW_T_DOORS, j.inst[3] = id, j.n = 4;
        else rc = kPwNatPack, why = "no memory for the doors";
    }
    if (!rc && !PwPackPost(&j)) rc = kPwNatPack, why = "pack job not taken";
    if (!rc) return Log("clouded: pwnat pack posted lot=0x%016I64X take=%u gen=%lu temp=%lu us=%lu", id, take, gen, n, ClUs(ClQpc() - q0)), 1;
    for (int i = 0; i < 4; i++) free((void*)j.res[i]);
    Log("clouded: pwnat seal refused lot=0x%016I64X take=%u gen=%lu rc=%d error=%lu: %s%s", id, take, gen, rc, err, why, types);
    return rc;
}
static int PwSealPoll(uint32_t take) {  // PwNatEa.poll
    uint32_t crc = 0, bytes = 0;
    const int r = PwPackPoll(take, &crc, &bytes);
    if (r < 0) return Log("clouded: pwnat pack failed or lost take=%u rc=%d", take, r), kPwNatPack;
    return r == 0;
}
