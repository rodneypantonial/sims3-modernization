using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F4 (docs/1064): player party, funeral. Stub. Switch farevplayerparty (default off, needs farevents); counter slots 9761-9770.
    public static partial class Fixes
    {
        const int kFevPlayerPartySlot = 9761;
        static void FevPlayerPartyRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
