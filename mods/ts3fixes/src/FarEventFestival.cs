using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F2 (docs/1064): festival. Stub. Switch farevfestival (default off, needs farevents); counter slots 9493-9502.
    public static partial class Fixes
    {
        const int kFevFestivalSlot = 9493;
        static void FevFestivalRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
