using System;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.ObjectComponents;
using Sims3.Gameplay.Objects.CookingObjects;
using Sims3.Gameplay.Objects.MinorPets;
using Sims3.Gameplay.Objects.Vehicles;
using Sims3.Gameplay.Socializing;
using Sims3.SimIFace;
using Sims3.SimIFace.CustomContent;

namespace Ts3Fixes
{
    // deadrefdelta (docs/336, LC-5 of docs/333; default OFF, needs deadrefsweep + deadrefcadence): an index of the objects
    // that hold an owner component, a GameObjectRelationship ObjectDisposed handler or a CookingProcess handler, so an
    // event-driven object pass (kSimDestroyed / kSimDescriptionDisposed) runs the owner, handler and cooking bodies of
    // phases 11, 12 and 14 only on indexed objects. Phase 10 (use, reference and routing-reference lists) still walks every
    // object: 27 direct ActorsUsingMe writes bypass any hook (docs/333 §7.1). The first pass after a load and the 24 h floor
    // (kDeadRefObjHours) walk every holder as before and re-seed the index.
    // Writers indexed [verified decompiled, docs/333 §7.1]: GameObject.SetStealActors and SetRewardGiver (the only adds of
    // ObjectOwnerComponent besides import), ObjectOwnerComponent.ImportContent (lot / household import, travel),
    // Vehicle.GetNewRelationship and MinorPetBirdLarge.GetNewRelationship (the only creators of CarRelationship /
    // BirdRelationship, whose base ctor subscribes the handler), CookingProcess.AddObjectListeners (the only += of the cooking
    // handler); our own DrGiveReward (repro seed). Anything else (another mod's AddComponent or +=) is caught by the 24 h
    // walk; deadrefdeltaverify (test only) checks every object outside the index for a gone holder on each delta pass.
    // Same removals as the full walk, household Sims included: the index only picks which objects are stepped; the bodies
    // and their tests are unchanged, so no household exemption is needed (docs/336 §3).
    // [1671] delta passes, [1672] indexed objects stepped, [1673] index size, [1674] hook adds, [1675] prunes (object holds
    // nothing), [1676] seed walks finished, [1677] verify: objects outside the index checked, [1678] verify misses (gone holder
    // outside the index, must stay 0), [1679] hook calls while the switch was off (each unseeds the index).
    public static partial class Fixes
    {
        static readonly HolderIndex<GameObject> sDrIdx = new HolderIndex<GameObject>();
        static bool sDrIdxSeeding, sDrIdxVerify, sDrIdxCook;

        static void ApplyDeadRefDelta()
        {
            Patch(typeof(GameObject), "SetStealActors", typeof(DrStealHook), "StealHook", "StealOrig");
            Patch(typeof(ObjectOwnerComponent), "ImportContent", new Type[] { typeof(ResKeyTable), typeof(ObjectIdTable), typeof(IPropertyStreamReader) }, typeof(DrOwnerImportHook), "ImportHook", "ImportOrig");
            Patch(typeof(Vehicle), "GetNewRelationship", typeof(DrCarRelHook), "NewHook", "NewOrig");
            Patch(typeof(MinorPetBirdLarge), "GetNewRelationship", typeof(DrBirdRelHook), "NewHook", "NewOrig");
            Patch(typeof(CookingProcess), "AddObjectListeners", typeof(DrCookAddHook), "AddHook", "AddOrig");
        }

        // A writer touched o: index it (the delta step prunes it when it holds nothing). With the switch off nothing is
        // added, so the index can no longer be trusted until the next full walk re-seeds it.
        static void DrIdxNote(GameObject o)
        {
            if (o == null) return;
            int[] c = PatchCounters();
            if (!ShortcutOn("deadrefdelta"))
            {
                if (sDrIdx.Seeded || sDrIdxSeeding) { sDrIdx.Seeded = false; sDrIdxSeeding = false; c[1679]++; } // a seed walk under way no longer seeds
                return;
            }
            if (sDrIdx.Add(o)) { c[1674]++; c[1673] = sDrIdx.Count; }
        }

