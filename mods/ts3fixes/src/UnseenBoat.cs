using System;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Island;
using Sims3.Gameplay.ObjectComponents;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.Gameplay.Routing;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/248 unseen boat trips (switch unseenboat, off; Rodney's design 2026-11-06). A boat trip costs a plan, a get-in, then a whole
    // replan on the sim thread with the boat as follower (docs/247 §3: 100-340 ms). An unseen lone townie that needs the water skips it:
    //   Transport: own Route.Plan that may take a boat, goal on outdoor ground in another land component (flood colours differ):
    //     the Sim waits for the travel time where it stands, is placed at the goal, plans the last metres. No get-in, no boat.
    //   Houseboat: goal on a houseboat lot: the same wait, then EA's Houseboat.PlaceSimAtEntrance, as Houseboat.cs does for a Sim
    //     with no boat beside it, and the same route options off.
    // Everything else keeps the exact path: unknown colours, a boat route (BeginAsBoat, EndAsBoat, deep-water goal), a group or
    // passenger, an owned or chosen boat (it must end up at the goal), an interaction about the water, a goal indoors, in the water
    // or seen. Seen during the wait: the Sim has not moved, the exact plan runs from there.
    // The call sits at the top of PlanBackoff, under the existing Route.Plan hook: no new swap, UfPre / UfPlanBody / UfPlan keep their
    // IL (a save can hold them, docs/242). The wait sleeps in the Sim's own task like D's UfHold. The plan itself stays in PlanBackoff,
    // issue #92. Memory only: nothing in saves. Counters [836-849] (Fixes.cs).
    public static partial class Fixes
    {
        const float kUbBoatRadiusM = 6f;

        public partial class RouteBackoffHook
        {
            // ReplanFromPointAsync: the replan after a get-in, the one docs/247 measured. Counted with the switch on or off, so the share
            // of unseen boat replans shows on both arms (the 89-99% of docs/247 is locomotion updates)
            void UbCountReplan()
            {
                IScriptProxy f = Follower;
                Boat boat = f != null ? f.Target as Boat : null;
                if (boat == null) return;
                try
                {
                    Sim sim = boat.Driver;
                    RoutingComponent rc = sim != null ? sim.RoutingComponent : null;
                    RouteAction prev = rc != null ? rc.GetPreviousRouteAction() : null;
                    if (prev == null || prev.GetType().Name != "GetInBoatRouteAction") return;  // internal class
                    int[] c = PatchCounters();
                    c[836]++;
                    c[UbCore.Unseen(UfWhy(sim)) && UfPosUnseen(boat.Position, kUbBoatRadiusM) ? 838 : 837]++;
                }
                catch (Exception) { }
            }

            // PlanBackoff, before the plan. Returns with the Sim moved, or as it was: the plan below is right either way
            void UbTrip(Sim sim)
            {
                if (sStuckIn || sInOwnCheck || sInRoutableCheck || sUfInLeg || Simulator.CurrentTask != sim.ObjectId) return;  // UfPlanBody's rule
                if (!GetOption2(Sims3.SimIFace.Route.RouteOption2.EnablePlanningAsBoat) || UfCarOrBoat(true)) return;
                int[] c = PatchCounters();
                Vector3 dest = GetApproximateOriginalDestination(), start = sim.Position;
                if (dest == Vector3.Origin || dest == Vector3.Invalid || !UbCore.FarEnough((dest - start).Length())) return;
                if (sUfPlanDepth.Depth(Simulator.CurrentTask.Value) > 1) return;
                Lot goal = LotManager.GetLotAtPoint(dest);
                int trip;
                Vector3 place = dest;
                try
                {
                    bool house = goal != null && goal.IsHouseboatLot(), same = goal == sim.LotCurrent;
                    int colours = house || same ? 1 : UfSameComponent(sim, start, dest, goal);
                    trip = UbCore.Trip(house, colours, same);
                    if (trip == UbCore.kExact) { if (colours == 0) c[849]++; return; }
                    c[845]++;
                    if (!UbGate(sim, trip, goal, dest, start, ref place, c)) return;
                }
                catch (Exception) { c[841]++; return; }  // a gate failure costs nothing but the exact plan
                bool marked = sUfLastMarked;
                if (marked) UfSend(2);  // unseenfbplan's cut mark is for the plan, not for a wait
                try { UbGo(sim, trip, goal, dest, start, place, c); }
                finally { if (marked) UfSend(1); }
            }

            bool UbGate(Sim sim, int trip, Lot goal, Vector3 dest, Vector3 start, ref Vector3 place, int[] c)
            {
                if (!UfOutdoorGround(start) || GetOption2(Sims3.SimIFace.Route.RouteOption2.EndAsBoat) || GetOption2(Sims3.SimIFace.Route.RouteOption2.DestinationMustBeInDeepWater)
                    || !UfFollows() || !MayYield()) return UfNo(841);
                if (!UfPreSim(sim, false) || UbCore.Denied(sim.CurrentInteraction.GetType().FullName)) return UfNo(842);
                if (UfWhy(sim) != 0 || !TownieUnseen(sim, null) || !UfGoalUnseen(dest)) return UfNo(846);
                bool temporary = false;
                if (sim.GetOwnedAndUsableBoat(sim.LotCurrent, false, null, ref temporary) != null || temporary) return UfNo(844);
                if (goal != null && goal == Household.ActiveHouseholdLot) return UfNo(847);
                if (trip == UbCore.kHouseboat) return goal.GetHouseboat() != null || UfNo(847);
                if (UfRelaxedLotWhy(goal, "goal", true) != null || !UfOutdoorGround(dest)) return UfNo(847);  // a resort, dive lot or water goal: exact
                RouteProfile prof = ProfileOf(sim);
                if (!prof.Ok || !(IsPointRoutable(dest) || UfNearGoal(dest, start, out place))) return UfNo(840);
                bool street = goal == null || goal.IsWorldLot;
                bool? gv = street ? true : UfVerdict(sim, goal, prof, dest);
                return gv == true || (gv == null && goal.IsCommunityLot) || UfNo(847);
            }

            void UbGo(Sim sim, int trip, Lot goal, Vector3 dest, Vector3 start, Vector3 place, int[] c)
            {
                float dist = (dest - start).Length(), minutes = UbCore.HoldMinutes(dist);
                bool ghost = UrGhostStart(sim), held;
                try { held = UfHold(sim, dest, minutes); }
                finally { if (ghost) UrGhostEnd(sim); }
                if ((int)minutes > c[848]) c[848] = (int)minutes;
                if (!held || sim.HasBeenDestroyed || UfWhy(sim) != 0 || !TownieUnseen(sim, null) || !UfGoalUnseen(dest)) { c[846]++; return; }
                if (trip == UbCore.kHouseboat)
                {
                    Houseboat h = goal.GetHouseboat();
                    if (h == null || !h.PlaceSimAtEntrance(sim)) { c[840]++; return; }
                    PlaceSim(sim, sim.Position, sim.ForwardVector, "unseenboat houseboat");  // footprint off and the moved list; same spot
                    SetOption(RouteOption.EnableWaterPlanning, false);  // as Houseboat.cs after its own PlaceSimAtEntrance
                    SetOption2(RouteOption2.EnablePlanningAsBoat, false);
                    SetOption2(RouteOption2.DestinationMustBeInDeepWater, false);
                    SetOption2(RouteOption2.EndAsBoat, false);
                    c[843]++;
                }
                else
                {
                    if (!IsPointRoutable(place)) { c[840]++; return; }
                    Vector3 fwd = dest - start;
                    fwd.y = 0f;
                    fwd = fwd.LengthSqr() > 0.01f ? fwd / fwd.Length() : sim.ForwardVector;
                    PlaceSim(sim, place, fwd, "unseenboat route goal");
                    if (sUrPlaced.Count >= 256) sUrPlaced.Clear();
                    sUrPlaced[sim.ObjectId.Value] = true;  // §3.9.7 (D): checked when it is seen and plans again
                }
                c[839]++;
                ShortcutLog(sim.FullName + " => " + (trip == UbCore.kHouseboat ? "houseboat" : "route goal") + " (unseenboat, " + (int)dist + " m, held " + (int)minutes + " sim-min)");
            }
        }
    }
}
