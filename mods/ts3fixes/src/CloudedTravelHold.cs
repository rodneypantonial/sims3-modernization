// node tools/harness/gate-check.ts --run-mutants mods/ts3fixes/src/CloudedTravelHold.cs --check "node tools/selftest/travelhold/run.ts"
// mutant: ["the switch is not read", "sThIn && Instantiator.kCloudedTravelHold", "sThIn"]
// mutant: ["a trip leaves with a lot out", "if (!ThWaitTry(\"travel\")) {", "ThWaitTry(\"travel\"); if (false) {"]
// mutant: ["a refusal for another reason counts as ok", "== kThDry;", "!= 11;"]
// mutant: ["a throwing attempt ends the hold", "ThLog(\"attempt threw \" + x.GetType().Name + \": \" + x.Message); return false;", "throw;"]
// mutant: ["a hold that threw lets the trip go", "return false; }   // the trip stays", "return true; }"]
// mutant: ["a caller that cannot wait goes unheld", "ok = !SbBusy() && ThAttempt();", "ok = true;"]
// mutant: ["a throw lets the trip home go", "ThLog(\"STUCK travel home threw \"", "HomeOrig(); ThLog(\"STUCK travel home threw \""]
// mutant: ["edit town leaves with a lot out", "{ ThEditStays(); return; }", "{ ThEditStays(); }"]
// mutant: ["edit town stays without its exit button", "m.Invoke(puck, new object[] { false });", ""]
// mutant: ["edit town stays without its height map", "if (h != null) h.SetValue(null, true);", ""]
// mutant: ["a stuck trip home leaves re-clouding frozen", "if (!SbBusy()) SaveThaw();   // the town plays on", ""]
// mutant: ["the last round does not load beside", "sThLast = !CloudedTravelHoldCore.HomeAgain(round);", ""]
// mutant: ["a cancelled trip leaves re-clouding frozen", "if (!go && !SbBusy()) SaveThaw();", ""]
// mutant: ["a refused town move goes on", "if (!cancel || saved)", "if (true)"]
// mutant: ["the town move stays requested", "GameStates.WorldMoveRequested = false;", ""]
// mutant: ["attempts of one hold count as separate saves", "sCarryRedo = true;", ""]
// mutant: ["the dry run can commit", "return kThDry;", "return 0;"]
// mutant: ["the trip home goes with a lot out", "            if (!go) return;", ""]
// mutant: ["a refused trip home can never be asked for again", "TravelUtil.PlayerMadeTravelRequest = false;", ""]
// mutant: ["the flag stays after a refused trip home", "finally { if (!go) ThHomeOff(); }", "finally { }"]
// mutant: ["the flag stays after a throw", "{ ThHomeOff(); ThLog(", "{ ThLog("]
// mutant: ["giving up is silent", "round == 1 || wait < 0", "round == 1"]
// mutant: ["a lot without scripts does not hold the trip", "SgOutCount() != 0 || sSgNoScript.Count > 0 || ", "SgOutCount() != 0 || "]
// mutant: ["a lot without scripts is not counted as left", " + sSgNoScript.Count + ", " + "]
// mutant: ["a trip refused by EA is silent", "\"refused \" + BoardRefusal(sims, world)", "\"refused\""]
// mutant: ["a throw in the boarding check is swallowed", "ThLog(\"board threw \" + x.GetType().Name + \": \" + x.Message); throw; }", "ThLog(\"board threw \" + x.GetType().Name + \": \" + x.Message); }"]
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
    // - trip home: GameStates.ReturnFromVacationWorld, before EA changes anything; a stuck lot = the household stays, a notice, two more
    //   rounds a minute apart (a death or the end of a term asks only once), then nothing until the next request
    // - edit another town and back: GameStates.EditWorld, before its state is set; a stuck lot = Edit Town stays open
    public static partial class Fixes
    {
        const uint kThDry = 0xFFFFFFFE;   // the dry run's result: not 0, so nothing is committed
        static bool sThIn, sThBusy, sThOk;
        static ObjectGuid sThTask = ObjectGuid.InvalidObjectGuid, sThHome = ObjectGuid.InvalidObjectGuid;

        static bool ThOn() { return sThIn && Instantiator.kCloudedTravelHold && !sSgOff && CbLive(); }

        static void ThInstall()   // always: the tuning is not read yet here, ThOn asks it at the call
        {
            bool ok = sCbSaveHooked;
            ok = ok && Patch(typeof(TravelUtil), "FinalBoardingCall", new Type[] { typeof(Household), typeof(List<Sim>), typeof(WorldName), typeof(bool) }, typeof(ThHooks), "BoardHook", "BoardOrig");
            ok = ok && Patch(typeof(MovingWorldUtil), "TriggerTravelToOtherWorld", new Type[] { typeof(Sim), typeof(IMovingWorldsModel), typeof(bool) }, typeof(ThHooks), "MoveHook", "MoveOrig");
            ok = ok && Patch(typeof(GameStates), "ReturnFromVacationWorld", Type.EmptyTypes, typeof(ThHooks), "HomeHook", "HomeOrig");
            ok = ok && Patch(typeof(GameStates), "EditWorld", new Type[] { typeof(WorldName), typeof(bool) }, typeof(ThHooks), "EditHook", "EditOrig");
            sThIn = ok;   // all or nothing: a hook without the others passes through
            ThLog(ok ? "hooks in" : "SKIP, a hook did not go in: travel saves keep the 30 s retry");
        }

        static void ThLog(string s) { s = "travel-hold: " + s; ShortcutLog(s); DiagLine(s); }
        static void ThReset() { sThBusy = sThOk = sThLast = false; SaveRun.MoveReset(); sThTask = sThHome = ObjectGuid.InvalidObjectGuid; }

        // nothing out, short, unchecked or half done: the trip starts as in vanilla
        static bool ThWork()
        {
            return SgOutCount() != 0 || sSgNoScript.Count > 0 || sSgShort.Count > 0 || sCbChecks.Count > 0 || sFpoIt != null || sRcSlice != null || sSpiFlight != 0 || sSpiLoading.Count > 0;
        }

        static int ThLeft() { try { return SgOut().Count + sSgNoScript.Count + sSgShort.Count; } catch (Exception) { return -1; } }

        // one normal save up to EA's write; false = the save would have been refused, or it threw
        static bool ThAttempt()
        {
            int token = SaveGate.Enter(System.Environment.TickCount), carried;
            sCarryRedo = true;   // nothing carried, and the whole hold is one save for "asked before"
            try { return SbRunOnce(false, CloudedSaveGuardCore.kHold, delegate { return kThDry; }, out carried) == kThDry; }   // any other result: the write was not reached
            catch (Exception x) { ThLog("attempt threw " + x.GetType().Name + ": " + x.Message); return false; }   // a try without progress
            finally { sCarryRedo = false; SaveGate.Leave(token); }
        }

        // Needs a task that can yield. True = every lot is in (or the player was asked before), false = no progress any more.
        static bool ThHold(string why)
        {
            if (!ThOn() || !ThWork()) { ThLog("hold " + why + " not needed any more (on=" + (ThOn() ? 1 : 0) + ")"); return true; }   // rc1219: a silent pass hid the trips that never left
            if (!SgTripOk()) return false;
            int t0 = System.Environment.TickCount, n = 0, step;
            CloudedTravelHoldCore core = new CloudedTravelHoldCore();
            int first = ThLeft();
            ThLog("hold " + why + " left=" + first);
            SaveRun outer = SaveRun.Cur;
            SaveRun.Cur = outer.ForHold();
            sSgSave = ++SaveRun.Saves;
            try
            {
            do
            {
                while (SbBusy()) using (SaveRun.Yield()) Simulator.Sleep(0);   // another save; SaveGate frees a dead one after 60 s
                if (n > 0) { long w0 = CbNowUs(); while (CbNowUs() - w0 < 1000000) using (SaveRun.Yield()) Simulator.Sleep(0); }   // a short lot's attempt is instant
                bool ok = ThAttempt();
                n++;
                int left = ThLeft();
                step = core.Step(ok, left);
                ThLog(why + " try=" + n + " ok=" + (ok ? 1 : 0) + " left=" + left + " ms=" + unchecked(System.Environment.TickCount - t0));
            } while (step == CloudedTravelHoldCore.kAgain);
            }
            finally { SaveRun.Cur = outer; }
            ThLog((step == CloudedTravelHoldCore.kGo ? "go " : "STUCK ") + why + " tries=" + n + " ms=" + unchecked(System.Environment.TickCount - t0));
            if (step != CloudedTravelHoldCore.kGo && why != "travel home" && Instantiator.kCloudedSavePageInFirst) ThLotNotice();   // trip home has its own (ThNotice)
            return step == CloudedTravelHoldCore.kGo;
        }

        static void ThLotNotice()
        {
            try { List<ulong> ids = SgOut(); if (ids.Count > 0) SgNotice(CloudedSaveGuardCore.MoveNotice(SgLotNames(ids))); }
            catch (Exception x) { ThLog("notice threw " + x.GetType().Name); }
        }

        // a hold that throws is stuck
        static bool ThTry(string why)
        {
            try { return ThHold(why); }
            catch (Exception x) { ThLog("STUCK " + why + " threw " + x.GetType().Name + ": " + x.Message); return false; }   // the trip stays
        }

        static void ThTask()
        {
            try { sThOk = ThTry("travel"); }
            finally { sThBusy = false; }
        }

        // The hold runs in a task of its own: a reset Sim must not end it half way. The Sim waits in frames, the game runs on.
        static bool ThWait(string why)
        {
            if (!ThWork()) return true;
            if (!Simulator.CheckYieldingContext(false))
            {   // no frames to wait in: one attempt now, as a save outside a task
                SaveRun outer = SaveRun.Cur;
                SaveRun.Cur = outer.ForHold();
                sSgSave = ++SaveRun.Saves;
                bool ok;
                try { ok = SgTripOk() && !SbBusy() && ThAttempt(); }
                finally { SaveRun.Cur = outer; }
                ThLog(why + ": caller cannot wait, one try ok=" + (ok ? 1 : 0));
                return ok;
            }
            if (!sThBusy || Simulator.GetTask(sThTask) == null)
            {
                sThBusy = true; sThOk = false;
                sThTask = Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(ThTask));
            }
            // GetTask, not GetProxy: our plain task has no proxy, GetProxy was always null, the wait ended at once and every held trip
            // was cancelled silently (rc1219). ThTask's finally ends sThBusy; a task gone without a result is logged below.
            while (sThBusy && Simulator.GetTask(sThTask) != null) using (SaveRun.Yield()) Simulator.Sleep(0);
            if (sThBusy) { sThBusy = false; ThLog("STUCK " + why + ": the hold task ended without a result"); }
            return sThOk;   // a hold that died counts as stuck: cancelled, nothing written
        }

        static bool ThWaitTry(string why)
        {
            try { return ThWait(why); }
            catch (Exception x) { ThLog("STUCK " + why + " threw " + x.GetType().Name + ": " + x.Message); return false; }
        }

        // the town plays on between the rounds
        static bool ThHomeHold()
        {
            for (int round = 1; ; round++)
            {
                bool ok;
                sThLast = !CloudedTravelHoldCore.HomeAgain(round);
                try { ok = ThTry("travel home"); } finally { sThLast = false; }
                if (GameStates.IsGameShuttingDown) return false;
                if (ok) return true;
                if (!SbBusy()) SaveThaw();   // the town plays on (audit F4: not out of another save)
                int wait = CloudedTravelHoldCore.HomeWaitMs(round, Household.ActiveHousehold != null);
                if (round == 1 || wait < 0) ThNotice();
                if (wait < 0) { ThLog("travel home given up after " + round + " rounds, the household stays until it is asked again"); return false; }
                if (round == CloudedTravelHoldCore.kHomeRounds) ThLog("travel home: no household left, tried again every 10 minutes");
                for (int t = System.Environment.TickCount; unchecked(System.Environment.TickCount - t) < wait; )
                {
                    using (SaveRun.Yield()) Simulator.Sleep(0);
                    if (GameStates.IsWorldShuttingDown || GameStates.IsGameShuttingDown) return false;
                    if (wait == CloudedTravelHoldCore.kNoHouseholdMs && Household.ActiveHousehold != null) { ThLog("travel home: a household is active again, it can ask"); return false; }
                }
            }
        }

        static void ThHomeTask()
        {
            bool go = false;
            try { go = ThHomeHold(); }
            finally { if (!go) ThHomeOff(); }
            if (!go) return;
            SaveFreeze("travel home");
            bool ok = false;
            try { ThHooks.HomeOrig(); ok = true; }
            finally { if (!ok) { ThHomeOff(); if (!SbBusy()) SaveThaw(); } }   // audit F3: a trip that threw leaves no freeze and no request
        }

        // EA's callers set this before they ask and only EA's trip home clears it: left on, every new request is greyed out and every save is refused
        static void ThHomeOff() { TravelUtil.PlayerMadeTravelRequest = false; }

        static void ThNotice()   // EA's own "the trip is off" text, a closed world has no Sim to ask
        {
            try { StyledNotification.Show(new StyledNotification.Format(Sims3.Gameplay.Utilities.Localization.LocalizeString("Gameplay/Visa/TravelUtil:ForceMoveCancel"), StyledNotification.NotificationStyle.kSystemMessage)); }
            catch (Exception x) { ThLog("notice threw " + x.GetType().Name); }
        }

        // Edit Town goes on as after a declined prompt. EA's callers hid the exit button and (on the way back) drop the height map after EditWorld.
        static void ThEditStays()
        {
            if (!SbBusy()) SaveThaw();
            ThNotice();
            try
            {
                const System.Reflection.BindingFlags any = System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic;
                Type e = typeof(GameStates).Assembly.GetType("Sims3.Gameplay.EditTownModel");
                System.Reflection.FieldInfo h = e == null ? null : e.GetField("sLoadHeightMapData", any);
                if (h != null) h.SetValue(null, true);
                Type t = typeof(Sims3.UI.Hud.HudController).Assembly.GetType("Sims3.UI.GameEntry.EditTownPuck");
                System.Reflection.PropertyInfo p = t == null ? null : t.GetProperty("Instance", any);
                object puck = p == null ? null : p.GetValue(null, null);
                System.Reflection.MethodInfo m = t == null ? null : t.GetMethod("UpdateBackButton", any);
                if (puck != null && m != null) m.Invoke(puck, new object[] { false });
                ThLog("edit other town cancelled, Edit Town stays button=" + (puck != null && m != null ? 1 : 0) + " map=" + (h != null ? 1 : 0));
            }
            catch (Exception x) { ThLog("edit other town cancelled, Edit Town not restored: " + x.GetType().Name); }
        }

        static class ThHooks
        {
            public static bool BoardHook(Household household, List<Sim> sims, WorldName world, bool move)
            {
                if (move || !ThOn()) return BoardOrig(household, sims, world, move);   // the town move was saved and judged before
                if (!ThWaitTry("travel")) { ThLog("board refused by the hold " + BoardState(household, sims)); return false; }
                SaveFreeze("travel");   // no lot leaves again before the travel save
                ThLog("board after hold " + BoardState(household, sims));   // rc1219: the trips that never left (docs/handoff/rc1219-travel-saves.md)
                bool go = false;
                try { go = BoardOrig(household, sims, world, move); }
                catch (Exception x) { ThLog("board threw " + x.GetType().Name + ": " + x.Message); throw; }
                finally { if (!go && !SbBusy()) SaveThaw(); }
                ThLog("board " + (go ? "ok" : "refused " + BoardRefusal(sims, world)) + " " + BoardState(household, sims));
                return go;
            }

            // per traveller: Sim gone, Household is the travelling one, CreatedSim is this Sim, the interaction now running; logging only
            static string BoardState(Household household, List<Sim> sims)
            {
                try
                {
                    string s = "sims=" + (sims == null ? -1 : sims.Count);
                    if (sims != null)
                        foreach (Sim sim in sims)
                        {
                            if (sim == null || sim.HasBeenDestroyed) { s += " [gone]"; continue; }
                            Sims3.Gameplay.Interactions.InteractionInstance cur = sim.CurrentInteraction;
                            s += " [hh=" + (sim.Household == household ? 1 : 0) + " cs=" + (sim.SimDescription != null && sim.SimDescription.CreatedSim == sim ? 1 : 0)
                                + " act=" + (sim.Household != null && sim.Household == Household.ActiveHousehold ? 1 : 0) + " ia=" + (cur == null ? "none" : cur.GetType().Name) + "]";
                        }
                    return s;
                }
                catch (Exception x) { return "state threw " + x.GetType().Name; }
            }

            // TravelUtil.CheckForReasonsToFailTravel is private: the first EA reason (localized text, cut) or the household check
            static string BoardRefusal(List<Sim> sims, WorldName world)
            {
                try
                {
                    System.Reflection.MethodInfo m = typeof(TravelUtil).GetMethod("CheckForReasonsToFailTravel", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static, null,
                        new Type[] { typeof(SimDescription), typeof(WorldName), typeof(bool) }, null);
                    if (m == null || sims == null) return "no reason readable";
                    foreach (Sim sim in sims)
                    {
                        if (sim == null || sim.HasBeenDestroyed) return "a traveller is gone";
                        string why = (string)m.Invoke(null, new object[] { sim.SimDescription, world, false });
                        if (!string.IsNullOrEmpty(why)) return "reason=" + (why.Length > 80 ? why.Substring(0, 80) : why);
                    }
                    return "no EA reason: a traveller is not in the travelling household";
                }
                catch (Exception x) { return "reason threw " + x.GetType().Name; }
            }
            public static bool BoardOrig(Household household, List<Sim> sims, WorldName world, bool move) { return false; }   // TravelUtil.FinalBoardingCall

            public static void MoveHook(Sim sim, IMovingWorldsModel info, bool saved)
            {
                bool cancel = SaveRun.MoveTake(Simulator.CurrentTask.Value);
                if (!cancel || saved) { MoveOrig(sim, info, saved); return; }
                GameStates.WorldMoveRequested = false;
                ThLog("town move cancelled, its save was refused: EA keeps the old file");
                if (sim != null) sim.ShowTNSIfSelectable(Sims3.Gameplay.Utilities.Localization.LocalizeString(sim.IsFemale, "Gameplay/Visa/TravelUtil:ForceMoveCancel"), StyledNotification.NotificationStyle.kSystemMessage, ObjectGuid.InvalidObjectGuid);
            }
            public static void MoveOrig(Sim sim, IMovingWorldsModel info, bool saved) { }   // MovingWorldUtil.TriggerTravelToOtherWorld

            public static void HomeHook()
            {
                if (!ThOn()) { HomeOrig(); return; }
                try
                {
                    if (ThWork())
                    {
                        if (Simulator.GetTask(sThHome) == null)   // else already on the way
                            sThHome = Simulator.AddObject(new Sims3.Gameplay.OneShotFunctionTask(ThHomeTask));   // own task, as EA's social worker trip end does
                        return;
                    }
                }
                catch (Exception x) { ThHomeOff(); ThLog("STUCK travel home threw " + x.GetType().Name + ": " + x.Message); return; }   // unknown = a lot may be out
                HomeOrig();
            }
            public static void HomeOrig() { }   // GameStates.ReturnFromVacationWorld

            public static void EditHook(WorldName world, bool back)
            {
                bool froze = ThOn();
                if (froze)
                {
                    if (!ThWaitTry("edit other town")) { ThEditStays(); return; }
                    SaveFreeze("edit other town");
                }
                bool ok = false;
                try { EditOrig(world, back); ok = true; }
                finally { if (froze && !ok && !SbBusy()) SaveThaw(); }   // audit F3
            }
            public static void EditOrig(WorldName world, bool back) { }   // GameStates.EditWorld
        }
    }
}
