using System;
using System.Collections.Generic;
using Sims3.Gameplay.Academics;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.EventSystem;
using Sims3.Gameplay.Skills;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CustomContent;

namespace Ts3Fixes
{
    // deadrefdescrev (docs/333 LC-7, docs/336 §10; default OFF, needs deadrefsweep + deadrefcadence): phase 4 of the sweep
    // (household descriptions: occupation / school Coworkers, FormerBoss, chess challenger, pregnancy dad) steps only the
    // descriptions that reference a description disposed or a Sim destroyed since its last run, from a reverse index
    // (DeadRefsCore.DescRevIndex: holder SimDescriptionId keyed by the referenced SimDescriptionId, or by the dad Sim's
    // ObjectId). A holder whose reference is already gone when noted is unkeyed and stepped on the next run.
    // Writers indexed [verified decompiled, docs/333 §7.3]: Occupation.AddCoworker (no override), School.SetCoworkersAndBoss
    // and AcademicCareer.SetUpStudent (direct Coworkers.Add on both sides: the owner and every coworker are re-noted),
    // Career.SetBoss (FormerBoss), Occupation.ImportContent (FormerBoss), LogicSkill.FindSuitableChessRankOpponent (the only
    // challenger writer; Batch591Logic invokes it, so the hook runs there too), Pregnancy.StartInternal / StartFromMerge
    // (the field SimDescription.Pregnancy is set there), Pregnancy.Continue + PetPregnancy.Continue
    // (mDad). Pregnancy.CheckForDad is not swapped (DeadRefs.cs invokes it by reflection, docs/242 swapinvoke): its EA caller
    // StartFromMerge is hooked, and the sweep re-notes the holder it called it for. Career clones start from the static template (no references) [inferred, I-601-2]. Mods write these public
    // fields without the hooks: the first run after a load and every kDeadRefIdleHours (4 sim hours) walk every description
    // and re-seed. Same removals as the full walk (the body is DescriptionHolders), household Sims included: an exact speedup.
    // deadrefdeltaverify (test only) walks every description on a delta run and counts misses (a description outside the
    // taken holders with a gone reference that no event of this run explains) and extras (a taken holder the walk never
    // reached although it is in a household of the walk); both must stay 0.
    // No leak: a disposed holder leaves at its event, Prune drops gone holders every run, any index reset clears the holder
    // map, reset at every load, capped at 2 x descriptions + 1024. Bookkeeping hooks run in every mode; the phase itself runs
    // only inside the sweep (live, not paused: DrWaitWhileFrozen).
    // [1744] delta runs, [1745] holders stepped by delta runs, [1746] index entries, [1747] holders held, [1748] hook notes,
    // [1749] full (seed) runs, [1750] verify descriptions checked, [1751] verify misses (must stay 0), [1752] verify extras
    // (must stay 0), [1753] unseeds by a hook call with the switch off, [1754] entries pruned, [1755] resets at load,
    // [1756] overflow resets, [1757] high-water entries.
    public static partial class Fixes
    {
        static readonly DescRevIndex<SimDescription> sDd = new DescRevIndex<SimDescription>();
        static bool sDdOpen, sDdDelta, sDdVerify;
        static float sDdFullH;
        static Dictionary<ulong, bool> sDdTaken, sDdLeft, sDdDuringDesc, sDdDuringSim;

        static void ApplyDeadRefDescRev()
        {
            Patch(typeof(Occupation), "AddCoworker", new Type[] { typeof(SimDescription) }, typeof(DdAddCoworkerHook), "AddHook", "AddOrig");
            Patch(typeof(Career), "SetBoss", typeof(DdSetBossHook), "BossHook", "BossOrig");
            Patch(typeof(School), "SetCoworkersAndBoss", typeof(DdSchoolSetHook), "SetHook", "SetOrig");
            Patch(typeof(AcademicCareer), "SetUpStudent", typeof(DdStudentHook), "SetHook", "SetOrig");
            Patch(typeof(Occupation), "ImportContent", new Type[] { typeof(ResKeyTable), typeof(ObjectIdTable), typeof(IPropertyStreamReader) }, typeof(DdOccImportHook), "ImportHook", "ImportOrig");
            Patch(typeof(LogicSkill), "FindSuitableChessRankOpponent", typeof(DdChessHook), "FindHook", "FindOrig");
            Patch(typeof(Pregnancy), "StartInternal", new Type[] { typeof(Sim), typeof(SimDescription) }, typeof(DdPregStartHook), "StartHook", "StartOrig");
            Patch(typeof(Pregnancy), "StartFromMerge", typeof(DdPregMergeHook), "MergeHook", "MergeOrig");
            Patch(typeof(Pregnancy), "Continue", typeof(DdPregContinueHook), "ContinueHook", "ContinueOrig");
            Patch(typeof(PetPregnancy), "Continue", typeof(DdPetPregContinueHook), "ContinueHook", "ContinueOrig");
        }

