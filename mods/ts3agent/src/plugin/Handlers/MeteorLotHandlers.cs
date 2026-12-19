using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Miscellaneous;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Agent
{
    // meteor_lot (docs/1036, TEST ONLY, never in a release package): EA's own random meteor draw limited to one safe loaded lot plus
    // born (clouded) decoy lots, so ts3fixes kCloudedMeteorSkip is really passed. NO IMPACT, EVER: the blast spread is unbounded
    // (REA 1.67), so the meteor is destroyed in the same call that made it (zero sim ticks, first lightning is >= 3 sim min away).
    // It tests the random lot draw, not the landing. Constants and pure rules: MeteorTargetCore.cs.
    //   {op: pick}                                    read only: target and decoys, or "hollow: <reason>"
    //   {op: fire, lot: "0x<16 hex>", decoys: 8, switch: on|off}   checks, narrows the draw, calls MeteorShower.SpawnMeteorShowerOnRandomLot
    //            once, destroys the meteor at once; switch off turns kCloudedMeteorSkip off for the call only; impact:true is refused
    //   {op: status}                                  state, evidence     {op: abort}  destroys our meteor if one is left
    // Household, selected-Sim and unknown-scope Sims are never on the target or a decoy lot; unreadable counts as unsafe.
    // Throwaway game only: never save (persisted alarms after a save are inferred).
    public static partial class Handlers
    {
        static void RegisterMeteorLot() { Dispatcher.Register("meteor_lot", MeteorLotCmd); }

        sealed class MlState
        {
            public string State = "idle", Reason = "", Verdict = "", Evidence = "";
            public ulong Target; public List<ulong> Decoys = new List<ulong>(); public ulong Drawn;
            public bool Probe, SwitchOn = true, Destroyed;
            public int CounterBefore, CounterAfter, HookCalls, Made; public float ElapsedMin; public Vector3 Pos;
        }
        static MlState sMl = new MlState();
        static Dictionary<ulong, bool> sMlSet; static bool sMlArmed;   // the narrowed draw: set of allowed lots, armed only inside fire
        static bool sMlSpawn; static int sMlHookCalls; static ulong sMlLastDrawn;   // draws made during the spawn call (the hook's own call site)

        // ts3fixes helpers, bound at run time: an unbound helper refuses the pick
        static MethodInfo MlFix(string m) { Type f = FindType("Ts3Fixes.Fixes"); return f == null ? null : f.GetMethod(m, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public); }
        static bool MlBorn(ulong id) { MethodInfo m = MlFix("CbIndex"); if (m == null) throw new McpException("no Ts3Fixes.Fixes.CbIndex"); return (int)m.Invoke(null, new object[] { id }) >= 0; }
        static bool MlOut(ulong id) { MethodInfo m = MlFix("HpClouded"); if (m == null) throw new McpException("no Ts3Fixes.Fixes.HpClouded"); return (bool)m.Invoke(null, new object[] { id }); }
        static int MlCounter() { MethodInfo m = MlFix("PatchCounters"); if (m == null) throw new McpException("no Ts3Fixes.Fixes.PatchCounters"); int[] c = m.Invoke(null, null) as int[]; if (c == null) throw new McpException("PatchCounters not int[]"); return c[6014]; }

        static bool MlOwnedOrHome(Lot l)
        {
            Household h = Household.ActiveHousehold;
            if (h == null) return true;
            return l.Household == h || h.LotHome == l || (l.Household != null && l.Household.IsActive);
        }

        // "" = safe; else the reason. Any Sim on the lot refuses it (household, selected and unknown scope are all Sims here). A decoy
        // (born) lot passes the same household, ownership and Sim rules, only "not loaded" is reversed.
        static string MlUnsafe(Lot lot, bool decoy)
        {
            try
            {
                if (lot == null) return "no lot";
                if (Household.ActiveHousehold == null) return "no active household";
                if (lot.IsWorldLot) return "world lot";
                if (lot.Household != null) return "lot has a household";
                if (MlOwnedOrHome(lot)) return "household home or owned";
                if (lot.IsActive || lot == LotManager.ActiveLot) return "active lot";
                if (lot.IsApartmentLot || lot.IsDormitoryLot) return "apartment or dormitory lot";
                if (decoy) { if (!MlBorn(lot.LotId)) return "decoy not born"; }
                else if (MlOut(lot.LotId) || MlBorn(lot.LotId)) return "not loaded";
                foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                {
                    if (s == null || s.HasBeenDestroyed) continue;
                    if (s.LotCurrent == lot) return "Sim on the lot";
                }
                return "";
            }
            catch (McpException) { throw; }
            catch (Exception e) { return "unreadable: " + e.GetType().Name; }
        }

        static List<Lot> MlTargets(out List<Lot> born, out string why)
        {
            List<Lot> ok = new List<Lot>(); born = new List<Lot>(); why = "";
            foreach (Lot l in LotManager.AllLots)
            {
                if (l == null || l.IsWorldLot) continue;
                try
                {
                    if (MlBorn(l.LotId)) { if (MlUnsafe(l, true) == "") born.Add(l); continue; }
                    if (MlUnsafe(l, false) == "") ok.Add(l);
                }
                catch (McpException) { throw; }
                catch (Exception) { }
            }
            if (ok.Count == 0) why = "no safe loaded lot";
            else if (born.Count == 0) why = "no born decoy lot";
            return ok;
        }

        static object MeteorLotCmd(Args a)
        {
            string op = a.Str("op", "status");
            if (op == "status") return MlStatus();
            RequireLive();
            if (op == "pick") return MlPick();
            if (op == "abort") { MlDestroyAll(); return MlStatus(); }
            if (op == "fire") return MlFire(a);
            throw new McpException("op: pick, fire, status or abort");
        }

        static object MlPick()
        {
            List<Lot> born; string why; List<Lot> ok = MlTargets(out born, out why);
            Dictionary<string, object> r = Util.Obj();
            if (why != "") { r["hollow"] = "hollow: " + why; r["safe"] = ok.Count; r["born"] = born.Count; return r; }
            r["target"] = "0x" + ok[0].LotId.ToString("X16"); r["safe"] = ok.Count; r["born"] = born.Count;
            return r;
        }

        // the narrowed draw: EA's SelectRandomLot (no world lot, caller's predicate, uniform) plus the set. Swapped in only inside fire.
        // Draws made during the spawn call are recorded: they are the hook's own call (or EA's body when the switch is off).
        public static Lot MlSelectRandomLot(LotManager.LotPredicate predicate)
        {
            List<Lot> list = new List<Lot>();
            foreach (Lot l in LotManager.AllLots)
                if (!l.IsWorldLot && MeteorTargetCore.FilterPass(sMlArmed, sMlSet != null && sMlSet.ContainsKey(l.LotId)) && (predicate == null || predicate(l))) list.Add(l);
            Lot r = list.Count > 0 ? RandomUtil.GetRandomObjectFromList(list) : null;
            if (sMlSpawn) { sMlHookCalls++; sMlLastDrawn = r != null ? r.LotId : 0; }
            return r;
        }

        static object MlFire(Args a)
        {
            MlState st = new MlState(); sMl = st;
            string refusal = MeteorTargetCore.ImpactRefusal(a.Bool("impact", false));
            if (refusal != "") return MlRefuse(st, refusal);
            string sw = a.Str("switch", "on"); st.SwitchOn = sw != "off";
            if (a.Str("lot", "") == "") throw new McpException("fire needs lot (from pick)");
            st.Target = Convert.ToUInt64(a.Str("lot").Replace("0x", ""), 16);
            int decoys = (int)Math.Min(a.Long("decoys", MeteorTargetCore.DecoysDefault), MeteorTargetCore.DecoysMax);
            if (Sims3.Gameplay.Queries.GetObjects<MeteorShower>().Length > 0) return MlRefuse(st, "a MeteorShower already exists");
            Lot target = LotManager.GetLot(st.Target);
            List<Lot> born; string why; List<Lot> ok = MlTargets(out born, out why);
            if (target == null || !ok.Contains(target)) return MlRefuse(st, "target not safe now: " + MlUnsafe(target, false));
            if (born.Count == 0) return MlRefuse(st, "no born decoy lot");
            sMlSet = new Dictionary<ulong, bool>(); sMlSet[st.Target] = true;
            for (int i = 0; i < born.Count && i < decoys; i++) { sMlSet[born[i].LotId] = true; st.Decoys.Add(born[i].LotId); }
            MethodInfo sel = typeof(LotManager).GetMethod("SelectRandomLot", BindingFlags.Static | BindingFlags.Public, null, new Type[] { typeof(LotManager.LotPredicate) }, null);
            MethodInfo mine = typeof(Handlers).GetMethod("MlSelectRandomLot", BindingFlags.Static | BindingFlags.Public);
            FieldInfo skip = FindType("Ts3Fixes.Instantiator") != null ? FindType("Ts3Fixes.Instantiator").GetField("kCloudedMeteorSkip") : null;
            if (sel == null || mine == null || skip == null) return MlRefuse(st, "hollow: draw or switch field not found");
            bool skipWas = (bool)skip.GetValue(null);
            byte[] saved = SwapMethod(sel, mine);
            float t0 = 0f;
            try
            {
                sMlArmed = true;
                st.Probe = true;
                for (int i = 0; i < MeteorTargetCore.ProbeDraws && st.Probe; i++)
                {
                    Lot p = LotManager.SelectRandomLot(null);
                    if (p != null && !sMlSet.ContainsKey(p.LotId)) st.Probe = false;
                }
                if (!st.Probe) return MlRefuse(st, "hollow: filter not live (a lot outside the set was drawn)");
                skip.SetValue(null, st.SwitchOn);
                st.CounterBefore = MlCounter();
                sMlHookCalls = 0; sMlLastDrawn = 0; sMlSpawn = true;
                t0 = SimClock.ElapsedTime(TimeUnit.Minutes);
                try { MeteorShower.SpawnMeteorShowerOnRandomLot(); }
                finally
                {
                    sMlSpawn = false;
                    // no sim tick has run since the call began: destroy every MeteorShower now, before any alarm can fire
                    MeteorShower[] made = Sims3.Gameplay.Queries.GetObjects<MeteorShower>();
                    st.Made = made.Length;
                    foreach (MeteorShower m in made) { st.Pos = m.Position; MlDestroy(m); }
                    st.ElapsedMin = SimClock.ElapsedTime(TimeUnit.Minutes) - t0;
                }
            }
            finally { sMlArmed = false; sMlSpawn = false; RestoreMethod(sel, saved); skip.SetValue(null, skipWas); sMlSet = null; }
            st.CounterAfter = MlCounter();
            st.HookCalls = sMlHookCalls; st.Drawn = sMlLastDrawn;
            int left = Sims3.Gameplay.Queries.GetObjects<MeteorShower>().Length;
            st.Destroyed = MeteorTargetCore.DestroyedEarly(left, st.ElapsedMin);
            string drawn = st.Drawn == st.Target ? "target" : (st.Decoys.Contains(st.Drawn) ? "decoy" : "none");
            st.Evidence = "counter " + st.CounterBefore + "->" + st.CounterAfter + " switch=" + (st.SwitchOn ? "on" : "off") + " hookdraws=" + st.HookCalls
                + " made=" + st.Made + " left=" + left + " elapsed_min=" + st.ElapsedMin.ToString("0.000") + " landing not tested";
            st.Verdict = MeteorTargetCore.Verdict(true, st.Probe, st.HookCalls, drawn, st.SwitchOn, st.CounterAfter - st.CounterBefore, st.Destroyed);
            st.State = "done"; st.Reason = "draw only, meteor destroyed at once";
            return MlStatus();
        }

        static object MlRefuse(MlState st, string why)
        {
            st.State = "refused"; st.Reason = why; st.Verdict = "HOLLOW " + why;
            return MlStatus();
        }

        static void MlDestroy(MeteorShower m)
        {
            try { m.RemoveFromWorld(); } catch (Exception) { }
            try { m.Destroy(); } catch (Exception) { }
        }

        static void MlDestroyAll()
        {
            foreach (MeteorShower m in Sims3.Gameplay.Queries.GetObjects<MeteorShower>()) MlDestroy(m);
        }

        static object MlStatus()
        {
            MlState s = sMl; Dictionary<string, object> r = Util.Obj();
            r["state"] = s.State; r["reason"] = s.Reason; r["verdict"] = s.Verdict; r["evidence"] = s.Evidence;
            r["target"] = s.Target == 0 ? "" : "0x" + s.Target.ToString("X16"); r["drawn"] = s.Drawn == 0 ? "" : "0x" + s.Drawn.ToString("X16");
            r["decoys"] = s.Decoys.Count; r["probe"] = s.Probe; r["hook_draws"] = s.HookCalls; r["destroyed_early"] = s.Destroyed;
            r["counter_before"] = s.CounterBefore; r["counter_after"] = s.CounterAfter; r["switch_on"] = s.SwitchOn;
            return r;
        }
    }
}
