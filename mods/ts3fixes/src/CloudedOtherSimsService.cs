// docs/12392 section 4: service Sims on duty. Rule slot of package V: this file is that package's alone.
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        internal static OsAnswer OsServiceAsk(Sim s, Lot lot) { return OsHold(OtherSimsCore.kService, "not built"); }
        internal static bool OsServiceLeave(Sim s, Lot lot) { return false; }
    }
}
