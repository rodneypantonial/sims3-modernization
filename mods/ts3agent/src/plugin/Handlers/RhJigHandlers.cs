using System.Globalization;
using Sims3.Gameplay.Objects.RabbitHoles;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects;

using Sims3.SimIFace;

namespace Ts3Agent
{
    // rh_jig {mode: "note"|"check"} (docs/1003, test only, read-only): City Hall's award jig. note: remember its id.
    // check: the same jig, exactly once. "users" = Sims using it.
    public static partial class Handlers
    {
        static ulong sRhJigNoted;

        static void RegisterRhJig() { Dispatcher.Register("rh_jig", RhJig); }

        static object RhJig(Args a)
        {
            RequireLive();
            CityHall hall = null;
            foreach (CityHall h in Sims3.Gameplay.Queries.GetObjects<CityHall>()) { hall = h; break; }
            if (hall == null) throw new McpException("rh_jig: no City Hall");
            bool note = a.Str("mode", "check") == "note";
            if (note) sRhJigNoted = 0;
            SocialJigTwoPerson jig = hall.AwardJig;
            ulong id = jig == null || jig.HasBeenDestroyed ? 0 : jig.ObjectId.Value;
            int n = 0, users = 0;
            if (id != 0)
            {
                // a second copy would come back on the same spot
                foreach (SocialJigTwoPerson j in Sims3.Gameplay.Queries.GetObjects<SocialJigTwoPerson>())
                    if ((j.Position - jig.Position).LengthSqr() < 0.25f) n++;
                if (jig.ActorsUsingMe != null) users = jig.ActorsUsingMe.Count;
            }
            string verdict = RhJigCore.Verdict(hall.CeremonyAwardInfo != null, id, sRhJigNoted, n);
            if (note && verdict == "ok") sRhJigNoted = id;
            ulong lot = hall.LotCurrent == null ? 0 : hall.LotCurrent.LotId;
            return "rh_jig lot=0x" + lot.ToString("X16", CultureInfo.InvariantCulture) + " jig=0x" + id.ToString("X16")
                + " n=" + n + " users=" + users + " verdict=" + verdict;
        }
    }
}
