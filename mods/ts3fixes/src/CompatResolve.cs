using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.DreamsAndPromises;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects.Gardening;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.UI.Hud;

namespace Ts3Fixes
{
    // Runtime precedence for mod methods that skip one of our EA fixes (docs/328 §7, table in CompatResolveCore.cs). A mod
    // whose override does not call the game's method (or whose copy hides a non-virtual one) never reaches our hook on the
    // game's method, so the EA bug stays for its interactions. Here the same fix goes onto the mod's method at run time; the
    // mod's files stay as they are. No switch of its own: each hook is pass-through while its fix's switch is off, and the
    // fix's counters count these cases too. Household rule: as each fix (cleanupvfx and lifeguardquit are exact EA bug fixes
    // for every Sim; stairwaitend keeps household and unknown-scope Sims waiting, HouseholdExempt).
    // When: after the fixes at tuning time and again at every world load (script mods may load after us), each target once;
    // a mod method that is already compiled is refused by Patch and logged. One "compat precedence: ..." line per target
    // found goes to ts3native.log at the first world load (DiagLine) and to the applied log.
    public static partial class Fixes
    {
        static readonly List<string> sCrDone = new List<string>();   // "<asm>/<type>.<method>" handled (once per session)
        static readonly List<string> sCrLines = new List<string>();  // lines not yet sent to ts3native.log
        static readonly Type[][] kCrHooks = {
            new Type[] { typeof(CrCv0), typeof(CrCv1), typeof(CrCv2), typeof(CrCv3), typeof(CrCv4), typeof(CrCv5), typeof(CrCv6), typeof(CrCv7), typeof(CrCv8), typeof(CrCv9), typeof(CrCv10), typeof(CrCv11) },
            new Type[] { typeof(CrLq0) },
            new Type[] { typeof(CrSwe0) },
            new Type[] { typeof(CrHe0), typeof(CrHe1) },
            new Type[] { typeof(CrDu0) },
            new Type[] { typeof(CrOa0), typeof(CrOa1), typeof(CrOa2), typeof(CrOa3), typeof(CrOa4), typeof(CrOa5), typeof(CrOa6), typeof(CrOa7), typeof(CrOa8), typeof(CrOa9), typeof(CrOa10), typeof(CrOa11), typeof(CrOa12), typeof(CrOa13), typeof(CrOa14), typeof(CrOa15), typeof(CrOa16), typeof(CrOa17), typeof(CrOa18), typeof(CrOa19), typeof(CrOa20), typeof(CrOa21), typeof(CrOa22), typeof(CrOa23) },
            new Type[] { typeof(CrOr0), typeof(CrOr1), typeof(CrOr2), typeof(CrOr3), typeof(CrOr4), typeof(CrOr5), typeof(CrOr6), typeof(CrOr7), typeof(CrOr8), typeof(CrOr9), typeof(CrOr10), typeof(CrOr11), typeof(CrOr12), typeof(CrOr13), typeof(CrOr14), typeof(CrOr15), typeof(CrOr16), typeof(CrOr17), typeof(CrOr18), typeof(CrOr19), typeof(CrOr20), typeof(CrOr21), typeof(CrOr22), typeof(CrOr23) },
            new Type[] { typeof(CrBr0) },
            new Type[] { typeof(CrBh0), typeof(CrBh1) },
            new Type[] { typeof(CrBc0), typeof(CrBc1) } };

        internal static void ApplyCompatPrecedence()
        { // reapply-safe: each target once (sCrDone)
            List<string> names = new List<string>();
            List<Assembly> asms = new List<Assembly>();
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies()) { names.Add(a.GetName().Name); asms.Add(a); }
            CompatResolveCore.Target[] table = CompatResolveCore.Targets;
            foreach (int i in CompatResolveCore.Loaded(table, names.ToArray()))
            {
                CompatResolveCore.Target t = table[i];
                string key = t.Asm + "/" + t.Type + "." + t.Method;
                if (sCrDone.Contains(key)) continue;
                sCrDone.Add(key);
                Assembly a = asms[names.IndexOf(t.Asm)];
                string line = CompatResolveCore.Line(t, ShortMvid(a), CrApply(a, t, CompatResolveCore.Slot(table, i)));
                AppliedLog().Add(line);
                sCrLines.Add(line);
            }
        }

