using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Socializing;
using Sims3.SimIFace.CAS;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Autonomy;

namespace Ts3Agent
{
    // Read-only save/load read-back for tools/harness/npc-ledger.ts (desimsave-1211): one row per resident, Sim in the world or not.
    public static partial class Handlers
    {
        static readonly CommodityKind[] kNrNeeds = { CommodityKind.Hunger, CommodityKind.Energy, CommodityKind.Bladder, CommodityKind.Hygiene, CommodityKind.Fun, CommodityKind.Social };

        static void RegisterNpcRecords() { Dispatcher.Register("npc_records", NpcRecords); }

        // npc_records {from?: 0, count?: 25}: {total, rows}. Only households with a home lot; service and special households are left out.
        static object NpcRecords(Args a)
        {
            int from = (int)a.Double("from", 0), count = (int)a.Double("count", 25), n = 0;
            List<object> rows = new List<object>();
            foreach (Household h in Household.sHouseholdList)
            {
                if (h == null || h.LotHome == null || h.IsServiceNpcHousehold || h.IsSpecialHousehold) continue;
                foreach (SimDescription sd in h.AllSimDescriptions)
                {
                    if (sd == null || sd.Household != h || sd.IsDead || sd.IsEnrolledInBoardingSchool()) continue;
                    if (n++ >= from && rows.Count < count) rows.Add(NrRow(h, sd));
                }
            }
            Dictionary<string, object> r = Util.Obj();
            r["total"] = n;
            r["rows"] = rows;
            return r;
        }

        static Dictionary<string, object> NrRow(Household h, SimDescription sd)
        {
            Dictionary<string, object> d = Util.Obj(), rel = Util.Obj();
            d["id"] = Util.Id(sd.SimDescriptionId);
            d["name"] = sd.FullName;
            d["active"] = h == Household.ActiveHousehold;
            d["household"] = Util.Id(h.HouseholdId);
            d["home"] = h.LotHome.LotId.ToString("X16");
            d["job"] = sd.Occupation == null ? "" : sd.Occupation.Guid + " L" + sd.Occupation.CareerLevel;
            d["age"] = sd.Age.ToString();
            d["age_days"] = Math.Round((double)sd.AgingYearsSinceLastAgeTransition, 2);
            foreach (Relationship r in Relationship.GetRelationships(sd))
            {
                SimDescription o = r == null || r.LTR == null ? null : r.GetOtherSimDescription(sd);
                if (o != null) rel[Util.Id(o.SimDescriptionId).ToString()] = r.LTR.CurrentLTR + " " + Math.Round(r.LTR.Liking);
            }
            d["rel"] = rel;
            Sim s = sd.CreatedSim;
            bool sim = s != null && !s.HasBeenDestroyed;
            d["sim"] = sim;
            if (sim)
            {
                Dictionary<string, object> needs = Util.Obj();
                foreach (CommodityKind k in kNrNeeds) { object v = ShMotive(s, k); if (v != null) needs[k.ToString()] = v; }
                d["needs"] = needs;
            }
            return d;
        }
    }
}
