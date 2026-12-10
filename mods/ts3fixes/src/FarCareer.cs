using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Careers;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;
using FC = Ts3Fixes.FarCareerCore;

namespace Ts3Fixes
{
    // Far-Sim career step (docs/406 §8.8, switch farcareer, default ON with the clouding fold; kill switch = farcareer 0).
    // Plugs into the far-Sim stack (FX-1 / FS-16, Dalexlol PR #977 as imported) without editing its files: the three
    // adapter calls at the bottom (FcFarSet, FcHeld, FcPlayer) are the only reads of it. Inert unless FS-16 (farsimt4) and cloudedborn (its tick) are on.
    //   Detach (L1, docs/406 §8.2): a far Sim = an FS-16 T4 record whose description has no Sim, scope Other (FxDescScope:
    //   household, selected and unknown scope are never detached; HouseholdToo is not read), with a Career that has a level
    //   and a CareerLoc and is not at work. Its seven work-day alarms are removed exactly as Career.Cleanup does
    //   (Occupation.CleanUpAlarmHandles + the three Career handles), not through the virtual Cleanup: Business, Education,
    //   Journalism and ProSports overrides also drop alarms that the reattach could not re-arm. Carpool: EA schedules one only
    //   for a selectable Sim (Occupation.cs:3975), so a far NPC has none. Kept: CareerLoc, owner id, Workers, Boss, Coworkers.
    //   Without the detach FS-8's Hook A rebuilds the far Sim at every work-day alarm (owned by the description).
    //   Far: once a sim hour (and on every change of the far set) the model settles each record: shifts worked, pay through
    //   EA's PayOwnerSim (EA's FinishWorking formula; household funds, no Sim needed: Occupation.cs:3429), performance written
    //   into Career.mPerformance. Level changes wait as Pending: EA's level setters must not run on a description with no
    //   Sim (docs/349 C-b, Music.SetLevel) and FS-8 wakes a held owner at every level-change entry.
    //   Reattach (docs/406 §8.3): when the description has a Sim again (go-live: the Instantiate post-hook in UnloadDesim.cs
    //   asks for a pass in the next frame, after FS-16 has forgotten the record), leaves FS-16 without a Sim, turns player
    //   scope, or farcareer goes off: settle to now (a running shift ends pro rata), Pending through EA's PromoteSim /
    //   DemoteSim (Sim present), model performance written back, then EA's OnSetupWorkDayAlarms(false) as Career.OnLoadFixup
    //   does (Career.cs:2716-2719), only with a CareerLoc. A job that changed or a description that died: record dropped.
    //   Save: nothing of ours is saved; the Career object is the far state (docs/406 §8.5). Records are runtime only.
    // Counters [6207-6218] (docs/registry.md): detached, settles, shifts, pay, promotes applied, demotes applied,
    // reattached, alarms re-armed, refused player (first sight), pending lost, must-be-0 (a player Sim reached a detach,
    // pay or reattach step), errors.
    public static partial class Fixes
    {
        const int kFc = 6207;
        const int FcDetached = 0, FcSettles = 1, FcShifts = 2, FcPay = 3, FcPromotes = 4, FcDemotes = 5, FcReattached = 6,
            FcRearmed = 7, FcRefPlayer = 8, FcLost = 9, FcMust0 = 10, FcErrors = 11, kFcN = 12;
        static readonly int[] sFcN = new int[kFcN];
        static readonly Dictionary<ulong, FC.Rec> sFc = new Dictionary<ulong, FC.Rec>();
        static readonly Dictionary<ulong, SimDescription> sFcDesc = new Dictionary<ulong, SimDescription>();
        static readonly Dictionary<ulong, Career> sFcJob = new Dictionary<ulong, Career>();
        static readonly Dictionary<ulong, bool> sFcSeenRefused = new Dictionary<ulong, bool>();
        static readonly Dictionary<ulong, string> sFcBack = new Dictionary<ulong, string>();   // last reattach per id (harness)
        static readonly FC.Tune sFcTune = new FC.Tune();
        static double sFcPassH = -1;
        static int sFcSeenCount = -1, sFcLines;
        static bool sFcDue;
        const int kFcLogCap = 60;
        static FieldInfo sFcPerfF, sFcAtWorkF;
        static FieldInfo[] sFcHandles;
        static MethodInfo sFcCleanM, sFcSetupM;

