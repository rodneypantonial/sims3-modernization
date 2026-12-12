// node tools/harness/gate-check.ts --run-mutants mods/ts3fixes/src/CloudedTravelHold.cs --check "node tools/selftest/travelhold/run.ts"
// mutant: ["the switch is not read", "sThIn && Instantiator.kCloudedTravelHold", "sThIn"]
// mutant: ["a trip leaves with a lot out", "if (!ThWait(\"travel\")) return false;", "ThWait(\"travel\");"]
// mutant: ["a cancelled trip leaves re-clouding frozen", "if (!go) SaveThaw();", ""]
// mutant: ["a refused town move goes on", "if (!cancel || saved)", "if (true)"]
// mutant: ["the town move stays requested", "GameStates.WorldMoveRequested = false;", ""]
// mutant: ["attempts of one hold count as separate saves", "sCarryRedo = true;", ""]
// mutant: ["the dry run can commit", "return kThDry;", "return 0;"]
// mutant: ["the trip home is dropped", "ThHold(\"travel home\");", "if (!ThHold(\"travel home\")) return;"]
using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.UI;
using Sims3.Gameplay.Visa;
using Sims3.SimIFace;
using Sims3.UI;
using Sims3.UI.Hud;

namespace Ts3Fixes
{
    // docs/handoff/travel-save-hold-1213.md, kCloudedTravelHold: EA ignores a refused travel save, so the lots come in BEFORE the trip starts,
    // in the live game (no loading screen, travel state not set). The hold runs the normal save barrier without EA's write.
    // - trip out (vacation, university, future): TravelUtil.FinalBoardingCall; a stuck lot = false = EA's own cancel (message, refund)
    // - town move: its save becomes refusable (SbRun), MovingWorldUtil.TriggerTravelToOtherWorld then cancels the move
    // - trip home, edit another town: no way back for EA; held while lots come in, then the travel save's own rules as before
    public static partial class Fixes
    {
        const uint kThDry = 0xFFFFFFFE;   // the dry run's result: not 0, so nothing is committed
        static bool sThIn, sThBusy, sThOk, sThMoveCancel;
        static ObjectGuid sThTask = ObjectGuid.InvalidObjectGuid, sThHome = ObjectGuid.InvalidObjectGuid;

        static bool ThOn() { return sThIn && Instantiator.kCloudedTravelHold && !sSgOff && CbLive(); }

        static void ThInstall()   // always: the tuning is not read yet here, ThOn asks it at the call
        {
            bool ok = sCbSaveHooked;
            ok = ok && Patch(typeof(TravelUtil), "FinalBoardingCall", new Type[] { typeof(Household), typeof(List<Sim>), typeof(WorldName), typeof(bool) }, typeof(ThHooks), "BoardHook", "BoardOrig");
            ok = ok && Patch(typeof(MovingWorldUtil), "TriggerTravelToOtherWorld", new Type[] { typeof(Sim), typeof(IMovingWorldsModel), typeof(bool) }, typeof(ThHooks), "MoveHook", "MoveOrig");
            ok = ok && Patch(typeof(GameStates), "ReturnFromVacationWorld", Type.EmptyTypes, typeof(ThHooks), "HomeHook", "HomeOrig");
            ok = ok && Patch(typeof(GameStates), "EditOtherTownSwitchWorlds", Type.EmptyTypes, typeof(ThHooks), "EditHook", "EditOrig");
            sThIn = ok;   // all or nothing: a hook without the others passes through
            ThLog(ok ? "hooks in" : "SKIP, a hook did not go in: travel saves keep the 30 s retry");
        }

        static void ThLog(string s) { s = "travel-hold: " + s; ShortcutLog(s); DiagLine(s); }
        static void ThReset() { sThBusy = sThOk = sThMoveCancel = false; sThTask = sThHome = ObjectGuid.InvalidObjectGuid; }

        // nothing out, short, unchecked or half done: the trip starts as in vanilla
        static bool ThWork()
        {
            return SgOut().Count > 0 || sSgShort.Count > 0 || sCbChecks.Count > 0 || sFpoIt != null || sRcSlice != null || sSpiFlight != 0 || sSpiLoading.Count > 0;
        }

        static int ThLeft() { try { return SgOut().Count + sSgShort.Count; } catch (Exception) { return -1; } }

        // one normal save up to EA's write; false = the save would have been refused for a lot
        static bool ThAttempt()
        {
            int token = SaveGate.Enter(System.Environment.TickCount), carried;
            sCarryRedo = true;   // nothing carried, and the whole hold is one save for "asked before"
            try { return SbRunOnce(false, CloudedSaveGuardCore.kHold, delegate { return kThDry; }, out carried) != 11; }
            finally { sCarryRedo = false; SaveGate.Leave(token); }
        }