        static void DdGauges(int[] c)
        {
            c[1746] = sDd.Idx.Entries; c[1747] = sDd.Holders; c[1756] = sDd.Idx.Overflows; c[1757] = sDd.Idx.HighEntries;
        }

        static void DdLoadReset()
        {
            int[] c = PatchCounters();
            sDd.Reset(); sDdOpen = sDdDelta = false; sDdTaken = sDdLeft = sDdDuringDesc = sDdDuringSim = null;
            c[1755]++; DdGauges(c);
        }

        // kSimDestroyed / kSimDescriptionDisposed: the holders of that Sim / description are due; a disposed holder leaves
        static void DdMarkEvent(Sims3.Gameplay.EventSystem.Event e)
        {
            Sim s = e != null ? e.TargetObject as Sim : null;
            if (s != null) { sDd.Idx.MarkSim(s.ObjectId.Value); if (sDdDuringSim != null) sDdDuringSim[s.ObjectId.Value] = true; }
            SimDescriptionEvent de = e as SimDescriptionEvent;
            if (de != null && de.SimDescription != null)
            {
                ulong id = de.SimDescription.SimDescriptionId;
                sDd.Drop(id); sDd.Idx.MarkDesc(id);
                if (sDdDuringDesc != null) sDdDuringDesc[id] = true;
            }
        }

        // the walk's members (Household.EverySimDescription): a household in the list, not the previous travellers
        static bool DdInWalk(SimDescription d)
        {
            Household h = d.Household;
            return h != null && !h.IsPreviousTravelerHousehold && Household.sHouseholdList.Contains(h) && h.AllSimDescriptions.Contains(d);
        }

        static void DdKey(SimDescription r, ulong id, ref bool any)
        {
            if (r == null) return;
            any = true;
            if (DescGone(r)) sDd.Idx.NoteUnkeyed(id); else sDd.Idx.NoteDesc(r.SimDescriptionId, id);
        }

        // Keys of every reference d holds now (the fields DescriptionHolders reads).
        static void DdNoteRefs(SimDescription d)
        {
            ulong id = d.SimDescriptionId;
            bool any = false;
            CareerManager cm = d.CareerManager;
            if (cm != null)
            {
                foreach (Occupation job in new Occupation[] { cm.Occupation, cm.School })
                {
                    if (job == null) continue;
                    if (job.Coworkers != null)
                        foreach (SimDescription w in job.Coworkers) { if (w == null) { sDd.Idx.NoteUnkeyed(id); any = true; } else DdKey(w, id, ref any); } // a null entry is "gone" to DescGone
                    DdKey(job.FormerBoss, id, ref any);
                }
            }
            if (d.SkillManager != null)
            {
                LogicSkill logic = d.SkillManager.GetSkill<LogicSkill>(SkillNames.Logic);
                if (logic != null) DdKey(logic.mChessRankingNextChallenger, id, ref any);
            }
            Pregnancy preg = d.Pregnancy;
            Sim dad = preg != null && sPregDad != null ? sPregDad.GetValue(preg) as Sim : null;
            if (dad != null)
            {
                any = true;
                if (dad.HasBeenDestroyed) sDd.Idx.NoteUnkeyed(id); else sDd.Idx.NoteSim(dad.ObjectId.Value, id);
            }
            if (any) sDd.Hold(id, d);
        }

        // Read-only: references of d that DescriptionHolders would clear now, less those an event of this run explains.
        static int DdGoneRefs(SimDescription d)
        {
            int n = 0;
            CareerManager cm = d.CareerManager;
            if (cm != null)
                foreach (Occupation job in new Occupation[] { cm.Occupation, cm.School })
                {
                    if (job == null) continue;
                    if (job.Coworkers != null) foreach (SimDescription w in job.Coworkers) if (DdGoneUnexplained(w)) n++;
                    if (job.FormerBoss != null && DdGoneUnexplained(job.FormerBoss)) n++;
                }
            if (d.SkillManager != null)
            {
                LogicSkill logic = d.SkillManager.GetSkill<LogicSkill>(SkillNames.Logic);
                if (logic != null && logic.mChessRankingNextChallenger != null && DdGoneUnexplained(logic.mChessRankingNextChallenger)) n++;
            }
            Pregnancy preg = d.Pregnancy;
            Sim dad = preg != null && sPregDad != null ? sPregDad.GetValue(preg) as Sim : null;
            if (dad != null && dad.HasBeenDestroyed && !(sDdDuringSim != null && sDdDuringSim.ContainsKey(dad.ObjectId.Value))) n++;
            return n;
        }
        static bool DdGoneUnexplained(SimDescription r)
        {
            return DescGone(r) && !(r != null && sDdDuringDesc != null && sDdDuringDesc.ContainsKey(r.SimDescriptionId));
        }