        static bool FcOn() { return ShortcutOn("farcareer") && Ft4On() && ShortcutOn("cloudedborn"); }   // cloudedborn: FcTick runs in CbStep

        static void FcCount(int i, long by)
        {
            long v = sFcN[i] + by;
            sFcN[i] = v > int.MaxValue ? int.MaxValue : (int)v;
            int[] k = PatchCounters();
            for (int j = 0; j < kFcN; j++) k[kFc + j] = sFcN[j];
        }

        static void FcLog(string s) { if (sFcLines++ < kFcLogCap) { string l = "farcareer: " + s; ShortcutLog(l); DiagLine(l); } }   // ts3native.log as "ts3fixes: farcareer: ..."

        static double FcNowH() { return SimClock.ConvertFromTicks(SimClock.CurrentTicks, TimeUnit.Hours); }

        static bool FcReflect()
        {
            if (sFcSetupM != null) return true;
            const BindingFlags I = BindingFlags.Instance | BindingFlags.NonPublic;
            sFcPerfF = typeof(Career).GetField("mPerformance", I);
            sFcAtWorkF = typeof(Occupation).GetField("mIsAtWork", I);
            sFcHandles = new FieldInfo[] { typeof(Career).GetField("mRegularWorkDayHourAfterStartHandle", I),
                typeof(Career).GetField("mRegularWorkDayFastWalkHandle", I), typeof(Career).GetField("mRegularWorkDayRunHandle", I) };
            sFcCleanM = typeof(Occupation).GetMethod("CleanUpAlarmHandles", I, null, Type.EmptyTypes, null);
            MethodInfo setup = typeof(Occupation).GetMethod("OnSetupWorkDayAlarms", I, null, new Type[] { typeof(bool) }, null);
            bool ok = sFcPerfF != null && sFcAtWorkF != null && sFcCleanM != null && setup != null;
            foreach (FieldInfo f in sFcHandles) ok &= f != null && f.FieldType == typeof(AlarmHandle);
            if (!ok) { FcCount(FcErrors, 1); FcLog("reflection lookup failed; the step stays off"); return false; }
            sFcSetupM = setup;
            return true;
        }

        // once a frame from UdTick (CloudedBorn.cs CbStep); does work once a sim hour, on a change of the far set, or on a go-live
        static void FcTick()
        {
            if (sFc.Count == 0 && !FcOn()) return;
            int n = FcFarSet() == null ? 0 : FcFarSet().Count;
            double now = FcNowH();
            if (!sFcDue && n == sFcSeenCount && now - sFcPassH < 1.0) return;
            if (SaveInProgress() || FarHubPaused()) return;   // no sim-state work while paused, in CAS / build / menus (pause gating)
            sFcDue = false; sFcSeenCount = n; sFcPassH = now;
            try
            {
                if (!FcReflect()) return;
                bool on = FcOn();
                foreach (ulong id in new List<ulong>(sFc.Keys))
                {
                    SimDescription d = sFcDesc[id];
                    Career c = d == null ? null : d.Occupation as Career;
                    int a = FC.ReattachRule(d != null && d.IsValidDescription, c != null && c == sFcJob[id] && c.CurLevel != null,
                        FcPlayer(d), d != null && d.CreatedSim != null, FcHeld(id), on);
                    if (a == FC.AStay) FcSettle(id, d, c, now, false);
                    else FcReattach(id, a, now);
                }
                Dictionary<ulong, SimDescription> far = on ? FcFarSet() : null;
                if (far != null)
                    foreach (KeyValuePair<ulong, SimDescription> kv in far)
                        if (!sFc.ContainsKey(kv.Key)) FcTryDetach(kv.Key, kv.Value, now);
            }
            catch (Exception e) { FcCount(FcErrors, 1); FcLog("tick threw " + e.GetType().Name + ": " + e.Message); }
        }

        // go-live (UnloadDesim.cs PosHook, after EA's Instantiate): reattach in the next frame, once FS-16 forgot the record
        static void FcGoLive(SimDescription d) { if (d != null && sFc.ContainsKey(d.SimDescriptionId)) sFcDue = true; }

