#if VENUE_GATE_SKETCH
// R12 sketch (branch redemptor/venue-gate-1216, local): [not compiled]. Kept out of the build until the branch is rebased onto
// integration/clouding-1216-main, where VnRun / VnImmediate (docs/1016 sec. 9) and VnRunGate live, and until the Lenovo's fact
// answers (F1-F6 of the R12 request) confirm the RunTest signature and that it reaches no yield of its own. Then: drop the #if,
// wire ApplyVenueGateTuned() into Fixes.ApplyTuned next to ApplyVnInst(), remove the refusals from VnQueue.InsertHook (they move
// to VgInsert below) and point VnRun.RunningHook at VgRun.
using System;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.ActorSystems;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Interactions;
using Sims3.SimIFace;

namespace Ts3Fixes
{
    // The clouding venue gate without a frame of ours under Run (docs/1016, docs/370 section proposed):
    //   insert  VnQueue.InsertHook (H2, existing): VgInsert refuses an NPC before EA's insert (no path to a yield on that branch;
    //           the pass branch ends in InsertOrig, which can reach a yield only through a virtual Test override [audit row])
    //   test    VnTestGate on InteractionQueue.RunTest (new, the pick): VgTest refuses or far-takes an NPC's head interaction; EA's
    //           failed-test path runs (OnValidInteractionFailed > DeQueue(false) > the failure callback), autonomyfailblock marks the
    //           target for an autonomous one. Returns before EA's RunTest body on every refusal; the pass branch is
    //           `return TestOrig(q, ii)` as its last statement, so nothing of ours runs after EA's body (stack map: nothing skipped)
    //   run     VnRun on PushRunningInteraction / VnImmediate on get_StandardEntryCalled (no path to a yield, audit rows): never
    //           refuse; VgRun pages in and flushes what reached Run anyway (posture transitions, immediate and nested runs)
    //   fallback VnRunGate on RunInteractionWithoutCleanup: today's RunHook with its waits; installed only with
    //           kCloudedVenueRunGate (default false), so it ships off
    // Household / selected / unknown-scope Sims, NPCs in a household plan (HhLinkedNpc), a household target and a player's click are
    // never refused (VenueGateCore.HouseholdScope; IsPlayerSim, never HouseholdExempt: a refusal is a cut, HouseholdToo never lifts it).
    // No wait here: TgHold and SpiWaitLoaded sleep. An Unloading landing pages in (no hold); the household edge wait stays in the
    // route hook (SpiRouteHook) only. Counters 6xxx: proposed numbers, reserved by the laptops (registry.ts), not here.
    public static partial class Fixes
    {
        const int kVgRefuse = 0, kVgTake = 1, kVgPageIn = 2, kVgLoop = 3, kVgHh = 4, kVgErr = 5;   // + kVgBase (to reserve)
        const int kVgBase = 0;   // placeholder: registry.ts reserve fixes 6
        static readonly VenueGateCore.Facts sVgF = new VenueGateCore.Facts();
        static readonly VenueGateCore.RefuseMemo sVgMemo = new VenueGateCore.RefuseMemo();
        static int sVgLines;

        static void ApplyVenueGateTuned()
        {
            if (!Instantiator.kCloudedVenues) return;   // same switch as every venue hook (ApplyVnInst)
            // F1: signature to confirm (Lenovo). Expected: private bool InteractionQueue.RunTest(InteractionInstance)
            TunedLog("kCloudedVenues", Patch(typeof(InteractionQueue), "RunTest", new Type[] { typeof(InteractionInstance) }, typeof(VnTestGate), "TestHook", "TestOrig"), "InteractionQueue.RunTest");
            if (Instantiator.kCloudedVenueRunGate)   // fallback, default false: frames under Run again (docs/1016)
                TunedLog("kCloudedVenueRunGate", Patch(typeof(InteractionInstance), "RunInteractionWithoutCleanup", Type.EmptyTypes, typeof(VnRunGate), "RunHook", "RunOrig"), "InteractionInstance.RunInteractionWithoutCleanup");
        }

