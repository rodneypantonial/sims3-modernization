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
    }
}
