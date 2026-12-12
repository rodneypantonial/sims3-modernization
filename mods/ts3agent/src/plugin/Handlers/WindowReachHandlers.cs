using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;

namespace Ts3Agent
{
    // window_reach {who: "household" | "npc"} (docs/714 §6, test only): the extinguish plan a firefighter's own ExtinguishWindow
    // makes (ExtinguishBase.RemoveFire -> Windows.PlanRouteToExtinguish(Actor)), without a fire: twice over every upper outside
    // window of the lot WindowReachMemoCheck picked. WindowReachMemoCheck probe only drives the spread probe (slot 8220);
    // this drives the two firefighter sites of windowreachmemo: NPC (8221) and household / selected (8222, exempt while
    // windowreachmemohh is off: 8223 "would"). Compiled on purpose: ts3fixes swaps the method, reflection cannot invoke it.
    // Plans only, nobody moves and no window burns.
    public static partial class Handlers
    {
        static void RegisterWindowReach() { Dispatcher.Register("window_reach", WindowReach); }

        static readonly Dictionary<ulong, string> sWinReachLast = new Dictionary<ulong, string>(); // per Sim: the last call's answers (arm against arm)

        static object WindowReach(Args a)
        {
            RequireLive();
            string who = a.Str("who");
            if (who != "household" && who != "npc") throw new McpException("who must be household or npc");
            Lot lot;
            try { lot = Resolve("Ts3Fixes.Fixes.sWrmLot") as Lot; } catch (McpException) { lot = null; }
            if (lot == null) throw new McpException("no picked lot: WindowReachMemoCheck pick first");
            Sim sim = who == "household" ? PlumbBob.SelectedActor : WindowReachNpc();
            if (sim == null) throw new McpException("hollow repro: no " + who + " Sim in the world");
            List<Windows> windows = new List<Windows>();
            foreach (Windows w in lot.GetObjects<Windows>())
                if (w != null && !w.HasBeenDestroyed && !w.IsOnFire() && w.Level == 1 && w.ConnectsToRoom(0)) windows.Add(w);
            int[] c = AppDomain.CurrentDomain.GetData("ts3fixes.counters") as int[];
            if (c == null || c.Length < 8230) throw new McpException("ts3fixes counters missing");
            string line = "window_reach " + who + ": windows " + windows.Count, first = null, last = null;
            int noDest = 0;
            for (int pass = 1; pass <= 2; pass++)
            {
                int[] c0 = { c[8220], c[8221], c[8222], c[8223], c[8225], c[8226] };
                noDest = 0;
                List<string> types = new List<string>();
                foreach (Windows w in windows)
                {
                    RoutePlanResultType t = w.PlanRouteToExtinguish(sim).PlanResult.mType;
                    if (t == RoutePlanResultType.FailedBecauseNoDestinationSpecified) noDest++;
                    types.Add(((int)t).ToString());
                }
                last = string.Join(",", types.ToArray());
                if (pass == 1) first = last;
                line += "; pass " + pass + ": EA calls " + (c[8226] - c0[5]) + ", skipped probe " + (c[8220] - c0[0]) + " npc " + (c[8221] - c0[1]) + " hh " + (c[8222] - c0[2])
                    + ", would " + (c[8223] - c0[3]) + ", errors " + (c[8225] - c0[4]);
            }
            ulong id = sim.SimDescription.SimDescriptionId;
            string before;
            string arms = !sWinReachLast.TryGetValue(id, out before) ? "first" : before == last ? "same" : "DIFFERENT (" + before + ")";
            sWinReachLast[id] = last;
            return line + "; no destination " + noDest + "; answers pass 1 and 2 " + (first == last ? "same" : "DIFFERENT") + ", last arm " + arms + "; " + last;
        }

        // the same Sim in every call while it is in the world, so its answers compare between the arms
        static ulong sWinReachNpc;
        static Sim WindowReachNpc()
        {
            Sim found = null;
            foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
            {
                SimDescription d = s != null && !s.HasBeenDestroyed && s.InWorld ? s.SimDescription : null;
                if (d == null || !d.IsHuman || !d.TeenOrAbove || d.IsGhost || s.IsSelectable || s == PlumbBob.SelectedActor
                    || s.Household == null || s.Household == Household.ActiveHousehold) continue;
                if (d.SimDescriptionId == sWinReachNpc) return s;
                if (found == null) found = s;
            }
            if (found != null) sWinReachNpc = found.SimDescription.SimDescriptionId;
            return found;
        }
    }
}
