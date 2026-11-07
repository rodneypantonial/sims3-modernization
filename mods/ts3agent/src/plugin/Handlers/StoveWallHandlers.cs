using System;
using System.Collections.Generic;
using System.Globalization;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Objects.Appliances;
using Sims3.Gameplay.Objects.FoodObjects;
using Sims3.Gameplay.Objects.Miscellaneous;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.BuildBuy;
using Sims3.UI.Hud;

namespace Ts3Agent
{
    // Player report 2026-11-07 (v0.2.8): a household Sim next to a stove, a wall between them, cannot reach it, while a wide way
    // round exists. Repros stove-wall-built / stove-wall-kitchen (tools/harness/repros.json): setup once, per arm plan probes, real bakes, probes.
    //   stove_wall_setup {existing?, stove_tile?, face?, fridge_tile?, counter_tile?, sim_tile?, bin_tile?, bin_park_tile?, level?}
    //     existing: the lot's own stove, the Sim spot = a routable point within 3 m of its routing slot behind a wall.
    //     Else stove, fridge and counter are created on the given home-lot tiles (a wall drawn before by the repro's build steps).
    //     Always a trash can, parked on bin_park_tile. No wall between Sim spot and slot = error (the layout proves nothing).
    //   stove_wall_probe {arm (1 on, 0 off), label, bin, region?}: the Sim on its spot, plans only (nothing walks), "stove-wall:" lines.
    //     region: then EA's own ImpassableRegion sequence with the Sim on the slot (Actor + stove, as BakingDish_Prepare and
    //     BakingDish_CookInOven: DynamicRegionBase.Cleanup destroys the slot and never calls Remove), and the plans again.
    //   stove_wall_cook {arm, bin}: Sim to its spot, the game's Fridge_Have of a baked recipe, as the user-directed menu entry.
    //   stove_wall_end {arm}: where the bake got to.
    public static partial class Handlers
    {
        static void RegisterStoveWall()
        {
            Dispatcher.Register("stove_wall_setup", StoveWallSetup);
            Dispatcher.Register("stove_wall_probe", StoveWallProbe);
            Dispatcher.Register("stove_wall_cook", StoveWallCook);
            Dispatcher.Register("stove_wall_end", StoveWallEnd);
        }

        static Stove sSwStove;
        static Fridge sSwFridge;
        static GameObject sSwBin;
        static Vector3 sSwSpot, sSwBinOn, sSwBinOff;
        static bool sSwBinIsOn;

        static Vector3 SwTile(Lot lot, List<object> t, int level)
        {
            int x = Convert.ToInt32(t[0], CultureInfo.InvariantCulture), z = Convert.ToInt32(t[1], CultureInfo.InvariantCulture);
            Vector3 a = Vector3.Zero, b = Vector3.Zero, c = Vector3.Zero;
            World.GetWorldPosition(lot.LotId, new LotLocation(x, z, (sbyte)level, 0), ref a);
            World.GetWorldPosition(lot.LotId, new LotLocation(x + 1, z, (sbyte)level, 0), ref b);
            World.GetWorldPosition(lot.LotId, new LotLocation(x, z + 1, (sbyte)level, 0), ref c);
            return a + (b - a) * 0.5f + (c - a) * 0.5f;
        }

        // the first catalog product with this name part whose created object passes `is`; the object class decides, not the name
        static GameObject SwCreate(string name, Type want, Vector3 pos, Vector3 fwd, Dictionary<string, object> r, string key)
        {
            foreach (BuildBuyProduct p in Catalog())
            {
                if ((p.CatalogName ?? "").ToLowerInvariant().IndexOf(name) < 0) continue;
                GameObject g = GlobalFunctions.CreateObjectOutOfWorld(p.ProductResourceKey) as GameObject;
                if (g == null) continue;
                if (!want.IsInstanceOfType(g)) { g.Destroy(); continue; }
                g.SetPosition(pos);
                g.SetForward(fwd);
                g.AddToWorld();
                CreatedObjects().Add(g.ObjectId.Value);
                r[key] = p.CatalogName + " " + g.GetType().Name;
                return g;
            }
            throw new McpException("no catalog product '" + name + "' of class " + want.Name);
        }

