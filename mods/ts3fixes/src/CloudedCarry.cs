using System;
using System.Collections.Generic;
using Sims3.Gameplay.Abstracts;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;

namespace Ts3Fixes
{
    // docs/1001 [Clouded] CarrySave (kCloudedCarrySave, shortcut cloudedcarrysave): at a game save a save-load deferred lot whose
    // record native can carry stays out (no page-in); its next defer row keeps its T0. Rules in CloudedCarryCore.
    public static partial class Fixes
    {
        static readonly Dictionary<ulong, long> sCarry = new Dictionary<ulong, long>();   // carried in this save: lot -> its T0
        static readonly Dictionary<ulong, int> sCarryTries = new Dictionary<ulong, int>();   // fallback page-ins tried in this save

        static bool CarryOn() { return Instantiator.kCloudedCarrySave && ShortcutOn("cloudedcarrysave") && CslNative() && CloudedIc.Version() >= 14; }

        // household home, a household / selected Sim on the lot, or unknown scope (no active household): never carried
        static bool CarryExempt(Lot lot)
        {
            if (lot == null || Household.ActiveHousehold == null || lot.Household == Household.ActiveHousehold) return true;
            try { foreach (Sim s in lot.GetObjects<Sim>()) if (s == null || PlayerSims.HouseholdExempt(s)) return true; }
            catch (Exception) { return true; }
            return false;
        }

        // a live object on a deferred lot: something reached it while held, its carried bytes would drop it
        static bool CarryTouched(Lot lot)
        {
            try { return lot.GetObjects<GameObject>().Length > 0; } catch (Exception) { return true; }
        }

        // the barrier's settle (CslPageInDeferred): true = carry this lot (it stays deferred into the save)
        static bool CarryPick(ulong id, bool travel)
        {
            Lot lot = null;
            try { lot = LotManager.GetLot(id); } catch (Exception) { }
            bool on = CarryOn();
            bool exempt = !on || CarryExempt(lot);
            bool cache = on && !exempt && CloudedIc.Carry(0, Lo(id), Hi(id)) > 0;   // native: switch on, record + patch table ready
            int why = CloudedCarryCore.Why(on, exempt, cache, on && !exempt && CarryTouched(lot), on && cache && CloudedIc.Carry(1, Lo(id), Hi(id)) > 0, travel);
            if (CloudedCarryCore.Plan(why) == CloudedCarryCore.kCarry)
            {
                if (!sCarry.ContainsKey(id)) { sCarry[id] = CslLotT0(id); CloudedIc.Carry(2, Lo(id), Hi(id)); PatchCounters()[6285]++; }
                return true;
            }
            if (on) { int t; sCarryTries.TryGetValue(id, out t); sCarryTries[id] = t + 1; PatchCounters()[6286]++; CbDiag("clouded carry: page in lot=0x" + id.ToString("X16") + " why=" + CloudedCarryCore.Name(why) + " try=" + (t + 1)); }
            return false;
        }

        // SbNotSettled: lots still out after the retries (memory save-retry-then-refuse); the refusal is CloudedCore.SaveRefuse of
        // feature/far-sim-takeover-1211 once merged, here the line and counter 6287
        static int CarryRefuseCheck()
        {
            int n = 0;
            foreach (KeyValuePair<ulong, int> e in sCarryTries)
                if (CloudedCarryCore.Refuse(e.Value, CslDeferred(e.Key)))
                {
                    n++; PatchCounters()[6287]++;
                    string l = "clouded carry: refuse lot=0x" + e.Key.ToString("X16") + " tries=" + e.Value + " (still out, never written empty)";
                    ShortcutLog(l); DiagLine(l);
                }
            return n;
        }

        // CslStage: a carried lot's next defer row (its load row + T0); true = staged
        static bool CarryStage(ulong id)
        {
            long t0;
            if (!sCarry.TryGetValue(id, out t0)) return false;
            ulong v = (ulong)CloudedCarryCore.RowT0(true, t0);
            return CloudedIc.DeferStage(5, Lo(id), Hi(id), (uint)v, (uint)(v >> 32), 0) > 0;
        }

        static void CarryReset() { sCarry.Clear(); sCarryTries.Clear(); try { if (CslNative() && CloudedIc.Version() >= 14) CloudedIc.Carry(3, 0, 0); } catch (Exception) { } }
    }
}
