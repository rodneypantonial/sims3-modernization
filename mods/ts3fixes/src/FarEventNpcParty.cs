using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F3 (docs/1064): NPC party. Stub. Switch farevnpcparty (default off, needs farevents); counter slots 9751-9760.
    public static partial class Fixes
    {
        const int kFevNpcPartySlot = 9751;
        static void FevNpcPartyRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