        // Called at world load (Instantiator), after ApplyCompatPrecedence: the lines go to ts3native.log once.
        internal static void CompatPrecedenceLog()
        {
            while (sCrLines.Count > 0 && DiagLine(sCrLines[0])) sCrLines.RemoveAt(0);
        }

        static string CrApply(Assembly a, CompatResolveCore.Target t, int slot)
        {
            Type type;
            try { type = a.GetType(t.Type, false); } catch (Exception e) { return "type lookup failed: " + e.GetType().Name; }
            if (type == null) return "type not in this build, left alone";
            if (slot < 0) return "no hook slot, left alone";
            Type[] args;
            string hook, stub;
            switch (t.Kind)
            {
                case CompatResolveCore.Cleanup:
                    if (sCvList == null) return "cleanupvfx not available (InteractionInstance.mVfxs not found)";
                    args = Type.EmptyTypes; hook = "CleanupHook"; stub = "CleanupOrig"; break;
                case CompatResolveCore.SurveyLot:
                    args = new Type[] { typeof(StateMachineClient), typeof(InteractionInstance.LoopData) }; hook = "LoopHook"; stub = "LoopOrig"; break;
                case CompatResolveCore.PortalStart:
                    if (sSweSleeping == null || sSweResult == null) return "stairwaitend not available (ActiveUserEntry fields not found)";
                    if (SweTasksOf(type) == null) return "no mSleepingTasks on the type, left alone";
                    args = new Type[] { typeof(Sim) }; hook = "StartHook"; stub = "StartOrig"; break;
                case CompatResolveCore.HarvestCopy:
                    if (sHeM13.Length > 0) return "harvestextras not available (not found: " + sHeM13 + ")";
                    args = new Type[] { typeof(HarvestPlant), typeof(Sim), typeof(bool), typeof(BurglarSituation) }; hook = "HarvestHook"; stub = "HarvestOrig"; break;
                case CompatResolveCore.WishCopy:
                    args = new Type[] { typeof(DreamsAndPromisesManager) }; hook = "UpdateHook"; stub = "UpdateOrig"; break;
                case CompatResolveCore.BoatRun:
                    if (!typeof(Sims3.Gameplay.Objects.Vehicles.Boat.BoatAround).IsAssignableFrom(type)) return "not a BoatAround subclass, left alone";
                    args = Type.EmptyTypes; hook = "RunHook"; stub = "RunOrig"; break;
                case CompatResolveCore.OccultAdd:
                    args = new Type[] { typeof(OccultManager), typeof(OccultTypes), typeof(bool), typeof(bool), typeof(bool), typeof(OccultBaseClass) }; hook = "AddHook"; stub = "AddOrig"; break;
                case CompatResolveCore.OccultRemove:
                    args = new Type[] { typeof(SimDescription), typeof(OccultTypes), typeof(bool) }; hook = "RemoveHook"; stub = "RemoveOrig";
                    if (type.GetMethod(t.Method, BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, args, null) == null)
                    { args = new Type[] { typeof(SimDescription), typeof(OccultTypes) }; hook = "Remove2Hook"; stub = "Remove2Orig"; }  // older NRaas Common builds
                    break;
                case CompatResolveCore.BirthHave:
                    if (!typeof(Pregnancy).IsAssignableFrom(type)) return "not a Pregnancy subclass, left alone";
                    args = Type.EmptyTypes; hook = "HaveHook"; stub = "HaveOrig"; break;
                case CompatResolveCore.BirthCleanup:
                    if (CrBirthFields(type) == null) return "no BabyShouldBeBorn / mNewborns on the type, left alone";
                    args = Type.EmptyTypes; hook = "CleanupHook"; stub = "CleanupOrig"; break;
                default: return "unknown kind";
            }
            const BindingFlags decl = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            if (type.GetMethod(t.Method, decl, null, args, null) == null) return "method not declared with the expected parameters, left alone";
            if (Patch(type, t.Method, args, kCrHooks[t.Kind][slot], hook, stub)) return "ok";
            List<object> log = AppliedLog();
            return "refused: " + (log.Count > 0 ? log[log.Count - 1] : "?");
        }

