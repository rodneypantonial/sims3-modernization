using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // Game-independent half of the P3 door mirror (docs/105 §10.5): the per-door record and the per-lot table with its
    // epochs. No game types here, so tools/selftest/doormirror can compile it outside the game. DoorMirror.cs reads the
    // doors and holds the CommonDoor.ImportContent postfix.

    // One door of a lot, as the door handler (CommonDoor.IsAllowedThrough, docs/105 §3 row 4a) reads it: the four lock
    // fields plus the class facts it tests, and the room pair its portals join.
    public sealed class DoorRecord
    {
        public const int kNoRoom = 36863;   // the game's "no room" id (one-way default, GetRoomConnections fallback)
        public const uint kLockMax = 6;     // CommonDoor.tLock: Nobody 0, SelectedActor 1, SelectedHousehold 2, Anybody 3, Pets 4, OwnerList 5, VIPRoom 6
        public const uint kSelectedHousehold = 2;
        // Kind bits: Door (the only class the Sim handler asks, docs/103 §1), IBarnDoor, GateDouble, IElectronicGate,
        // GameObject.CanLargeAnimalUse, DoorSingleGender (its own rule, tier P, docs/105 §3 row 4b).
        public const int kIsDoor = 1, kBarnDoor = 2, kGateDouble = 4, kElectronicGate = 8, kLargeAnimalUse = 16, kSingleGender = 32;

        public ulong ObjectId;              // the portal owner id: the key of the native portal answer (docs/105 §2)
        public uint LockType;               // mLockType
        public ulong LockOwnerId;           // mLockOwner.SimDescriptionId, 0 = no owner
        public ulong LockOwnerHouseholdId;  // mLockOwner.Household.HouseholdId, 0 = none
        public ulong[] OwnerList;           // copy of mOwnerList (SimDescription ids), never the game's list
        public int OneWayRoom;              // mOneWayDestinationRoomId, kNoRoom = both ways
        public int RoomA, RoomB;            // GetRoomConnections(): the two rooms this door's portals join
        public int Kind;

        // The record of one door, or null when the door cannot be mirrored and its lot must stay invalid: no object id,
        // a lock value outside tLock, or SelectedHousehold with no owner (the game's rule would throw on it, so only the
        // game's own code may answer that door).
        public static DoorRecord Make(ulong objectId, uint lockType, ulong ownerId, ulong ownerHouseholdId, IList<ulong> ownerList,
                                      int oneWayRoom, int[] rooms, int kind)
        {
            if (objectId == 0 || lockType > kLockMax || (lockType == kSelectedHousehold && ownerId == 0)) return null;
            DoorRecord r = new DoorRecord();
            r.ObjectId = objectId;
            r.LockType = lockType;
            r.LockOwnerId = ownerId;
            r.LockOwnerHouseholdId = ownerHouseholdId;
            r.OwnerList = new ulong[ownerList == null ? 0 : ownerList.Count];
            for (int i = 0; i < r.OwnerList.Length; i++) r.OwnerList[i] = ownerList[i];
            r.OneWayRoom = oneWayRoom;
            bool two = rooms != null && rooms.Length >= 2;
            r.RoomA = two ? rooms[0] : kNoRoom;
            r.RoomB = two ? rooms[1] : kNoRoom;
            r.Kind = kind;
            return r;
        }
    }

    // Per-lot door records, built lazily on the sim thread at the first ask after an invalidation (docs/105 §10.3 point
    // 1, §10.4.5). Epoch: a number that changes every time a lot is invalidated, so a reader that kept the records of
    // epoch E knows they are still current while Get answers E with a non-null array.
    public sealed class DoorMirrorTable
    {
        // Appends the lot's door records to into; false = some door could not be read (the lot stays invalid).
        public delegate bool LotReader(ulong lotId, List<DoorRecord> into);

        sealed class Entry { public uint Epoch; public DoorRecord[] Doors; } // Doors null = invalid

        readonly Dictionary<ulong, Entry> mLots = new Dictionary<ulong, Entry>();
        readonly List<DoorRecord> mScratch = new List<DoorRecord>();
        uint mClock;
        public int Builds, Refused, Invalidations;

        Entry EntryOf(ulong lotId)
        {
            Entry e;
            if (!mLots.TryGetValue(lotId, out e)) { e = new Entry(); e.Epoch = ++mClock; mLots[lotId] = e; }
            return e;
        }

        // The lot's records (built by read when invalid), or null when read refused or threw; the epoch is the lot's
        // current one either way. A refused lot is read again at the next call.
        public DoorRecord[] Get(ulong lotId, LotReader read, out uint epoch)
        {
            Entry e = EntryOf(lotId);
            epoch = e.Epoch;
            if (e.Doors != null) return e.Doors;
            mScratch.Clear();
            bool ok;
            try { ok = read(lotId, mScratch); } catch (Exception) { ok = false; }
            if (!ok) { Refused++; return null; }
            Builds++;
            return e.Doors = mScratch.ToArray();
        }

        public void Invalidate(ulong lotId)
        {
            Entry e = EntryOf(lotId);
            e.Doors = null;
            e.Epoch = ++mClock;
            Invalidations++;
        }

        public void InvalidateAll()
        {
            foreach (Entry e in mLots.Values) { e.Doors = null; e.Epoch = ++mClock; }
            Invalidations++;
        }
    }
}
