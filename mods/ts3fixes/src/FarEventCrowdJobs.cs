using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F6 (docs/1064): gig, DJ, career sessions. Stub. Switch farevcrowd (default off, needs farevents); counter slots 9490-9499.
    public static partial class Fixes
    {
        const int kFevCrowdSlot = 9490;
        static void FevCrowdRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
