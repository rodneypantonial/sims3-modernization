using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects.Decorations;
using Sims3.Gameplay.Objects.MinorPets;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // cloudedrecloudcagedpets (default off): bring the lot's pets and cages to rest before the page-out.
    public static partial class Fixes
    {
        static object PetField(object o, Type t, string name) { return t.GetField(name, kCbAny).GetValue(o); }

        // EA's private method on the pet; its own ResetException (ResetFromFlying) is swallowed as EA does
        static void PetCall(object o, Type t, string name, params object[] args)
        {
            try { t.GetMethod(name, kCbAny).Invoke(o, args); }
            catch (TargetInvocationException x) { if (!(x.InnerException is ResetException)) throw; }
        }

        static RecloudPetCore.Pet PetRead(GameObject g)
        {
            RecloudPetCore.Pet p = new RecloudPetCore.Pet();
            if (g.ActorsUsingMe != null)
                foreach (Sim s in g.ActorsUsingMe) { p.Users = true; if (UdPlayer(s)) p.PlayerUser = true; }
            MinorPetTerrarium cage = g as MinorPetTerrarium;
            if (cage is BirdCage) p.LandingZone = (bool)PetField(cage, typeof(BirdCage), "IsLandingZone");
            MinorPet m = g as MinorPet;
            if (m == null) return p;
            p.Flying = m is MinorPetBirdLarge && Convert.ToInt32(typeof(Bird).GetProperty("CurrentBirdState", kCbAny).GetValue(m, null)) == 16;
            p.Dead = m.IsDead;
            MinorPetTerrarium home = m.Parent as MinorPetTerrarium;
            p.Caged = home != null;
            p.Mourned = home != null && PetField(home, typeof(MinorPetTerrarium), "mMournBroadcaster") != null;
            p.Limbo = m.Parent == null && !m.InWorld && !m.InInventory;
            p.Loose = home == null && m.Parent == null && m.InWorld;
            return p;
        }

        static void PetAct(GameObject g, int a)
        {
            MinorPet m = g as MinorPet;
            if (a == RecloudPetCore.kCancel)
            {
                List<Sim> users = new List<Sim>(g.ActorsUsingMe);
                foreach (Sim s in users) if (!UdPlayer(s) && s.InteractionQueue != null) s.InteractionQueue.CancelAllInteractions();
            }
            else if (a == RecloudPetCore.kLand) PetCall(m, typeof(MinorPetBirdLarge), "ResetFromFlying");
            else if (a == RecloudPetCore.kUnflag) typeof(BirdCage).GetField("IsLandingZone", kCbAny).SetValue(g, false);
            else if (a == RecloudPetCore.kFinish)
            {
                if (m is Bird) PetCall(m, typeof(Bird), "FinalizeDeath", false);
                else PetCall(m, typeof(MinorPet), "KillPet");
            }
            else if (a == RecloudPetCore.kPlace)
            {
                World.FindGoodLocationParams at = new World.FindGoodLocationParams(m.PositionOnFloor);
                if (Sims3.Gameplay.GlobalFunctions.PlaceAtGoodLocation(m, at, false)) m.AddToWorld();
            }
            else PetCall(m, typeof(MinorPet), "StopBehaviorSMC");
        }

        // true = this object's use keeps the lot
        static bool RcUseHolds(GameObject g)
        {
            int users = g.ActorsUsingMe == null ? 0 : g.ActorsUsingMe.Count;
            if (!g.InUse && users == 0) return false;
            bool settles = (g is MinorPet || g is MinorPetTerrarium) && PetEa(g) && ShortcutOn("cloudedrecloudcagedpets");
            return RecloudPetCore.UseHolds(settles, users, settles && PetRead(g).PlayerUser);
        }

        static bool PetEa(GameObject g)
        {
            Assembly a = g.GetType().Assembly;
            return a == typeof(MinorPet).Assembly || a == typeof(BirdCage).Assembly;
        }

        const long kPetBudgetUs = 50000;   // of one sim step
        class PetRun { public List<GameObject> All; public int Next; public long Us; public int Waited = -1; }

        // the whole step in one go (the commit: no step ends between it and OutBegin, so a lot never goes out half settled)
        static string RcPetSettle(ulong id, Lot lot)
        {
            bool more;
            return RcPetSettle(id, lot, new PetRun(), long.MaxValue, out more);
        }

        // null = every pet and cage rests, or there is nothing to do (switch off, a player Sim on the lot keeps it loaded anyway),
        // or, with more, the budget of this step is used: call again with the same run
        static string RcPetSettle(ulong id, Lot lot, PetRun run, long budgetUs, out bool more)
        {
            more = false;
            if (!ShortcutOn("cloudedrecloudcagedpets")) return null;
            long t0 = CbNowUs();
            try
            {
                foreach (Sim s in lot.GetAllActors()) if (UdPlayer(s)) return null;
                if (run.All == null)
                {
                    List<GameObject> all = run.All = new List<GameObject>();
                    RecloudCore.TaskRefusal(RcTaskIds(id, null), o =>
                    {
                        GameObject g = RcObj(o);
                        if (g is MinorPet || g is MinorPetTerrarium) all.Add(g);
                        return false;
                    }, RcInside);
                }
                string why = RecloudPetCore.Slice(run.All.Count, ref run.Next, i =>
                {
                    GameObject g = run.All[i];
                    if (g.HasBeenDestroyed || !PetEa(g)) return null;   // mod class: the task check refuses it
                    string name = g.GetType().Name + " 0x" + g.ObjectId.Value.ToString("X16");
                    string w = RecloudPetCore.Settle(after => PetRead(g), act =>
                    {
                        DiagLine("recloud pet-settle " + name + " step " + act);
                        PetAct(g, act);
                    });
                    // our cancel needs one step to take; the commit (no budget) cannot wait
                    if (w == "still in use" && run.Waited != i && budgetUs != long.MaxValue) { run.Waited = i; return RecloudPetCore.kStepWait; }
                    return w == null ? null : "pet " + name + " " + w + " (retry)";
                }, CbNowUs, budgetUs - (CbNowUs() - t0), out more);
                run.Us += CbNowUs() - t0;
                if (run.All.Count > 0) DiagLine("recloud pet-settle lot=0x" + id.ToString("X16") + " objects=" + run.All.Count + " done=" + run.Next + " us=" + run.Us + " " + (why ?? (more ? "goes on" : "resting")));
                return why;
            }
            catch (Exception x) { return "pet settle threw " + x.GetType().Name + " (retry)"; }
        }

        // store Tree of Prosperity: EA starts its task only at creation or reset. After a page-in, start it when the task is gone.
        static void CbTreeRestart(Lot lot)
        {
            if (!ShortcutOn("cloudedrecloudcagedpets")) return;
            foreach (GameObject g in lot.GetObjects<GameObject>())
            {
                if (g == null || g.GetType().FullName != "Sims3.Store.Objects.TreeOfProsperity") continue;
                FieldInfo f = g.GetType().GetField("mTreeFunction", kCbAny);
                ScriptObject task = f.GetValue(g) as ScriptObject;
                if (task != null && Simulator.GetProxy(task.ObjectId) != null) continue;   // alive: never a second one
                f.SetValue(g, null);
                PetCall(g, g.GetType(), "StartTree");
                DiagLine("recloud tree-restart 0x" + g.ObjectId.Value.ToString("X16"));
            }
        }
    }
}
