using System.Collections.Generic;

namespace Ts3Agent
{
    // Game-independent verdict of rh_inside check (tools/selftest/rhinside checks it).
    public static class RhInsideCore
    {
        // "" = not judged (skipped). works: the snapped interaction is work or school. shouldBeAtWork: EA's schedule still
        // wants the Sim there. found false = the Sim no longer exists; the now* values are then ignored.
        public static string Verdict(bool skipped, bool found, string wasType, ulong wasTarget, long wasStart, bool works,
            string type, ulong target, long start, bool inside, bool shouldBeAtWork)
        {
            if (skipped) return "";
            if (!found) return "lost";
            if (type == wasType && target == wasTarget && start == wasStart) return "same";
            // a work or school interaction may end or change only once EA's schedule says the day is over
            if (works && !shouldBeAtWork) return "shiftend";
            // EA stores no end time for a visit: a Sim that walked out of the hole cannot be judged
            if (!works && !inside) return "left";
            if (type == "none") return "lost";
            if (type == wasType && target == wasTarget) return "restarted";
            return "changed";
        }

        // Sims inside now that the snap did not hold: counted, not judged
        public static int New(IEnumerable<ulong> inside, ICollection<ulong> snapped, ulong skip)
        {
            int n = 0;
            foreach (ulong id in inside) if (id != skip && !snapped.Contains(id)) n++;
            return n;
        }
    }
}
