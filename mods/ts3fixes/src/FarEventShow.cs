using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F5 (docs/1064): NPC show, SimFest. Stub. Switch farevshow (default off, needs farevents); counter slots 9480-9489.
    public static partial class Fixes
    {
        const int kFevShowSlot = 9480;
        static void FevShowRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
