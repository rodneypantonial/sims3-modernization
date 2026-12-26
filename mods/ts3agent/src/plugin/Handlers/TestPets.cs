using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.PetSystems;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace Ts3Agent
{
    // Shared test set-up of pet repros: grown pets made with EA's own maker (GeneticsPet.MakeRandomPet + AssignRandomTraits)
    // instead of EA's adoption pools, which can be empty. No command of its own: a force handler calls TestPetGrown in its set-up
    // and TestPetsUndo in its op undo. Never used by a fix. The same file, same text, is on every branch with such a repro.
    public static partial class Handlers
    {
        static readonly List<SimDescription> sTestPets = new List<SimDescription>();

        static bool TestPetIs(SimDescription d, CASAgeGenderFlags species, CASAgeGenderFlags gender, bool body)
        {
            if (d == null || !d.IsValidDescription || d.IsHuman || d.ChildOrBelow) return false;
            bool kind = species == CASAgeGenderFlags.Dog ? d.IsADogSpecies : d.Species == species;
            Sim s = d.CreatedSim;
            return kind && (gender == CASAgeGenderFlags.None || d.Gender == gender) && (!body || (s != null && !s.HasBeenDestroyed && s.InWorld && s.Parent == null));
        }

        static bool TestPetMade(SimDescription d) { return d != null && sTestPets.Contains(d); }

        // One grown pet: a live test pet, else a new one in the first of `houses` with room, else a pet such a household has.
        // gender None: either. at: where its body is made; null: no body wanted (and none asked for).
        static SimDescription TestPetGrown(CASAgeGenderFlags species, CASAgeGenderFlags gender, List<Household> houses, Vector3? at)
        {
            foreach (SimDescription d in sTestPets) if (TestPetIs(d, species, gender, at != null)) return d;
            string want = "test pet (" + (gender == CASAgeGenderFlags.None ? "" : gender + " ") + species + "): ";
            if (!GameUtils.IsInstalled(ProductVersion.EP5)) throw new McpException(want + "Pets (EP5) is not installed");
            foreach (Household h in houses)
            {
                if (h == null || (!h.IsPetHousehold && !h.CanAddSpeciesToHousehold(species))) continue;
                CASAgeGenderFlags g = gender != CASAgeGenderFlags.None ? gender : RandomUtil.CoinFlip() ? CASAgeGenderFlags.Female : CASAgeGenderFlags.Male;
                SimDescription made = GeneticsPet.MakeRandomPet(CASAgeGenderFlags.Adult, g, species);
                if (made == null) throw new McpException(want + "EA's GeneticsPet.MakeRandomPet made none; " + TestPetHouses(houses));
                sTestPets.Add(made);  // before the steps that can fail, so that undo finds it
                GeneticsPet.AssignRandomTraits(made);
                h.Add(made);
                if (at != null) made.Instantiate(at.Value);
                if (TestPetIs(made, species, gender, at != null)) return made;
                Sim s = made.CreatedSim;
                throw new McpException(want + "made as " + made.Species + " " + made.Gender + " " + made.Age + " in " + (made.Household != null ? made.Household.Name : "no household")
                    + ", body " + (s == null ? "none" : s.HasBeenDestroyed ? "destroyed" : "in world " + s.InWorld) + "; " + TestPetHouses(houses));
            }
            foreach (Household h in houses)
                if (h != null)
                    foreach (SimDescription d in h.PetSimDescriptions)
                        if (TestPetIs(d, species, gender, at != null)) return d;
            throw new McpException(want + "no household has room for one or a usable one; " + TestPetHouses(houses));
        }

        static string TestPetHouses(List<Household> houses)
        {
            string line = "households";
            foreach (Household h in houses)
                line += h == null ? " [none]" : " [" + h.Name + ": " + h.SimDescriptions.Count + " humans, " + h.PetSimDescriptions.Count + " pets]";
            foreach (PetPoolType t in kAdoptPools) line += ", pool " + t + " " + PetPoolManager.GetPoolSize(t);
            return line;
        }

        // takes every test pet away again, body included; how many. Safe to call twice.
        static int TestPetsUndo()
        {
            int n = 0;
            string failed = "";
            foreach (SimDescription d in new List<SimDescription>(sTestPets))
            {
                sTestPets.Remove(d);
                if (d == null || !d.IsValidDescription) continue;
                string name = d.FullName;
                try
                {
                    Sim s = d.CreatedSim;
                    if (s != null && !s.HasBeenDestroyed && s.InteractionQueue != null) s.InteractionQueue.CancelAllInteractions();
                    if (d.Household != null) d.Household.RemoveSimKeepHousehold(d);  // Remove would end an emptied PetHousehold
                    d.Dispose(true, false, false);  // also destroys the body
                    n++;
                }
                catch (Exception e) { failed += " " + name + ": " + DescribeError(e); }
            }
            if (failed.Length > 0) throw new McpException("test pets: " + n + " removed, failed:" + failed);
            return n;
        }
    }
}
