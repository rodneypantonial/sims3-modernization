using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F3 (docs/1064): NPC party. Stub. Switch farevnpcparty (default off, needs farevents); counter slots 9503-9512.
    public static partial class Fixes
    {
        const int kFevNpcPartySlot = 9503;
        static void FevNpcPartyRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
