// Page writer: what clouded-pw-ic.inl needs from clouded.cpp around the pack job. Sim thread.
static bool PwNatMetaPut(uint32_t take, const u8* doors, DWORD count, DWORD census) {
    PwJob j = {take, g_pwEa.id, g_pwEa.gen};
    static ClU64 ids[CL_IDS_MAX];
    const DWORD lot = ClFindLotWalk(g_pwEa.id);
    const int n = lot ? ClLotObjectsInto(lot, ids, CL_IDS_MAX) : -1;
    if (n <= 0 || n > (int)CL_IDS_MAX) return false;  // over the cap: refused
    wchar_t dir[MAX_PATH];
    if (!ClDir(dir)) return false;
    PwMeta m = {dir, g_clGuid, g_clTicks, ClWorldHash(), ClStamp(), count, census, ids, (DWORD)n};
    if (g_pwEa.eaPage[0]) m.dir = PwPairDir(), m.ea = g_pwEa.eaPage;  // shadow
    g_pwDoorsLot = 0;
    if (doors) memcpy(g_pwDoors, doors, sizeof g_pwDoors), g_pwDoorsLot = g_pwEa.id;
    return PwPackMeta(&j, &m);
}
// The page is in place: its row, then the publish lines of OutWrite. false = no row, the page is the take's to cancel
static bool PwNatRowPut(uint32_t take, ClU64 id) {
    if (g_clSetN >= CL_MAX) return false;
    for (int i = 0; i < g_clSetN; i++)
        if (g_clSet[i].id == id) return false;
    // shortcut: a lot with kept or omitted objects is refused, the page writer records neither yet
    if (ClRckCount(id) || ClOmitCount(id)) return false;
    ClPageHdr h;
    wchar_t page[MAX_PATH];
    AcquireSRWLockShared(&g_pwLock);
    const PwSlot* s = PwFind(take);
    const bool have = s && s->state == PW_DONE && s->job.lotId == id;
    if (have) h = s->hdr, wcscpy_s(page, s->page);
    ReleaseSRWLockShared(&g_pwLock);
    if (!have || !PwPackRow(take, false, &g_clSet[g_clSetN])) return false;
    ClRowPublish(page, h);
    Log("clouded: pwnat row lot=0x%016I64X gen=%lu objects=%lu bytes=%lu left=%d", id, h.generation, h.objectCount, h.pkgLength, g_clSetN);
    return true;
}