        // Phase 4's items (DeadRefSweepRun). Switch off: every description, as before. On: the first run after a load, an
        // unseeded index or the 4 h floor walk every description and seed; else only the taken holders (verify: every
        // description, the taken set compared in DdStep / DdPhaseEnd).
        static List<object> DdGather(bool cad)
        {
            int[] c = PatchCounters();
            if (!cad || !ShortcutOn("deadrefdescrev"))
            {
                if (sDd.Live || sDd.Holders > 0) { sDd.Reset(); DdGauges(c); }
                return ToObjects(Household.EverySimDescription());
            }
            sDdVerify = ShortcutOn("deadrefdeltaverify");
            sDdOpen = true;
            sDdTaken = sDdLeft = null;
            bool full = !sDd.Idx.Seeded || SimClock.ElapsedTime(TimeUnit.Hours) - sDdFullH >= kDeadRefIdleHours;
            if (!full && sDd.OverCap(DdDescCount())) full = true; // bigger than the world explains: walk and seed again
            if (full)
            {
                sDdDelta = false; sDdDuringDesc = sDdDuringSim = null;
                sDd.BeginSeed(); c[1749]++; DdGauges(c);
                return ToObjects(Household.EverySimDescription());
            }
            sDdDelta = true; c[1744]++;
            c[1754] += sDd.Prune(DescGone);
            int fromKeys, fromUnkeyed;
            sDdTaken = sDd.Idx.TakeHolders(out fromKeys, out fromUnkeyed);
            sDdDuringDesc = new Dictionary<ulong, bool>(); sDdDuringSim = new Dictionary<ulong, bool>();
            List<object> l = new List<object>();
            List<SimDescription> walk = null;
            if (sDdVerify) sDdLeft = new Dictionary<ulong, bool>();
            foreach (ulong id in sDdTaken.Keys)
            {
                SimDescription d = sDd.Get(id);
                if (d == null || DescGone(d)) continue;
                if (!DdInWalk(d)) { DdNoteRefs(d); continue; } // outside the walk: not stepped, its keys kept for later
                if (sDdLeft != null) sDdLeft[id] = true; else l.Add(d);
            }
            if (sDdVerify) { walk = Household.EverySimDescription(); l = ToObjects(walk); }
            else c[1745] += l.Count;
            DdGauges(c);
            return l;
        }

        // descriptions in the walk's households, without building the list
        static int DdDescCount()
        {
            int n = 0;
            foreach (Household h in Household.sHouseholdList) if (h != null && !h.IsPreviousTravelerHousehold) n += h.AllSimDescriptions.Count;
            return n;
        }

        // Phase 4's step: verify compare, DescriptionHolders, then what the description still holds is noted again.
        static void DdStep(SimDescription d)
        {
            if (sDdOpen && sDdDelta && sDdVerify && d != null && sDdTaken != null)
            {
                int[] c = PatchCounters();
                ulong id = d.SimDescriptionId;
                c[1750]++;
                if (sDdLeft != null) sDdLeft.Remove(id);
                try
                {
                    if (!sDdTaken.ContainsKey(id) && !DescGone(d))
                    {
                        int g = DdGoneRefs(d);
                        if (g > 0 && c[1751]++ < 5) ShortcutLog("deadrefdescrev verify: " + d.FullName + " " + id.ToString("X") + " holds " + g + " gone references outside the taken holders (unhooked writer)");
                    }
                }
                catch (Exception) { c[410]++; } // the step below still runs, as on a full walk
            }
            DescriptionHolders(d);
            if (sDdOpen && d != null && !DescGone(d) && sDd.Live) DdNoteRefs(d);
        }

        // phase 4 finished (DeadRefSweepRun)
        static void DdPhaseEnd()
        {
            if (!sDdOpen) return;
            int[] c = PatchCounters();
            if (sDd.Idx.Seeding) { sDd.Idx.EndSeed(); sDdFullH = SimClock.ElapsedTime(TimeUnit.Hours); }
            if (sDdLeft != null)
                foreach (ulong id in sDdLeft.Keys)
                {
                    SimDescription d = sDd.Get(id);
                    if (d != null && !DescGone(d) && DdInWalk(d) && c[1752]++ < 5) ShortcutLog("deadrefdescrev verify: taken holder " + id.ToString("X") + " not reached by the walk");
                }
            sDdOpen = sDdDelta = false; sDdTaken = sDdLeft = sDdDuringDesc = sDdDuringSim = null;
            DdGauges(c);
        }

