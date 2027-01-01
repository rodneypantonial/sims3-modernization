// Harness only (npc-trip-resume-0101 repros): an EA visitor on a far NPC lot and a service NPC, both through EA's own
// Service.MakeServiceRequest. Never a household, selectable or unknown-scope Sim as the worker; far lots are NPC lots only.
using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Services;
using Sims3.SimIFace;

namespace Ts3Agent
{
    public static partial class Handlers
    {
        // os_visitor {do: "spawn", kind: burglar | police | repo, lot?: hex} | {do: "state", id}
        static object OsVisitor(Args a)
        {
            RequireLive();
            Household act = NpcTripHousehold();
            string what = a.Str("do");
            if (what == "state")
            {
                string id = a.Str("id");
                Dictionary<string, object> r = Util.Obj();
                r["id"] = id; r["situation"] = false; r["lot"] = "none"; r["body"] = false;
                foreach (Situation x in Situation.sAllSituations)
                {
                    ServiceSituation s = x as ServiceSituation;
                    if (s == null || !(s is BurglarSituation || s is PoliceSituation || s is RepomanSituation)) continue;
                    if (s.Worker == null || Util.Id(s.Worker.SimDescription.SimDescriptionId).ToString() != id) continue;
                    r["situation"] = true; r["type"] = s.GetType().Name; r["lot"] = NpcTripHex(s.Lot);
                }
                foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                    if (s.SimDescription != null && !s.HasBeenDestroyed && Util.Id(s.SimDescription.SimDescriptionId).ToString() == id)
                    {
                        r["body"] = true; r["sim_lot"] = NpcTripHex(s.LotCurrent);
                    }
                return r;
            }
            if (what != "spawn") throw new McpException("os_visitor: do is spawn or state");
            string kind = a.Str("kind");
            Service service = kind == "police" ? (Service)Police.Instance : kind == "repo" ? (Service)Repoman.Instance : null;
            if (kind == "burglar")   // EA's Burglar class is private: take it from the registry
                foreach (Service s in Sims3.Gameplay.Services.Services.AllServices) if (s.ServiceType == ServiceType.Burglar) service = s;
            if (service == null) throw new McpException("os_visitor: unknown kind or EA service not created: " + kind);
            return NpcTripPlace("os_visitor", service, NpcTripFarLot(a, act));
        }

        // service_order {do: "place", kind, lot?: hex} | {do: "order", kind} | {do: "state", kind}; kind: maid | repairman | pizza (PizzaDelivery)
        static object ServiceOrder(Args a)
        {
            RequireLive();
            Household act = NpcTripHousehold();
            string what = a.Str("do"), kind = a.Str("kind").ToLowerInvariant();
            Service service = kind == "maid" ? (Service)Maid.Instance : kind == "repairman" ? (Service)Repairman.Instance
                : kind == "pizza" || kind == "pizzadelivery" ? (Service)PizzaDelivery.Instance : null;
            if (service == null) throw new McpException("service_order: unknown kind or EA service not created: " + kind);
            if (what == "place") return NpcTripPlace("service_order", service, NpcTripFarLot(a, act));
            Lot home = act.LotHome;
            if (home == null) throw new McpException("service_order: the household has no home lot");
            if (what == "order")
            {
                if (service.IsServiceRequested(home) || service.IsAnySimAssignedToLot(home))
                    throw new McpException("service_order: " + kind + " already requested or assigned at home");
                service.MakeServiceRequest(home, true, Util.ActiveSim().ObjectId);   // what the phone order calls
                if (!service.IsServiceRequested(home)) throw new McpException("service_order: EA did not take the request");
            }
            else if (what != "state") throw new McpException("service_order: do is place, order or state");
            Dictionary<string, object> r = Util.Obj();
            r["kind"] = kind; r["lot"] = NpcTripHex(home);
            r["requested"] = service.IsServiceRequested(home);
            bool onHome = false;
            List<object> workers = new List<object>();
            foreach (Sim s in service.GetSimsAssignedToLot(home))
            {
                if (s == null || s.HasBeenDestroyed) continue;
                onHome |= s.LotCurrent == home;
                Dictionary<string, object> w = Util.Obj();
                w["id"] = Util.Id(s.SimDescription.SimDescriptionId).ToString(); w["name"] = s.FullName; w["sim_lot"] = NpcTripHex(s.LotCurrent);
                workers.Add(w);
            }
            r["workers"] = workers;
            r["on_home_lot"] = onHome;
            return r;
        }

        // The service's own request, then its own Simulate (EA assigns a pool NPC and makes the ServiceSituation there),
        // so the answer says at once whether it happened.
        static object NpcTripPlace(string cmd, Service service, Lot lot)
        {
            if (service.IsAnySimAssignedToLot(lot)) throw new McpException(cmd + ": that service already has a worker on the lot");
            service.MakeServiceRequest(lot, true, ObjectGuid.InvalidObjectGuid);
            service.Simulate();
            foreach (Sim s in service.GetSimsAssignedToLot(lot))
            {
                if (s == null || s.HasBeenDestroyed || s.IsSelectable || s.Household == Household.ActiveHousehold) continue;
                Dictionary<string, object> r = Util.Obj();
                r["id"] = Util.Id(s.SimDescription.SimDescriptionId).ToString(); r["name"] = s.FullName;
                r["lot"] = NpcTripHex(lot); r["sim_lot"] = NpcTripHex(s.LotCurrent);
                r["situation"] = false;
                foreach (Situation x in Situation.sAllSituations)
                {
                    ServiceSituation ss = x as ServiceSituation;
                    if (ss != null && ss.Worker == s) { r["situation"] = true; r["type"] = ss.GetType().Name; }
                }
                return r;
            }
            service.ClearServiceForLot(lot);
            throw new McpException(cmd + ": EA assigned no worker to the lot");
        }

        static Household NpcTripHousehold()
        {
            Household act = Household.ActiveHousehold;
            if (act == null) throw new McpException("no active household: scope unknown, refused");
            return act;
        }

        static string NpcTripHex(Lot lot) { return lot == null || lot.IsWorldLot ? "none" : "0x" + lot.LotId.ToString("X16"); }

        // lot: hex, or else the NPC home lot farthest from the household's. Refused: the active lot, the household's home, a lot with
        // a household or selectable Sim on it.
        static Lot NpcTripFarLot(Args a, Household act)
        {
            string hex = a.Str("lot", null);
            if (hex != null)
            {
                Lot l = LotManager.GetLot(Convert.ToUInt64(hex, 16));
                if (l == null || !NpcTripLotOk(l, act)) throw new McpException("no lot, or not a lot without the household: " + hex);
                return l;
            }
            Lot best = null;
            float far = -1;
            foreach (Household h in Household.sHouseholdList)
            {
                Lot l = h == null || h == act ? null : h.LotHome;
                if (l == null || !NpcTripLotOk(l, act)) continue;
                float d = act.LotHome == null ? 0 : (l.Position - act.LotHome.Position).Length();
                if (d > far) { far = d; best = l; }
            }
            if (best == null) throw new McpException("no NPC home lot without the household");
            return best;
        }

        static bool NpcTripLotOk(Lot lot, Household act)
        {
            if (lot.IsWorldLot || lot == LotManager.ActiveLot || lot == act.LotHome) return false;
            foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                if (s.LotCurrent == lot && (s.IsSelectable || s.Household == act)) return false;
            return true;
        }
    }
}
