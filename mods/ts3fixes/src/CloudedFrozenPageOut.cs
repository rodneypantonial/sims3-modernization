using System;
using System.Collections;
using System.Collections.Generic;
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
    // S1 limits (docs/399 sec. 10): F steps are still one sim step (S2 slices them), Global timers of lot objects are not held (nothing
    // ticks inside one step; S2), Lot.UpdateReactions is not skipped (O6: FarObj and WakePark already patch it), no reset step (S3),
    // no dirty / clean path (S5): every lot logs path=dirty. One lot at a time (sRcSlice / sRcJob are single).
    // Counters [6113-6124] (fixes-6113): started, done, cancelled in F (refused / error), flushed in D by a household-scope reader or a
    // page-in, flushed by save / quit / travel, flushed by the cap, NPC inserts refused, NPC runs refused, alarm managers skipped
    // (Hook A), timers shifted, end-check FAIL, end-check ok.
    public static partial class Fixes
    {
        const int kFpo = 6113;
        static ulong sFpoId;
        static long sFpoTicks, sFpoUs;
        static int sFpoLines;

        static bool FpoOn() { return Instantiator.kCloudedFrozenPageOut && RecloudOn(); }
        static bool FpoFrozen(ulong id) { return sFpoId != 0 && sFpoId == id; }
        static void FpoReset() { sFpoId = 0; }   // world reset / quit: the world ends, no shift needed

        // RcOut's wrapper: the freeze starts here, before the first census read (docs/399 sec. 5 step 1)
        static string RcOut(ulong id, bool sliced)
        {
            bool frozen = FpoBegin(id);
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
        static void FpoRelease(ulong id)
        {
            if (!FpoFrozen(id)) return;
            long dt = FrozenPageOutCore.ShiftTicks(SimClock.CurrentTicks, sFpoTicks);
            sFpoId = 0;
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
            FpoRelease(id);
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
    }
}
