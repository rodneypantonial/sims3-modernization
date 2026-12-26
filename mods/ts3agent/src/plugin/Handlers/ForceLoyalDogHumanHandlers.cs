using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Services;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace Ts3Agent
{
    // loyaldoghuman_force {op: pets|setup|trigger|read|undo} (repro loyaldoghuman-force, docs/2563). Test set-up only.
    // pets: picks the scene lot (the home lot, else another household's home lot, with an indoor ground-floor object that has
    //   room around it), takes the active (human) Sim there and makes a grown dog and cat (TestPets.cs). setup: the dog
    //   (Loyal), the cat and the human together beside that object (the "fire" object: TryLoyalDogSaving reads only its
    //   IsOutside, LotCurrent and RoomId), autonomy off. trigger: a ReactToFire made for the dog runs EA's
    //   TryLoyalDogSaving (hooked by loyaldoghuman when on at load) up to 8 times; after each the dog's queued DogBark
    //   target is noted and the dog's queue is cancelled, so nothing runs. read: "loyaldoghuman force (switch off|on): ...;
    //   verdict: BROKEN (a pet was picked) | FIXED (the human every time)". undo: the human back, the pets gone.
    public static partial class Handlers
    {
        delegate bool LdfSaveFn(GameObject nearestObjectOnFire);

        static void RegisterForceLoyalDogHuman() { Dispatcher.Register("loyaldoghuman_force", ForceLoyalDogHuman); }

        static Sim sLdfDog, sLdfCat, sLdfHuman;
        static GameObject sLdfAnchor;
        static Lot sLdfLot;
        static Vector3 sLdfHumanFrom;
        static bool sLdfTrait;
        static readonly List<Sim> sLdfHeld = new List<Sim>();
        static int[] sLdfC0;
        static int sLdfTries, sLdfPet, sLdfHum, sLdfNone;

        static object ForceLoyalDogHuman(Args a)
        {
            RequireLive();
            string op = a.Str("op");
            if (op == "pets") return LdfPets();
            if (op == "undo") return LdfUndo();
            if (op == "setup") return LdfSetup();
            if (sLdfDog == null) throw new McpException("loyaldoghuman_force: run op setup first");
            if (op == "trigger") return LdfTrigger();
            if (op != "read") throw new McpException("op: pets, setup, trigger, read or undo");
            if (sLdfTries == 0) throw new McpException("loyaldoghuman_force: run op trigger first");
            int[] c = AppDomain.CurrentDomain.GetData("ts3fixes.counters") as int[];
            bool on = ModOn("loyaldoghuman") == true;
            string verdict = sLdfPet > 0 ? "BROKEN" : sLdfHum == sLdfTries ? "FIXED" : "NOBUG";
            Dictionary<string, object> r = Util.Obj();
            r["line"] = "loyaldoghuman force (switch " + (on ? "on" : "off") + "): dog " + sLdfDog.FullName + ", " + sLdfTries + " tries: bark at a pet "
                + sLdfPet + ", at the human " + sLdfHum + ", none " + sLdfNone + "; verdict: " + verdict;
            r["would"] = LdfDelta(c, 14390); r["fixed"] = LdfDelta(c, 13530); r["nohuman"] = LdfDelta(c, 13531); r["errors"] = LdfDelta(c, 13532);
            return r;
        }

        static int LdfDelta(int[] c, int i) { return c == null || sLdfC0 == null || c.Length <= i ? -1 : c[i] - sLdfC0[i]; }

        static readonly Vector3[] kLdfSpots = { new Vector3(0.6f, 0f, 0f), new Vector3(0f, 0f, 0.6f), new Vector3(-0.6f, 0f, 0f) };  // human, dog, cat

        // the home lot of the active household first, then every other household's
        static List<Lot> LdfLots()
        {
            List<Lot> lots = new List<Lot>();
            Household h = Household.ActiveHousehold;
            if (h != null && h.LotHome != null) lots.Add(h.LotHome);
            foreach (Household o in Household.sHouseholdList)
                if (o != null && !o.IsSpecialHousehold && o.LotHome != null && !lots.Contains(o.LotHome)) lots.Add(o.LotHome);
            return lots;
        }

        // an indoor ground-floor object whose three spots lie in its own room; indoor: how many such objects, spots or not
        static GameObject LdfAnchor(Lot lot, ref int indoor)
        {
            foreach (GameObject o in new List<GameObject>(lot.GetObjects<GameObject>()))
            {
                if (o == null || o.HasBeenDestroyed || o is Sim || !o.InWorld || o.Parent != null || o.Level != 0 || o.RoomId <= 0 || o.IsOutside) continue;
                indoor++;
                bool room = true;
                foreach (Vector3 d in kLdfSpots) if (World.GetRoomId(o.Position + d) != o.RoomId) room = false;
                if (room) return o;
            }
            return null;
        }

        static object LdfPets()
        {
            LdfUndo();
            Household h = Household.ActiveHousehold;
            Sim human = Util.ActiveSim();
            if (h == null || human == null || !human.IsHuman || !human.InWorld || human.Parent != null)
                throw new McpException("needs an active human Sim standing free in the world; active Sim " + (human == null ? "none" : human.FullName + ", human " + human.IsHuman
                    + ", in world " + human.InWorld + ", parent " + (human.Parent == null ? "none" : human.Parent.GetType().Name)));
            List<Lot> lots = LdfLots();
            GameObject anchor = null;
            Lot scene = null, most = null;
            int indoor = 0, count = -1;
            foreach (Lot lot in lots)
            {
                anchor = LdfAnchor(lot, ref indoor);
                if (anchor != null) { scene = lot; break; }
                int n = lot.GetObjects<GameObject>().Length;
                if (lot != h.LotHome && n > count) { count = n; most = lot; }
            }
            if (scene == null) scene = most;  // its rooms may not be loaded yet: the Sim and the camera go there, setup looks again
            if (scene == null) throw new McpException("no home lot to use: " + lots.Count + " home lots, " + indoor + " indoor objects, none with room around it");
            sLdfHuman = human; sLdfHumanFrom = human.Position; sLdfLot = scene;
            Vector3 at = anchor != null ? anchor.Position + kLdfSpots[0] : Service.GetPositionInRandomLot(scene);
            human.InteractionQueue.CancelAllInteractions();
            human.SetPosition(at);
            try { Camera.FocusOnLot(scene.LotId, 0f); } catch (Exception) { }
            List<Household> houses = new List<Household>();
            houses.Add(h);
            foreach (Lot lot in lots) if (lot.Household != null && !houses.Contains(lot.Household)) houses.Add(lot.Household);
            sLdfDog = TestPetGrown(CASAgeGenderFlags.Dog, CASAgeGenderFlags.None, houses, at).CreatedSim;
            sLdfCat = TestPetGrown(CASAgeGenderFlags.Cat, CASAgeGenderFlags.None, houses, at).CreatedSim;
            return "scene lot " + scene.Name + " (home lot " + (scene == h.LotHome) + ", indoor object " + (anchor != null ? anchor.GetType().Name : "none seen yet") + "), dog " + sLdfDog.FullName
                + " and cat " + sLdfCat.FullName + " of " + sLdfDog.Household.Name + " / " + sLdfCat.Household.Name;
        }

        static object LdfSetup()
        {
            sLdfTries = sLdfPet = sLdfHum = sLdfNone = 0;
            if (sLdfLot == null || sLdfDog == null || sLdfCat == null) throw new McpException("loyaldoghuman_force: run op pets first");
            foreach (Sim s in new Sim[] { sLdfHuman, sLdfDog, sLdfCat })
                if (s.HasBeenDestroyed || !s.InWorld || s.Parent != null) throw new McpException(s.HasBeenDestroyed ? "a Sim of the scene is gone" : s.FullName + ": in world " + s.InWorld + ", parent " + (s.Parent == null ? "none" : s.Parent.GetType().Name));
            int indoor = 0;
            GameObject anchor = LdfAnchor(sLdfLot, ref indoor);
            if (anchor == null) throw new McpException("no indoor ground-floor object with room around it on " + sLdfLot.Name + ": " + sLdfLot.GetObjects<GameObject>().Length + " objects, " + indoor + " indoor; the human is in room " + sLdfHuman.RoomId);
            Sim dog = sLdfDog;
            if (!dog.TraitManager.HasElement(TraitNames.LoyalPet))
            {
                Trait clash;
                for (int i = 0; i < 5 && TestPetMade(dog.SimDescription) && dog.TraitManager.IsConflictingTrait(TraitNames.LoyalPet, out clash) && clash != null; i++) dog.TraitManager.RemoveElement(clash.Guid);
                sLdfTrait = dog.TraitManager.AddElement(TraitNames.LoyalPet);
                if (!dog.TraitManager.HasElement(TraitNames.LoyalPet)) throw new McpException(dog.FullName + " did not take the Loyal trait (conflict " + dog.TraitManager.IsConflictingTrait(TraitNames.LoyalPet, out clash) + ")");
            }
            sLdfAnchor = anchor;
            foreach (Sim s in new Sim[] { sLdfHuman, dog, sLdfCat })
            {
                if (!sLdfHeld.Contains(s)) { s.Autonomy.IncrementAutonomyDisabled(); sLdfHeld.Add(s); }
                s.InteractionQueue.CancelAllInteractions();
            }
            LdfPlace(false);
            int[] c = AppDomain.CurrentDomain.GetData("ts3fixes.counters") as int[];
            sLdfC0 = c == null ? null : (int[])c.Clone();
            return "dog " + dog.FullName + " (Loyal), cat " + sLdfCat.FullName + ", human " + sLdfHuman.FullName + " beside " + anchor.GetType().Name + " in room " + anchor.RoomId + " on " + sLdfLot.Name;
        }

        // the three on their spots; strayed: only those who left the room
        static void LdfPlace(bool strayed)
        {
            Sim[] all = { sLdfHuman, sLdfDog, sLdfCat };
            for (int i = 0; i < 3; i++)
                if (!strayed || all[i].RoomId != sLdfAnchor.RoomId || all[i].LotCurrent != sLdfAnchor.LotCurrent) all[i].SetPosition(sLdfAnchor.Position + kLdfSpots[i]);
        }

        static object LdfUndo()
        {
            foreach (Sim s in sLdfHeld) if (s != null && !s.HasBeenDestroyed && s.Autonomy != null) s.Autonomy.DecrementAutonomyDisabled();
            sLdfHeld.Clear();
            if (sLdfTrait && sLdfDog != null && !sLdfDog.HasBeenDestroyed && !TestPetMade(sLdfDog.SimDescription)) sLdfDog.TraitManager.RemoveElement(TraitNames.LoyalPet);
            bool back = sLdfLot != null && sLdfHuman != null && !sLdfHuman.HasBeenDestroyed;
            if (back)
            {
                sLdfHuman.InteractionQueue.CancelAllInteractions();
                sLdfHuman.SetPosition(sLdfHumanFrom);
                Lot home = sLdfHuman.LotHome;
                if (home != null && home != sLdfLot) try { Camera.FocusOnLot(home.LotId, 0f); } catch (Exception) { }
            }
            sLdfTrait = false; sLdfLot = null; sLdfDog = sLdfCat = sLdfHuman = null; sLdfAnchor = null; sLdfTries = 0;
            return "human back " + back + ", test pets removed " + TestPetsUndo();
        }

        static object LdfTrigger()
        {
            if (sLdfAnchor == null) throw new McpException("loyaldoghuman_force: run op setup first");
            int room = sLdfAnchor.RoomId;
            LdfPlace(true);
            foreach (Sim s in new Sim[] { sLdfHuman, sLdfDog, sLdfCat })
                if (s.RoomId != room || s.LotCurrent != sLdfAnchor.LotCurrent)
                    throw new McpException(s.FullName + " is in room " + s.RoomId + " of " + (s.LotCurrent == null ? "no lot" : s.LotCurrent.Name) + " (its position is in room " + World.GetRoomId(s.Position) + "), not in " + room + " of " + sLdfLot.Name + ": setup failed");
            MethodInfo mi = typeof(FireSource.ReactToFire).GetMethod("TryLoyalDogSaving", BindingFlags.Instance | BindingFlags.NonPublic);
            if (mi == null) throw new McpException("FireSource.ReactToFire.TryLoyalDogSaving not found");
            bool on = ModOn("loyaldoghuman") == true;
            // EA's bark is refused unless its target reacts to the fire at that moment (Sim.IsBarkable): the human and the cat count as doing so
            // for the length of this call, their own queues come back untouched
            FieldInfo listF = typeof(InteractionQueue).GetField("mInteractionList", BindingFlags.Instance | BindingFlags.NonPublic);
            FieldInfo headF = typeof(InteractionQueue).GetField("mIsHeadInteractionActive", BindingFlags.Instance | BindingFlags.NonPublic);
            if (listF == null || headF == null) throw new McpException("InteractionQueue.mInteractionList / mIsHeadInteractionActive not found");
            Sim[] seen = new Sim[] { sLdfHuman, sLdfCat };
            object[] lists = new object[2], heads = new object[2];
            for (int k = 0; k < 2; k++) { lists[k] = listF.GetValue(seen[k].InteractionQueue); heads[k] = headF.GetValue(seen[k].InteractionQueue); }
            try
            {
            for (int k = 0; k < 2; k++)
            {
                List<InteractionInstance> one = new List<InteractionInstance>();
                one.Add(FireSource.ReactToFire.Singleton.CreateInstance(sLdfAnchor, seen[k], new InteractionPriority(InteractionPriorityLevel.High), true, false));
                listF.SetValue(seen[k].InteractionQueue, one);
                headF.SetValue(seen[k].InteractionQueue, true);
                if (!seen[k].IsBarkable()) throw new McpException(seen[k].FullName + " does not count as reacting to the fire");
            }
            for (int i = 0; i < 8; i++)
            {
                FireSource.ReactToFire rtf = FireSource.ReactToFire.Singleton.CreateInstance(sLdfAnchor, sLdfDog, new InteractionPriority(InteractionPriorityLevel.High), true, false) as FireSource.ReactToFire;
                if (rtf == null) throw new McpException("no ReactToFire instance for the dog");
                ((LdfSaveFn)Delegate.CreateDelegate(typeof(LdfSaveFn), rtf, mi))(sLdfAnchor);  // bind-ok: private concrete method; MethodInfo.Invoke on the swapped body throws TargetException
                GameObject barkAt = null;
                foreach (InteractionInstance ii in sLdfDog.InteractionQueue.InteractionList)
                    if (ii is Sim.DogBark) { barkAt = ii.Target as GameObject; break; }
                sLdfDog.InteractionQueue.CancelAllInteractions();
                sLdfTries++;
                Sim t = barkAt as Sim;
                if (t == null) sLdfNone++;
                else if (t.IsHuman) sLdfHum++;
                else sLdfPet++;
                if (!on && sLdfPet > 0) break;
            }
            }
            finally
            {
                for (int k = 0; k < 2; k++) { listF.SetValue(seen[k].InteractionQueue, lists[k]); headF.SetValue(seen[k].InteractionQueue, heads[k]); }
            }
            return sLdfTries + " tries: pet " + sLdfPet + ", human " + sLdfHum + ", none " + sLdfNone;
        }
    }
}
