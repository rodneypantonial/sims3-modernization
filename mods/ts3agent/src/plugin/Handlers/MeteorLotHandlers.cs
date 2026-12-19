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
    // born (clouded) decoy lots, so ts3fixes kCloudedMeteorSkip is really passed. Constants and pure rules: MeteorTargetCore.cs.
    //   {op: pick}                                    read only: target and decoys, or "hollow: <reason>"
    //   {op: fire, lot: "0x<16 hex>", decoys: 8, impact: true, switch: on|off}   checks, narrows the draw, calls
    //            MeteorShower.SpawnMeteorShowerOnRandomLot once, starts the guard; switch off turns kCloudedMeteorSkip off for the call only
    //   {op: status}                                  state, positions, reason, evidence     {op: abort}  destroys our meteor
    // Household, selected-Sim and unknown-scope Sims are never inside the margin of a meteor we make; unreadable counts as unsafe.
    // Throwaway game only: never save. A save in the window keeps a live meteor (docs/1036 s5).
    public static partial class Handlers
    {
        static void RegisterMeteorLot() { Dispatcher.Register("meteor_lot", MeteorLotCmd); }

        sealed class MlState
        {
            public string State = "idle", Reason = "", Verdict = "";
            public ulong Target; public List<ulong> Decoys = new List<ulong>(); public ulong Drawn;
            public bool Probe, Impacted, NewRock, Aborted, Impact, SwitchOn = true;
            public int CounterBefore, CounterAfter; public ObjectGuid Meteor; public Vector3 Pos;
            public float StartMin; public ulong RockBefore; public string Evidence = "";
            public int Gen; public bool Landed, Passerby;
        }
        static MlState sMl = new MlState();
        static int sMlGen;
        static Dictionary<ulong, bool> sMlSet; static bool sMlArmed;   // the narrowed draw: set of allowed lots, armed only inside fire

        // ts3fixes helpers, bound at run time: an unbound helper refuses the pick
        static MethodInfo MlFix(string m) { Type f = FindType("Ts3Fixes.Fixes"); return f == null ? null : f.GetMethod(m, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public); }
        static bool MlBorn(ulong id) { MethodInfo m = MlFix("CbIndex"); if (m == null) throw new McpException("no Ts3Fixes.Fixes.CbIndex"); return (int)m.Invoke(null, new object[] { id }) >= 0; }
        static bool MlOut(ulong id) { MethodInfo m = MlFix("HpClouded"); if (m == null) throw new McpException("no Ts3Fixes.Fixes.HpClouded"); return (bool)m.Invoke(null, new object[] { id }); }
        static int MlCounter() { MethodInfo m = MlFix("PatchCounters"); if (m == null) throw new McpException("no Ts3Fixes.Fixes.PatchCounters"); int[] c = m.Invoke(null, null) as int[]; if (c == null) throw new McpException("PatchCounters not int[]"); return c[6014]; }

        // Sim scope: household = active household or selectable; no household or description = unknown, counts as household
        static bool MlHouseholdScope(Sim s)
        {
            try
            {
                if (s == null || s.SimDescription == null || s.Household == null) return true;
                return s.Household == Household.ActiveHousehold || s.IsSelectable || s == Sim.ActiveActor;
            }
            catch (Exception) { return true; }
        }

        static float MlDist(Vector3 a, Vector3 b) { float dx = a.x - b.x, dz = a.z - b.z; return (float)Math.Sqrt(dx * dx + dz * dz); }

        // metres from p to the nearest edge of the lot (0 inside); conservative (centre distance minus the largest corner radius)
        static float MlEdge(Lot l, Vector3 p)
        {
            Vector3 c = l.Position; float r = 0f;
            for (int i = 0; i < 4; i++) r = Math.Max(r, MlDist(c, l.Corners[(Corner)i]));
            return Math.Max(0f, MlDist(p, c) - r);
        }

        static bool MlOwnedOrHome(Lot l)
        {
            Household h = Household.ActiveHousehold;
            if (h == null) return true;
            return l.Household == h || h.LotHome == l || (l.Household != null && l.Household.IsActive);
        }

        // "" = safe; else the reason. target: also the lot rules. p: the meteor's position (null at pick time = lot centre)
        static string MlUnsafe(Lot lot, Vector3 p, bool targetRules)
        {
            try
            {
                if (lot == null) return "no lot";
                if (Household.ActiveHousehold == null) return "no active household";
                if (targetRules)
                {
                    if (lot.IsWorldLot) return "world lot";
                    if (lot.Household != null) return "lot has a household";
                    if (MlOwnedOrHome(lot)) return "household home or owned";
                    if (lot.IsActive || lot == LotManager.ActiveLot) return "active lot";
                    if (lot.IsApartmentLot || lot.IsDormitoryLot) return "apartment or dormitory lot";
                    if (MlOut(lot.LotId) || MlBorn(lot.LotId)) return "not loaded";
                }
                foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                {
                    if (s == null || s.HasBeenDestroyed || !s.InWorld) continue;
                    float d = MlDist(s.Position, p);
                    if (MeteorTargetCore.OutsideMargin(d)) continue;
                    return (MlHouseholdScope(s) ? "household/selected/unknown Sim " : "Sim ") + s.SimDescription.FirstName + " at " + d.ToString("0.0") + " m";
                }
                foreach (Lot o in LotManager.AllLots)
                {
                    if (o == null || o.IsWorldLot) continue;
                    if (!MeteorTargetCore.OutsideMargin(MlEdge(o, p)) && MlOwnedOrHome(o)) return "household lot within the margin";
                }
                return "";
            }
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
                    if (MlBorn(l.LotId)) { if (!MlOwnedOrHome(l) && l.Household == null) born.Add(l); continue; }
                    if (MlUnsafe(l, l.Position, true) == "") ok.Add(l);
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
            if (op == "abort") { MlAbort("operator"); return MlStatus(); }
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
        public static Lot MlSelectRandomLot(LotManager.LotPredicate predicate)
        {
            List<Lot> list = new List<Lot>();
            foreach (Lot l in LotManager.AllLots)
                if (!l.IsWorldLot && MeteorTargetCore.FilterPass(sMlArmed, sMlSet != null && sMlSet.ContainsKey(l.LotId)) && (predicate == null || predicate(l))) list.Add(l);
            return list.Count > 0 ? RandomUtil.GetRandomObjectFromList(list) : null;
        }

        static object MlFire(Args a)
        {
            if (sMl.State == "armed" || sMl.State == "guarding") throw new McpException("meteor_lot: a meteor is live, abort first");
            MlState st = new MlState(); st.Gen = ++sMlGen; sMl = st;
            st.Impact = a.Bool("impact", true);
            string sw = a.Str("switch", "on"); st.SwitchOn = sw != "off";
            if (a.Str("lot", "") == "") throw new McpException("fire needs lot (from pick)");
            st.Target = Convert.ToUInt64(a.Str("lot").Replace("0x", ""), 16);
            int decoys = (int)Math.Min(a.Long("decoys", MeteorTargetCore.DecoysDefault), MeteorTargetCore.DecoysMax);
            if (Sims3.Gameplay.Queries.GetObjects<MeteorShower>().Length > 0) return MlRefuse(st, "a MeteorShower already exists");
            Lot target = LotManager.GetLot(st.Target);
            List<Lot> born; string why; List<Lot> ok = MlTargets(out born, out why);
            if (target == null || !ok.Contains(target)) return MlRefuse(st, "target not safe now: " + MlUnsafe(target, target != null ? target.Position : Vector3.Invalid, true));
            if (born.Count == 0) return MlRefuse(st, "no born decoy lot");
            sMlSet = new Dictionary<ulong, bool>(); sMlSet[st.Target] = true;
            for (int i = 0; i < born.Count && i < decoys; i++) { sMlSet[born[i].LotId] = true; st.Decoys.Add(born[i].LotId); }
            string noSafe = MlUnsafe(target, target.Position, true);
            if (noSafe != "") return MlRefuse(st, "target not safe: " + noSafe);
            MethodInfo sel = typeof(LotManager).GetMethod("SelectRandomLot", BindingFlags.Static | BindingFlags.Public, null, new Type[] { typeof(LotManager.LotPredicate) }, null);
            MethodInfo mine = typeof(Handlers).GetMethod("MlSelectRandomLot", BindingFlags.Static | BindingFlags.Public);
            FieldInfo skip = FindType("Ts3Fixes.Instantiator") != null ? FindType("Ts3Fixes.Instantiator").GetField("kCloudedMeteorSkip") : null;
            if (sel == null || mine == null || skip == null) return MlRefuse(st, "hollow: draw or switch field not found");
            bool skipWas = (bool)skip.GetValue(null);
            byte[] saved = SwapMethod(sel, mine);
            Lot probeOut = null; bool live = true;
            try
            {
                sMlArmed = true;
                for (int i = 0; i < MeteorTargetCore.ProbeDraws && live; i++)
                {
                    Lot p = LotManager.SelectRandomLot(null);
                    if (p != null && !sMlSet.ContainsKey(p.LotId)) { live = false; probeOut = p; }
                }
                st.Probe = live;
                if (!live) return MlRefuse(st, "hollow: filter not live (a lot outside the set was drawn)");
                skip.SetValue(null, st.SwitchOn);
                st.CounterBefore = MlCounter();
                st.StartMin = SimClock.ElapsedTime(TimeUnit.Minutes);
                MeteorShower.SpawnMeteorShowerOnRandomLot();
            }
            finally { sMlArmed = false; RestoreMethod(sel, saved); skip.SetValue(null, skipWas); sMlSet = null; }
            st.CounterAfter = MlCounter();
            MeteorShower[] made = Sims3.Gameplay.Queries.GetObjects<MeteorShower>();
            st.Evidence = "counter " + st.CounterBefore + "->" + st.CounterAfter + " switch=" + (st.SwitchOn ? "on" : "off");
            if (made.Length == 0) { st.State = "done"; st.Verdict = MeteorTargetCore.Verdict(true, true, "none", st.SwitchOn, st.CounterAfter - st.CounterBefore, false, false, false, false, st.Impact); st.Reason = "no valid spot"; return MlStatus(); }
            MeteorShower m = made[0]; st.Meteor = m.ObjectId; st.Pos = m.Position;
            Lot at = LotManager.GetLotAtPoint(m.Position);
            st.Drawn = at != null ? at.LotId : 0;
            string drawn = st.Drawn == st.Target ? "target" : (st.Decoys.Contains(st.Drawn) ? "decoy" : "none");
            string bad = drawn == "target" ? MlUnsafe(at, m.Position, true) : "";
            if (drawn != "target" || bad != "" || !st.Impact)
            {
                MlDestroy(m);
                st.Aborted = bad != ""; st.Reason = bad != "" ? "safety at real position: " + bad : (drawn != "target" ? "drawn " + drawn : "draw only");
                st.State = "done";
                st.Verdict = MeteorTargetCore.Verdict(true, true, drawn, st.SwitchOn, st.CounterAfter - st.CounterBefore, drawn == "target", st.Aborted, false, false, st.Impact);
                return MlStatus();
            }
            st.Landed = true; st.State = "guarding";
            ulong rock = MlRockCount(); st.RockBefore = rock;
            Simulator.AddObject(new MlGuard(st));
            return MlStatus();
        }

        static object MlRefuse(MlState st, string why)
        {
            st.State = "refused"; st.Reason = why; st.Verdict = "HOLLOW " + why;
            return MlStatus();
        }

        static ulong MlRockCount()
        {
            ulong n = 0;
            foreach (RockGemMetalBase r in Sims3.Gameplay.Queries.GetObjects<RockGemMetalBase>())
                if (r != null && !r.Collected && r.Guid == RockGemMetal.SpaceRockLarge) n++;
            return n;
        }

        static void MlDestroy(MeteorShower m)
        {
            try { m.RemoveFromWorld(); } catch (Exception) { }
            try { m.Destroy(); } catch (Exception) { }
        }

        static void MlAbort(string why)
        {
            MlState st = sMl;
            foreach (MeteorShower m in Sims3.Gameplay.Queries.GetObjects<MeteorShower>()) if (m.ObjectId == st.Meteor) MlDestroy(m);
            if (st.State == "guarding") { st.Aborted = true; st.Reason = why; st.State = "done"; st.Verdict = "HOLLOW aborted: " + why; }
            st.Gen = -1;
        }

        // guard: per sim minute, then every tick from minute 29; abort when a household-scope Sim, the lot, the active household or a
        // missed check says unsafe. Ends at mHasImpacted (rock check) or the deadline minute.
        sealed class MlGuard : Task
        {
            readonly MlState mSt; readonly ulong mHh; readonly ulong mLot;
            public MlGuard(MlState st) { mSt = st; mHh = Household.ActiveHousehold != null ? Household.ActiveHousehold.HouseholdId : 0; mLot = LotManager.ActiveLot != null ? LotManager.ActiveLot.LotId : 0; }
            public override void Simulate()
            {
                int last = -1;
                try
                {
                    while (mSt.State == "guarding" && mSt.Gen == sMlGen)
                    {
                        float min = SimClock.ElapsedTime(TimeUnit.Minutes) - mSt.StartMin;
                        int mi = (int)min;
                        MeteorShower m = null;
                        foreach (MeteorShower x in Sims3.Gameplay.Queries.GetObjects<MeteorShower>()) if (x.ObjectId == mSt.Meteor) m = x;
                        if (m == null || m.HasBeenDestroyed) { MlFinish(mSt, mi); break; }
                        if (m.mHasImpacted) { MlFinish(mSt, mi); break; }
                        if (mi > MeteorTargetCore.GuardDeadlineMinute) { mSt.Reason = "no-impact"; MlFinish(mSt, mi); break; }
                        if (MeteorTargetCore.GuardDue(mi, last))
                        {
                            last = mi;
                            Household hh = Household.ActiveHousehold;
                            string bad = MlUnsafe(LotManager.GetLotAtPoint(m.Position), m.Position, false);
                            if (hh == null || hh.HouseholdId != mHh || (LotManager.ActiveLot != null ? LotManager.ActiveLot.LotId : 0) != mLot) bad = "active household or lot changed";
                            if (bad != "") { MlAbort(bad); break; }
                        }
                        Simulator.Sleep(0);
                    }
                }
                catch (Exception e) { MlAbort("guard threw " + e.GetType().Name); }
                Simulator.DestroyObject(ObjectId);
            }
        }

        static void MlFinish(MlState st, int minute)
        {
            if (st.State != "guarding") return;
            st.Impacted = true;
            foreach (MeteorShower x in Sims3.Gameplay.Queries.GetObjects<MeteorShower>()) if (x.ObjectId == st.Meteor) st.Impacted = x.mHasImpacted;
            st.NewRock = MlRockCount() > st.RockBefore;
            st.State = "done";
            st.Verdict = MeteorTargetCore.Verdict(true, true, st.Drawn == st.Target ? "target" : "decoy", st.SwitchOn, st.CounterAfter - st.CounterBefore, st.Landed, st.Aborted, st.Impacted, st.NewRock, st.Impact);
            st.Evidence += " impacted=" + st.Impacted + " newrock=" + st.NewRock + " minute=" + minute;
        }

        static object MlStatus()
        {
            MlState s = sMl; Dictionary<string, object> r = Util.Obj();
            r["state"] = s.State; r["reason"] = s.Reason; r["verdict"] = s.Verdict; r["evidence"] = s.Evidence;
            r["target"] = s.Target == 0 ? "" : "0x" + s.Target.ToString("X16"); r["drawn"] = s.Drawn == 0 ? "" : "0x" + s.Drawn.ToString("X16");
            r["decoys"] = s.Decoys.Count; r["probe"] = s.Probe; r["impacted"] = s.Impacted; r["new_rock"] = s.NewRock; r["aborted"] = s.Aborted;
            r["counter_before"] = s.CounterBefore; r["counter_after"] = s.CounterAfter; r["switch_on"] = s.SwitchOn;
            r["pos"] = s.Pos.x.ToString("0.0") + "," + s.Pos.z.ToString("0.0");
            return r;
        }
    }
}