        static void FcTryDetach(ulong id, SimDescription d, double now)
        {
            Career c = d == null ? null : d.Occupation as Career;
            bool player = FcPlayer(d);
            int r = FC.DetachRule(player, true, c != null && c.CurLevel != null && c.CareerLoc != null, d != null && d.CreatedSim != null,
                c != null && (bool)sFcAtWorkF.GetValue(c));
            if (r != FC.ROk)
            {
                if (r == FC.RPlayer && !sFcSeenRefused.ContainsKey(id)) { sFcSeenRefused[id] = true; FcCount(FcRefPlayer, 1); }
                return;
            }
            if (d.Household != null && d.Household == Household.ActiveHousehold) { FcCount(FcMust0, 1); return; }   // belt and braces
            sFcCleanM.Invoke(c, null);   // Occupation.CleanUpAlarmHandles: go-to-work, two hours before, start, end
            foreach (FieldInfo f in sFcHandles)
            {
                AlarmManager.Global.RemoveAlarm((AlarmHandle)f.GetValue(c));
                f.SetValue(c, AlarmHandle.kInvalidHandle);
            }
            FcL1Strip(id, d, c);   // FarCareerL1.cs (farrhl1): ProSports game days, demotion, carpool
            FC.Rec rec = new FC.Rec();
            rec.Id = id; rec.FromH = now; rec.Perf = c.Performance;
            sFc[id] = rec; sFcDesc[id] = d; sFcJob[id] = c;
            FcCount(FcDetached, 1);
            FcLog("detach sim=" + d.FullName + " job=" + c.GetType().Name + " level=" + c.CurLevel.Level + " perf=" + c.Performance.ToString("0.0"));
        }

        static FC.Job FcJob(Career c)
        {
            FC.Job j = new FC.Job();
            j.Start = c.StartTime; j.Length = c.DayLength; j.Pay = c.PayPerHourOrStipend * c.SalaryMultiplier;
            j.Days = (int)c.DaysOfWeekToWork & 0x7F;
            int up = 0;
            for (CareerLevel l = c.CurLevel; l != null && l.NextLevels.Count > 0 && up < 20; l = l.NextLevels[0]) up++;
            j.MaxUp = up;
            j.MaxDown = Math.Max(0, c.CurLevel.Level - 1);
            return j;
        }

        static FC.Settle FcSettle(ulong id, SimDescription d, Career c, double now, bool close)
        {
            FC.Rec r = sFc[id];
            FC.Settle s = FC.Run(r, FcJob(c), sFcTune, now, close);
            if (s.Shifts == 0 && s.Pay == 0) return s;
            FcCount(FcSettles, 1); FcCount(FcShifts, s.Shifts);
            if (s.Pay > 0)
            {
                if (FcPlayer(d)) FcCount(FcMust0, 1);
                else { c.PayOwnerSim((int)Math.Min(s.Pay, int.MaxValue), GotPaidEvent.PayType.kCareerNormalPay); FcCount(FcPay, s.Pay); }
            }
            sFcPerfF.SetValue(c, r.Perf);
            if (s.Cut) FcLog("settle cut at " + sFcTune.MaxDays + " days sim=" + d.FullName);
            return s;
        }

        static void FcReattach(ulong id, int why, double now)
        {
            FC.Rec r = sFc[id];
            SimDescription d = sFcDesc[id];
            Career c = sFcJob[id];
            sFc.Remove(id); sFcDesc.Remove(id); sFcJob.Remove(id);
            if (why == FC.AGone)
            {
                if (r.Pending != 0) FcCount(FcLost, 1);
                FcL1Rearm(id, d, c, false);   // FarCareerL1.cs: forget the stripped kinds (job or description gone)
                FcLog("drop sim=" + (d != null ? d.FullName : "?") + " (job or description gone) " + FC.Line(r));
                return;
            }
            try
            {
                sFc[id] = r;   // FcSettle reads the record
                if (why != FC.APlayer) FcSettle(id, d, c, now, true);
                sFc.Remove(id);
                int from = c.CurLevel.Level;
                if (d.CreatedSim != null && why != FC.APlayer)
                {
                    for (int i = 0; i < r.Pending; i++) { if (c.CurLevel.NextLevels.Count == 0) break; c.PromoteSim(); FcCount(FcPromotes, 1); }
                    for (int i = 0; i < -r.Pending; i++) { if (c.CurLevel.Level <= 1) break; c.DemoteSim(); FcCount(FcDemotes, 1); }
                    sFcPerfF.SetValue(c, r.Perf);   // EA's SetLevel reset it to 0; the model's value is the one after the last change
                }
                else if (r.Pending != 0) FcCount(FcLost, 1);
                bool armed = false;
                if (c.CareerLoc != null && d.Occupation == c) { sFcSetupM.Invoke(c, new object[] { false }); armed = true; FcCount(FcRearmed, 1); }
                FcL1Rearm(id, d, c, armed);   // FarCareerL1.cs: game days, demotion, carpool, go-to-work one-shot
                FcCount(FcReattached, 1);
                string line = "reattach sim=" + d.FullName + " why=" + FC.kAName[why] + " level=" + from + "->" + c.CurLevel.Level + " " + FC.Line(r) + " rearmed=" + armed;
                sFcBack[id] = line;
                FcLog(line);
            }
            catch (Exception e) { FcCount(FcErrors, 1); FcLog("reattach threw " + e.GetType().Name + ": " + e.Message); }
        }

