using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.BuildBuy;

namespace Ts3Agent
{
    // Shared test set-up of the seat repros (cancelkeepseat, standdedupe, rockkeep, seateatstand): one free adult Sim, one new
    // seat in a room of the active household's home, EA's own sit push, all in one task so that nothing (rain, work, autonomy,
    // another lot) comes between. Never used by a fix. SeatStart queues the task; SeatReady says how far it is (ready, line, failed).
    // The same file, same text, is on every branch with such a repro.
    public static partial class Handlers
    {
        static Sim sSeatSim;
        static GameObject sSeatObj;
        static bool sSeatHeld, sSeatDone;
        static string sSeatErr = "", sSeatTest = "";

        static bool SeatFree(Sim s)
        {
            if (s == null || s.HasBeenDestroyed || !s.InWorld || !s.IsHuman || s.SimDescription == null || !s.SimDescription.YoungAdultOrAbove
                || s.Household == null || s.LotHome == null || s.Service != null || s.SimDescription.AssignedRole != null || s.SimDescription.IsPregnant
                || s.IsSleeping || s.Parent != null || s.SimInRabbitHolePosture || s.InteractionQueue == null || s.LotCurrent == null) return false;
            Career c = s.Occupation as Career;
            return c == null || !c.IsAtWork;
        }

        // hh: a Sim of the active household (the selected one first); else a townsperson, one without a job before one with a job
        static Sim SeatPick(bool hh)
        {
            Sim me = PlumbBob.SelectedActor, spare = null;
            if (hh && SeatFree(me)) return me;
            foreach (Sim s in new List<Sim>(LotManager.Actors))
            {
                if (!SeatFree(s) || (s.Household == Household.ActiveHousehold) != hh || (!hh && s.IsSelectable)) continue;
                if (hh || s.Occupation == null) return s;
                if (spare == null) spare = s;
            }
            return spare;
        }

        static GameObject SeatMake(string key, Predicate<GameObject> kind)
        {
            foreach (BuildBuyProduct p in Catalog())
            {
                if ((p.ObjectInstanceName ?? "").ToLowerInvariant().IndexOf(key) < 0) continue;
                GameObject go = null;
                try { go = GlobalFunctions.CreateObjectOutOfWorld(p.ProductResourceKey) as GameObject; } catch (Exception) { }
                if (go == null) continue;
                if (kind(go)) return go;
                go.Destroy();
            }
            throw new McpException("seat set-up: no " + key + " seat in the catalog (pack not installed?)");
        }

        // a free indoor spot for the new seat and a second one in the same room for the Sim; one try per room of the lot
        static bool SeatPlace(Lot lot, GameObject seat, Sim s, out Vector3 stand)
        {
            Vector3 at, dir;
            List<int> seen = new List<int>();
            foreach (GameObject o in new List<GameObject>(lot.GetObjects<GameObject>()))
            {
                if (o == null || o.HasBeenDestroyed || o is Sim || !o.InWorld || o.RoomId == 0 || LotManager.RoomIdIsOutside(o.RoomId) || seen.Contains(o.RoomId)) continue;
                seen.Add(o.RoomId);
                World.FindGoodLocationParams p = new World.FindGoodLocationParams(o.PositionOnFloor);
                p.RequiredRoomID = o.RoomId;
                if (!GlobalFunctions.FindGoodLocation(seat, p, out at, out dir) || LotManager.GetLotAtPoint(at) != lot) continue;
                seat.SetPosition(at);
                seat.SetForward(dir);
                seat.AddToWorld();
                p.StartPosition = at;
                if (GlobalFunctions.FindGoodLocation(s, p, out stand, out dir) && LotManager.GetLotAtPoint(stand) == lot && s.IsPointInLotSafelyRoutable(lot, stand)) return true;
                seat.RemoveFromWorld();
            }
            stand = Vector3.Invalid;
            return false;
        }

        static bool SeatSettled()
        {
            Sim s = sSeatSim;
            return s != null && !s.HasBeenDestroyed && sSeatObj != null && !sSeatObj.HasBeenDestroyed && s.Posture != null
                && s.Posture.Container == sSeatObj && s.InteractionQueue.TransitionInteraction == null;
        }

