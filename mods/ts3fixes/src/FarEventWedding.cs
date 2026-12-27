using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F1 (docs/1064): player and NPC wedding, bachelor party. Stub. Switch farevwedding (default off, needs farevents); counter slots 9731-9740.
    public static partial class Fixes
    {
        const int kFevWeddingSlot = 9731;
        static void FevWeddingRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
