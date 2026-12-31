// docs/12392 section 3: staff, tourist, paparazzi, deer, raccoon, genie. Rule slot of package R: this file is that package's alone.
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        internal static OsAnswer OsRoleAsk(Sim s, Lot lot, int type) { return OsHold(type, "not built"); }
        internal static bool OsRoleLeave(Sim s, Lot lot, int type) { return false; }
    }
}
