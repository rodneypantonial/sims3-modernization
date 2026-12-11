using System;
using System.Collections.Generic;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;

namespace Ts3Fixes
{
    // NRaas compat shims under far-Sim and clouding (docs/386 L2-L4, docs/891 F3). Our side only: hooks by name on the mod's
    // methods through CompatResolve (rows StuckReset / InspectPass, CompatResolveCore.cs); the mod's files are never changed.
    // Not loaded = no hook (no-op). Switches default off: overwatchshim (L2 + L3), storyprogressionshim (L4).
    // Household / selected / unknown scope: the mod's own body (HouseholdExempt / IsPlayerDesc). No counter slots (the
    // maintainer block 6000-6999 is full, docs/386 §12): capped log lines carry the running counts (n=, hh=).
    public static partial class Fixes
    {
        static int sNcStuck, sNcStuckHh, sNcInspect, sNcInspectHh, sNcLines;
        static void NcLog(string s) { if (sNcLines++ < 64) ShortcutLog(s); }

        // L3: true = skip Overwatch's reset of this Sim (StuckCheck.cs:145 ResetTask.Perform).
        static bool NcStuckSkip(Sim sim)
        {
            bool on = ShortcutOn("overwatchshim");
            if (!on) return false;
            bool player, parked;
            try
            {
                player = sim == null || HouseholdExempt(sim);
                Sim held;
                parked = !player && sim.SimDescription != null
                    && ((sFpSims.TryGetValue(sim.SimDescription.SimDescriptionId, out held) && held == sim) || FarIsSimHeld(sim.ObjectId.Value));
            }
            catch (Exception) { return false; }  // unreadable: the mod's reset
            if (player && sim != null)
            {
                Sim held;
                bool heldHh = sim.SimDescription != null && sFpSims.TryGetValue(sim.SimDescription.SimDescriptionId, out held) && held == sim;
                if (heldHh) NcLog("nraas-compat: overwatch-stuck household-parked sim=" + sim.FullName + " hh=" + (++sNcStuckHh));  // must stay 0
            }
            if (!NraasCompatCore.StuckSkip(on, player, parked)) return false;
            NcLog("nraas-compat: overwatch-stuck skip sim=" + sim.FullName + " n=" + (++sNcStuck));
            return true;
        }

        // L4: true = SP's PassesHomeInspection passes for this clouded target lot without the object walk.
        static bool NcInspectPass(Lot lot, ICollection<SimDescription> sims)
        {
            bool on = ShortcutOn("storyprogressionshim");
            if (!on || lot == null) return false;
            bool clouded, anyPlayer = sims == null;
            try
            {
                clouded = CbIndex(lot.LotId) >= 0;
                if (sims != null) foreach (SimDescription d in sims) if (IsPlayerDesc(d)) { anyPlayer = true; break; }
            }
            catch (Exception) { return false; }  // unreadable: the mod's body
            if (clouded && anyPlayer) { sNcInspectHh++; return false; }  // counted only (household moves keep the mod's inspection)
            if (!NraasCompatCore.InspectPass(on, clouded, anyPlayer)) return false;
            NcLog("nraas-compat: sp-inspect clouded-pass lot=0x" + lot.LotId.ToString("X16") + " n=" + (++sNcInspect) + " hh=" + sNcInspectHh);
            return true;
        }
    }
}