        static object StoveWallSetup(Args a)
        {
            RequireLive();
            Lot lot = HomeLot();
            Sim s = Util.ActiveSim();
            int level = (int)a.Long("level", 0);
            Dictionary<string, object> r = Util.Obj();
            if (a.Bool("existing", false))
            {
                foreach (Stove st in lot.GetObjects<Stove>()) { sSwStove = st; break; }
                foreach (Fridge f in lot.GetObjects<Fridge>()) { sSwFridge = f; break; }
                if (sSwStove == null || sSwFridge == null) throw new McpException("the home lot needs a stove and a fridge: pick a save with a kitchen");
                Vector3 slot = sSwStove.GetPositionOfSlot(Slot.RoutingSlot_0), best = Vector3.Invalid;
                float bestD = float.MaxValue;
                for (int ring = 2; ring <= 6; ring++)
                    for (int i = 0; i < 16; i++)
                    {
                        double t = i * Math.PI / 8;
                        Vector3 p = slot + new Vector3((float)Math.Cos(t), 0f, (float)Math.Sin(t)) * (ring * 0.5f);
                        if (!World.WallExistsBetweenPoints(lot.LotId, slot, p, eRoomDefinition.PlacementBlocking) || !s.CreateRoute().IsPointRoutable(p)) continue;
                        float d = (p - slot).Length();
                        if (d < bestD) { bestD = d; best = p; }
                    }
                if (best == Vector3.Invalid) throw new McpException("no routable spot behind a wall within 3 m of the stove slot");
                sSwSpot = best;
                Vector3 along = new Vector3(slot.z - best.z, 0f, best.x - slot.x);
                sSwBinOn = best + along.Normalize() * 1.5f;
                sSwBinOff = lot.EntryPoint();
            }
            else
            {
                Vector3 pos = SwTile(lot, a.List("stove_tile"), level), front = SwTile(lot, a.List("face"), level) - pos;
                sSwStove = SwCreate("stove", typeof(Stove), pos, front.Normalize(), r, "stove") as Stove;
                sSwFridge = SwCreate("fridge", typeof(Fridge), SwTile(lot, a.List("fridge_tile"), level), front.Normalize(), r, "fridge") as Fridge;
                SwCreate("counter", typeof(GameObject), SwTile(lot, a.List("counter_tile"), level), front.Normalize(), r, "counter");
                sSwSpot = SwTile(lot, a.List("sim_tile"), level);
                sSwBinOn = SwTile(lot, a.List("bin_tile"), level);
                sSwBinOff = SwTile(lot, a.List("bin_park_tile"), level);
            }
            sSwBin = SwCreate(a.Str("bin_name", "trash"), typeof(Trashcan), sSwBinOff, Vector3.UnitZ, r, "bin");
            sSwBinIsOn = false;
            Vector3 sl = sSwStove.GetPositionOfSlot(Slot.RoutingSlot_0);
            if (!World.WallExistsBetweenPoints(lot.LotId, sSwSpot, sl, eRoomDefinition.PlacementBlocking))
                throw new McpException("no wall between the Sim spot and the stove slot: the layout proves nothing");
            r["slot"] = V3(sl);
            r["spot"] = V3(sSwSpot);
            r["straight_m"] = Math.Round((sl - sSwSpot).Length(), 2);
            r["spot_room"] = World.GetRoomId(sSwSpot);
            r["slot_room"] = World.GetRoomId(sl);
            DiagLine("stove-wall: setup " + (a.Bool("existing", false) ? "existing" : "built") + " slot " + V3(sl) + " room " + r["slot_room"] + ", spot " + V3(sSwSpot) + " room " + r["spot_room"] + ", " + r["straight_m"] + " m apart, bin " + r["bin"]);
            return r;
        }

        static string V3(Vector3 v) { return v.x.ToString("0.0", CultureInfo.InvariantCulture) + "," + v.z.ToString("0.0", CultureInfo.InvariantCulture); }

        static void SwPlace(Sim s, bool bin)
        {
            if (sSwStove == null) throw new McpException("stove_wall_setup first");
            if (bin != sSwBinIsOn) { sSwBin.SetPosition(bin ? sSwBinOn : sSwBinOff); sSwBinIsOn = bin; }
            s.InteractionQueue.CancelAllInteractions();
            s.SetPosition(sSwSpot);
        }

        // one plan, nothing walks. kind 0 = the stove's routing slot (BakingDish_CookInOven's plan), 1 = point
        static string SwPlan(Sim s, string arm, string label, bool bin, int kind, Vector3 to)
        {
            Route route = s.CreateRoute();
            uint t0 = (uint)System.Environment.TickCount;
            if (kind == 0) route.PlanToSlot(sSwStove, Slot.RoutingSlot_0); else route.PlanToPoint(to);
            uint ms = (uint)System.Environment.TickCount - t0;
            RoutePlanResult p = route.PlanResult;
            string line = "stove-wall: arm " + arm + " " + label + " bin " + (bin ? 1 : 0) + ", " + p.mType + ", blocker " + p.mBlockerType + " 0x" + p.mBlockerObjectId.ToString("X")
                + (p.mBlockerType != RouteBlockerType.None ? " at " + V3(p.mBlockerLocation) : "")
                + ", path " + p.mDistanceTotal.ToString("0.0", CultureInfo.InvariantCulture) + " m, candidates " + p.mNumCandidatePointsGenerated + "/" + p.mNumAcceptedPoints + "/" + p.mNumRejectedPoints
                + ", plan " + ms + " ms, from " + V3(s.Position) + " room " + World.GetRoomId(s.Position);
            DiagLine(line);
            return line;
        }