        static void FcReset()
        {
            sFc.Clear(); sFcDesc.Clear(); sFcJob.Clear(); sFcSeenRefused.Clear(); sFcBack.Clear(); FcL1Reset();
            sFcPassH = -1; sFcSeenCount = -1; sFcDue = false; sFcLines = 0; sFcPick = 0;
        }

        // ---- adapter to the far-Sim stack (FX-1 surface + FS-16 table, PR #977 as imported); the only reads of it ----
        static Dictionary<ulong, SimDescription> FcFarSet() { return sFt4Desc; }
        static bool FcHeld(ulong id) { return sFt4Desc.ContainsKey(id); }
        static bool FcPlayer(SimDescription d) { return d == null || FxDescScope(d) != FarScope.Other || IsPlayerDesc(d); }   // unknown = household

        // ---- harness (reflect_call Ts3Fixes.Fixes.FarCareerCheck) ----
        static ulong sFcPick;
        static int sFcPickLevel;
        static long sFcPickFunds;

        // test tooling (Rodney 12-10): give one far NPC a job so a repro never goes hollow in a world with no employed far NPC. Refuses household,
        // selectable and unknown-scope Sims (FcPlayer); only a far (held, no Sim) human teen-or-above with a home and no occupation qualifies.
        static string sFcJobResult = "farcareer: job ok=False why=not run";
        static string FcGiveJob(string career)
        {
            try
            {
                if (!FcReflect()) return "farcareer: job ok=False why=reflection failed";
                Career c = null;
                if (career == "any" || career == "") { List<Career> all = Career.ValidRabbitHoleCareers(true); if (all != null && all.Count > 0) c = all[0]; }
                else
                {
                    OccupationNames on = (OccupationNames)Enum.Parse(typeof(OccupationNames), career == "ProSports" ? "ProfessionalSports" : career, true);
                    c = CareerManager.GetStaticOccupation(on) as Career;
                }
                if (c == null || c.Locations == null || c.Locations.Count == 0) return "farcareer: job ok=False why=no career or location for " + career;
                Dictionary<ulong, SimDescription> far = FcFarSet();
                if (far == null) return "farcareer: job ok=False why=no far set";
                foreach (KeyValuePair<ulong, SimDescription> kv in far)
                {
                    SimDescription d = kv.Value;
                    if (d == null || !d.IsValidDescription || d.IsDead || !d.IsHuman || !d.TeenOrAbove || d.CreatedSim != null || d.Occupation != null
                        || d.LotHome == null || d.Household == null || FcPlayer(d)) continue;   // never a household, selectable or unknown-scope Sim
                    bool ok = d.AcquireOccupation(new AcquireOccupationParameters(c.Guid, c.Locations[0], false, false));
                    return "farcareer: job ok=" + ok + " sim=" + d.FullName + " career=" + career + " has=" + (d.Occupation != null);
                }
                return "farcareer: job ok=False why=no eligible far NPC without a job (far=" + far.Count + ")";
            }
            catch (Exception e) { return "farcareer: job ok=False why=" + e.GetType().Name + ": " + e.Message; }
        }

        public static string FarCareerCheck(string what)
        {
            string r;
            try { r = FcCheck(what ?? ""); }
            catch (Exception e) { r = "error " + e.GetType().Name + ": " + e.Message; }
            DiagLine("farcareer check: " + r + " (" + what + ")");
            return r;
        }

