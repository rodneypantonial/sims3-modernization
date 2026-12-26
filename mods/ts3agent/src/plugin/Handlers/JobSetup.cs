using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.ActiveCareer;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using Sims3.SimIFace.CAS;

namespace Ts3Agent
{
    // Shared set-up of forced repros that need a Sim with a job (sureshotkeep, sickdaynoloc, carpoolgoingwork). No command of its own.
    // JobSetupHire gives a jobless adult a job through EA's AcquireOccupation (no dialog, no lesson); if there is no jobless adult it
    // makes a test Sim. JobSetupUndo ends the jobs and takes the test Sims away. Never save in between.
    public static partial class Handlers
    {
        delegate bool JobSetupFits(Occupation job);

        static readonly List<Occupation> sJobSetupJobs = new List<Occupation>();
        static readonly List<ulong> sJobSetupMade = new List<ulong>();

        static bool JobSetupAdult(Sim s, bool household)
        {
            if (s == null || s.HasBeenDestroyed || !s.InWorld || s.SimDescription == null || !s.SimDescription.IsValidDescription) return false;
            SimDescription d = s.SimDescription;
            if (!d.IsHuman || !d.YoungAdultOrAdult || d.IsGhost || d.IsPregnant || s.Household == null || s.CareerManager == null) return false;
            if (household) return s.Household == Household.ActiveHousehold;
            return !s.IsSelectable && s.Household != Household.ActiveHousehold && !s.Household.IsSpecialHousehold && s.Service == null && d.AssignedRole == null;
        }

        // Hires for the active household or, with household false, a townsperson. offer: which of EA's static occupations to try (rabbit-hole
        // careers need a workplace in this town); fits: whether the job the Sim then has will do. Throws with the state it saw.
        static Occupation JobSetupHire(string test, bool household, JobSetupFits offer, JobSetupFits fits)
        {
            int adults = 0;
            List<Sim> jobless = new List<Sim>();
            foreach (Sim s in Sims3.Gameplay.Queries.GetObjects<Sim>())
            {
                if (!JobSetupAdult(s, household)) continue;
                adults++;
                if (s.Occupation == null && s.CareerManager.RetiredCareer == null) jobless.Add(s);  // leaving a pension opens a dialog
            }
            int found = jobless.Count, offered = 0, places = 0;
            string refused = "";
            for (int i = 0; i <= found; i++)
            {
                if (i == found && offered == 0 && found > 0) break;  // no such job in this town: a test Sim would not get one either
                Sim s = i < found ? jobless[i] : JobSetupMake(test, household);
                offered = 0; places = 0; refused = "";
                foreach (Occupation o in CareerManager.OccupationList)
                {
                    if (o == null || o is School || !offer(o) || s.CareerManager.QuitCareers.ContainsKey(o.Guid)) continue;
                    offered++;
                    AcquireOccupationParameters p;
                    if (o is ActiveCareer) p = new AcquireOccupationParameters(o.Guid, false, false);
                    else
                    {
                        CareerLocation place = Career.FindClosestCareerLocation(s, o.Guid);
                        if (place == null) continue;
                        places++;
                        p = new AcquireOccupationParameters(place, false, false);
                    }
                    p.CharacterImportRequest = false;
                    string why = "refused";
                    try { s.AcquireOccupation(p); }
                    catch (Exception e) { why = e.GetType().Name; }
                    Occupation job = s.Occupation;
                    if (job != null)
                    {
                        sJobSetupJobs.Add(job);
                        if (why == "refused" && job.Guid == o.Guid && fits(job)) return job;
                        if (why == "refused") why = "does not fit the test";
                        JobSetupLeave(job);
                    }
                    refused += (refused == "" ? "" : ", ") + o.Guid + " " + why;
                }
            }
            JobSetupUndo();
            throw new McpException(test + " setup: no " + (household ? "household Sim" : "townsperson") + " got a job that fits (adults " + adults + ", without a job " + found
                + "; for the last one asked: occupations offered " + offered + ", with a workplace in this town " + places + "; answers: " + (refused == "" ? "none" : refused) + ")");
        }

        // A young adult in the active household, or in a household of her own. She needs the household before Instantiate.
        static Sim JobSetupMake(string test, bool household)
        {
            Sim near = Sim.ActiveActor;
            if (near == null || Household.ActiveHousehold == null) throw new McpException(test + " setup: nobody without a job, and no active Sim to place a test Sim at");
            SimDescription d = Genetics.MakeSim(CASAgeGenderFlags.YoungAdult, CASAgeGenderFlags.Female, GameUtils.GetCurrentWorld(), uint.MaxValue);
            if (d == null) throw new McpException(test + " setup: nobody without a job, and EA made no test Sim");
            d.FirstName = "Test"; d.LastName = "Worker";
            Household home = household ? Household.ActiveHousehold : Household.Create();
            home.Add(d);
            sJobSetupMade.Add(d.SimDescriptionId);
            Vector3 pos = near.Position, fwd = Vector3.UnitZ;
            Sim s = d.Instantiate(pos);
            if (s != null && GlobalFunctions.FindGoodLocationNearby(s, ref pos, ref fwd)) s.SetPosition(pos);
            if (s != null && household && s.DreamsAndPromisesManager == null) s.OnBecameSelectable();
            if (JobSetupAdult(s, household)) return s;
            JobSetupUndo();
            throw new McpException(test + " setup: nobody without a job, and the test Sim " + (s == null ? "got no body" : "is no adult in the world"));
        }

        static void JobSetupLeave(Occupation job)
        {
            SimDescription owner = job.OwnerDescription;
            if (owner == null || owner.CareerManager == null) return;
            if (owner.Occupation == job) job.LeaveJob(false, Career.LeaveJobReason.kDebug);
            owner.CareerManager.QuitCareers.Remove(job.Guid);  // JobSetupHire offers only careers the Sim never had
        }

        // Puts everything back; answers what it did. Safe to call twice.
        static object JobSetupUndo()
        {
            Dictionary<string, object> r = Util.Obj();
            r["jobs_ended"] = sJobSetupJobs.Count; r["test_sims_removed"] = sJobSetupMade.Count;
            foreach (Occupation job in sJobSetupJobs) JobSetupLeave(job);
            sJobSetupJobs.Clear();
            foreach (ulong id in sJobSetupMade)
            {
                SimDescription d = SimDescription.Find(id);
                if (d == null) continue;
                Household home = d.Household;
                if (home != null) home.Remove(d);
                d.Dispose();
                if (home != null && home != Household.ActiveHousehold && home.AllSimDescriptions.Count == 0) home.Destroy();
            }
            sJobSetupMade.Clear();
            return r;
        }
    }
}
