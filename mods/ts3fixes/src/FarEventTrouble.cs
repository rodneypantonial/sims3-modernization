using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F10 (docs/1067): bar brawl, UFO invasion. Stub. Switch farevtrouble (default off, needs farevents); no counter slots yet, the lane reserves them.
    public static partial class Fixes
    {
        static void FevTroubleRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind or (FevKind, Sub)
    }
}