        // everything a failed set-up must say
        static string SeatLine()
        {
            Sim s = sSeatSim;
            if (s == null || s.HasBeenDestroyed) return "no Sim";
            InteractionInstance head = s.InteractionQueue.GetHeadInteraction();
            return s.FullName + ": posture " + (s.Posture != null ? s.Posture.GetType().Name : "none") + ", on the new seat " + (s.Posture != null && s.Posture.Container == sSeatObj)
                + ", transition " + (s.InteractionQueue.TransitionInteraction != null ? s.InteractionQueue.TransitionInteraction.GetType().Name : "none")
                + ", head " + (head != null ? head.GetType().Name : "none") + ", queue " + s.InteractionQueue.Count + ", lot " + (s.LotCurrent != null ? s.LotCurrent.Name : "none")
                + ", room " + s.RoomId + ", outside " + s.IsOutside + ", parent " + (s.Parent != null ? s.Parent.GetType().Name : "none")
                + ", seat " + (sSeatObj != null && !sSeatObj.HasBeenDestroyed ? sSeatObj.GetType().Name + " room " + sSeatObj.RoomId : "none")
                + (sSeatTest.Length > 0 ? ", EA's test " + sSeatTest : "") + (sSeatErr.Length > 0 ? ", error " + sSeatErr : "");
        }

        delegate bool SeatIs();

        // waits up to `minutes` Sim minutes
        static bool SeatWait(float minutes, SeatIs ok)
        {
            uint step = (uint)SimClock.ConvertToTicks(0.5f, TimeUnit.Minutes);
            for (int i = 0; i < minutes * 2f; i++)
            {
                if (ok()) return true;
                Simulator.Sleep(step);
            }
            return ok();
        }

        static void SeatStart(Sim s, GameObject seat, InteractionDefinition push, InteractionPriorityLevel level)
        {
            Household hh = Household.ActiveHousehold;
            if (hh == null || hh.LotHome == null) throw new McpException("seat set-up: no active household with a home lot");
            Lot home = hh.LotHome;
            SeatRelease();
            sSeatSim = s; sSeatObj = seat; sSeatDone = false; sSeatErr = ""; sSeatTest = "";
            RunAsync("seat set-up", delegate
            {
                try
                {
                    s.Autonomy.IncrementAutonomyDisabled();
                    sSeatHeld = true;
                    Umbrella.HoldingUmbrella u = Umbrella.SearchForHoldingUmbrellaPosture(s);
                    if (u != null) u.StopHoldingUmbrella(false, true);
                    s.InteractionQueue.CancelAllInteractions();
                    s.SetObjectToReset();
                    Simulator.Sleep(0u);
                    if (!SeatWait(10f, delegate { return s.Posture == s.Standing && s.InteractionQueue.Count == 0; })) { sSeatErr = "the Sim did not get free after a reset"; return; }
                    Vector3 stand;
                    if (!SeatPlace(home, seat, s, out stand)) { sSeatErr = "no room of the home lot has a free spot for the seat and the Sim"; return; }
                    if (s.Household != hh) s.GreetSimOnLot(home);
                    SetupSimsAt(new List<Sim>(new Sim[] { s }), home, stand, true, true, false, true);
                    if (!SeatWait(20f, delegate { return s.LotCurrent == home && s.RoomId == seat.RoomId && s.InteractionQueue.Count == 0; })) { sSeatErr = "the Sim did not arrive in the seat's room"; return; }
                    for (int i = 0; i < 3 && !SeatSettled(); i++)
                    {
                        InteractionInstance sit = push.CreateInstance(seat, s, new InteractionPriority(level), false, true);
                        if (sit == null) { sSeatErr = "EA made no " + push.GetType().Name + " instance"; return; }
                        InteractionInstanceParameters ps = sit.GetInteractionParameters();
                        GreyedOutTooltipCallback why = null;
                        sSeatTest = push.Test(ref ps, ref why).ToString();
                        if (s.InteractionQueue.Add(sit)) SeatWait(30f, delegate { return SeatSettled() || s.InteractionQueue.Count == 0; });
                        else Simulator.Sleep((uint)SimClock.ConvertToTicks(1f, TimeUnit.Minutes));
                    }
                    if (!SeatSettled()) sSeatErr = "not seated after 3 pushes";
                }
                catch (Exception e) { sSeatErr = DescribeError(e); throw; }
                finally { sSeatDone = true; }
            });
        }

        // poll step: {ready, line, failed}; failed (the poll's failOn) is there once the task has given up
        static object SeatReady(string cmd)
        {
            Dictionary<string, object> r = Util.Obj();
            r["ready"] = sSeatDone && SeatSettled();
            r["line"] = SeatLine();
            if (sSeatDone && sSeatErr.Length > 0) r["failed"] = cmd + " set-up failed: " + SeatLine();
            return r;
        }

        // autonomy back on (op clean, and before a new set-up)
        static void SeatRelease()
        {
            if (sSeatHeld && sSeatSim != null && !sSeatSim.HasBeenDestroyed) sSeatSim.Autonomy.DecrementAutonomyDisabled();
            sSeatHeld = false;
        }
    }
}
