using System;
using System.Collections.Generic;
using System.Reflection;
using Sims3.Gameplay;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;
using Sims3.UI;

namespace Ts3Fixes
{
    // docs/handoff/family-switch-1227.md. Switching to a family whose home is clouded: wait (CmiLotIn, 20 s), then ask.
    // Edit Town "switch to" only; the picker's Play is CloudedPlayPick.cs. SwitchToClick names the household, ExitEditTown (the
    // first thing that changes) is where the switch is held; returning false is EA's own "did not leave". Behind cloudedborn.
    // No Sim or save data is touched here, so no exemption question.
    public static partial class Fixes
    {
        static ulong sFsHousehold;   // the household being switched to, only while EA's SwitchToClick runs

        static void FsApply()
        {
            try
            {
                Type model = typeof(GameStates).Assembly.GetType("Sims3.Gameplay.EditTownModel");
                Patch(typeof(Sims3.UI.GameEntry.EditTownInfoPanel), "SwitchToClick", Type.EmptyTypes, typeof(FsHook), "ClickHook", "ClickOrig");
                Patch(model, "ExitEditTown", new Type[] { typeof(bool) }, typeof(FsHook), "ExitHook", "ExitOrig");
            }
            catch (Exception x) { ShortcutLog("cloudedborn: family switch hooks failed " + x.GetType().Name + ": " + x.Message); }
        }

        static ulong FsTarget(object panel)
        {
            try
            {
                object info = typeof(Sims3.UI.GameEntry.EditTownInfoPanel).GetField("mInfo", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(panel);
                return ((Sims3.UI.GameEntry.UIBinInfo)info).HouseholdId;
            }
            catch (Exception x) { ShortcutLog("cloudedborn: family switch target threw " + x.GetType().Name); return 0; }
        }

        // False = stay. No delegate here: this frame sleeps (waitinglocals). A caller that cannot sleep gets EA's switch unasked.
        static bool FsMayLeave(ulong household)
        {
            Household hh = Household.Find(household);
            Lot lot = hh == null ? null : hh.LotHome;
            if (lot == null || !ShortcutOn("cloudedborn") || !HlBorn(lot.LotId) || !Simulator.CheckYieldingContext(false)) return true;
            // EA has hidden the panel and set IsSwitchingHouseholds: a throw must end as "did not leave"
            try
            {
                ulong id = lot.LotId;
                CmiLotIn(lot);
                bool yes = CloudedPlayPickCore.Ask(HlBorn(id), GameStates.IsWorldShuttingDown) && FsAsk(lot);
                int after = CloudedPlayPickCore.After(HlBorn(id), yes, GameStates.IsWorldShuttingDown);
                // EA checked for a running save before the wait; one may have started since
                if (after == CloudedPlayPickCore.kGo && Sims3.UI.Responder.Instance.OptionsModel.SaveGameInProgress) after = CloudedPlayPickCore.kStay;
                FsNote(id, false, after);
                if (after != CloudedPlayPickCore.kGo) return false;
                PpMake(id, lot, true);   // EA's ActivateSim needs a Sim
                return FsBodyThere(lot);
            }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception x) { ShortcutLog("cloudedborn: family switch threw " + x.GetType().Name + ": " + x.Message); return false; }
        }

        static bool FsBodyThere(Lot lot)
        {
            if (lot.Household != null)
                foreach (SimDescription d in lot.Household.AllSimDescriptions)
                    if (d.CreatedSim != null) return true;
            FsNoBody(lot);
            return false;
        }

        // could PpMake give anyone a Sim, with the lot taken as in
        static bool FsCanBody(Lot lot)
        {
            if (lot.Household != null)
                foreach (SimDescription d in new List<SimDescription>(lot.Household.AllSimDescriptions))
                    if (CloudedPlayPickCore.CanBody(d.CreatedSim != null, d.CreatedSim == null && (sFt4.Has(d.SimDescriptionId) || ClwHas(d)), PpEligible(d, lot, true))) return true;
            return false;
        }

        static string FsName(Lot lot) { return string.IsNullOrEmpty(lot.Name) ? lot.Address : lot.Name; }

        static void FsNoBody(Lot lot)
        {
            string l = "cloudedborn: family switch lot=0x" + lot.LotId.ToString("X16") + " refused, nobody can be brought in";
            ShortcutLog(l); DiagLine(l);
            try { SimpleMessageDialog.Show("Switch not made", CloudedPlayPickCore.NoBody(FsName(lot)), ModalDialog.PauseMode.PauseSimulator); }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception x) { ShortcutLog("cloudedborn: family switch notice threw " + x.GetType().Name); }
        }

        // A dialog that fails counts as No. No Yes is offered when nobody could be brought in.
        static bool FsAsk(Lot lot)
        {
            try
            {
                if (!FsCanBody(lot)) { FsNoBody(lot); return false; }
                return TwoButtonDialog.Show(CloudedPlayPickCore.Question(FsName(lot)), "Yes", "No");
            }
            catch (Sims3.SimIFace.ResetException) { throw; }
            catch (Exception x) { ShortcutLog("cloudedborn: family switch question threw " + x.GetType().Name); return false; }
        }

        static void FsNote(ulong lot, bool picker, int after)
        {
            string l = CloudedPlayPickCore.SwitchLine(lot, picker, after);
            ShortcutLog(l); DiagLine(l);
            // Yes with the house still out: the save guard copies and writes instead of refusing once
            if (after == CloudedPlayPickCore.kGo && HlBorn(lot) && !sFsAccepted.Contains(lot)) sFsAccepted.Add(lot);
        }
        static readonly List<ulong> sFsAccepted = new List<ulong>();

        public class FsHook
        {
            public void ClickHook()
            {
                sFsHousehold = FsTarget((object)this);
                try { ClickOrig(); }
                finally { sFsHousehold = 0; }
            }
            public void ClickOrig() { }

            public bool ExitHook(bool cancelled)
            {
                ulong household = sFsHousehold;
                sFsHousehold = 0;
                if (household != 0 && !cancelled && !FsMayLeave(household)) return false;
                return ExitOrig(cancelled);
            }
            public bool ExitOrig(bool cancelled) { return false; }
        }
    }
}