        // ---- the fix steps the hooks share ----

        // cleanupvfx (Batch592Logic.cs) after the mod's Cleanup.
        static void CrCleanupAfter(object self)
        {
            try
            {
                InteractionInstance ii = self as InteractionInstance;
                if (ii == null || sCvList.GetValue(ii) == null || GameStates.IsGameShuttingDown) return;
                if (!ShortcutOn("cleanupvfx")) { PatchCounters()[3179]++; return; }
                if (CvDisposeList(ii, true)) PatchCounters()[3178]++;
            }
            catch (Exception) { PatchCounters()[3180]++; }
        }

        // lifeguardquit (Batch590Logic.cs) before the mod's survey loop body; true = the loop ends here.
        static bool CrSurveyStop(object self)
        {
            InteractionInstance ii = self as InteractionInstance;
            Sim a = ii == null ? null : ii.InstanceActor as Sim;
            bool quit = false;
            try { quit = a != null && CompatResolveCore.SurveyStop(a.Occupation != null, a.Occupation != null && a.Occupation.CurrentJob != null); }
            catch (Exception) { PatchCounters()[3072]++; }
            if (!quit) return false;
            if (ShortcutOn("lifeguardquit")) { a.AddExitReason(ExitReason.Finished); PatchCounters()[3070]++; return true; }
            PatchCounters()[3071]++;
            return false;
        }

