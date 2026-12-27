using System;
using Sims3.Gameplay;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;
using Sims3.UI;

namespace Ts3Fixes
{
    // docs/handoff/clouded-home-movein-1227.md. The Move dialog's Accept onto a clouded lot. A page-in can be refused for a moment
    // (flush settle, nested load, lag); EA then put the family on the empty lot, and its objects never came back for the active
    // household. Lot.MoveIn is too late to refuse: GameplayMovingModel.Apply has already packed, moved the family out and set its
    // funds. So the wait and the refusal sit in front of Apply; a refused move is EA's own cancel (OnCanceled) plus a notice.
    // No switch: without clouded lots both hooks only call EA. No Sim or save data is touched, so no exemption question.
    public static partial class Fixes
    {
        internal const int kCmiCeilingMs = 20000, kCmiStepMs = 250;   // ceiling: how long "Processing" may stay; step: between page-in attempts
        static object sCmiRefused;   // the model whose Apply was refused, until its MovingDialog.Show returns

        // True when the lot is in. Sleeps in the dialog's own task, where EA's Apply sleeps too.
        // No delegate here: this frame can sleep (waitinglocals).
        static bool CmiLotIn(Lot lot)
        {
            ulong id = lot.LotId;
            CmiPage(id, "move dialog accept");
            if (!HlBorn(id)) return true;
            int t0 = System.Environment.TickCount, last = t0, f0 = CmiFails(id);
            ProgressDialog.Show(Sims3.Gameplay.Utilities.Localization.LocalizeString("Ui/Caption/Global:Processing"), false);
            try
            {
                while (!GameStates.IsWorldShuttingDown && HlBorn(id) && CmiFails(id) - f0 < 2 && unchecked(System.Environment.TickCount - t0) < kCmiCeilingMs)
                {
                    using (SaveRun.Yield()) Simulator.Sleep(0);
                    if (unchecked(System.Environment.TickCount - last) < kCmiStepMs) continue;
                    last = System.Environment.TickCount;
                    CmiPage(id, "move dialog accept wait");
                }
            }
            finally { ProgressDialog.Close(); }   // before the notice; EA's Apply opens its own
            return !GameStates.IsWorldShuttingDown && !HlBorn(id);
        }

        // Counted refusals only: a "not yet" (lag, settle) is not counted. Two of them in one wait will not turn into a yes.
        static int CmiFails(ulong id) { int f; sCbFails.TryGetValue(id, out f); return f; }

        static void CmiPage(ulong id, string why)
        {
            try { HlPage(id, why); }
            catch (Exception x) { ShortcutLog("cloudedborn: " + why + " threw " + x.GetType().Name); }
        }

        static void CmiRefuse(object model, Lot lot)
        {
            sCmiRefused = model;
            string l = "cloudedborn: move refused lot=0x" + lot.LotId.ToString("X16") + " (still clouded, nothing moved)";
            ShortcutLog(l); DiagLine(l);
            if (GameStates.IsWorldShuttingDown) return;
            try
            {
                string name = string.IsNullOrEmpty(lot.Name) ? lot.Address : lot.Name;
                StyledNotification.Show(new StyledNotification.Format(name + " could not be loaded, so nobody moved. Nothing was packed or moved. Please try the move again; if it happens again, saving and reloading may help.", StyledNotification.NotificationStyle.kSystemMessage));
                DiagLine("cloudedborn: move notice shown");
            }
            catch (Exception x) { ShortcutLog("cloudedborn: move notice threw " + x.GetType().Name); }
        }

        // MoveDialog sets "accepted" after every Apply, so MovingDialog.Show would report a refused move as done.
        static bool CmiShown(bool accepted, object model)
        {
            bool refused = sCmiRefused != null && sCmiRefused == model;
            sCmiRefused = null;
            return accepted && !refused;
        }

        // Derives from EA's base class for its protected fields; `this` is the GameplayMovingModel.
        public class CmiModelHook : GameEntryMovingModel
        {
            public void ApplyHook()
            {
                if (mTargetLot != null && !CmiLotIn(mTargetLot))
                {
                    OnCanceled();   // EA's cancel: drops mTempHousehold
                    CmiRefuse(this, mTargetLot);
                    return;
                }
                CmiApplyOrig();
            }
            public void CmiApplyOrig() { } // receives GameplayMovingModel.Apply (with MoveFix's hook around it)

            // Edit Town merge and split (MergeSplitDialogBase, a OneShotFunctionTask, so the wait may sleep). EA's Apply never calls
            // Lot.MoveIn, so nothing else pages a target lot here; refused before its first change.
            public void EditTownHook()
            {
                if (mTargetLot != null && !CmiLotIn(mTargetLot))
                {
                    OnCanceled();
                    CmiRefuse(this, mTargetLot);
                    return;
                }
                CmiEditTownOrig();
            }
            public void CmiEditTownOrig() { } // receives GameEntryMovingModel.Apply
        }
    }
}
