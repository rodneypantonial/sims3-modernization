// docs/12392 section 6: non-household Sims tied to the household. Rule slot of package M: this file is that package's alone.
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        // kPass = no tie that holds, the Sim's own type decides. Until package M: the wide tests the unload already uses
        internal static OsAnswer OsTiedAsk(Sim s, Lot lot)
        {
            if (HhLinkedNpc(s, s.CurrentInteraction) || FqOppTie(Household.ActiveHousehold, s) || UdTied(s)) return OsHold(OtherSimsCore.kTied, "not built");
            OsAnswer a = new OsAnswer(); a.Type = OtherSimsCore.kNotMine; a.Act = OtherSimsCore.kPass; a.Why = "no tie";
            return a;
        }
        internal static bool OsTiedLeave(Sim s, Lot lot) { return false; }
    }
}
