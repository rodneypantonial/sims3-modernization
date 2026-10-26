using System;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Live-mode fallback for unseen Sims (docs/202, "hitch guard"): no freeze >= 300 ms from routing work for a Sim the player
    // cannot see. All switches default off.
    //   unseenfbstuck    (phase B, docs/202 §3.3): the stuck check plans nothing for an unseen Sim and re-arms itself at the
    //                    same round (the game's own CreateAlarm); a Sim that moves ends it, a seen Sim gets the game's check.
    //   unseenfbplan     (phase A, §3.1-§3.2): a plan whose follower is unseen is marked for ts3native ([UnseenFallback]),
    //                    which cuts that sync plan or route job at DeadlineMs through the existing no-path exits; a cut plan
    //                    returns as an ordinary failed plan. Then a no-retry window (same Sim, same 1 m goal cell, 1.5 s) and
    //                    a per-Sim cap (4 cuts in 10 s, then uncut) (UfLimiter).
    //   unseenfbteleport (§3.2 item 1, needs unseenfbplan): a cut own-task Route.Plan of a standing unseen townie places it at
    //                    a point-routable, unseen route goal (the trip shortcuts' PlaceSim) and plans once more from there.
    // Counters: [303] stuck checks deferred, [304] stuck checks run (Sim seen), [305] plans marked, [306] marked plans cut,
    // [307] teleports, [308] teleports refused (no spot), [309] no-retry answers, [310] plans checked but seen,
    // [311] marks refused (no ts3native, [UnseenFallback] off or not installed), [312] longest marked plan (ms, wall).
    public static partial class Fixes
    {
        static readonly UfLimiter sUf = new UfLimiter();
        static bool sInRoutableCheck;  // inside Sim.IsPointInLotSafelyRoutable (RoutableCacheHook): never marked

        // docs/202 §2; 0 = unseen. GameStates.IsLiveState = in-world substate id 0 (LiveModeState): Build, Buy, CAS and Edit
        // Town are other substates [verified, decompiled].
        static int UfWhy(Sim s)
        {
            bool live = GameStates.IsLiveState && !GameStates.IsTravelling && !GameStates.IsWorldShuttingDown;
            if (!live) return UnseenFallbackCore.kNotLive;
            if (s == null || s.HasBeenDestroyed || s.SimDescription == null) return UnseenFallbackCore.kGone;
            Lot lot = s.LotCurrent;
            Sim t = s.CurrentInteraction != null ? s.CurrentInteraction.Target as Sim : null;
            return UnseenFallbackCore.Why(true, true, s.IsSelectable || s.Household == Household.ActiveHousehold,
                UfLotSeen(lot), World.IsObjectOnScreen(s), UfPosUnseen(s.Position, kUfSimRadiusM), UfHeld(s),
                t != null && t != s && (t.IsSelectable || t.Household == Household.ActiveHousehold || World.IsObjectOnScreen(t) || !UfPosUnseen(t.Position, kUfSimRadiusM)));
        }

        // docs/202 §2.1 camera checks. Seen unless ts3native's camera query (unseenfb.cpp UfCamMsg: the game's camera frustum
        // and the reach rule max(80 m, 2 |cam y - target y|), wide camera = all seen) says unseen; the map view is all seen; plus
        // our 80 m household rule (FarFromViewers). Without ts3native 0.36.89+ the query answers 0: everything is seen, nothing acts.
        const float kUfSimRadiusM = 3f;  // EA's per-agent on-screen byte tests 3x the model bounds (docs/143 §3)
        static bool UfPosUnseen(Vector3 p, float r)
        {
            if (CameraController.IsMapViewModeEnabled() || !FarFromViewers(p)) return false;
            return UfCamAsk(3, p.x) && UfCamAsk(4, p.y) && UfCamAsk(5, p.z) && UfCamAsk(6, r);
        }
        static bool UfCamAsk(int code, float f) { return sYieldProbe.GetOption2((Sims3.SimIFace.Route.RouteOption2)(0x8300000000000000UL | (ulong)(uint)code << 48 | Bits(f))); }

        // the camera's lot (the lot under the camera target, LotManager.GetLotAtPoint), the active household's lot, or a lot whose
        // bounding circle reaches into the view (frustum or reach); the world lot (streets) is judged by position only
        static bool UfLotSeen(Lot lot)
        {
            if (lot == null || lot.IsWorldLot) return false;
            if (lot == Household.ActiveHouseholdLot || lot == UfCameraLot()) return true;
            long now = Sims3.Gameplay.Utilities.SimClock.CurrentTicks;
            if (now != sUfLotTick) { sUfLotTick = now; sUfLotSeen.Clear(); }
            bool seen;
            if (sUfLotSeen.TryGetValue(lot.LotId, out seen)) return seen;
            Vector3 c = lot.GetCenterPosition();
            float r = 0f;
            Corners k = lot.Corners;
            if (k != null) for (int i = 0; i < 4; i++) r = Math.Max(r, (k[i] - c).Length());
            seen = !UfPosUnseen(c, r);
            sUfLotSeen[lot.LotId] = seen;
            return seen;
        }
        static long sUfLotTick = -1, sUfCamLotTick = -1;
        static readonly System.Collections.Generic.Dictionary<ulong, bool> sUfLotSeen = new System.Collections.Generic.Dictionary<ulong, bool>();
        static Lot sUfCamLot;
        static Lot UfCameraLot()
        {
            long now = Sims3.Gameplay.Utilities.SimClock.CurrentTicks;
            if (now != sUfCamLotTick) { sUfCamLotTick = now; sUfCamLot = LotManager.GetLotAtPoint(CameraController.GetTarget()); }
            return sUfCamLot;
        }

        // §3.2 / §2.1 (2): a teleport goal must be out of view: the point (Sim-sized), its lot (not the camera's, not in view)
        static bool UfGoalUnseen(Vector3 goal)
        {
            if (!UfPosUnseen(goal, kUfSimRadiusM)) return false;
            Lot lot = LotManager.GetLotAtPoint(goal);
            return !UfLotSeen(lot);
        }

        // riding, ridden, in a vehicle, carried, or carrying a child, pet or object (their routes move another object too)
        static bool UfHeld(Sim s)
        {
            if (s.IsInRidingPosture || s.IsInBeingRiddenPosture || s.Parent is Vehicle || s.Parent is Sim) return true;
            var p = s.Posture;
            return p != null && (p.Satisfies(CommodityKind.CarryingChild, null) || p.Satisfies(CommodityKind.CarryingPet, null)
                || p.Satisfies(CommodityKind.CarryingObject, null) || p.Satisfies(CommodityKind.BeingRidden, null));
        }

        // docs/202 §3.7: a cut plan (or a no-retry answer) is not a route failure of the Sim: our watchdog's route-fail count
        // (NotePlanResult, read by PlanHook through UfTakeNotFail), the backoff entry (30 sim-minutes of instant failures) and
        // failrepeat's entry for this goal are dropped; Overwatch V2 never saw it (sOwProbe above)
        static bool sUfNotFail;
        static bool UfTakeNotFail() { bool v = sUfNotFail; sUfNotFail = false; return v; }
        static void UfNotAFailure(ulong id, Vector3 dest)
        {
            sUfNotFail = true;
            BackoffKey k = new BackoffKey(id, dest);
            sBackoff.Remove(k);
            sFailRepeat.Remove(k);
        }

        // phase B (StuckCheckRun): true = deferred (re-armed at the same round, nothing planned)
        static bool UfStuckDefer(object helper, Sim sim)
        {
            if (sim == null || !StuckNearReflect(helper.GetType())) return false;
            Lot lot = sim.LotCurrent;
            // the game's own early return and its world-lot branch (plans only for selectable Sims) plan nothing: leave them to it
            if (lot == null || lot.IsWorldLot || lot == Household.ActiveHouseholdLot || sim.Position != (Vector3)sStuckLoc.GetValue(helper) || sim.SimInRabbitHolePosture) return false;
            int[] c = PatchCounters();
            if (UfWhy(sim) != 0) { c[304]++; return false; }
            sStuckAlarm.Invoke(null, new object[] { sim, (uint)sStuckAttempt.GetValue(helper) });
            c[303]++;
            return true;
        }

        public partial class RouteBackoffHook
        {
            // docs/202 §3.1 channel (ts3native unseenfb.cpp UfMsg): GetOption2 with optHi top byte 0x83 (bits 63 + 57 + 56, no
            // RouteOption2 name), optLo 1 = MARK this route's next plan or job, 2 = CUT? (answers once, clears the mark).
            // The game and older ts3native answer false.
            const ulong kUfBits = 0x8300000000000000UL;
            bool UfSend(uint code) { return GetOption2((Sims3.SimIFace.Route.RouteOption2)(kUfBits | code)); }

            RoutePlanResult UfInner(int kind, Vector3 p)
            {
                switch (kind)
                {
                    case 0: return PlanBackoff();
                    case 1: return ReplanAsync();
                    case 2: return PlanFromPointAsync(p);
                    default: return ReplanFromPointAsync(p);
                }
            }

            // kind 0 Plan, 1 Replan, 2 PlanFromPoint, 3 ReplanFromPoint (the A10 kinds)
            RoutePlanResult UfPlan(int kind, Vector3 p)
            {
                if (!ShortcutOn("unseenfbplan")) return UfInner(kind, p);
                IScriptProxy proxy = Follower;
                Sim sim = proxy != null ? proxy.Target as Sim : null;
                // never: stuck-check probes (phase B), our own route checks, IsPointInLotSafelyRoutable, non-Sims, pets
                if (sim == null || sStuckIn || sInOwnCheck || sInRoutableCheck || sim.SimDescription == null || sim.SimDescription.IsPet)
                    return UfInner(kind, p);
                int[] c = PatchCounters();
                if (UfWhy(sim) != 0) { c[310]++; return UfInner(kind, p); }
                ulong id = sim.ObjectId.Value;
                Vector3 dest = GetApproximateOriginalDestination();
                int x = UnseenFallbackCore.Cell(dest.x), y = UnseenFallbackCore.Cell(dest.y), z = UnseenFallbackCore.Cell(dest.z);
                int t0 = System.Environment.TickCount;
                object prev;
                if (sUf.NoRetry(id, x, y, z, t0, out prev)) { c[309]++; sUfNotFail = kind == 0; return FailFast((RoutePlanResult)prev); }
                if (!sUf.MayMark(id, t0)) return UfInner(kind, p);
                if (!UfSend(1)) { c[311]++; return UfInner(kind, p); }
                c[305]++;
                bool cut = false;
                RoutePlanResult r;
                // docs/202 §3.7: Overwatch's Stuck Check V2 (OnPostPlan, inside the original plan) must not count a cut plan as the
                // Sim's route failure: the same (Sim, task) hide owprobeplans uses for EA's stuck-check probes (OverwatchProbe.cs)
                ulong task = Simulator.CurrentTask.Value;
                sOwProbe.Enter(id, task);
                try { r = UfInner(kind, p); }
                finally { cut = UfSend(2); sOwProbe.Exit(id, task); }
                int ms = unchecked(System.Environment.TickCount - t0);
                if (ms > c[312]) c[312] = ms;
                if (!cut || r.mType == RoutePlanResultType.Succeeded) return r;
                c[306]++;
                UfNotAFailure(id, dest);
                if (kind != 0) sUfNotFail = false;  // only Route.Plan (PlanHook) reads it
                RoutePlanResult tr;
                if (kind == 0 && ShortcutOn("unseenfbteleport") && Simulator.CurrentTask == sim.ObjectId && UfTeleport(sim, dest, out tr)) return tr;
                sUf.Cut(id, x, y, z, System.Environment.TickCount, r);
                return r;
            }

            // §3.2 item 1: own-task Route.Plan only (the caller follows this route next)
            bool UfTeleport(Sim sim, Vector3 dest, out RoutePlanResult r)
            {
                r = default(RoutePlanResult);
                int[] c = PatchCounters();
                if (dest == Vector3.Origin || dest == Vector3.Invalid || (sim.Position - dest).Length() < kBackoffMinDistance
                    || UfWhy(sim) != 0 || !TownieUnseen(sim, null) || !UfGoalUnseen(dest) || !IsPointRoutable(dest))  // checked again here, right before the move
                {
                    c[308]++;
                    return false;
                }
                PlaceSim(sim, dest, sim.ForwardVector, "unseenfb route goal");
                c[307]++;
                ShortcutLog(sim.FullName + " => route goal (unseenfb, cut plan)");
                bool marked = UfSend(1);
                try { r = PlanBackoff(); }
                finally { if (marked) UfSend(2); }
                return true;
            }
        }
    }
}