        static bool DdDeltaOpen() { return sDdOpen && sDdDelta && !sDdVerify; }

        // the pass stopped inside phase 4: a seed is incomplete, a delta run lost the keys it took; the next run walks again
        static void DdStopped()
        {
            if (!sDdOpen) return;
            sDd.Reset(); sDdOpen = sDdDelta = false; sDdTaken = sDdLeft = sDdDuringDesc = sDdDuringSim = null;
            DdGauges(PatchCounters());
        }

        // A writer touched d's references (hooks).
        static void DdNote(SimDescription d)
        {
            if (d == null || !sDd.Live) return;
            int[] c = PatchCounters();
            if (!ShortcutOn("deadrefdescrev") || !DrCadence()) { sDd.Reset(); c[1753]++; DdGauges(c); return; } // the index misses this write
            try { if (!DescGone(d)) { DdNoteRefs(d); c[1748]++; } } catch (Exception) { c[410]++; }
            DdGauges(c);
        }

        // d and every coworker of d (writers that add on both sides)
        static void DdNoteBoth(SimDescription d)
        {
            if (d == null || !sDd.Live) return;
            DdNote(d);
            CareerManager cm = d.CareerManager;
            if (cm == null) return;
            foreach (Occupation job in new Occupation[] { cm.Occupation, cm.School })
                if (job != null && job.Coworkers != null)
                    foreach (SimDescription w in new List<SimDescription>(job.Coworkers)) DdNote(w);
        }

        static SimDescription DdOwner(object job) { Occupation o = job as Occupation; return o != null ? o.OwnerDescription : null; }

        public class DdAddCoworkerHook
        {
            public void AddHook(SimDescription coworker) { AddOrig(coworker); DdNote(DdOwner(this)); }
            public void AddOrig(SimDescription coworker) { } // Occupation.AddCoworker
        }

        public class DdSetBossHook
        {
            public void BossHook(SimDescription boss) { BossOrig(boss); DdNote(DdOwner(this)); }
            public void BossOrig(SimDescription boss) { } // Career.SetBoss (FormerBoss = Boss)
        }

        public class DdSchoolSetHook
        {
            public void SetHook() { SetOrig(); DdNoteBoth(DdOwner(this)); }
            public void SetOrig() { } // School.SetCoworkersAndBoss (Coworkers.Add on both sides)
        }

        public class DdStudentHook
        {
            public void SetHook() { SetOrig(); DdNoteBoth(DdOwner(this)); }
            public void SetOrig() { } // AcademicCareer.SetUpStudent (Coworkers.Add on both sides)
        }

        public class DdOccImportHook
        {
            public bool ImportHook(ResKeyTable resKeyTable, ObjectIdTable objIdTable, IPropertyStreamReader reader)
            {
                bool ok = ImportOrig(resKeyTable, objIdTable, reader);
                DdNote(DdOwner(this));
                return ok;
            }
            public bool ImportOrig(ResKeyTable resKeyTable, ObjectIdTable objIdTable, IPropertyStreamReader reader) { return false; } // Occupation.ImportContent (FormerBoss)
        }

        public class DdChessHook
        {
            public void FindHook() { FindOrig(); LogicSkill l = (object)this as LogicSkill; if (l != null) DdNote(l.SkillOwner); }
            public void FindOrig() { } // LogicSkill.FindSuitableChessRankOpponent
        }

        public static class DdPregStartHook
        {
            public static bool StartHook(Sim woman, SimDescription manDesc) { bool ok = StartOrig(woman, manDesc); if (woman != null) DdNote(woman.SimDescription); return ok; }
            public static bool StartOrig(Sim woman, SimDescription manDesc) { return false; } // Pregnancy.StartInternal(Sim, SimDescription)
        }

        public static class DdPregMergeHook
        {
            public static void MergeHook(Sim woman, Pregnancy incomingPreg) { MergeOrig(woman, incomingPreg); if (woman != null) DdNote(woman.SimDescription); }
            public static void MergeOrig(Sim woman, Pregnancy incomingPreg) { } // Pregnancy.StartFromMerge
        }

        public class DdPregContinueHook
        {
            public bool ContinueHook(Sim mom, bool momJustCreated) { bool ok = ContinueOrig(mom, momJustCreated); if (mom != null) DdNote(mom.SimDescription); return ok; }
            public bool ContinueOrig(Sim mom, bool momJustCreated) { return false; } // Pregnancy.Continue
        }

        public class DdPetPregContinueHook
        {
            public bool ContinueHook(Sim mom, bool momJustCreated) { bool ok = ContinueOrig(mom, momJustCreated); if (mom != null) DdNote(mom.SimDescription); return ok; }
            public bool ContinueOrig(Sim mom, bool momJustCreated) { return false; } // PetPregnancy.Continue
        }
    }
}
