using System.Collections.Generic;

namespace Ts3Fixes
{
    // Hired resort staff kept while a lot is out (docs/handoff/resort-staff-1228.md). Pure: no game types, selftest resortstaff.
    // EA deletes a staff record in two ways: the object's Dispose, and a staffing pass that does not find the object.
    public sealed class ResortStaffCore
    {
        // lot out -> ids of its objects; null = ids not known (left out at world load without a mark)
        readonly Dictionary<ulong, List<ulong>> mOut = new Dictionary<ulong, List<ulong>>();

        public void Clear() { mOut.Clear(); }
        public int Count { get { return mOut.Count; } }
        public void Out(ulong lot, List<ulong> ids) { mOut[lot] = ids; }

        // Dispose: only our own drop of that lot keeps the record, so a sale deletes it whatever other lot is out.
        public bool KeepOnDispose(ulong droppingLot, ulong id)
        {
            List<ulong> ids;
            return droppingLot != 0 && mOut.TryGetValue(droppingLot, out ids) && ids != null && ids.Contains(id);
        }

        // Staffing pass: an object that is not found may be on any lot that is out; a sale never comes this way.
        public bool KeepOnPass(bool found, bool anyLotOut) { return !found && (anyLotOut || mOut.Count > 0); }

        // The lot is in again: its ids, for the check that each object came back. A failed page-in never asks.
        public List<ulong> In(ulong lot)
        {
            List<ulong> ids;
            if (!mOut.TryGetValue(lot, out ids)) return new List<ulong>();
            mOut.Remove(lot);
            return ids ?? new List<ulong>();
        }

        // An object came back under a new id: its record replaces the empty one its start-up registered. The caller ends the
        // replaced record's shift (gone).
        public static bool Move<K, T>(Dictionary<K, T> records, K from, K to, out T replaced) where T : class
        {
            T rec;
            replaced = null;
            if (!records.TryGetValue(from, out rec)) return false;
            records.TryGetValue(to, out replaced);
            records.Remove(from);
            records[to] = rec;
            return true;
        }
    }
}
