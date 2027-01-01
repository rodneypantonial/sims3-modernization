using System.Collections.Generic;
using System.Globalization;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;

using Sims3.SimIFace;

namespace Ts3Agent
{
    // rh_onlot {mode: "put"|"check", lot} (docs/1003, test only). put: teleports one visible NPC (never household, selectable or
    // unknown scope) to the centre of the lot; the placement is forced. check: where that Sim stands now. lot = decimal or lot id.
    public static partial class Handlers
    {
        static ulong sRhOnLotSim, sRhOnLotLot;

        static void RegisterRhOnLot() { Dispatcher.Register("rh_onlot", RhOnLot); }

        static string RhOnLotRefuse(Sim s)
        {
            Household h = s.SimDescription == null ? null : s.Household;
            return RhOnLotCore.Refuse(h != null, h != null && h == Household.ActiveHousehold, s.IsSelectable,
                !s.InWorld || s.GetHiddenFlags() != HiddenFlags.Nothing);
        }

        static object RhOnLot(Args a)
        {
            RequireLive();
            Lot lot = FindLot(a.Str("lot"));
            bool put = a.Str("mode", "check") == "put";
            Sim sim = null;
            if (put)
            {
                foreach (Sim s in LotManager.Actors)
                    if (s != null && !s.HasBeenDestroyed && s.LotCurrent != lot && RhOnLotRefuse(s) == "") { sim = s; break; }
                if (sim == null) throw new McpException("rh_onlot: no visible NPC to place");
                Vector3 p = lot.Position;
                p.y = World.GetTerrainHeight(p.x, p.z);
                sim.InteractionQueue.CancelAllInteractions();
                sim.SetPosition(p);
                sRhOnLotSim = sim.SimDescription.SimDescriptionId;
                sRhOnLotLot = lot.LotId;
            }
            else
            {
                if (sRhOnLotLot != lot.LotId) throw new McpException("rh_onlot: no put for this lot");
                foreach (Sim s in LotManager.Actors)
                    if (s != null && !s.HasBeenDestroyed && s.SimDescription != null && s.SimDescription.SimDescriptionId == sRhOnLotSim) { sim = s; break; }
            }
            string verdict = RhOnLotCore.Verdict(sim != null, sim == null || sim.LotCurrent == null ? 0 : sim.LotCurrent.LotId, lot.LotId,
                sim != null && sim.GetHiddenFlags() != HiddenFlags.Nothing);
            return "rh_onlot sim=0x" + sRhOnLotSim.ToString("X16", CultureInfo.InvariantCulture) + " lot=0x" + lot.LotId.ToString("X16")
                + " rh=" + (lot.GetObjects<RabbitHole>().Length > 0 ? 1 : 0) + " verdict=" + verdict;
        }
    }
}
