using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F11 (docs/1067): orientation, science gathering, band jam. Stub. Switch farevgather (default off, needs farevents); no counter slots yet, the lane reserves them.
    public static partial class Fixes
    {
        static void FevGatherRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind or (FevKind, Sub)
    }
}
