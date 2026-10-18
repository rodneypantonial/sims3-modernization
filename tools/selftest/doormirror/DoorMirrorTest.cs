// Usage: node tools/selftest/doormirror/run.ts  (compiles this with mods/ts3fixes/src/DoorMirrorCore.cs)
// Offline self-check of the P3 door mirror records and per-lot table (docs/105 §10.5) with fake doors: record building
// (owner list copied, room fallback, unreadable doors refused), lazy build and epochs, refused or throwing reads keep
// the lot invalid, and a random model run where every mutation is followed by the invalidation the game hooks would
// send: the table must then always answer exactly what a fresh read of the fake doors gives. Exit code 1 on failure.
using System;
using System.Collections.Generic;
using Ts3Fixes;

static class DoorMirrorTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL: " + what); } }

    sealed class FakeDoor
    {
        public ulong Id; public uint Lock = 3; public ulong Owner, OwnerHousehold; public List<ulong> OwnerList = new List<ulong>();
        public int OneWay = DoorRecord.kNoRoom; public int[] Rooms = { 1, 2 }; public int Kind = DoorRecord.kIsDoor; public bool Bound = true;
    }

    static readonly Dictionary<ulong, List<FakeDoor>> sLots = new Dictionary<ulong, List<FakeDoor>>();
    static int sReads;
    static bool sThrow;

    // Same shape as DoorMirror.ReadLotDoors: false on a missing lot or the first door that cannot be mirrored.
    static bool Read(ulong lotId, List<DoorRecord> into)
    {
        sReads++;
        if (sThrow) throw new InvalidOperationException("fake read failure");
        List<FakeDoor> doors;
        if (!sLots.TryGetValue(lotId, out doors)) return false;
        foreach (FakeDoor d in doors)
        {
            if (!d.Bound) return false;
            DoorRecord r = DoorRecord.Make(d.Id, d.Lock, d.Owner, d.OwnerHousehold, d.OwnerList, d.OneWay, d.Rooms, d.Kind);
            if (r == null) return false;
            into.Add(r);
        }
        return true;
    }

    static bool Same(DoorRecord a, FakeDoor d)
    {
        if (a.ObjectId != d.Id || a.LockType != d.Lock || a.LockOwnerId != d.Owner || a.LockOwnerHouseholdId != d.OwnerHousehold
            || a.OneWayRoom != d.OneWay || a.RoomA != d.Rooms[0] || a.RoomB != d.Rooms[1] || a.Kind != d.Kind || a.OwnerList.Length != d.OwnerList.Count) return false;
        for (int i = 0; i < a.OwnerList.Length; i++) if (a.OwnerList[i] != d.OwnerList[i]) return false;
        return true;
    }

    static void Records()
    {
        List<ulong> owners = new List<ulong>(new ulong[] { 11, 12 });
        DoorRecord r = DoorRecord.Make(0x100, 5, 0, 0, owners, 7, new int[] { 3, 4 }, DoorRecord.kIsDoor | DoorRecord.kBarnDoor);
        Check(r != null && r.LockType == 5 && r.OneWayRoom == 7 && r.RoomA == 3 && r.RoomB == 4 && r.Kind == 3, "OwnerList door: fields copied");
        owners.Add(13);
        Check(r.OwnerList.Length == 2 && r.OwnerList[1] == 12, "owner list is a copy, not the game's list");
        r = DoorRecord.Make(0x101, 3, 0, 0, null, DoorRecord.kNoRoom, new int[] { 9 }, 0);
        Check(r != null && r.OwnerList.Length == 0 && r.RoomA == DoorRecord.kNoRoom && r.RoomB == DoorRecord.kNoRoom, "null list and short room array: empty list, no-room pair");
        Check(DoorRecord.Make(0, 3, 0, 0, null, 0, null, 0) == null, "object id 0 refused");
        Check(DoorRecord.Make(0x102, 7, 0, 0, null, 0, null, 0) == null, "lock value outside tLock refused");
        Check(DoorRecord.Make(0x103, 2, 0, 0, null, 0, null, 0) == null, "SelectedHousehold without owner refused");
        Check(DoorRecord.Make(0x104, 2, 21, 0, null, 0, null, 0) != null, "SelectedHousehold with owner kept (homeless owner: household 0)");
        Check(DoorRecord.Make(0x105, 1, 0, 0, null, 0, null, 0) != null, "SelectedActor without owner kept (the game's rule answers it: restricted)");
        for (uint t = 0; t <= DoorRecord.kLockMax; t++)
            Check(DoorRecord.Make(0x106, t, 21, 31, null, 0, null, 0) != null, "every tLock value with an owner kept: " + t);
    }

    static void TableRules()
    {
        sLots.Clear();
        FakeDoor a = new FakeDoor(); a.Id = 0x200;
        FakeDoor b = new FakeDoor(); b.Id = 0x201; b.Lock = 0;
        sLots[1] = new List<FakeDoor>(new FakeDoor[] { a, b });
        sLots[2] = new List<FakeDoor>();
        DoorMirrorTable t = new DoorMirrorTable();
        DoorMirrorTable.LotReader read = Read;
        uint e1, e2, e3;
        sReads = 0;
        DoorRecord[] r1 = t.Get(1, read, out e1);
        Check(r1 != null && r1.Length == 2 && Same(r1[0], a) && Same(r1[1], b) && sReads == 1, "first ask builds");
        DoorRecord[] r2 = t.Get(1, read, out e2);
        Check(r2 == r1 && e2 == e1 && sReads == 1, "second ask: same array, same epoch, no read");
        a.Lock = 0; // an import writes Nobody without a lock event
        Check(t.Get(1, read, out e2) == r1, "without the postfix the table is stale (why the ImportContent postfix exists)");
        t.Invalidate(1);
        DoorRecord[] r3 = t.Get(1, read, out e3);
        Check(e3 != e1 && r3 != r1 && r3[0].LockType == 0 && sReads == 2, "after Invalidate: new epoch, rebuilt with the imported lock");
        DoorRecord[] empty = t.Get(2, read, out e2);
        Check(empty != null && empty.Length == 0 && e2 != e3, "lot without doors: empty table, its own epoch");

        b.Bound = false; // a door whose managed target is not bound yet
        t.Invalidate(1);
        int refused = t.Refused;
        Check(t.Get(1, read, out e1) == null && t.Refused == refused + 1, "unbound door: lot invalid, never defaults");
        Check(t.Get(1, read, out e2) == null && e2 == e1 && t.Refused == refused + 2, "refused lot is read again at the next ask, epoch unchanged");
        b.Bound = true;
        r1 = t.Get(1, read, out e2);
        Check(r1 != null && r1.Length == 2 && e2 == e1, "bound again: built under the same epoch");
        Check(t.Get(3, read, out e3) == null, "unknown lot: invalid");

        uint before1, before2, after1, after2;
        t.Get(1, read, out before1); t.Get(2, read, out before2);
        t.InvalidateAll();
        int reads = sReads;
        t.Get(1, read, out after1); t.Get(2, read, out after2);
        Check(after1 != before1 && after2 != before2 && after1 != after2 && sReads == reads + 2, "InvalidateAll: every lot new epoch and rebuilt");

        t.Invalidate(2);
        uint again;
        t.Get(1, read, out again);
        Check(again == after1, "Invalidate of one lot leaves the other's epoch");

        sThrow = true;
        t.Invalidate(1);
        Check(t.Get(1, read, out e1) == null, "a throwing read: lot invalid, no exception out");
        sThrow = false;
        Check(t.Get(1, read, out e1) != null, "next ask after the throw builds");
    }

    // Random lots and doors; every mutation is followed by the invalidation its game hook sends (lock change: that
    // lot; load: all). After any op, a valid answer must equal a fresh read and an epoch seen with valid records must
    // still mean the same records.
    static void RandomModel()
    {
        Random rnd = new Random(105);
        for (int run = 0; run < 50; run++)
        {
            sLots.Clear();
            ulong next = 0x1000;
            for (ulong lot = 1; lot <= 6; lot++)
            {
                List<FakeDoor> doors = new List<FakeDoor>();
                int n = rnd.Next(0, 5);
                for (int i = 0; i < n; i++) { FakeDoor d = new FakeDoor(); d.Id = next++; d.Lock = (uint)rnd.Next(0, 7); d.Owner = d.Lock == 2 ? 50UL : 0UL; doors.Add(d); }
                sLots[lot] = doors;
            }
            DoorMirrorTable t = new DoorMirrorTable();
            DoorMirrorTable.LotReader read = Read;
            Dictionary<ulong, KeyValuePair<uint, DoorRecord[]>> seen = new Dictionary<ulong, KeyValuePair<uint, DoorRecord[]>>();
            for (int op = 0; op < 400; op++)
            {
                ulong lot = (ulong)rnd.Next(1, 7);
                List<FakeDoor> doors = sLots[lot];
                int k = rnd.Next(10);
                if (k < 3 && doors.Count > 0)
                {
                    FakeDoor d = doors[rnd.Next(doors.Count)];
                    d.Lock = (uint)rnd.Next(0, 7); d.Owner = d.Lock == 2 ? 60UL : 0UL; d.OwnerHousehold = d.Owner == 0 ? 0UL : 70UL;
                    if (rnd.Next(3) == 0) d.OwnerList.Add((ulong)rnd.Next(100));
                    t.Invalidate(lot);
                }
                else if (k == 3 && doors.Count > 0)
                {
                    doors[rnd.Next(doors.Count)].Bound = rnd.Next(2) == 0;
                    t.Invalidate(lot);
                }
                else if (k == 4)
                {
                    FakeDoor d = new FakeDoor(); d.Id = next++; doors.Add(d); // door placed on the lot
                    t.Invalidate(lot);
                }
                else if (k == 5 && rnd.Next(8) == 0) t.InvalidateAll();
                else
                {
                    uint e;
                    DoorRecord[] r = t.Get(lot, read, out e);
                    bool allBound = true;
                    foreach (FakeDoor d in doors) allBound &= d.Bound;
                    if (!allBound) { Check(r == null, "run " + run + " op " + op + ": unbound door answered"); continue; }
                    Check(r != null && r.Length == doors.Count, "run " + run + " op " + op + ": bound lot not built");
                    if (r == null || r.Length != doors.Count) continue;
                    for (int i = 0; i < r.Length; i++) Check(Same(r[i], doors[i]), "run " + run + " op " + op + ": stale record");
                    KeyValuePair<uint, DoorRecord[]> old;
                    if (seen.TryGetValue(lot, out old) && old.Key == e) Check(old.Value == r, "run " + run + " op " + op + ": same epoch, other records");
                    seen[lot] = new KeyValuePair<uint, DoorRecord[]>(e, r);
                }
            }
        }
    }

    static int Main()
    {
        Records();
        TableRules();
        RandomModel();
        Console.WriteLine(sFails == 0 ? "doormirror selftest: all checks passed" : "doormirror selftest: " + sFails + " failures");
        return sFails == 0 ? 0 : 1;
    }
}