        // o holds an owner component, a relationship handler or a cooking handler (whether gone or not)
        static bool DrHeld(GameObject o)
        {
            if (o.ObjectOwnerComponent != null) return true;
            Delegate ev = sObjDisposed != null ? sObjDisposed.GetValue(o) as Delegate : null;
            if (ev == null) return false;
            foreach (Delegate d in ev.GetInvocationList()) if (d.Target is GameObjectRelationship || d.Target is CookingProcess) return true;
            return false;
        }

        // The object step of a delta pass: phase 10 on every object, phases 11, 12, 14 on indexed ones (DrObjectStep's
        // order and tries). With verify, an object outside the index is tested with the read-only Gone counts first.
        static void DrDeltaStep(object x)
        {
            GameObject o = x as GameObject;
            int[] c = PatchCounters();
            try { if (o == null || o.HasBeenDestroyed) return; } catch (Exception) { c[410]++; return; }
            try { if (UseListGone(o) > 0) UseListBody(o); } catch (Exception) { c[410]++; }
            bool cook = sDrIdxCook; // the cooking switch, read once per pass in DeadRefSweepRun
            bool inIdx = sDrIdx.Contains(o);
            if (!inIdx)
            {
                if (!sDrIdxVerify) return;
                c[1677]++;
                int gone = 0;
                try { gone = OwnerGone(o) + HandlerGone(o) + (cook ? CookingGone(o) : 0); } catch (Exception) { c[410]++; }
                if (gone == 0) return;
                if (c[1678]++ < 5) ShortcutLog("deadrefdelta verify: " + o.GetType().Name + " " + o.ObjectId.Value.ToString("X") + " holds " + gone + " gone entries outside the index (owner " + OwnerGone(o) + ", handlers " + HandlerGone(o) + ")");
                sDrIdx.Add(o);
            }
            else c[1672]++;
            try { OwnerBody(o); } catch (Exception) { c[410]++; }
            try { HandlerBody(o); } catch (Exception) { c[410]++; }
            try { if (cook) CookingBody(o); } catch (Exception) { c[410]++; }
            try { if (inIdx && !DrHeld(o)) { sDrIdx.Remove(o); c[1675]++; } } catch (Exception) { c[410]++; }
            c[1673] = sDrIdx.Count;
        }

        public class DrStealHook : GameObject
        {
            public void StealHook(Sim thief, GameObject victim) { StealOrig(thief, victim); DrIdxNote(this); }
            public void StealOrig(Sim thief, GameObject victim) { } // receives GameObject.SetStealActors' original body
        }

        public class DrOwnerImportHook : ObjectOwnerComponent
        {
            public bool ImportHook(ResKeyTable resKeyTable, ObjectIdTable objIdTable, IPropertyStreamReader reader)
            {
                bool ok = ImportOrig(resKeyTable, objIdTable, reader);
                DrIdxNote(Owner);
                return ok;
            }
            public bool ImportOrig(ResKeyTable resKeyTable, ObjectIdTable objIdTable, IPropertyStreamReader reader) { return false; } // ObjectOwnerComponent.ImportContent
        }

        public class DrCarRelHook
        {
            public GameObjectRelationship NewHook(SimDescription simDesc)
            {
                GameObjectRelationship r = NewOrig(simDesc);
                if (r != null) DrIdxNote((object)this as GameObject);
                return r;
            }
            public GameObjectRelationship NewOrig(SimDescription simDesc) { return null; } // Vehicle.GetNewRelationship
        }

        public class DrBirdRelHook
        {
            public GameObjectRelationship NewHook(SimDescription simDesc)
            {
                GameObjectRelationship r = NewOrig(simDesc);
                if (r != null) DrIdxNote((object)this as GameObject);
                return r;
            }
            public GameObjectRelationship NewOrig(SimDescription simDesc) { return null; } // MinorPetBirdLarge.GetNewRelationship
        }

        public class DrCookAddHook
        {
            public void AddHook()
            {
                AddOrig();
                CookingProcess cp = (object)this as CookingProcess;
                if (cp != null) DrIdxNote(cp.ObjectClickedOn);
            }
            public void AddOrig() { } // CookingProcess.AddObjectListeners
        }
    }
}
