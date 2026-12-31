using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F8 (docs/1064): sports, protest, field trip, trick-or-treat, lecture, NPC birthday. Stub. Switch farevmisc (default off, needs farevents); counter slots 9420-9429.
    public static partial class Fixes
    {
        const int kFevMiscSlot = 9420;
        static void FevMiscRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
