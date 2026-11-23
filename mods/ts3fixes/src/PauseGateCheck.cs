using System.Collections.Generic;
using Sims3.Gameplay;
using Sims3.Gameplay.Actors;
using Sims3.Gameplay.CAS;
using Sims3.Gameplay.Core;
using Sims3.Gameplay.Objects;
using Sims3.Gameplay.Interfaces;
using Sims3.Gameplay.Socializing;

namespace Ts3Fixes
{
    // Agent check for the spread-pass pause gate (docs/205 §2.3c, repro pausegate-spread-check). "start" starts every spread
    // pass now without its alarm (venue cleanup, test pet build, relationship decay, Overwatch inventory, ErrorTrap
    // inventory, save cleanup) and names those that started; "mark" keeps the counters and the active household's
    // relationships and inventories; "state" prints what changed since the mark.
    public static partial class Fixes
    {
        static readonly string[] kPgName = { "lots", "pets", "decay", "owinv", "et", "sc" };
        static readonly int[] kPgDone = { 177, 186, 189, 159, 167, 411 }; // passes finished per group ([186] pets: ticks, added once at the end)
        static bool[] sPgStarted = new bool[6];
        static int[] sPgMark = new int[12];
        static string sPgHhMark = "";

        public static string PauseGateCheck(string what)
        {
            switch (what)
            {
                case "start": return "start: " + PgStart();
                case "mark": sPgMark = PgCounts(); sPgHhMark = PgHousehold(); return "mark: " + PgState();
                case "state": return "state: " + PgState();
                default: return "unknown check " + what + " (start, mark, state)";
            }
        }

        static string PgStart()
        {
            sPgStarted = new bool[6];
            if (ShortcutOn("easpreadlots") && !TaskAlive(sLotTask)) { LotCleanupHook.CleanHook(); sPgStarted[0] = true; }
            if (ShortcutOn("easpreadpets") && !TaskAlive(sPetTask)) { PetTask(BuildTestPet, "test pet"); sPgStarted[1] = true; }
            if (ShortcutOn("easpreaddecay") && !TaskAlive(sDecayTask)) { DecayHook.RunHook(); sPgStarted[2] = true; }
            if (sOwFind != null && sOwInvSetting != null && (bool)sOwInvSetting.GetValue(sOwSettings.GetValue(null, null)))
                foreach (object option in OwOptions()) if (OwIsInventory(option)) { OwStartTask(option, true); sPgStarted[3] = true; break; }
            sPgStarted[4] = ErrorTrapSpreadNow("ours") == "Ours";
            sPgStarted[5] = SaveCleanupSpreadStart();
            string s = "";
            for (int g = 0; g < 6; g++) if (sPgStarted[g]) s += kPgName[g] + " ";
            return s + "| " + (SpreadCleanupUnsafe() ?? "safe");
        }

        static int[] PgCounts()
        {
            int[] c = PatchCounters(), n = new int[12];
            for (int g = 0; g < 6; g++) { n[g] = c[kPgDone[g]]; n[6 + g] = c[1728 + g]; }
            return n;
        }

        // started S groups, done +D of them, W of them waited | per group +done/+waits | household fingerprint mark -> now
        static string PgState()
        {
            int[] n = PgCounts(), m = sPgMark;
            int started = 0, done = 0, waited = 0;
            string per = "";
            for (int g = 0; g < 6; g++)
            {
                int d = n[g] - m[g], w = n[6 + g] - m[6 + g];
                per += kPgName[g] + " +" + d + "/+" + w + (g < 5 ? ", " : "");
                if (!sPgStarted[g]) continue;
                started++;
                if (d > 0) done++;
                if (w > 0) waited++;
            }
            return "started " + started + ", done +" + done + ", waited " + waited + " of " + started + " | " + per
                + " | household " + sPgHhMark + " -> " + PgHousehold() + ", frozen " + SimFrozenOrNotLive();
        }

        // Active household: relationship pairs and summed liking, items in member, family and fridge inventories.
        static string PgHousehold()
        {
            Household hh = Household.ActiveHousehold;
            if (hh == null) return "none";
            int pairs = 0, items = 0;
            double liking = 0;
            foreach (SimDescription d in hh.AllSimDescriptions)
            {
                if (d == null) continue;
                Dictionary<SimDescription, Relationship> rel;
                if (Relationship.sAllRelationships.TryGetValue(d, out rel))
                    foreach (Relationship r in rel.Values) { pairs++; liking += r.LTR.Liking; }
                Sim s = d.CreatedSim;
                if (s != null) items += PgItems(s.Inventory);
            }
            if (hh.SharedFamilyInventory != null) items += PgItems(hh.SharedFamilyInventory.Inventory);
            if (hh.SharedFridgeInventory != null) items += PgItems(hh.SharedFridgeInventory.Inventory);
            return "rel " + pairs + "/" + liking.ToString("0.000") + " inv " + items;
        }

        static int PgItems(Inventory inv)
        {
            int n = 0;
            if (inv != null) foreach (InventoryStack st in inv.InventoryItems.Values) if (st != null && st.List != null) n += st.List.Count;
            return n;
        }
    }
}