        static object StoveWallProbe(Args a)
        {
            RequireLive();
            Sim s = Util.ActiveSim();
            string arm = a.Long("arm", -1).ToString(), label = a.Str("label", "before");
            bool bin = a.Bool("bin", false);
            SwPlace(s, bin);
            Simulator.Sleep(30);
            List<object> lines = new List<object>();
            Vector3 slot = sSwStove.GetPositionOfSlot(Slot.RoutingSlot_0);
            lines.Add(SwPlan(s, arm, label + " to-slot", bin, 0, slot));
            lines.Add(SwPlan(s, arm, label + " to-slot-point", bin, 1, slot));
            lines.Add(SwPlan(s, arm, label + " own-spot", bin, 1, s.Position));
            if (a.Bool("region", false))
            {
                s.SetPosition(slot);
                Simulator.Sleep(10);
                ImpassableRegion region = new ImpassableRegion();
                region.AddMember(s);
                region.AddMember(sSwStove);
                region.UpdateFootprint();
                Simulator.Sleep(30);
                lines.Add(SwPlan(s, arm, label + " region-live at-slot", bin, 0, slot));
                region.Cleanup();
                Simulator.Sleep(30);
                lines.Add(SwPlan(s, arm, label + " region-gone at-slot", bin, 0, slot));
                lines.Add(SwPlan(s, arm, label + " region-gone own-spot", bin, 1, s.Position));
                s.SetPosition(sSwSpot);
                Simulator.Sleep(10);
                lines.Add(SwPlan(s, arm, label + " region-gone to-slot", bin, 0, slot));
                lines.Add(SwPlan(s, arm, label + " region-gone to-slot-point", bin, 1, slot));
            }
            Dictionary<string, object> r = Util.Obj();
            r["lines"] = lines;
            int fails = 0;
            foreach (object l in lines) if (((string)l).IndexOf("Failed", StringComparison.Ordinal) >= 0) fails++;
            r["failed"] = fails;
            return r;
        }

        static object StoveWallCook(Args a)
        {
            RequireLive();
            Sim s = Util.ActiveSim();
            string arm = a.Long("arm", -1).ToString();
            bool bin = a.Bool("bin", false);
            SwPlace(s, bin);
            s.Motives.MaxEverything();
            Recipe pick = null;
            foreach (Recipe rc in Recipe.Recipes)
            {
                if (rc.CookingProcessData == null || !rc.CookingProcessData.UsesAStove || (pick != null && rc.CookingSkillLevelRequired >= pick.CookingSkillLevelRequired)) continue;
                foreach (CookingStepsAndTargetPair pair in rc.CookingProcessData.OrderOfStepsList)
                    if (pair.Steps.Contains(CookingStep.PutInBakingTray) && pair.Steps.Contains(CookingStep.CookInOven)) { pick = rc; break; }
            }
            if (pick == null) throw new McpException("no baked recipe in Recipe.Recipes");
            Fridge_Have.Definition def = new Fridge_Have.Definition(pick.GenericName, pick, new string[0], null, Recipe.MealDestination.SurfaceOrEat,
                Recipe.MealQuantity.Single, Recipe.MealRepetition.MakeOne, false, 0);
            InteractionInstance ii = def.CreateInstance(sSwFridge, s, new InteractionPriority(InteractionPriorityLevel.UserDirected), false, true);
            if (ii == null) throw new McpException("the game could not create Fridge_Have");
            bool q = s.InteractionQueue.Add(ii);
            DiagLine("stove-wall: arm " + arm + " cook bin " + (bin ? 1 : 0) + ", recipe " + pick.GenericName + ", queued " + q);
            Dictionary<string, object> r = Util.Obj();
            r["recipe"] = pick.GenericName;
            r["queued"] = q;
            return r;
        }

        static object StoveWallEnd(Args a)
        {
            RequireLive();
            Sim s = Util.ActiveSim();
            InteractionInstance cur = s.CurrentInteraction;
            string line = "stove-wall: arm " + a.Long("arm", -1) + " cook end, at " + V3(s.Position) + " room " + World.GetRoomId(s.Position) + ", interaction " + (cur != null ? cur.GetType().Name : "none")
                + ", queue " + s.InteractionQueue.Count + ", exit " + s.ExitReason;
            DiagLine(line);
            s.InteractionQueue.CancelAllInteractions();
            Dictionary<string, object> r = Util.Obj();
            r["line"] = line;
            return r;
        }
    }
}
