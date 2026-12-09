using System;
using System.Collections;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Utilities;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // docs/399 S1 (Rodney 12-09 22:40 PHT, every recommended option): the lot of a re-cloud page-out is FROZEN from the start of the
    // op (before the census) to the end of the sliced drop.
    //   Switch kCloudedFrozenPageOut (default off, needs kCloudedRecloud; off = today's path, byte for byte).
    //   - Alarm hold: the lot's AlarmManager is not simulated (Hook A, FhAlarmHook.SimHook, before the farhold switch gate; the
    //     household exemption FarLotExempt is re-read on every call). Nothing is removed. At the end (cancel or drop done) each timer
    //     of the manager moves by the frozen time (UpdateAlarmTime), so the time left equals the one at the freeze. The carried
    //     alarms count from the freeze clock (RcLot.OutT = freeze ticks, docs/399 sec. 4 tFreeze).
    //   - New interactions: an NPC insert / run on an object of the frozen lot is refused (VnQueue.InsertHook / VnInst.RunHook, as a
    //     Loading lot's, docs/384 sec. 2.3); a household, selected or unknown-scope Sim keeps the vanilla insert: the drop flushes first
    //     (today's sec. 114 rule) and the lot waits. IsPlayerSim is the exemption (a refusal is a cut: never lifted by HouseholdToo).
    //   - Census after the freeze: RcOut is wrapped, the freeze starts before its first census read.
    //   - End check: the census id set must be gone from the lot after the drop and nothing else may be left on it (FrozenPageOutCore.EndCheck).
    //   - Freeze cap 30 s (drop slices only in S1: the F steps are one sim step until S2), checked by RcSliceStep: flush.
    // S2 (docs/399 sec. 12): the F steps run in RcStep slices of 10 ms (RcOutIter yields between F steps; one body, the one-call op drives
    // it to its end), so the freeze covers them. The freeze is cancelled (lot stays live, vanilla path) when a household, selected or
    // unknown-scope Sim arrives (FarLotExempt re-read before every step, or its insert / run on a lot object), a save starts, the
    // switch goes off or the 30 s cap runs out. Global timers of the lot's objects are held (pushed out by one sim day, brought back by
    // the hold or by the hold plus the frozen time on a cancel), Lot.UpdateReactions is skipped through FoLotHook (kFarObjLight patches
    // it), HpCloudedNpc answers yes for the spawn gate from the freeze. A census that moved while F waited refuses the op (retry).
    // Limits (docs/399 sec. 10): no reset step (S3), no dirty / clean path (S5): every lot logs path=dirty; Global timers are held in F
    // only (AcCapture takes them at the end of F, the drop destroys their objects). One lot at a time (sRcSlice / sRcJob are single).
    // Counters [6125-6136] S1, [6137-6144] S2 (fixes-6125): started, done, cancelled in F (refused / error), flushed in D by a household-scope reader or a
    // page-in, flushed by save / quit / travel, flushed by the cap, NPC inserts refused, NPC runs refused, alarm managers skipped
    // (Hook A), timers shifted, end-check FAIL, end-check ok. S2 [6137-6144]: F steps run, F cancelled by an arrival / save / cap,
    // F refused by a moved census, Global timers held, Global timers brought back, reactions skipped, spawn-gate answers yes only for
    // the freeze (HpCloudedNpc), sliced F ops started.
    public static partial class Fixes
    {
        const int kFpo = 6125;
        static ulong sFpoId;
        static long sFpoTicks, sFpoUs;
        static int sFpoLines;

        static bool FpoOn() { return Instantiator.kCloudedFrozenPageOut && RecloudOn(); }
        static bool FpoFrozen(ulong id) { return sFpoId != 0 && sFpoId == id; }
        static void FpoReset() { sFpoId = 0; sFpoIt = null; sFpoRunning = false; sFpoCancelWhy = null; sFpoHeld.Clear(); sFpoHeldState = 0; }   // world reset / quit: the world ends, no shift needed

        // S2 state: the F iterator of the one frozen op in F (RcOutIter), its answer cell, the hold of the Global timers
        static IEnumerator<bool> sFpoIt; static string[] sFpoAns; static ulong sFpoItId; static bool sFpoRunning; static string sFpoCancelWhy;
        static readonly List<object> sFpoHeld = new List<object>(); static int sFpoHeldState;   // 0 none, 1 held (+kGlobalHoldTicks), 2 released for the drop
        // the NPC readers (spawn gate): clouded, or frozen (F and D); household readers keep HpClouded
        static bool HpCloudedNpc(ulong id)
        {
            if (!Instantiator.kCloudedFrozenPageOut) return HpClouded(id);   // switch OFF: exactly the old reader
            bool cl = HpClouded(id), fr = FpoFrozen(id);
            if (fr && !cl) PatchCounters()[kFpo + 18]++;
            return FrozenPageOutCore.NpcClouded(cl, fr);
        }
        // FoLotHook.ReactHook: true = skip this lot's broadcasters now
        static bool FpoReactSkip(Lot lot)
        {
            if (sFpoId == 0 || lot == null || sFpoId != lot.LotId || FarLotExempt(lot)) return false;
            PatchCounters()[kFpo + 17]++;
            return true;
        }

        // RcOut's wrapper: the freeze starts here, before the first census read (docs/399 sec. 5 step 1)
        static string RcOut(ulong id, bool sliced)
        {
            bool frozen = FpoBegin(id);
            if (frozen && sliced)   // S2: RcOutIter drives in RcStep slices; null = F goes on or the drop was started (as RcOutBody's sliced answer)
            {
                sFpoAns = new string[1]; sFpoIt = RcOutIter(id, true, sFpoAns, true); sFpoItId = id; sFpoCancelWhy = null;
                PatchCounters()[kFpo + 19]++;
                return FpoFDrive();
            }
            string r;
            try { r = RcOutBody(id, sliced); }
            catch (Exception) { if (frozen) FpoCancel(id, "error"); throw; }
            // sliced and written: the freeze goes on to the end of the drop. Anything else that returns with the freeze still on
            // (a refusal, a native fault, an abort) never started the drop: cancel (the lot stays live)
            if (frozen && FpoFrozen(id) && sRcSlice == null) FpoCancel(id, r == null ? "none" : r.Length > 90 ? r.Substring(0, 90) : r);
            return r;
        }

        static bool FpoBegin(ulong id)
        {
            if (!FpoOn() || sFpoId != 0) return false;
            int[] c = PatchCounters();
            if (!sFhIn) { if (sFpoLines++ < 4) DiagLine("recloud: frozen lot=0x" + id.ToString("X16") + " not frozen: alarm Hook A is not patched"); return false; }
            Lot lot = LotManager.GetLot(id);
            if (lot == null || FarLotExempt(lot)) return false;   // household / selected / unknown scope or no lot: RcOut's own gates answer
            sFpoId = id; sFpoTicks = SimClock.CurrentTicks; sFpoUs = CbNowUs();
            c[kFpo]++;
            DiagLine(FrozenPageOutCore.PathLine(id));
            return true;
        }

        // the lot goes back to the game: timers moved by the frozen time, freeze off
        static void FpoRelease(ulong id) { FpoRelease(id, false); }
        static void FpoRelease(ulong id, bool dropped)
        {
            if (!FpoFrozen(id)) return;
            long dt = FrozenPageOutCore.ShiftTicks(SimClock.CurrentTicks, sFpoTicks);
            sFpoId = 0;
            FpoGlobalEnd(dt, dropped);
            if (dt <= 0) return;
            try
            {
                Lot lot = LotManager.GetLot(id);
                if (lot == null || lot.HasBeenDestroyed || lot.AlarmManager == null || !AcReflect()) return;
                IDictionary timers = sCxTimers.GetValue(lot.AlarmManager) as IDictionary;
                if (timers == null) return;
                List<object> handles = new List<object>();
                foreach (DictionaryEntry e in timers)
                {
                    IList ts = e.Value as IList;
                    if (ts == null) continue;
                    foreach (object t in ts) if (((byte)sCxData.GetValue(t) & 0x20) == 0) { handles.Add(e.Key); break; }   // 0x20 = cleared
                }
                float minutes = SimClock.ConvertFromTicks(dt, TimeUnit.Minutes);
                foreach (object h in handles) lot.AlarmManager.UpdateAlarmTime((AlarmHandle)h, minutes, TimeUnit.Minutes);
                PatchCounters()[kFpo + 9] += handles.Count;
            }
            catch (Exception x) { DiagLine("recloud: frozen lot=0x" + id.ToString("X16") + " timer shift threw " + x.GetType().Name); }
        }

        // F cancel (before the row is written): the lot stays live
        static void FpoCancel(ulong id, string why)
        {
            if (!FpoFrozen(id)) return;
            double ms = (CbNowUs() - sFpoUs) / 1000.0;
            FpoRelease(id);
            PatchCounters()[kFpo + 2]++;
            DiagLine(FrozenPageOutCore.EndLine(true, id, "pre-write", ms, 0, why));
        }

        // RcSliceEnd: the drop is over (last slice or a flush): the end check, the end line, the release. True = the end check failed
        static bool FpoEnd(RcSlice s, int left)
        {
            ulong id = s.Id;
            if (!FpoFrozen(id)) return false;
            int[] c = PatchCounters();
            List<ulong> census = new List<ulong>(s.Vector); census.AddRange(s.NativeOnly);
            List<ulong> remain = new List<ulong>();
            uint lo = Lo(id), hi = Hi(id);
            for (int i = 0; i < left; i++) remain.Add(CloudedIc.LotObject(lo, hi, i));
            FrozenPageOutCore.EndResult er = FrozenPageOutCore.EndCheck(id, census, remain);
            foreach (string l in er.Lines) DiagLine(l);
            c[kFpo + (er.Ok ? 11 : 10)]++;
            double ms = (CbNowUs() - sFpoUs) / 1000.0;
            string why = s.Cancel == null ? null : s.Cancel == "run" || s.Cancel == "queue" ? "household" : s.Cancel;
            FpoRelease(id, true);
            if (why == null) c[kFpo + 1]++;
            else c[kFpo + (why == "household" || why.StartsWith("pagein") ? 3 : why == "frozen-timeout" ? 5 : 4)]++;
            DiagLine(FrozenPageOutCore.EndLine(why != null, id, "drop", ms, s.MaxSliceUs / 1000.0, why));
            return !er.Ok;
        }

        // RcSliceStep, before a slice: flush the rest of the drop when the cap ran out or the lot became household scope
        static string FpoDropGate(RcSlice s)
        {
            if (!FpoFrozen(s.Id)) return null;
            if (FrozenPageOutCore.TimedOut(sFpoUs, CbNowUs())) return "frozen-timeout";
            if (FarLotExempt(s.Lot)) return "household";
            return null;
        }

        // VnQueue.InsertHook / VnInst.RunHook: true = refuse (an NPC on a frozen lot). The household-scope reader falls through to the flush.
        static bool FpoGate(Lot vl, Sim actor, bool run)
        {
            if (vl == null || !FpoFrozen(vl.LotId)) return false;
            if (FrozenPageOutCore.InsertAct(FpoOn(), true, IsPlayerSim(actor)) != FrozenPageOutCore.kActRefuse) return false;
            PatchCounters()[kFpo + (run ? 7 : 6)]++;
            if (sFpoLines++ < 16) DiagLine("recloud: frozen refuse lot=0x" + vl.LotId.ToString("X16") + " " + (run ? "run" : "queue"));
            return true;
        }

        // FhAlarmHook.SimHook: true = do not simulate this manager now (the frozen lot's)
        static bool FpoSkip(object am)
        {
            try
            {
                ulong id = (ulong)sFhLotId.GetValue(am);
                if (!FpoFrozen(id)) return false;
                bool skip = FrozenPageOutCore.SkipManager(true, true, FarLotExempt(LotManager.GetLot(id)));
                if (skip) PatchCounters()[kFpo + 8]++;
                return skip;
            }
            catch (Exception) { return false; }
        }

        // ---- S2: F stepping, cancel, Global timers ----

        // one RcStep call of the F steps: null = F goes on (or the drop was started), else the op's answer
        static string FpoFDrive()
        {
            ulong id = sFpoItId; int[] c = PatchCounters(); string why; int steps, run;
            sFpoRunning = true;
            try { run = FrozenPageOutCore.Drive(sFpoIt, FrozenPageOutCore.kFBudgetUs, delegate { return CbNowUs(); }, FpoFCancelWhy, out why, out steps); }
            catch (Exception) { sFpoRunning = false; FpoFClear(); FpoCancel(id, "error"); throw; }
            sFpoRunning = false;
            c[kFpo + 12] += steps;
            string late = sFpoCancelWhy; sFpoCancelWhy = null;   // a reader asked for the cancel while a step ran: the step finished first
            if (run == FrozenPageOutCore.kRunMore) return null;
            if (run == FrozenPageOutCore.kRunCancel || (late != null && sRcSlice == null))
            {
                why = why ?? late;
                FpoFClear(); FpoCancel(id, why); c[kFpo + 13]++;
                return "recloud: REFUSED frozen lot cancelled (" + why + ")";
            }
            string r = sFpoAns[0];
            FpoFClear();
            if (late != null && sRcSlice != null) { c[kFpo + 13]++; RcSliceFlush(id, late); return null; }   // the row was written in that step: today's flush path
            if (sRcSlice == null) FpoCancel(id, r == null ? "none" : r.Length > 90 ? r.Substring(0, 90) : r);   // refused before the row: the lot stays live
            return r;
        }

        static void FpoFClear() { sFpoIt = null; sFpoAns = null; sFpoItId = 0; }

        // read before every F step: why the freeze must end now (null = go on)
        static string FpoFCancelWhy()
        {
            if (sFpoCancelWhy != null) return sFpoCancelWhy;
            Lot lot = LotManager.GetLot(sFpoItId);
            if (lot == null || lot.HasBeenDestroyed) return "lot-gone";
            if (FarLotExempt(lot)) return "household";   // household, selected or unknown scope arrived: the vanilla path, the lot waits
            if (sRcSaving || SaveInProgress()) return "save";   // decision 3: cancel, restart after the save
            if (!RecloudOn() || !FpoOn()) return "off";
            if (FrozenPageOutCore.TimedOut(sFpoUs, CbNowUs())) return "frozen-timeout";
            return null;
        }

        // a reader of the lot (a household Sim's insert / run, save, quit, travel) while F waits: the freeze ends, the lot stays live
        static void FpoFCancel(ulong id, string why)
        {
            if (sFpoIt == null || sFpoItId != id) return;
            if (sFpoRunning) { sFpoCancelWhy = why == "run" || why == "queue" ? "household" : why; return; }
            string w = why == "run" || why == "queue" ? "household" : why;
            FpoFClear(); FpoCancel(id, w); PatchCounters()[kFpo + 13]++;
            sRcJob = null; sRcJobAnswer = "recloud: REFUSED frozen lot cancelled (" + w + ")"; sRcRouteCancel.Clear(); sRcRouteFaded.Clear();
            RcStage("done");
        }

        // F step 3: the Global timers of the lot's objects are pushed out by kGlobalHoldTicks (UpdateAlarmTime adds to the due, verified in
        // AlarmManager.UpdateAlarmTime) so none fires while the lot waits; owner-less timers and Sims' stay
        static void FpoGlobalHold(List<ulong> vector)
        {
            if (!FpoFrozen(sFpoItId) || sFpoHeldState != 0 || AlarmManager.Global == null || !AcReflect()) return;
            try
            {
                Dictionary<ulong, bool> set = new Dictionary<ulong, bool>();
                foreach (ulong o in vector) set[o] = true;
                IDictionary timers = sCxTimers.GetValue(AlarmManager.Global) as IDictionary;
                if (timers == null) return;
                foreach (DictionaryEntry e in timers)
                {
                    IList ts = e.Value as IList;
                    if (ts == null) continue;
                    foreach (object t in ts)
                    {
                        GameObject owner = sCxOwner.GetValue(t) as GameObject;
                        if (owner == null || owner is Sim || ((byte)sCxData.GetValue(t) & 0x20) != 0 || !set.ContainsKey(owner.ObjectId.Value)) continue;
                        sFpoHeld.Add(e.Key); break;
                    }
                }
                if (sFpoHeld.Count == 0) return;
                float minutes = SimClock.ConvertFromTicks(FrozenPageOutCore.kGlobalHoldTicks, TimeUnit.Minutes);
                foreach (object h in sFpoHeld) AlarmManager.Global.UpdateAlarmTime((AlarmHandle)h, minutes, TimeUnit.Minutes);
                sFpoHeldState = 1;
                PatchCounters()[kFpo + 15] += sFpoHeld.Count;
            }
            catch (Exception x) { DiagLine("recloud: frozen lot=0x" + sFpoItId.ToString("X16") + " global hold threw " + x.GetType().Name); }
        }

        static void FpoGlobalShift(long ticks)
        {
            if (ticks == 0 || AlarmManager.Global == null) return;
            float minutes = SimClock.ConvertFromTicks(ticks, TimeUnit.Minutes);
            foreach (object h in sFpoHeld) AlarmManager.Global.UpdateAlarmTime((AlarmHandle)h, minutes, TimeUnit.Minutes);   // a handle the drop destroyed is a no-op
        }

        // end of F going on to the drop: the hold is lifted before AcCapture (it counts the time left from the freeze clock, not the pushed due)
        static void FpoGlobalRelease(ulong id, bool toDrop)
        {
            if (sFpoHeldState != 1 || !FpoFrozen(id)) return;
            try { FpoGlobalShift(FrozenPageOutCore.GlobalRelease(0, FrozenPageOutCore.kGlobalHoldTicks, toDrop)); sFpoHeldState = 2; PatchCounters()[kFpo + 16] += sFpoHeld.Count; }
            catch (Exception x) { DiagLine("recloud: frozen lot=0x" + id.ToString("X16") + " global release threw " + x.GetType().Name); sFpoHeldState = 2; }
        }

        // FpoRelease: a cancel gives the Global timers hold-plus-frozen-time back (state 1) or the frozen time (state 2); the end of the drop only forgets them
        static void FpoGlobalEnd(long dt, bool dropped)
        {
            try
            {
                if (sFpoHeldState == 1 && !dropped) { FpoGlobalShift(FrozenPageOutCore.GlobalRelease(dt, FrozenPageOutCore.kGlobalHoldTicks, false)); PatchCounters()[kFpo + 16] += sFpoHeld.Count; }
                else if (sFpoHeldState == 1) FpoGlobalShift(-FrozenPageOutCore.kGlobalHoldTicks);   // a drop that ended with the hold still on: never leave a timer pushed out
                else if (sFpoHeldState == 2 && !dropped) FpoGlobalShift(dt);
            }
            catch (Exception x) { DiagLine("recloud: frozen global end threw " + x.GetType().Name); }
            sFpoHeld.Clear(); sFpoHeldState = 0;
        }
    }
}
