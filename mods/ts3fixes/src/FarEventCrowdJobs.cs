using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F6 (docs/1064): gig, DJ, career sessions. Stub. Switch farevcrowd (default off, needs farevents); counter slots 9781-9790.
    public static partial class Fixes
    {
        const int kFevCrowdSlot = 9781;
        static void FevCrowdRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
