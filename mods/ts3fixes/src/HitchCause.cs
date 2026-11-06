using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Routing;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // Hitch-cause logging (docs/247 §9), observe only. Nothing here changes what the game does. Lines go to ts3native.log through
    // the [UserDiag] channel; tools/harness/hitch-cause-report.ts reads them.
    // Patches go in only with tuning kHitchCauseHooks (test package: build-fixes.ts --on kHitchCauseHooks), so a release package
    // has none of these swaps. Runtime switches, all off: alarmtime, boatreplanlog, owresettime.
    //
    // alarmtime: which alarm or lot update made a long Lot.Simulate pass. AlarmManager.Simulate reaches a yield (an inline alarm
    // may sleep, docs/141), so it is not swapped: its leaf Sims3.Collections.PriorityQueue.RemoveAt(0), which it calls just
    // before each callback, stamps the alarm, and the next stamp closes the one before. The rest of the pass is stamped by the
    // leaves Lot.UpdateDoorPrivacy and Lot.UpdateDetailPriority (neither yields, swap-stack-audit). After them come the display
    // level and UpdateReactions, which yields: no stamp there, so rest<= is the time to the next stamp of any lot, an upper bound
    // that can hold other tasks' runs.
    // Lines: "alarmtime:" per alarm >= 20 ms, "lotpass:" per pass with alarms + door + detail >= 20 ms or world lot rest<= >= 100 ms.
    // An alarm that sleeps is closed by the next stamp of another task, ended=yield: its ms run to that stamp and the work
    // after the sleep is not in it.
    // shortcut: one open alarm at a time; if two lots ever needed overlapping timing, key this state by task.
    //
    // boatreplanlog: every Route.ReplanFromPoint with a boat as follower, stamped from the leaves RouteSrcBegin and RflPlan so no
    // hook that can sit on a saved stack changes. Line "boatreplan:": ms, caller, previous route action, Sim and boat seen or
    // unseen (UfWhy), why [UnseenFallback] did not take it, why the docs/176 job would refuse it (ts3native ArWould), route size.
    //
    // owresettime: which part of a Overwatch reset ran how long. ResetSimTask.Perform and FixInvisibleTask.InstantiateAtHome are
    // swapped with stubs (they can sleep; test package only). Line "owreset:".
    //
    // Counters: [826] alarms timed, [827] alarmtime lines, [828] lotpass lines, [829] boatreplan lines, [830] of those the
    // docs/176 job could take if it were on, [831] of those with the Sim and the boat unseen, [832] owreset lines, [833] lines
    // dropped by the cap, [834] / [835] boat replan ms seen / unseen.
    public static partial class Fixes
    {
        const uint kHcMinUs = 20000, kHcRestMinUs = 100000;
        const int kHcLinesPerMin = 120;
        static Type sHcTimer;
        static FieldInfo sHcCallBack;
        static bool sHcOwTried;
        static int sHcMinute = -1, sHcInMinute;

        // from ApplyTuned, so a release package patches nothing
        static void ApplyHitchCause()
        {
            if (!Instantiator.kHitchCauseHooks) return;
            sHcTimer = typeof(AlarmManager).GetNestedType("Timer", BindingFlags.NonPublic);
            sHcCallBack = sHcTimer != null ? sHcTimer.GetField("CallBack") : null;
            bool ok = sHcCallBack != null
                && Patch(typeof(Sims3.Collections.PriorityQueue), "RemoveAt", new Type[] { typeof(int) }, typeof(HcQueueHook), "RemoveAtHook", "RemoveAtOrig")
                && Patch(typeof(Lot), "UpdateDoorPrivacy", Type.EmptyTypes, typeof(HcLotHook), "DoorHook", "DoorOrig")
                && Patch(typeof(Lot), "UpdateDetailPriority", Type.EmptyTypes, typeof(HcLotHook), "DetailHook", "DetailOrig");
            TunedLog("kHitchCauseHooks", ok, "alarm and lot pass stamps");
            HcApplyOverwatch();
        }

        // again at the first world load: the mod may load after app startup
        internal static void HcApplyOverwatch()
        {
            if (sHcOwTried || !Instantiator.kHitchCauseHooks) return;
            Assembly ow = null;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
                if (a.GetName().Name == "NRaasOverwatch") { ow = a; break; }
            if (ow == null) return;
            sHcOwTried = true;
            Type simReset = ow.GetType("NRaas.CommonSpace.Tasks.ResetSimTask"), inst = ow.GetType("NRaas.CommonSpace.Tasks.FixInvisibleTask");
            bool ok = simReset != null && inst != null
                && Patch(simReset, "Perform", new Type[] { typeof(Sim), typeof(bool) }, typeof(HcResetHook), "PerformHook", "PerformOrig")
                && Patch(inst, "InstantiateAtHome", null, typeof(HcInstHook), "InstHook", "InstOrig");
            TunedLog("kHitchCauseHooks", ok, "Overwatch reset timing");
        }

        static void HcLine(string s)
        {
            int minute = (int)(SrcNowUs() / 60000000u); // SrcNowUs wraps after ~71 min: one short bucket
            if (minute != sHcMinute) { sHcMinute = minute; sHcInMinute = 0; }
            if (sHcInMinute >= kHcLinesPerMin) { PatchCounters()[833]++; return; }
            sHcInMinute++;
            DiagLine(s);
        }

        static string HcSimTime()
        {
            return "day " + (SimClock.CurrentTicks / SimClock.ConvertToTicks(1f, TimeUnit.Days)) + " hour " + SimClock.HoursPassedOfDay.ToString("0.00");
        }

        static string HcName(object o)
        {
            if (o == null) return "static";
            Sim s = o as Sim;
            if (s != null) return "Sim " + s.FullName;
            Lot l = o as Lot;
            if (l != null) return (l.IsWorldLot ? "WorldLot " : "Lot ") + l.LotId.ToString("X");
            return o.GetType().FullName;
        }

        static string HcMethod(Delegate d)
        {
            if (d == null) return "?";
            Delegate[] all = d.GetInvocationList();
            MethodInfo m = all[0].Method;
            return (m.DeclaringType != null ? m.DeclaringType.FullName + "." : "") + m.Name + (all.Length > 1 ? " +" + (all.Length - 1) : "");
        }

        // ---- alarmtime ----
        static Delegate sHcCb, sHcTopCb;
        static bool sHcOpen, sHcDetailDone;
        static ObjectGuid sHcTask;
        static uint sHcT0, sHcTopUs, sHcPassUs, sHcDoorUs, sHcDetailUs, sHcRestT0;
        static int sHcPassN, sHcPhase; // 0 none, 1 alarms, 2 lot updates
        static Lot sHcLot;

        // closes the open alarm at now
        static void HcClose(uint now, bool yielded)
        {
            if (!sHcOpen) return;
            sHcOpen = false;
            uint us = unchecked(now - sHcT0);
            int[] c = PatchCounters();
            c[826]++;
            sHcPassN++;
            sHcPassUs += us;
            if (us >= sHcTopUs) { sHcTopUs = us; sHcTopCb = sHcCb; }
            if (us < kHcMinUs) return;
            c[827]++;
            IScriptProxy p = Simulator.GetProxy(sHcTask);
            HcLine("alarmtime: " + (us / 1000) + " ms, " + HcMethod(sHcCb) + ", target " + HcName(sHcCb != null ? sHcCb.Target : null)
                + ", task " + HcName(p != null ? p.Target : null) + ", " + HcSimTime() + ", ended=" + (yielded ? "yield" : "run"));
        }

        // now = the next stamp after the pass
        static void HcPassFlush(uint now)
        {
            if (sHcPhase == 0) return;
            uint total = sHcPassUs + sHcDoorUs + sHcDetailUs, rest = sHcDetailDone ? unchecked(now - sHcRestT0) : 0;
            if (total >= kHcMinUs || (rest >= kHcRestMinUs && sHcLot != null && sHcLot.IsWorldLot))
            {
                PatchCounters()[828]++;
                HcLine("lotpass: " + (total / 1000) + " ms, lot " + HcName(sHcLot) + ", alarms " + sHcPassN + " " + (sHcPassUs / 1000) + " ms, top " + (sHcTopUs / 1000)
                    + " ms " + HcMethod(sHcTopCb) + ", door " + (sHcDoorUs / 1000) + " ms, detail " + (sHcDetailUs / 1000) + " ms, rest<= " + (sHcDetailDone ? (rest / 1000).ToString() : "?")
                    + " ms, " + HcSimTime());
            }
            sHcDetailDone = false;
            sHcPhase = 0; sHcPassN = 0; sHcPassUs = sHcTopUs = sHcDoorUs = sHcDetailUs = 0; sHcTopCb = null; sHcLot = null;
        }

        // the queue's head just before Simulate removes it: a due alarm, or a cleared one (its ms are ~0)
        static void HcAlarmDue(Sims3.Collections.PriorityQueue q)
        {
            try
            {
                if (q.Count == 0) return;
                object t = q[0];
                if (t == null || t.GetType() != sHcTimer) return;
                ObjectGuid task = Simulator.CurrentTask;
                uint now = SrcNowUs();
                HcClose(now, sHcOpen && sHcTask != task);
                if (sHcPhase == 2) HcPassFlush(now);
                sHcPhase = 1;
                sHcCb = (Delegate)sHcCallBack.GetValue(t); // now: InternalRemoveAlarm clears it before the callback
                sHcTask = task;
                sHcOpen = true;
                sHcT0 = SrcNowUs();
            }
            catch (Exception) { sHcOpen = false; }
        }

        static uint HcDoorStart(Lot lot)
        {
            uint now = SrcNowUs();
            try
            {
                HcClose(now, sHcOpen && sHcTask != Simulator.CurrentTask);
                if (sHcPhase == 2) HcPassFlush(now);
                sHcPhase = 2;
                sHcLot = lot;
            }
            catch (Exception) { }
            return SrcNowUs();
        }

        public class HcQueueHook
        {
            public void RemoveAtHook(int index)
            {
                if (index == 0 && ShortcutOn("alarmtime")) HcAlarmDue((Sims3.Collections.PriorityQueue)(object)this);
                RemoveAtOrig(index);
            }
            public void RemoveAtOrig(int index) { }
        }

        public class HcLotHook
        {
            public void DoorHook()
            {
                if (!ShortcutOn("alarmtime")) { DoorOrig(); return; }
                uint t = HcDoorStart((Lot)(object)this);
                DoorOrig();
                sHcDoorUs = unchecked(SrcNowUs() - t);
            }
            public void DoorOrig() { }

            public void DetailHook()
            {
                if (!ShortcutOn("alarmtime")) { DetailOrig(); return; }
                uint t = SrcNowUs();
                DetailOrig();
                sHcDetailUs = unchecked(SrcNowUs() - t);
                sHcRestT0 = SrcNowUs();
                sHcDetailDone = true;
            }
            public void DetailOrig() { }
        }

        // ---- boatreplanlog ----
        static readonly Sims3.SimIFace.Route.RouteOption2 kWouldBits = unchecked((Sims3.SimIFace.Route.RouteOption2)0x8800000000000000UL);
        struct HcBoat
        {
            public ScriptCore.Route Route;
            public string Caller, Prev, Sim, Boat, Lot, Why, Uf;
            public int SimWhy;
            public bool Unseen, Take;
            public Vector3 From;
        }
        static HcBoat sHcBoat;

        static bool HcWould(ScriptCore.Route r, uint q) { return r.GetOption2((Sims3.SimIFace.Route.RouteOption2)((ulong)kWouldBits | q)); }

        // RouteSrcBegin, before the plan
        static void HcBoatBegin(ScriptCore.Route r, Vector3 fromPt)
        {
            sHcBoat.Route = null;
            if (!ShortcutOn("boatreplanlog")) return;
            try
            {
                IScriptProxy f = r.Follower;
                GameObject boat = f != null ? f.Target as GameObject : null;
                if (!(boat is IBoat)) return;
                string caller = "?";
                for (int i = 1; i < 24; i++)
                {
                    MethodBase m = new StackFrame(i, false).GetMethod();
                    if (m == null) break;
                    string ft = m.DeclaringType != null ? m.DeclaringType.FullName : null;
                    if (ft == "Ts3Fixes.Fixes" || RouteSrcCore.IsPassThrough(ft, m.Name)) continue;
                    caller = ft + "." + m.Name;
                    break;
                }
                IScriptProxy task = Simulator.GetProxy(Simulator.CurrentTask);
                Sim sim = task != null ? task.Target as Sim : null;
                RouteAction prev = sim != null && sim.RoutingComponent != null ? sim.RoutingComponent.GetPreviousRouteAction() : null;
                if (prev == null && boat.RoutingComponent != null) prev = boat.RoutingComponent.GetPreviousRouteAction();
                bool boatUnseen = UfPosUnseen(boat.Position, kUfSimRadiusM);
                Vector3 dest = r.GetApproximateOriginalDestination();
                HcBoat b = default(HcBoat);
                b.SimWhy = sim != null ? UfWhy(sim) : -1;
                b.Unseen = b.SimWhy == 0 && boatUnseen;
                b.Route = r;
                b.Caller = caller;
                b.Prev = prev != null ? prev.GetType().Name : "none";
                b.Sim = sim != null ? sim.FullName : HcName(task != null ? task.Target : null);
                b.Boat = boat.GetType().Name + " seen=" + (boatUnseen ? 0 : 1);
                b.From = fromPt;
                Lot lot = sim != null ? sim.LotCurrent : null, goal = LotManager.GetLotAtPoint(dest);
                b.Lot = (lot != null ? lot.LotId.ToString("X") : "0") + " goalLot " + (goal != null ? goal.LotId.ToString("X") : "0");
                // ts3native: what a foreign START meets now (RouteBackoff.cs AsyncKindStart, then GetOptionHook, AsyncStart)
                string why = "";
                bool could = true;
                if (!RouteBackoffHook.ForeignEligible()) { why += ",noTaskYield"; could = false; }
                if (!(ShortcutOn("asyncreplan") && ShortcutOn("asyncreplanforeign"))) { why += ",switch"; could = false; }
                if (!HcWould(r, 1)) { why += ",asyncOff"; could = false; }
                if (!HcWould(r, 5)) { why += ",afNoYield"; could = false; }
                if (HcWould(r, 6)) { why += ",afActive"; could = false; }
                if (!HcWould(r, 7)) { why += ",m1"; could = false; }
                b.Take = could;
                if (!HcWould(r, 2)) why += ",ForeignKinds=0";
                if (!HcWould(r, 3)) why += ",afMode=0";
                if (!HcWould(r, 4)) why += ",Kinds=0";
                b.Why = why.Length > 0 ? why.Substring(1) : "none";
                // UnseenFallback: UfPlanBody takes a Sim follower only, and D (unseenfbpre) kind 0 only
                b.Uf = "follower=boat,kind=3, townieUnseen=" + (sim != null && TownieUnseen(sim, null) ? 1 : 0) + " goalUnseen=" + (UfGoalUnseen(dest) ? 1 : 0);
                sHcBoat = b;
            }
            catch (Exception) { sHcBoat.Route = null; }
        }

        // RflPlan, after the plan; t0 = SrcNowUs() before it
        static void HcBoatEnd(ScriptCore.Route r, uint t0, RoutePlanResult res, bool async)
        {
            if (sHcBoat.Route == null) return;
            HcBoat b = sHcBoat;
            sHcBoat.Route = null;
            if (!ReferenceEquals(b.Route, r)) return;
            try
            {
                uint ms = unchecked(SrcNowUs() - t0) / 1000;
                int[] c = PatchCounters();
                c[829]++;
                if (b.Take) c[830]++;
                if (b.Unseen) c[831]++;
                c[b.Unseen ? 835 : 834] += (int)ms;
                Vector3 dest = r.GetApproximateOriginalDestination();
                HcLine("boatreplan: " + ms + " ms, " + (async ? "async" : "sync") + " " + res.mType + ", caller " + b.Caller + ", prev " + b.Prev + ", sim " + b.Sim + " uf=" + b.SimWhy
                    + ", " + b.Boat + ", class " + (b.Unseen ? "unseen" : "seen") + ", job " + (b.Take ? "could" : "no") + " why " + b.Why + ", ufskip " + b.Uf + ", dist " + (dest - b.From).Length().ToString("0.0")
                    + ", route " + r.GetRouteLength().ToString("0.0") + " paths " + r.GetNumPaths() + ", lot " + b.Lot + ", " + V(b.From) + " to " + V(dest));
            }
            catch (Exception) { }
        }

        // ---- owresettime ----
        static readonly Dictionary<ulong, uint> sHcResetMark = new Dictionary<ulong, uint>(); // task -> InstantiateAtHome end

        public class HcResetHook
        {
            public static Sim PerformHook(Sim sim, bool fadeOut)
            {
                if (!ShortcutOn("owresettime")) return PerformOrig(sim, fadeOut);
                uint t0 = SrcNowUs();
                string name = sim != null ? sim.FullName : "null";
                bool home = sim != null && sim.LotHome != null;
                Sim r = null;
                try { r = PerformOrig(sim, fadeOut); }
                finally { HcResetDone(name, home, fadeOut, r != null, t0); }
                return r;
            }
            public static Sim PerformOrig(Sim sim, bool fadeOut) { return null; }
        }

        static void HcResetDone(string name, bool home, bool fade, bool made, uint t0)
        {
            try
            {
                uint now = SrcNowUs(), mark;
                ulong task = Simulator.CurrentTask.Value;
                bool inst = sHcResetMark.TryGetValue(task, out mark);
                if (inst) sHcResetMark.Remove(task);
                PatchCounters()[832]++;
                HcLine("owreset: Perform " + name + ", " + (unchecked(now - t0) / 1000) + " ms with sleeps, tail " + (inst ? (unchecked(now - mark) / 1000).ToString() : "-") + " ms, home " + home + " fade " + fade
                    + " result " + made + ", " + HcSimTime());
            }
            catch (Exception) { }
        }

        public class HcInstHook
        {
            public static Sim InstHook(SimDescription d, object onReset)
            {
                if (!ShortcutOn("owresettime")) return InstOrig(d, onReset);
                uint t0 = SrcNowUs();
                long tick = SimClock.CurrentTicks;
                Sim r = InstOrig(d, onReset);
                try
                {
                    uint now = SrcNowUs();
                    sHcResetMark[Simulator.CurrentTask.Value] = now;
                    PatchCounters()[832]++;
                    HcLine("owreset: InstantiateAtHome " + (d != null ? d.FullName : "null") + ", " + (unchecked(now - t0) / 1000) + " ms, yielded " + (SimClock.CurrentTicks != tick) + ", result " + (r != null));
                }
                catch (Exception) { }
                return r;
            }
            public static Sim InstOrig(SimDescription d, object onReset) { return null; }
        }
    }
}
