using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F12 (docs/1067): foreign and hologram visitors, welcome wagon, tournaments, mascot. Stub. Switch farevguests (default off, needs farevents); counter slots 9450-9459.
    public static partial class Fixes
    {
        static void FevGuestsRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind or (FevKind, Sub)
    }
}
