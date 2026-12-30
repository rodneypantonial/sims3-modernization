using System.Collections.Generic;

namespace Ts3Fixes
{
    // Check-ins and VIP rooms of a resort that is out (docs/handoff/resort-guests-1230.md). Pure: no game types, selftest resortguests.
    public static class ResortGuestCore
    {
        // EA forgets a VIP door when the door is disposed; our drop is not a removal
        public static bool KeepDoor(bool on, bool ourDrop) { return on && ourDrop; }

        // EA's refresh drops every door it cannot find; with the lot out it finds none
        public static bool SkipRefresh(bool on, bool lotOut) { return on && lotOut; }

        // An object came back under a new id. False when the old id is a live door or tower of this very resort: the reference is to that one.
        public static bool MayMove(bool on, bool oldLiveHere) { return on && !oldLiveHere; }

        public static bool MoveDoor<K>(List<K> doors, K from, K to)
        {
            int i = doors.IndexOf(from);
            if (i < 0) return false;
            if (doors.Contains(to)) doors.RemoveAt(i); else doors[i] = to;
            return true;
        }
    }
}
