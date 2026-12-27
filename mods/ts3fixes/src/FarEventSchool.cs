using System.Collections.Generic;

namespace Ts3Fixes
{
    // Far events lane F7 (docs/1064): prom, graduation. Stub. Switch farevschool (default off, needs farevents); counter slots 9500-9509.
    public static partial class Fixes
    {
        const int kFevSchoolSlot = 9500;
        static void FevSchoolRegister(List<FevAdapter> into) { }  // add one FevAdapter per FevKind
    }
}