        // fills sVgF for one stage; field reads and the existing predicates only, nothing that sleeps
        static int VgDecide(InteractionInstance ii, Lot vl, int stage, bool noTest, out int why)
        {
            VenueGateCore.Facts f = sVgF;
            f.Clear();
            why = VenueGateCore.kWhyNone;
            if (vl == null || ii == null) return VenueGateCore.kPass;
            f.On = VnOn(); f.Stage = stage; f.NoTestStage = noTest;
            if (!f.On || CbCount() <= 0 && !FpoFrozen(vl.LotId)) return VenueGateCore.kPass;   // cheap out: nothing clouded or frozen
            Sim a = ii.InstanceActor as Sim;
            f.Player = IsPlayerSim(a);
            f.Frozen = FpoOn() && FpoFrozen(vl.LotId);
            f.Loading = SpiOn() && SpiPipeline(vl.LotId) && SpiLoading(vl.LotId);
            f.FarLanding = !f.Player && UhOn() && TpGateCore.FarScope(true, false, a.LotCurrent == vl) && TgState(vl) == TpGateCore.kClouded && TownieUnseen(a, null);
            if (!f.Frozen && !f.Loading && !f.FarLanding) return VenueGateCore.kPass;
            Sim ts = ii.Target as Sim;
            f.TargetPlayer = ts != null && IsPlayerSim(ts);
            f.UserDirected = ii.GetPriority().Level >= InteractionPriorityLevel.UserDirected;   // F5: field / getter to confirm
            f.Linked = !f.Player && HhLinkedNpc(a, ii);
            f.RefusedBefore = f.Player ? 0 : sVgMemo.Count(a.SimDescription.SimDescriptionId, vl.LotId, VgNowMin());
            return VenueGateCore.Decide(f, out why);
        }
        static int VgNowMin() { return (int)SimClock.ElapsedTime(TimeUnit.Minutes); }

        // true = refused (or taken): the caller returns false before EA's body
        static bool VgGate(InteractionInstance ii, int stage)
        {
            int why, act;
            Lot vl = VnLotOf(ii.Target);
            act = VgDecide(ii, vl, stage, false, out why);
            Sim a = ii.InstanceActor as Sim;
            if (why == VenueGateCore.kWhyHousehold) PatchCounters()[kVgBase + kVgHh]++;
            if (act == VenueGateCore.kPass || act == VenueGateCore.kPageIn)
            {
                if (act == VenueGateCore.kPageIn) PatchCounters()[kVgBase + (why == VenueGateCore.kWhyLoop ? kVgLoop : kVgPageIn)]++;
                if (vl != null && a != null && !IsPlayerSim(a) && stage == VenueGateCore.kStageTest) sVgMemo.Done(a.SimDescription.SimDescriptionId, vl.LotId);
                return false;   // the run stage (VgRun) pages in and flushes
            }
            if (act == VenueGateCore.kFarTake)
            {
                // TgFarTake: EA cancel + SetObjectToReset + fade, returns at once (ledger I-710-2); no hold, no sleep
                if (!TgFarTake(a, vl, vl.EntryPoint(), "test " + ii.GetType().Name)) return false;
                PatchCounters()[kVgBase + kVgTake]++;
            }
            else
            {
                sVgMemo.Add(a.SimDescription.SimDescriptionId, vl.LotId, VgNowMin());
                PatchCounters()[kVgBase + kVgRefuse]++;
                if (act == VenueGateCore.kRefuse && why == VenueGateCore.kWhyFrozen) PatchCounters()[kFpo + (stage == VenueGateCore.kStageTest ? 7 : 6)]++;   // FpoGate's counters kept
                if (act == VenueGateCore.kRefuse && why == VenueGateCore.kWhyLoading) PatchCounters()[6024]++;   // Spi's refusal counter kept
            }
            if (sVgLines++ < 64) DiagLine(VenueGateCore.Line(stage, act, why, RcSimName(a), a.ObjectId.Value, vl.LotId, ii.GetType().Name));
            return true;
        }

        // H2: VnQueue.InsertHook calls this in place of FpoGate(.., false) + SpiQueueHook's refusal (the ETA want of a household
        // Sim stays in SpiQueueHook, which then never refuses)
        static bool VgInsert(InteractionInstance entry) { return VgGate(entry, VenueGateCore.kStageInsert); }

        // run stage, from VnRun.RunningHook / VnImmediate.EnteredHook (no path to a yield): what reached Run pages in, as the lever does
        static void VgRun(InteractionInstance ii)
        {
            Lot vl = VnLotOf(ii.Target);
            Sim a = ii.InstanceActor as Sim;
            VnCost(1);
            FpoDirtyRun(vl, a);
            RcSliceFlushLot(vl, "run");   // ends a freeze (FpoFCancel) or a re-cloud slice of that lot: the vanilla path
            VnDestOf(vl, "run ", ii, a);
        }

        public class VnTestGate
        {
            public bool TestHook(InteractionInstance ii)
            {
                try { if (ii != null && VgGate(ii, VenueGateCore.kStageTest)) return false; } catch (ResetException) { throw; } catch (Exception) { PatchCounters()[kVgBase + kVgErr]++; }
                return TestOrig(ii);   // last statement; nothing after EA's body
            }
            public bool TestOrig(InteractionInstance ii) { return false; } // receives InteractionQueue.RunTest(ii)
        }

        // fallback, off (kCloudedVenueRunGate): the base's VnRunGate stays as it is in integration/clouding-1216-main; this stub only
        // marks where it is installed. Never on together with VnTestGate in a shipped tuning (the Lenovo's arms set one or the other).
        public static void VgReset() { sVgMemo.Clear(); sVgLines = 0; }   // CbWorldQuit
    }
}
#endif
