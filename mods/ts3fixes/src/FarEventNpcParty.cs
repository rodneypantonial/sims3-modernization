using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F3 (docs/1064): NPC party. Stub. Switch farevnpcparty (default off, needs farevents); counter slots 9460-9469.
    public static partial class Fixes
    {
        const int kFevNpcPartySlot = 9460;
        static void FevNpcPartyRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
