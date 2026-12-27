// No interaction object of ours in a save (rule "no mod data in saves"). InteractionQueue is persisted with its
// mInteractionList, so a queued RhHhWaitWork or HsHelmHandOff would be written and no reset clears it on a load without
// the mod. For the write only, each is swapped for the EA interaction it stands for (the Sim still goes to work, school or
// the helm after a load, with or without the mod: EA's load fixup only re-arms the day alarms), or left out when there is
// none. Right after the write, also a failed one, ours go back where they were. Household and selected Sims keep their exact
// state: this changes the file only by leaving our own objects out of it. No OnReset, so no other queued action is touched.
// FsbDrive has its own flush (FsbSaveFlush). Always on: it has no switch, like the other save flushes.
#if !AUTONLY
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Autonomy;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Objects.Island;

namespace Ts3Fixes
{
    public static partial class Fixes
    {
        static readonly List<SaveOwnCore.Taken> sSoTaken = new List<SaveOwnCore.Taken>();

        static bool SoOurs(object o) { return o is RhHhWaitWork || o is HsHelmHandOff; }

        static object SoStand(object o)
        {
            RhHhWaitWork w = o as RhHhWaitWork;
            if (w != null)
            {
                RhHhCarDef cd = w.InteractionDefinition as RhHhCarDef;
                Career job = w.Job != null ? w.Job : cd != null ? cd.Job : null;
                if (job == null || RhHhParkedOcc(job)) return null;   // still not bound: no EA interaction can be made
                return w.Then != null ? w.Then() : cd != null ? RhHhCarThen(w, cd) : job.CreateWorkInteractionInstance();
            }
            HsHelmHandOff h = (HsHelmHandOff)o;
            HsHelmHandOff.Definition d = h.InteractionDefinition as HsHelmHandOff.Definition;
            Sim a = h.InstanceActor;
            if (d == null || d.Ea == null || a == null) return null;
            Houseboat hull = h.Target as Houseboat;
            Helm helm = hull == null ? null : Helm.GetPreferredHelm(a, hull.GetHouseboatLot());
            if (helm == null) return null;
            string want = d.Ea.GetType().FullName;
            foreach (InteractionObjectPair iop in helm.GetAllInteractionsForActor(a))
                if (iop != null && iop.InteractionDefinition != null && iop.InteractionDefinition.GetType().FullName == want)
                    return iop.InteractionDefinition.CreateInstance(helm, a, h.GetPriority(), h.Autonomous, h.CancellableByPlayer);
            return null;
        }

        static void SoOut()
        {
            SoBack();   // nothing is left from a save before this one
            try
            {
                FieldInfo fl = typeof(InteractionQueue).GetField("mInteractionList", kInstAll);
                FieldInfo fr = typeof(InteractionQueue).GetField("mRunningInteractions", kInstAll);
                FieldInfo ft = typeof(InteractionQueue).GetField("mCurrentTransitionInteraction", kInstAll);
                if (fl == null || fr == null || ft == null) { ShortcutLog("save-own: queue fields not found"); return; }
                int left = 0;
                foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
                {
                    InteractionQueue q = s == null ? null : s.InteractionQueue;
                    if (q == null) continue;
                    try
                    {
                        object moving = ft.GetValue(q);
                        IEnumerable running = fr.GetValue(q) as IEnumerable;
                        SaveOwnCore.Out(fl.GetValue(q) as IList, SoOurs, delegate(object o)
                        {
                            if (o == moving) return true;
                            foreach (object r in running) if (r == o) return true;
                            return false;
                        }, SoStand, sSoTaken, ref left);
                    }
                    catch (Exception e) { ShortcutLog("save-own: queue threw " + e.GetType().Name); }
                }
                if (sSoTaken.Count > 0 || left > 0) DiagLine("save-own: out=" + sSoTaken.Count + " running-left=" + left);
            }
            catch (Exception e) { ShortcutLog("save-own: threw " + e.GetType().Name); }
        }

        static void SoBack()
        {
            try { SaveOwnCore.Back(sSoTaken); }
            catch (Exception e) { ShortcutLog("save-own: back threw " + e.GetType().Name); sSoTaken.Clear(); }
        }
    }
}
#endif