        // Needs a task that can yield. True = every lot is in (or the player was asked before), false = no progress any more.
        static bool ThHold(string why)
        {
            if (!ThOn() || !ThWork()) return true;
            int t0 = System.Environment.TickCount, n = 0, step;
            CloudedTravelHoldCore core = new CloudedTravelHoldCore();
            int first = ThLeft();
            ThLog("hold " + why + " left=" + first);
            sSgSave++;
            do
            {
                while (SbBusy()) Simulator.Sleep(0);   // another save; SaveGate frees a dead one after 60 s
                if (n > 0) { long w0 = CbNowUs(); while (CbNowUs() - w0 < 1000000) Simulator.Sleep(0); }   // a short lot's attempt is instant
                bool ok = ThAttempt();
                n++;
                int left = ThLeft();
                step = core.Step(ok, left);
                ThLog(why + " try=" + n + " ok=" + (ok ? 1 : 0) + " left=" + left + " ms=" + unchecked(System.Environment.TickCount - t0));
            } while (step == CloudedTravelHoldCore.kAgain);
            ThLog((step == CloudedTravelHoldCore.kGo ? "go " : "STUCK ") + why + " tries=" + n + " ms=" + unchecked(System.Environment.TickCount - t0));
            return step == CloudedTravelHoldCore.kGo;
        }

        static void ThTask()
        {
            try { sThOk = ThHold("travel"); }
            finally { sThBusy = false; }
        }

        // The hold runs in a task of its own: a reset Sim must not end it half way. The Sim waits in frames, the game runs on.
        static bool ThWait(string why)
        {
            if (!ThWork()) return true;
            if (!Simulator.CheckYieldingContext(false)) { ThLog(why + ": caller cannot wait, not held"); return true; }
            if (!sThBusy || Simulator.GetProxy(sThTask) == null)
            {
                sThBusy = true; sThOk = false;
                sThTask = Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(ThTask));
            }
            while (sThBusy && Simulator.GetProxy(sThTask) != null) Simulator.Sleep(0);
            return sThOk;   // a hold that died counts as stuck: cancelled, nothing written
        }

        static void ThHomeTask()
        {
            ThHold("travel home");
            if (GameStates.IsGameShuttingDown) return;
            SaveFreeze("travel home");
            ThHooks.HomeOrig();
        }

        static class ThHooks
        {
            public static bool BoardHook(Household household, List<Sim> sims, WorldName world, bool move)
            {
                if (move || !ThOn()) return BoardOrig(household, sims, world, move);   // the town move was saved and judged before
                if (!ThWait("travel")) return false;
                SaveFreeze("travel");   // no lot leaves again before the travel save
                bool go = false;
                try { go = BoardOrig(household, sims, world, move); }
                finally { if (!go) SaveThaw(); }
                return go;
            }
            public static bool BoardOrig(Household household, List<Sim> sims, WorldName world, bool move) { return false; }   // TravelUtil.FinalBoardingCall

            public static void MoveHook(Sim sim, IMovingWorldsModel info, bool saved)
            {
                bool cancel = sThMoveCancel;
                sThMoveCancel = false;
                if (!cancel || saved) { MoveOrig(sim, info, saved); return; }
                GameStates.WorldMoveRequested = false;
                ThLog("town move cancelled, its save was refused: EA keeps the old file");
                if (sim != null) sim.ShowTNSIfSelectable(Sims3.Gameplay.Utilities.Localization.LocalizeString(sim.IsFemale, "Gameplay/Visa/TravelUtil:ForceMoveCancel"), StyledNotification.NotificationStyle.kSystemMessage, ObjectGuid.InvalidObjectGuid);
            }
            public static void MoveOrig(Sim sim, IMovingWorldsModel info, bool saved) { }   // MovingWorldUtil.TriggerTravelToOtherWorld

            public static void HomeHook()
            {
                if (!ThOn() || !ThWork()) { HomeOrig(); return; }
                if (Simulator.GetProxy(sThHome) != null) return;   // already on the way
                sThHome = Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(ThHomeTask));   // own task, as EA's social worker trip end does
            }
            public static void HomeOrig() { }   // GameStates.ReturnFromVacationWorld

            public static void EditHook() { ThHold("edit other town"); EditOrig(); }
            public static void EditOrig() { }   // GameStates.EditOtherTownSwitchWorlds
        }
    }
}
