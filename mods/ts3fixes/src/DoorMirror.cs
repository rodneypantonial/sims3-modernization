using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.SimIFace;
using Sims3.SimIFace.CustomContent;

namespace Ts3Fixes
{
    // Managed side of the P3 door mirror (docs/105 §10.5, plan in §10.4.5), switch doormirror (tuning kDoorMirror,
    // default off). The native snapshot (ts3native snap.cpp) answers door portals from a per-lot table of the lot's
    // managed doors instead of asking script. This file builds that table on the sim thread and keeps it current:
    // - DoorMirror.GetLotDoors(lotId, out epoch): the lot's door records, built at the first ask after an invalidation;
    //   null = the lot is invalid (switch off, lot gone, or a door that cannot be read): take the guard path.
    // - DoorMirror.Invalidate(lotId) / InvalidateAll(): for the native invalidation sources (docs/76 load epoch 5, 7, 9,
    //   0x0A, lot added 0x0D, lot bounds 0x0F, build/buy exit). The binding to the native export is pending (§10.5).
    // - A postfix on CommonDoor.ImportContent (every door subclass chains to it, incl. the closed ElectronicGate) marks
    //   the door's lot invalid after the import wrote mLockType, which raises no lock event (docs/105 §10.1).
    // A door with no bound managed target is not in the lot's managed object query, so the native side must treat a
    // portal owner id with no record as unknown (guard path), never as Anybody (§10.4.5 point 3).
    // Counters: [102] door imports seen, [103] lot invalidations, [104] lot tables built, [105] builds refused.
    public static partial class Fixes
    {
        static bool sDoorImportReady;

        static void ApplyDoorMirror()
        {
            sDoorImportReady = Patch(typeof(CommonDoor), "ImportContent", new Type[] { typeof(ResKeyTable), typeof(ObjectIdTable), typeof(IPropertyStreamReader) },
                                     typeof(DoorImportHook), "ImportHook", "ImportOrig");
        }

        // Interface for the native binding (docs/105 §10.5). Sim thread only, like every caller of managed game code.
        public static class DoorMirror
        {
            static readonly DoorMirrorTable sTable = new DoorMirrorTable();
            static readonly DoorMirrorTable.LotReader sRead = ReadLotDoors;

            public static DoorRecord[] GetLotDoors(ulong lotId, out uint epoch)
            {
                if (!ShortcutOn("doormirror")) { epoch = 0; return null; }
                int built = sTable.Builds, refused = sTable.Refused;
                DoorRecord[] r = sTable.Get(lotId, sRead, out epoch);
                int[] c = PatchCounters();
                c[104] += sTable.Builds - built;
                c[105] += sTable.Refused - refused;
                return r;
            }

            public static void Invalidate(ulong lotId) { sTable.Invalidate(lotId); PatchCounters()[103]++; }

            public static void InvalidateAll() { sTable.InvalidateAll(); PatchCounters()[103]++; }

            // Every CommonDoor on the lot (Lot.GetObjects, the native lot object query); false on the first door that is
            // gone or whose lock state cannot be mirrored (DoorRecord.Make).
            static bool ReadLotDoors(ulong lotId, List<DoorRecord> into)
            {
                Lot lot = LotManager.GetLot(lotId);
                if (lot == null || lot.HasBeenDestroyed) return false;
                foreach (CommonDoor d in lot.GetObjects<CommonDoor>())
                {
                    if (d == null || d.HasBeenDestroyed) return false;
                    SimDescription owner = d.LockOwner;
                    Household h = owner != null ? owner.Household : null;
                    int kind = (d is Door ? DoorRecord.kIsDoor : 0) | (d is IBarnDoor ? DoorRecord.kBarnDoor : 0)
                             | (d is GateDouble ? DoorRecord.kGateDouble : 0) | (d is IElectronicGate ? DoorRecord.kElectronicGate : 0)
                             | (d.CanLargeAnimalUse ? DoorRecord.kLargeAnimalUse : 0) | (d is DoorSingleGender ? DoorRecord.kSingleGender : 0);
                    DoorRecord r = DoorRecord.Make(d.ObjectId.Value, (uint)d.LockType, owner != null ? owner.SimDescriptionId : 0,
                                                   h != null ? h.HouseholdId : 0, d.OwnerList, d.OneWayRoomDestinationId, d.GetRoomConnections(), kind);
                    if (r == null) return false;
                    into.Add(r);
                }
                return true;
            }
        }

        // Postfix on CommonDoor.ImportContent (docs/105 §10.3 point 2): after the game's body, mark the door's lot invalid
        // and log the imported lock type. Runs whatever the switch says, so a table built while the switch was on is
        // never kept stale; it only touches our own table.
        public class DoorImportHook
        {
            public bool ImportHook(ResKeyTable resKeyTable, ObjectIdTable objIdTable, IPropertyStreamReader reader)
            {
                bool result = ImportOrig(resKeyTable, objIdTable, reader);
                if (!sDoorImportReady) return result;
                try
                {
                    CommonDoor door = (CommonDoor)(object)this;
                    Lot lot = door.LotCurrent;
                    if (lot != null) DoorMirror.Invalidate(lot.LotId); else DoorMirror.InvalidateAll();
                    PatchCounters()[102]++;
                    if (ShortcutOn("doormirror"))
                        ShortcutLog("door import " + door.ObjectId.Value.ToString("X") + " lot " + (lot != null ? lot.LotId.ToString("X") : "none") + " lock " + door.LockType);
                }
                catch (Exception) { DoorMirror.InvalidateAll(); }
                return result;
            }
            public bool ImportOrig(ResKeyTable resKeyTable, ObjectIdTable objIdTable, IPropertyStreamReader reader) { return false; } // receives CommonDoor.ImportContent's original header
        }
    }
}
