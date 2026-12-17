using System;
using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Core;
using Sims3.SimIFace;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;

namespace Ts3Fixes
{
    // RC 12-19 lane B bug 1 (docs/handoff/rc1219-golive-hold.md Pass 2). Root cause: after a save load the picked home is born (clouded)
    // and its residents are held far or queued for a later make; the picker's page-in skips it and nothing makes the Sims before EA's
    // PlayExisting -> MiniLoad -> BinCommon.ActivateSim, which needs one Sim object. Fix: before PlayExistingOrig the lot pages in whole
    // and synchronously (as Lot.MoveIn does) and every resident without a Sim is rebuilt by the existing paths (Ft4Wake, UdRsMake).
    // Not a retry. The picked household's own Sims exist as in vanilla: no skip, fake or teleport, so no exemption question.
    public static partial class Fixes
    {
        // PlayHooks.PlayExistingHook, before PlayExistingOrig. Never throws.
        static void PlayPickPageIn(ulong lotId)
        {
            try
            {
                Lot lot = LotManager.GetLot(lotId);
                if (!CloudedPlayPickCore.On(Instantiator.kCloudedPlayPick, ShortcutOn("cloudedborn"), CbLive(), lot != null)) return;
                bool born = HlBorn(lotId);
                CloudedHomesCore.PageBefore(true, new List<ulong>(new ulong[] { lotId }), HlBorn, delegate (ulong x) { return HlPage(x, "play pick"); }, kHlTries, delegate { }, null);
                long w0 = CbNowUs(), last = w0;   // deferred page-in (CbPageIn after-flush / nested): spin on the sim thread (no Thread in this mscorlib), retry each step
                while (CloudedPlayPickCore.WaitMore(HlBorn(lotId), (CbNowUs() - w0) / 1000))
                {
                    if ((CbNowUs() - last) / 1000 < CloudedPlayPickCore.kStepMs) continue;
                    last = CbNowUs();
                    HlPage(lotId, "play pick wait");
                }
                bool paged = !HlBorn(lotId);
                int made = 0, left = 0;
                Household hh = lot.Household;
                if (hh != null)
                    foreach (SimDescription d in new List<SimDescription>(hh.AllSimDescriptions))
                    {
                        bool far = d.CreatedSim == null && sFt4.Has(d.SimDescriptionId);
                        int a = CloudedPlayPickCore.Action(d.CreatedSim != null, far || (d.CreatedSim == null && ClwHas(d)), PpEligible(d, lot));
                        if (a == CloudedPlayPickCore.kWake) Ft4Wake(d, FarSimT4Core.KScope);
                        if (a == CloudedPlayPickCore.kWake || a == CloudedPlayPickCore.kMake)
                        {
                            sUdRsLater.RemoveAll(e => e.Key == d);
                            if (d.CreatedSim == null && CloudedPlayPickCore.MakeAfterWake(false, PpEligible(d, lot))) UdRsMake(d, lot, 1);
                            if (d.CreatedSim != null) made++;
                        }
                        if (CloudedPlayPickCore.Owed(d.CreatedSim != null, PpEligible(d, lot))) left++;
                    }
                string l = CloudedPlayPickCore.Line(lotId, born, paged, made, left);
                ShortcutLog(l); DiagLine(l);
            }
            catch (Exception x) { DiagLine("cloudedborn: play pick threw " + x.GetType().Name + ": " + x.Message); }
        }

        // UnloadDesimCore.Reinstate with the picked household taken as the played one (player=false: with no active household
        // IsPlayerDesc answers household for everyone, the G2 case in UnloadDesimCore.SaveScope) and the lot taken as paged in.
        static bool PpEligible(SimDescription d, Lot lot)
        {
            try
            {
                return UnloadDesimCore.Reinstate(d.CreatedSim != null, false, CbIndex(lot.LotId) >= 0, UdAway(d, lot),
                    !d.IsValidDescription || (d.IsDead && !d.IsPlayableGhost), d.AssignedRole != null || d.IsGenie || d.IsImaginaryFriend) == UnloadDesimCore.kRsYes;
            }
            catch (Exception) { return false; }
        }
    }
}