        // One hook class per patched method (each stub receives that method's original body).
        public class CrCv0 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv1 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv2 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv3 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv4 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv5 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv6 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv7 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv8 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv9 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv10 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }
        public class CrCv11 { public void CleanupHook() { CleanupOrig(); CrCleanupAfter(this); } public void CleanupOrig() { } }

        public class CrLq0
        {
            public void LoopHook(StateMachineClient smc, InteractionInstance.LoopData ld) { if (CrSurveyStop(this)) return; LoopOrig(smc, ld); }
            public void LoopOrig(StateMachineClient smc, InteractionInstance.LoopData ld) { }
        }

        public class CrSwe0
        {
            public bool StartHook(Sim s)
            {
                AlarmHandle h = SweArm(this, s);
                try { return StartOrig(s); }
                finally { SweDisarm(h); }
            }
            public bool StartOrig(Sim s) { return false; }
        }

        // harvestextras for a mod's static DoHarvest copy (NRaas Overwatch: its Harvest replacement calls it, so B13HeHook never
        // runs for menu harvests). Switch off, or a MoneyTree (the mod's copy has its own money-tree journal): the mod's body.
        public class CrHe0
        {
            public static bool HarvestHook(HarvestPlant hp, Sim actor, bool hasHarvested, BurglarSituation b)
            {
                if (hp is MoneyTree) return HarvestOrig(hp, actor, hasHarvested, b);
                if (!ShortcutOn("harvestextras")) { PatchCounters()[3209]++; return HarvestOrig(hp, actor, hasHarvested, b); }
                return B13HeHook.HeDoHarvest(hp, actor, hasHarvested, b);
            }
            public static bool HarvestOrig(HarvestPlant hp, Sim actor, bool hasHarvested, BurglarSituation b) { return false; }
        }
        public class CrHe1
        {
            public static bool HarvestHook(HarvestPlant hp, Sim actor, bool hasHarvested, BurglarSituation b)
            {
                if (hp is MoneyTree) return HarvestOrig(hp, actor, hasHarvested, b);
                if (!ShortcutOn("harvestextras")) { PatchCounters()[3209]++; return HarvestOrig(hp, actor, hasHarvested, b); }
                return B13HeHook.HeDoHarvest(hp, actor, hasHarvested, b);
            }
            public static bool HarvestOrig(HarvestPlant hp, Sim actor, bool hasHarvested, BurglarSituation b) { return false; }
        }

        // wishupdatelost + dreamcleanup part 2 around a mod's static Update copy (NRaas Dreamer drains the update list with it
        // before EA's drain runs). Each step checks its own switch (pass-through while off); the mod's own exception handling stays.
        public class CrDu0
        {
            public static void UpdateHook(DreamsAndPromisesManager mgr)
            {
                object prev; bool prevLost;
                W86UpdateBegin(mgr, out prev, out prevLost);
                bool ok = false;
                try { List<object> woke = DcBeforeUpdate(mgr); UpdateOrig(mgr); DcAfterUpdate(mgr, woke); ok = true; }
                finally { W86UpdateEnd(mgr, prev, prevLost, ok); }
            }
            public static void UpdateOrig(DreamsAndPromisesManager mgr) { }
        }

        // boatroamcap before a mod's BoatAround.Run (Autonomous Fun in the Sun roams rowboats / paddleboats itself, motorboats via
        // base): the same BrcBefore check as BrcRunHook; while the mod's body runs, BrcBefore skips its base call (BrcModRuns).
        public class CrBr0
        {
            public bool RunHook()
            {
                if (ShortcutOn("boatroamcap"))
                {
                    bool capped = false;
                    try { capped = BrcBefore((object)this as Sims3.Gameplay.Objects.Vehicles.Boat.BoatAround); }
                    catch (Exception ex) { PatchCounters()[1396]++; BrcLog("error " + ex.GetType().Name); }
                    if (capped) return true;  // no roam; the pushed ReturnToShore runs next
                }
                sBrcModRuns.Add(this);
                try { return RunOrig(); }
                finally { sBrcModRuns.Remove(this); }
            }
            public bool RunOrig() { return false; }
        }

        // birthroute around a mod's own birth step (Enhanced Hospitals' donor / surrogate pregnancies: HaveTheBaby without base,
        // their own HaveBabyHospital* interactions). BrHave's F3 / F1 / F2 steps and BrCleanupStep's F5 on the mod's types; the
        // home-birth switch, the homeless-mom hospital and the BabyIsComing restore are EA-flow steps and stay EA-only (docs/328
        // §7). Household, selected and unknown-scope moms (IsNpcSim false) keep the 1-minute re-have, as in BrHave.
        public class CrBh0 : Pregnancy
        {
            public void HaveHook()
            {
                Sim mom = null;
                int act = CompatResolveCore.BmOff;
                try { act = CrBirthBefore((object)this as Pregnancy, mMom, HaveTheBaby, out mom); } catch (Exception) { PatchCounters()[2442]++; act = CompatResolveCore.BmOff; }
                if (act == CompatResolveCore.BmNothing || act == CompatResolveCore.BmDefer) return;
                HaveOrig();
                if (act == CompatResolveCore.BmRun) try { CrBirthAfter((object)this as Pregnancy, mom, HaveTheBaby); } catch (Exception) { PatchCounters()[2442]++; }
                if (sBmrMom != null) BmrFailQueued((object)this as Pregnancy, mMom);  // harness repro only (CompatResolveChecks.cs)
            }
            public void HaveOrig() { }
        }
        public class CrBh1 : Pregnancy
        {
            public void HaveHook()
            {
                Sim mom = null;
                int act = CompatResolveCore.BmOff;
                try { act = CrBirthBefore((object)this as Pregnancy, mMom, HaveTheBaby, out mom); } catch (Exception) { PatchCounters()[2442]++; act = CompatResolveCore.BmOff; }
                if (act == CompatResolveCore.BmNothing || act == CompatResolveCore.BmDefer) return;
                HaveOrig();
                if (act == CompatResolveCore.BmRun) try { CrBirthAfter((object)this as Pregnancy, mom, HaveTheBaby); } catch (Exception) { PatchCounters()[2442]++; }
                if (sBmrMom != null) BmrFailQueued((object)this as Pregnancy, mMom);  // harness repro only (CompatResolveChecks.cs)
            }
            public void HaveOrig() { }
        }
        public class CrBc0 { public void CleanupHook() { CrBirthCleanup(this); CleanupOrig(); } public void CleanupOrig() { } }
        public class CrBc1 { public void CleanupHook() { CrBirthCleanup(this); CleanupOrig(); } public void CleanupOrig() { } }

        static readonly Dictionary<Type, FieldInfo[]> sCrBirthF = new Dictionary<Type, FieldInfo[]>();

        // { BabyShouldBeBorn, mNewborns } of a mod's birth interaction (public fields, as on EA's HaveBabyHospital), else null
        static FieldInfo[] CrBirthFields(Type t)
        {
            FieldInfo[] f;
            if (sCrBirthF.TryGetValue(t, out f)) return f;
            FieldInfo b = t.GetField("BabyShouldBeBorn", BindingFlags.Instance | BindingFlags.Public), n = t.GetField("mNewborns", BindingFlags.Instance | BindingFlags.Public);
            f = typeof(InteractionInstance).IsAssignableFrom(t) && b != null && b.FieldType == typeof(bool) && n != null && n.FieldType == typeof(List<Sim>) ? new FieldInfo[] { b, n } : null;
            sCrBirthF[t] = f;
            return f;
        }

        // The Sim who gives birth: a surrogate pregnancy's mSurrogateMom (null until the mod sets it: then no step of ours), else mMom.
        static Sim CrBirthMom(Pregnancy p, Sim mMom)
        {
            for (Type t = p.GetType(); t != null && t != typeof(Pregnancy); t = t.BaseType)
            {
                FieldInfo f = t.GetField("mSurrogateMom", kInstAll | BindingFlags.DeclaredOnly);
                if (f != null) return f.GetValue(p) as Sim;
            }
            return mMom;
        }

        // The mod's birth interaction in the mom's queue with the birth due (BrBirthInteraction for the mod's types).
        static InteractionInstance CrBirthQueued(Sim mom, Assembly modAsm)
        {
            InteractionQueue q = mom.InteractionQueue;
            if (q == null) return null;
            foreach (InteractionInstance ia in q.InteractionList)
            {
                if (ia == null || ia.GetType().Assembly != modAsm) continue;
                FieldInfo[] f = CrBirthFields(ia.GetType());
                if (f != null && (bool)f[0].GetValue(ia)) return ia;
            }
            return null;
        }

        static int CrBirthBefore(Pregnancy p, Sim mMom, AlarmTimerCallback reHave, out Sim mom)  // reHave: the mod's HaveTheBaby (protected: bound in the hook)
        {
            mom = null;
            if (!ShortcutOn("birthroute") || p == null) return CompatResolveCore.BmOff;
            mom = CrBirthMom(p, mMom);
            if (mom == null || mom.HasBeenDestroyed || mom.SimDescription == null) return CompatResolveCore.BmOff;
            ulong id = mom.SimDescription.SimDescriptionId;
            bool current = mom.SimDescription.Pregnancy == p, npc = IsNpcSim(mom);
            BrState st;
            sBr.TryGetValue(id, out st);
            long now = SimClock.CurrentTicks;
            float waitLeft = 0f;
            if (npc && st != null && st.Attempts > 0)
            {
                long left = st.Last + SimClock.ConvertToTicks(BirthRetryWaitMin(true, true, st.Attempts), TimeUnit.Minutes) - now;
                if (left > 0 && now >= st.Last) waitLeft = SimClock.ConvertFromTicks(left, TimeUnit.Minutes);
            }
            int act = CompatResolveCore.BirthModBefore(true, current, current && CrBirthQueued(mom, p.GetType().Assembly) != null, npc, waitLeft > 0f);
            if (act == CompatResolveCore.BmNothing) { if (!current) sBr.Remove(id); PatchCounters()[2471]++; }
            else if (act == CompatResolveCore.BmDefer)
            {
                mom.AddAlarm(Math.Max(1f, waitLeft), TimeUnit.Minutes, reHave, "Re-have the baby.", AlarmType.AlwaysPersisted);
                PatchCounters()[2469]++;
            }
            return act;
        }

        static void CrBirthAfter(Pregnancy p, Sim mom, AlarmTimerCallback reHave)
        {
            if (mom == null || mom.SimDescription == null) return;
            int[] c = PatchCounters();
            ulong id = mom.SimDescription.SimDescriptionId;
            InteractionInstance queued = CrBirthQueued(mom, p.GetType().Assembly);
            if (CompatResolveCore.BirthModRearm(queued != null, mom.SimDescription.Pregnancy == p))
            {
                mom.AddAlarm(kBirthLostRetryMin, TimeUnit.Minutes, reHave, "Re-have the baby.", AlarmType.AlwaysPersisted);  // F2
                c[2470]++;
                return;
            }
            if (queued == null) { sBr.Remove(id); return; }  // the mod ended the pregnancy itself (no hospital)
            BrState st;
            if (!sBr.TryGetValue(id, out st))
            {
                if (sBr.Count > 256) sBr.Clear();  // shortcut: a storm of distinct moms starts over
                sBr[id] = st = new BrState();
            }
            st.Attempts++;
            st.Last = SimClock.CurrentTicks;
            st.LastKind = 1;
            if (IsNpcSim(mom) && st.Attempts >= 2) BrPlaceNearHospital(mom, queued.Target as RabbitHole);
            if (st.Watch != AlarmHandle.kInvalidHandle) mom.RemoveAlarm(st.Watch);
            st.Watch = mom.AddAlarm(kBirthWatchdogMin, TimeUnit.Minutes, reHave, "Re-have the baby.", AlarmType.AlwaysPersisted);  // F2 watchdog
            c[2474]++;
        }

        // before the mod's birth Cleanup: BrCleanupStep (failed / completed counts, F5) on the mod's fields
        static void CrBirthCleanup(object self)
        {
            try
            {
                InteractionInstance ii = self as InteractionInstance;
                FieldInfo[] f = ii == null ? null : CrBirthFields(ii.GetType());
                if (f == null) return;
                if (BrCleanupStep(ii.InstanceActor as Sim, (bool)f[0].GetValue(ii), f[1].GetValue(ii) != null)) f[0].SetValue(ii, false);
            }
            catch (Exception) { PatchCounters()[2442]++; }
        }

        // doorgen after NRaas Common's occult add / remove (each NRaas assembly has its own copy): the same occult-source refresh
        // DoorGenOccultHook sends after EA's Add/RemoveOccultType; DoorGenBump is a no-op while doorgen is off.
        public class CrOa0 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr0 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa1 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr1 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa2 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr2 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa3 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr3 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa4 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr4 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa5 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr5 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa6 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr6 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa7 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr7 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa8 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr8 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa9 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr9 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa10 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr10 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa11 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr11 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa12 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr12 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa13 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr13 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa14 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr14 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa15 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr15 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa16 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr16 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa17 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr17 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa18 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr18 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa19 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr19 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa20 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr20 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa21 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr21 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa22 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr22 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
        public class CrOa23 { public static bool AddHook(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { bool r = AddOrig(m, t, outfit, reward, restore, o); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool AddOrig(OccultManager m, OccultTypes t, bool outfit, bool reward, bool restore, OccultBaseClass o) { return false; } }
        public class CrOr23 { public static bool RemoveHook(SimDescription s, OccultTypes t, bool outfit) { bool r = RemoveOrig(s, t, outfit); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool RemoveOrig(SimDescription s, OccultTypes t, bool outfit) { return false; } public static bool Remove2Hook(SimDescription s, OccultTypes t) { bool r = Remove2Orig(s, t); DoorGenBump(DoorShareCore.kSrcOccult, 0); return r; } public static bool Remove2Orig(SimDescription s, OccultTypes t) { return false; } }
    }
}
