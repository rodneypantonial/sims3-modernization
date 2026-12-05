using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/370 sec. 56 kCloudedRabbitHoleHousehold (default off; needs kCloudedRabbitHoleLive): the job / school lot of a household,
    // selected or unknown-scope Sim may stay clouded between commutes (Rodney 2026-12-05).
    //   park: at load a household-scope job / school whose rabbit hole is out goes back into the CareerManager unbound (CareerLoc
    //       null, owner id kept), so the Sim looks employed exactly as in vanilla; EA's CareerManager.OnLoadFixup (binding, work
    //       alarms, carpool) runs once the lot is in (the rh-live per-Sim rebind).
    //   rule (RhHhMust): the row stays in while a household-scope Sim it may host is at work / inside / commuting, an on-demand
    //       page-in is pending, the schedule is unknown, or the commute window is open (start - 3 h to shift end on a work day);
    //       every per-frame reader of the job building must be classified with its guard installed, else household rows stay in.
    //   readers (sec. 56.2): guarded from the mark-time record, null-safe skip, page-in first, or reachable only while the lot is
    //       in by rule. A guard that does not install makes RhHhReadersOk false (fail closed, logged once).
    //   late page-in: the Sim leaves once the lot is in; the wait is logged and compensated in the late check (sec. 56.3).
    public static partial class Fixes
    {
        static bool RhHhOn() { return RhLiveOn() && Instantiator.kCloudedRabbitHoleHousehold; }

        // parked household-scope occupations: in the manager, unbound, waiting for their lot (also in sRhHeld for the rebind)
        static readonly Dictionary<SimDescription, bool> sRhHhParked = new Dictionary<SimDescription, bool>();
        static readonly Dictionary<SimDescription, double> sRhHhDemand = new Dictionary<SimDescription, double>();   // on-demand page-in asked at (sim hour)
        static readonly Dictionary<SimDescription, DateAndTime> sRhHhWaitFrom = new Dictionary<SimDescription, DateAndTime>();   // sim time the Sim started waiting
        static readonly Dictionary<SimDescription, double> sRhHhWaitMin = new Dictionary<SimDescription, double>();  // our wait before the shift (sim minutes)
        static bool sRhHhReadersOk;
        static string sRhHhReaderFail;

        static void RhHhReset() { sRhHhParked.Clear(); sRhHhDemand.Clear(); sRhHhWaitFrom.Clear(); sRhHhWaitMin.Clear(); }

        // FixHook, after EA's fixup ran without the held occupations: a household-scope Sim keeps them in the manager, unbound
        static bool RhHhPark(CareerManager cm, SimDescription d, Occupation job, Occupation school)
        {
            if (!RhHhOn() || !sRhHhReadersOk || RhScope(d) == CloudedRhLiveCore.kUnseen) return false;
            try
            {
                if (job != null && sRhJob.GetValue(cm) == null) sRhJob.SetValue(cm, job);
                if (school != null && sRhSchool.GetValue(cm) == null) sRhSchool.SetValue(cm, school);
                sRhHhParked[d] = true;
                if (sRhHhParked.Count <= 20) CbDiag("cloudedborn: rhhh park sim=" + d.FullName + " job=" + (job != null) + " school=" + (school != null));
                return true;
            }
            catch (Exception x) { ShortcutLog("cloudedborn: rhhh park threw " + x.GetType().Name); return false; }
        }

        static bool RhHhParkedOcc(Occupation o)
        {
            if (o == null || o.OwnerDescription == null || !sRhHhParked.ContainsKey(o.OwnerDescription)) return false;
            Career c = o as Career;
            return c != null && c.CareerLoc == null;
        }

        // RhLiveMust, household scope: null = this occupation does not need its lot now
        static string RhHhMust(SimDescription d, Occupation o)
        {
            if (!RhHhOn() || !sRhHhParked.ContainsKey(d)) return "rabbit hole bound job";
            CloudedRhHouseholdCore.Facts f = new CloudedRhHouseholdCore.Facts();
            try
            {
                f.ReadersOk = sRhHhReadersOk;
                Sim s = d.CreatedSim;
                Career c = o as Career;
                if (s != null && s.RabbitHoleCurrent != null) f.AtLotOrInside++;
                if (s != null && RhHhCommuting(s)) f.Commuting++;
                if (sRhHhDemand.ContainsKey(d)) f.OnDemand++;
                if (c == null || c.CurLevel == null) f.ScheduleUnknown++;
                else if (CloudedRhHouseholdCore.InWindow(c.IsWorkDay, SimClock.HoursPassedOfDay, c.StartTime, c.CurLevel.DayLength)) f.InWindow++;
                f.Known = true;
            }
            catch (Exception) { f.Known = false; }
            return CloudedRhHouseholdCore.MustLoad(f);
        }

        // a work / school trip in the queue (go to work, go to school, carpool / bus ride)
        static bool RhHhCommuting(Sim s)
        {
            if (s.InteractionQueue == null) return false;
            foreach (InteractionInstance i in s.InteractionQueue.InteractionList)
            {
                if (i == null) continue;
                string n = i.GetType().Name;
                if (n.IndexOf("Work", StringComparison.Ordinal) >= 0 || n.IndexOf("School", StringComparison.Ordinal) >= 0 || n.IndexOf("Carpool", StringComparison.Ordinal) >= 0) return true;
            }
            return false;
        }

        // on demand (sec. 56.4): a household Sim heads for its job building outside the schedule; the rows that may host it page in
        // now (synchronous) and the rebind follows in RhTick
        static void RhHhDemand(Occupation o, string why)
        {
            if (!RhHhParkedOcc(o) || OnWorker()) return;
            SimDescription d = o.OwnerDescription;
            sRhHhDemand[d] = SimClock.HoursPassedOfDay;
            ulong g = (ulong)o.Guid;
            RhPageRows(f => CloudedRhLiveCore.MayHost(f, g), "household " + why);
            sRhAnyOut = CbRhOut();   // the rebind follows in RhTick once the page-in replayed (RabbitHole.OnLoad fills Career.Locations)
        }

        // RhTick: a parked Sim leaves the parked set once rebound; a Sim that waited for its lot gets its wait recorded
        static void RhHhAfterRebind(SimDescription d)
        {
            sRhHhParked.Remove(d); sRhHhDemand.Remove(d);
            DateAndTime from;
            if (!sRhHhWaitFrom.TryGetValue(d, out from)) return;
            sRhHhWaitFrom.Remove(d);
            double min = SimClock.ElapsedTime(TimeUnit.Minutes, from);
            sRhHhWaitMin[d] = min;
            string l = "cloudedborn: rhhh late page-in sim=" + d.FullName + " wait=" + min.ToString("F1") + " min";
            ShortcutLog(l); DiagLine(l);
        }

        // ---- commute log (both games): per household-scope worker, leave and arrive hour per shift ----
        sealed class RhHhTrip { public bool Going, AtWork; public double Start, Leave = -1, Arrive = -1; public int Day; }
        static readonly Dictionary<SimDescription, RhHhTrip> sRhHhTrips = new Dictionary<SimDescription, RhHhTrip>();
        static readonly List<string> sRhHhCommutes = new List<string>();
        static List<string> sRhHhCommuteBase;   // game 1 (vanilla control), kept across world loads (script statics), never saved

        static void RhHhTick()
        {
            if (!RhHhOn()) return;
            Household hh = Household.ActiveHousehold;
            if (hh == null) return;
            try
            {
                foreach (SimDescription d in hh.AllSimDescriptions)
                {
                    Sim s = d == null ? null : d.CreatedSim;
                    CareerManager cm = d == null ? null : d.CareerManager;
                    if (s == null || cm == null) continue;
                    Career c = (cm.Occupation as Career) ?? (cm.School as Career);
                    if (c == null || c.CurLevel == null) continue;
                    // a parked Sim whose commute starts before its lot is in: it waits (logged, compensated in the late check)
                    if (RhHhParkedOcc(c) && CloudedRhHouseholdCore.InWindow(c.IsWorkDay, SimClock.HoursPassedOfDay, c.StartTime, c.CurLevel.DayLength)
                        && SimClock.HoursPassedOfDay >= c.StartTime - CloudedRhHouseholdCore.kAlarmLeadMinutes / 60.0 && !sRhHhWaitFrom.ContainsKey(d))
                        sRhHhWaitFrom[d] = SimClock.CurrentTime();
                    RhHhTrip t;
                    if (!sRhHhTrips.TryGetValue(d, out t)) sRhHhTrips[d] = t = new RhHhTrip();
                    bool going = RhHhCommuting(s), at = s.IsAtWork;
                    double now = SimClock.HoursPassedOfDay;
                    if (going && !t.Going && t.Leave < 0) { t.Leave = now; t.Start = c.StartTime; t.Day = (int)SimClock.ElapsedTime(TimeUnit.Days); }
                    if (at && !t.AtWork) t.Arrive = now;
                    if (!at && t.AtWork && t.Leave >= 0)
                    {   // shift over: one line per shift
                        double w; sRhHhWaitMin.TryGetValue(d, out w);
                        string l = "rhhh commute sim=" + d.SimDescriptionId.ToString("X16") + " day=" + t.Day + " start=" + t.Start.ToString("F2") + " leave=" + t.Leave.ToString("F2")
                            + " arrive=" + t.Arrive.ToString("F2") + " late=" + (t.Arrive > t.Start + 0.01 ? 1 : 0) + " wait=" + w.ToString("F1") + " perf=" + c.Performance.ToString("F1");
                        sRhHhCommutes.Add(l); DiagLine("cloudedborn: " + l);
                        sRhHhWaitMin.Remove(d);
                        sRhHhTrips[d] = new RhHhTrip();
                        continue;
                    }
                    t.Going = going; t.AtWork = at;
                }
            }
            catch (Exception x) { ShortcutLog("cloudedborn: rhhh tick threw " + x.GetType().Name); }
        }

        // harness ops: rhhh = parked / guard state; commute-base stores game 1's shifts; commute compares: every game-2 shift has
        // wait 0 (or a logged, compensated wait) and no more late arrivals than the control
        static string RhHhCheck(string op)
        {
            if (op == "rhhh")
            {
                int rows = 0, n = CbCount();
                for (int i = 0; i < n; i++) if (CbIsProxy(CloudedNative.Id(i), CloudedReaderProxyCore.kPxRabbitHole)) rows++;
                return "cloudedborn: rhhh parked " + sRhHhParked.Count + " rhout " + rows + " readers " + (sRhHhReadersOk ? "ok" : "FAIL " + sRhHhReaderFail)
                    + " guards " + sRhHhGuardHits + " demand " + sRhHhDemandHits + " on " + RhHhOn();
            }
            if (op == "rhhhreaders")
            {   // the career panel / tooltip paths of every household worker (parked or bound): what they read, and any throw
                int sims = 0, parked = 0, throws = 0;
                Household ah = Household.ActiveHousehold;
                if (ah != null) foreach (SimDescription d in ah.AllSimDescriptions)
                    {
                        CareerManager cm = d == null ? null : d.CareerManager;
                        if (cm == null || (cm.Occupation == null && cm.School == null)) continue;
                        sims++;
                        foreach (Occupation o in new Occupation[] { cm.Occupation, cm.School })
                        {
                            if (o == null) continue;
                            if (RhHhParkedOcc(o)) parked++;
                            try { object x = o.OfficeLocation; x = o.CareerLevel; x = o.CurLevelJobTitle; if (d.CreatedSim != null) x = d.CreatedSim.CareerLocation; }
                            catch (Exception) { throws++; }
                        }
                    }
                string l = "cloudedborn: rhhhreaders sims " + sims + " parked " + parked + " throws " + throws;
                DiagLine(l);
                return l;
            }
            if (op == "commute-base") { sRhHhCommuteBase = new List<string>(sRhHhCommutes); return "cloudedborn: commute stored " + sRhHhCommuteBase.Count; }
            if (sRhHhCommuteBase == null) return "cloudedborn: commute REFUSED no baseline";
            int late0 = 0, late1 = 0, waited = 0;
            foreach (string l in sRhHhCommuteBase) if (l.Contains(" late=1")) late0++;
            foreach (string l in sRhHhCommutes) { if (l.Contains(" late=1")) late1++; if (!l.Contains(" wait=0.0")) waited++; }
            string r = "cloudedborn: commute control " + sRhHhCommuteBase.Count + " late " + late0 + " born " + sRhHhCommutes.Count + " late " + late1 + " waited " + waited
                + (late1 <= late0 ? " ok" : " MORE-LATE");
            DiagLine(r);
            return r;
        }
        static int sRhHhGuardHits, sRhHhDemandHits;

        // ---- readers of the job building (docs/370 sec. 56.2, tools/selftest/rhhousehold/readers.tsv) ----
        // one row per reader: site, class (G guarded, S skip, P page-in first, W lot in by rule), and for G/S/P the hook that
        // installs it. A row whose hook does not install, or any F row, keeps household rows in (fail closed, logged once).
        delegate bool RhHhInstall();
        sealed class RhHhReader { public string Site; public char Cls; public RhHhInstall Install; public RhHhReader(string s, char c, RhHhInstall i) { Site = s; Cls = c; Install = i; } }

        static void ApplyCloudedRabbitHoleHousehold()
        {
            if (!Instantiator.kCloudedRabbitHoleHousehold) return;   // default off: no hooks at all
            List<RhHhReader> rs = RhHhReaders();
            string cls = ""; bool[] ok = new bool[rs.Count];
            for (int i = 0; i < rs.Count; i++)
            {
                cls += rs[i].Cls;
                try { ok[i] = rs[i].Install == null || rs[i].Install(); } catch (Exception) { ok[i] = false; }
                if (!ok[i] || rs[i].Cls == CloudedRhHouseholdCore.kUnclassified) sRhHhReaderFail = (sRhHhReaderFail == null ? "" : sRhHhReaderFail + ",") + rs[i].Site;
            }
            sRhHhReadersOk = CloudedRhHouseholdCore.ReadersOk(cls, ok);
            if (!sRhHhReadersOk && Instantiator.kCloudedRabbitHoleHousehold) ShortcutLog("cloudedborn: rhhh readers not ok, household job lots stay in: " + sRhHhReaderFail);
        }

        // patch one method; true when the target exists and the patch went in
        static bool RhHhPatch(Type t, string method, Type hook, string repl, string stub)
        {
            if (t == null || t.GetMethod(method, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic) == null) return false;
            Patch(t, method, hook, repl, stub);
            return true;
        }


        // generated from tools/selftest/rhhousehold/readers.tsv (census 2026-12-05, Steam 1.67); RhHhTodo = guard not built yet
        // (installs false, so household rows stay in until every G / S / P guard and every F site is handled)
        static bool RhHhTodo() { return false; }
        static List<RhHhReader> RhHhReaders()
        {
            return new List<RhHhReader>(new RhHhReader[] {
                new RhHhReader("Career.CareerLoc setter (Career.cs:1690)", 'F', RhHhTodo),
                new RhHhReader("Career.OnLoadFixup (Career.cs:2679-2705)", 'F', RhHhTodo),
                new RhHhReader("CareerManager.OnLoadFixup (CareerManager.cs:1073)", 'F', RhHhTodo),
                new RhHhReader("CareerManager.OnLoadFixup QuitCareers loop", 'F', RhHhTodo),
                new RhHhReader("Career.RepairLocation (Career.cs:2754)", 'F', RhHhTodo),
                new RhHhReader("CareerManager.FixUpCareersAndCareerLocations (CareerManager.cs:638,644)", 'F', RhHhTodo),
                new RhHhReader("CareerLocation.Dispose (CareerLocation.cs:47-89)", 'F', RhHhTodo),
                new RhHhReader("SimDescription.AssignSchool(bool) (SimDescription.cs:4937,4941)", 'F', RhHhTodo),
                new RhHhReader("Household.ImportContent (Household.cs:1119-1120)", 'F', RhHhTodo),
                new RhHhReader("Career.FindClosestCareerLocation (Career.cs:3544-3569)", 'F', RhHhTodo),
                new RhHhReader("Career.ChooseBoss/AddCoworker (Career.cs:4527-4557,4631-4656)", 'W', null),
                new RhHhReader("Career.ChooseBossFromSet (Career.cs:4686)", 'W', null),
                new RhHhReader("Career.SetCoworkersAndBoss (Career.cs:4699)", 'W', null),
                new RhHhReader("Occupation.OccupationParametersForCoworker (Occupation.cs:3088)", 'W', null),
                new RhHhReader("Career.CreateWorkInteractionInstance (Career.cs:2238)", 'P', RhHhTodo),
                new RhHhReader("Career.CreateWorkOrCarpoolInteractionInstance (Career.cs:2241)", 'P', RhHhTodo),
                new RhHhReader("Career.GetInteractionToTakeSimToWork (Career.cs:2194)", 'P', RhHhTodo),
                new RhHhReader("HudModel.PushGoWork / PushGoSchool (HudModel.cs:2641,2674)", 'P', RhHhTodo),
                new RhHhReader("Career.RegularWorkDayGoToWorkHandle (Career.cs:2872)", 'P', RhHhTodo),
                new RhHhReader("Career.StartWorking(Sim,Lot,bool) static (Career.cs:5031)", 'P', RhHhTodo),
                new RhHhReader("School.StartSchool (School.cs:1720)", 'P', RhHhTodo),
                new RhHhReader("CarpoolManager rider handler (CarpoolManager.cs:212,216)", 'P', RhHhTodo),
                new RhHhReader("SchoolRabbitHole (SchoolRabbitHole.cs:1130)", 'P', RhHhTodo),
                new RhHhReader("Career.CarpoolLotEndLocation (Career.cs:2122)", 'G', RhHhTodo),
                new RhHhReader("Occupation.ScheduleCarpool (Occupation.cs:3974)", 'G', RhHhTodo),
                new RhHhReader("Occupation.ScheduleCarpoolDebug (Occupation.cs:4017,4021)", 'P', RhHhTodo),
                new RhHhReader("Career.OnStartup (Career.cs:2221)", 'G', RhHhTodo),
                new RhHhReader("Career.OnOwnerBecameSelectable (Career.cs:2177)", 'G', RhHhTodo),
                new RhHhReader("Career.SetLevel (Career.cs:4224)", 'G', RhHhTodo),
                new RhHhReader("Career.TransferBetweenCareerLocations (Career.cs:2796)", 'P', RhHhTodo),
                new RhHhReader("Occupation.RegularWorkDayEndAlarmHandler fake-sick branch (Occupation.cs:3227)", 'P', RhHhTodo),
                new RhHhReader("Occupation.RegularWorkDayEndAlarmHandler anniversary (Occupation.cs:3250)", 'P', RhHhTodo),
                new RhHhReader("Occupation.CheckForReward (Occupation.cs:3296)", 'G', RhHhTodo),
                new RhHhReader("Career.CheckForHolidayBonus (Career.cs:3878)", 'P', RhHhTodo),
                new RhHhReader("Phone call-in-sick OnCallFinished (Phone.cs:5287)", 'P', RhHhTodo),
                new RhHhReader("Career.LeaveJobNow (Career.cs:3667-3695)", 'P', RhHhTodo),
                new RhHhReader("School.LeaveJobNow (School.cs:1657)", 'P', RhHhTodo),
                new RhHhReader("CareerManager.AssignJob / AssignSchool (CareerManager.cs:857,868,895)", 'P', RhHhTodo),
                new RhHhReader("CareerManager.IsLocationTransfer (CareerManager.cs:580)", 'G', RhHhTodo),
                new RhHhReader("Career.GetNewOccupationTnsText (Career.cs:3229)", 'W', null),
                new RhHhReader("Career.SetAttributesForNewJob (Career.cs:3240)", 'W', null),
                new RhHhReader("Career.StartWorking (Career.cs:3068)", 'W', null),
                new RhHhReader("Career.ExportContent (Career.cs:5077)", 'G', RhHhTodo),
                new RhHhReader("Career.ImportContent (Career.cs:5091)", 'G', RhHhTodo),
                new RhHhReader("Occupation.OfficeLocation (Occupation.cs:390)", 'F', RhHhTodo),
                new RhHhReader("Sim.CareerLocation (Sim.cs:46665)", 'F', RhHhTodo),
                new RhHhReader("WorkMapTag.Target (WorkMapTag.cs:73-75)", 'F', RhHhTodo),
                new RhHhReader("Opportunity.MapTagTarget (Opportunity.cs:902-904)", 'F', RhHhTodo),
                new RhHhReader("Opportunity.CheckRequirement NotWorkplace (Opportunity.cs:3124-3126)", 'G', RhHhTodo),
                new RhHhReader("OpportunityManager.GetTargetForEvent (OpportunityManager.cs:3085-3092)", 'P', RhHhTodo),
                new RhHhReader("OpportunityManager.GetCompletionEventTarget (OpportunityManager.cs:3609-3616)", 'P', RhHhTodo),
                new RhHhReader("OpportunityManager.GetSetupObject Workplace/NotWorkplace (OpportunityManager.cs:4618,4626)", 'P', RhHhTodo),
                new RhHhReader("Sim.IsScenarioForSetObjectWorklotBonus (Sim.cs:54032)", 'G', RhHhTodo),
                new RhHhReader("Sim.SetDefaultGraduatedStateIfNeccessary (Sim.cs:52249)", 'G', RhHhTodo),
                new RhHhReader("School.ApplyGraduation (School.cs:2213)", 'G', RhHhTodo),
                new RhHhReader("AgeUp.RunNonPersistable Film (AgeUp.cs:427)", 'P', RhHhTodo),
                new RhHhReader("AgeUpNpcSituation ctor (AgeUpNpcSituation.cs:172)", 'S', RhHhTodo),
                new RhHhReader("TraitFunctions.AddToInventory klepto (TraitFunctions.cs:2373)", 'W', null),
                new RhHhReader("Astronomer.StartWorking/FinishWorking (Astronomer.cs:194,203)", 'W', null),
                new RhHhReader("CareerEventManager.IsValidToTriggerCareerEvent (CareerEventManager.cs:214)", 'W', null),
                new RhHhReader("Criminal.RunEvent (Criminal.cs:182)", 'W', null),
                new RhHhReader("LawEnforcement.AddCoworker / HasValidPartner (LawEnforcement.cs:620,695)", 'W', null),
                new RhHhReader("LawEnforcement.BeeperEventHandler (LawEnforcement.cs:960)", 'P', RhHhTodo),
                new RhHhReader("Medical.BeeperEventHandler (Medical.cs:1071)", 'P', RhHhTodo),
                new RhHhReader("ProSports PlayGame push (ProSports.cs:650)", 'P', RhHhTodo),
                new RhHhReader("ProSports.ScheduleGameDayCarpool (ProSports.cs:746,750)", 'G', RhHhTodo),
                new RhHhReader("ProSports.GamesTillSeasonEnds (ProSports.cs:483)", 'P', RhHhTodo),
                new RhHhReader("ProSports.GameDayEndAlarmHandler / StartGame (ProSports.cs:678,850)", 'W', null),
                new RhHhReader("Stadium.PlayerWinPercentage (Stadium.cs:1267)", 'W', null),
                new RhHhReader("Restaurant.GetCostForSim (Restaurant.cs:391)", 'G', RhHhTodo),
                new RhHhReader("Tablet.ShowShoppingDialog (Tablet.cs:2210)", 'G', RhHhTodo),
                new RhHhReader("RabbitHole.BeforeExitRabbitHoleAndRouteAway (RabbitHole.cs:548)", 'G', RhHhTodo),
                new RhHhReader("RabbitHole.ShouldPushOnSim (RabbitHole.cs:2456)", 'S', RhHhTodo),
                new RhHhReader("RabbitHole.InRabbitHole (RabbitHole.cs:3290)", 'G', RhHhTodo),
                new RhHhReader("ShoppingRabbitHole.InRabbitHole / RecipeShoppingRabbitHole.InRabbitHole (:289, :94)", 'G', RhHhTodo),
                new RhHhReader("GetJobInRabbitHole.AddInteractions/Test (GetJobInRabbitHole.cs:40,44,101)", 'G', RhHhTodo),
                new RhHhReader("WorkInRabbitHole/GoToSchool/Quit/Retire/DemandRaise/GoToPassport/Debug/Cheats .Test (WorkInRabbitHole.cs:51 etc.)", 'W', null),
                new RhHhReader("CarOwnable.GoToWorkOrSchoolProxy.AddInteractions (CarOwnable.cs:571-580)", 'P', RhHhTodo),
                new RhHhReader("Teleporter.DoTeleport (Teleporter.cs:145)", 'P', RhHhTodo),
                new RhHhReader("RoutineMachine.DoTeleport (RoutineMachine.cs:919-923)", 'P', RhHhTodo),
                new RhHhReader("PickUpFoodAtRabbitholeJob.Run (PickUpFoodAtRabbitholeJob.cs:69)", 'S', RhHhTodo),
                new RhHhReader("FireEngine.Run / ActiveFireFighter (FireEngine.cs:165, ActiveFireFighter.cs:713)", 'S', RhHhTodo),
                new RhHhReader("ActiveCareer.FixUpActiveCareers (ActiveCareer.cs:1518)", 'S', RhHhTodo),
                new RhHhReader("FieldTripSituation ctor (FieldTripSituation.cs:330)", 'W', null),
                new RhHhReader("School.SetCoworkersAndBoss (School.cs:1669)", 'W', null),
                new RhHhReader("SocialCallback.BeggedForJobBack / SocialTest.TestBegForJobBack (SocialCallback.cs:1811, SocialTest.cs:598)", 'P', RhHhTodo),
                new RhHhReader("Career.ShouldBeAtWork / IsWorkHour (Career.cs:4835)", 'G', RhHhTodo),
                new RhHhReader("Career.AverageTimeToReachWork (Career.cs:1885)", 'G', RhHhTodo),
                new RhHhReader("Career.IsAtWork (Career.cs:1866)", 'G', RhHhTodo),
                new RhHhReader("UI dll (Sims3.UI.Hud CareerPanel etc.)", 'G', RhHhTodo),
            });
        }
    }
}
