using System.Collections.Generic;

namespace Ts3Agent
{
    // Game-independent part of et_move_lot {action: bulldoze} (tools/selftest/etbulldoze checks it): which lot it refuses, and
    // whether an object of the old lot is back. It deletes a lot, so an unknown lot or unknown owner is refused.
    //   node tools/harness/run-mutants.ts mods/ts3agent/src/plugin/EtBulldozeCore.cs --check "node tools/selftest/etbulldoze/run.ts"
    // mutant: ["unknown id not refused", "if (!found)", "if (false)"]
    // mutant: ["household lot not refused", "if (household)", "if (false)"]
    // mutant: ["active lot not refused", "if (active)", "if (false)"]
    // mutant: ["EA-refused lot not refused", "if (!editable)", "if (false)"]
    // mutant: ["empty lot not refused", "if (empty)", "if (false)"]
    // mutant: ["object that stayed counted as back", "&& !end.Contains(s)", ""]
    // mutant: ["returned object not counted", "before.Contains(s) &&", "false &&"]
    public static class EtBulldozeCore
    {
        // "" = may be bulldozed
        public static string Refusal(bool found, bool household, bool active, bool editable, bool empty)
        {
            if (!found) return "unknown lot id";
            if (household) return "a household lives on or owns the lot, or its owner is unknown";
            if (active) return "the active lot, the active household's home, or one of its Sims stands on it";
            if (!editable) return "the Edit Town tool does not take this lot (locked, not valid, houseboat or port)";
            if (empty) return "the lot is already empty";
            return "";
        }

        // objects there now that were on the old lot and were gone when the bulldoze ended (type and place)
        public static int OldBack(ICollection<string> before, ICollection<string> end, IEnumerable<string> now)
        {
            int n = 0;
            foreach (string s in now) if (before.Contains(s) && !end.Contains(s)) n++;
            return n;
        }
    }
}