        static string FcCheck(string what)
        {
            string[] w = what.Split(' ');
            string tail = " detached=" + sFcN[FcDetached] + " settles=" + sFcN[FcSettles] + " shifts=" + sFcN[FcShifts] + " pay=" + sFcN[FcPay]
                + " promotes=" + sFcN[FcPromotes] + " demotes=" + sFcN[FcDemotes] + " reattached=" + sFcN[FcReattached] + " rearmed=" + sFcN[FcRearmed]
                + " refusedPlayer=" + sFcN[FcRefPlayer] + " lost=" + sFcN[FcLost] + " must0=" + sFcN[FcMust0] + " errors=" + sFcN[FcErrors];
            if (w[0] == "state") return "farcareer: state on=" + FcOn() + " far=" + sFc.Count + tail;
            if (w[0] == "job") return sFcJobResult = FcGiveJob(w.Length > 1 ? w[1] : "any");   // run with reflect_call_async: AcquireOccupation can yield
            if (w[0] == "job-result") return sFcJobResult;
            if (w[0] == "pick")
            {
                sFcDue = true; FcTick();
                foreach (ulong id in sFc.Keys)
                {
                    SimDescription d = sFcDesc[id];
                    if (d.LotHome == null || d.Household == null || FcPlayer(d)) continue;   // test tooling: never a household, selectable or unknown-scope Sim
                    sFcPick = id; sFcPickLevel = sFcJob[id].CurLevel.Level; sFcPickFunds = d.Household.FamilyFunds;
                    return "farcareer: pick sim=" + d.FullName + " level=" + sFcPickLevel + " perf=" + sFc[id].Perf.ToString("0.0") + " funds=" + sFcPickFunds;
                }
                return "farcareer: no employed far NPC (detached far Sims with a job, a home and scope Other: 0, far=" + sFc.Count + ")";
            }
            FC.Rec rec;
            if (sFcPick == 0) return "farcareer: N/A, nothing picked (hollow)";
            if (w[0] == "age")
            {
                if (!sFc.TryGetValue(sFcPick, out rec)) return "farcareer: WRONG picked Sim is no longer far";
                int days = w.Length > 1 ? int.Parse(w[1]) : 4;
                rec.FromH -= days * 24.0;   // the stretch so far as if it began N days earlier: same closed form
                FC.Settle s = FcSettle(sFcPick, sFcDesc[sFcPick], sFcJob[sFcPick], FcNowH(), false);
                return "farcareer: aged sim=" + sFcDesc[sFcPick].FullName + " days=" + days + " shifts=" + s.Shifts + " paid=" + s.Pay + " " + FC.Line(rec);
            }
            if (w[0] == "golive")
            {
                if (!sFcDesc.ContainsKey(sFcPick)) return "farcareer: WRONG picked Sim is no longer far";
                CameraController.FocusOnLot(sFcDesc[sFcPick].LotHome.LotId, 20f, 45f, 0f);   // FS-16 rebuilds on approach
                return "farcareer: golive armed sim=" + sFcDesc[sFcPick].FullName;
            }
            if (w[0] == "back")
            {
                string line;
                if (!sFcBack.TryGetValue(sFcPick, out line)) return "farcareer: WRONG not reattached yet" + tail;
                SimDescription d = null;
                foreach (SimDescription x in Household.EverySimDescription()) if (x.SimDescriptionId == sFcPick) d = x;
                Career c = d == null ? null : d.Occupation as Career;
                bool ok = d != null && d.CreatedSim != null && c != null && c.CurLevel != null && c.CurLevel.Level >= 1
                    && Math.Abs(c.CurLevel.Level - sFcPickLevel) <= 3 && c.Performance >= -100f && c.Performance <= 100f
                    && d.Household != null && d.Household.FamilyFunds >= sFcPickFunds && line.EndsWith("rearmed=True") && sFcN[FcMust0] == 0 && sFcN[FcErrors] == 0;
                return "farcareer: back ok=" + ok + " " + line + " funds=" + sFcPickFunds + "->" + (d != null && d.Household != null ? d.Household.FamilyFunds : -1) + tail;
            }
            if (w[0] == "household")
            {
                int n = 0, hit = 0;
                if (Household.ActiveHousehold != null)
                    foreach (SimDescription x in Household.ActiveHousehold.AllSimDescriptions) { n++; if (sFc.ContainsKey(x.SimDescriptionId) || sFcBack.ContainsKey(x.SimDescriptionId)) hit++; }
                return "farcareer: household untouched=" + (hit == 0 && sFcN[FcMust0] == 0) + " members=" + n + " touched=" + hit + " must0=" + sFcN[FcMust0];
            }
            return "farcareer: unknown mode";
        }
    }
}
