// docs/12392 section 5: unicorn, vehicle, rider, carrier, homeless. Rule slot of package M: this file is that package's alone.
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        internal static OsAnswer OsMoverAsk(Sim s, Lot lot, int type, Dictionary<Sim, bool> carriers) { return OsHold(type, "not built"); }
        internal static bool OsMoverLeave(Sim s, Lot lot, int type) { return false; }
    }
}
