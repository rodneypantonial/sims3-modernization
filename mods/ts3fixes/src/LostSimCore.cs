// The lost-Sim list, pure decisions (game side: LostSim.cs, list and file: native/ts3native/lostsim.cpp).
using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    public static class LostSimCore
    {
        public const int kDrop = 0, kBuilt = 1, kFailed = 2, kKept = 3;   // kDrop and kBuilt end the entry, the others keep it
        public delegate bool Make();

        // one listed Sim found in this world. gone = died, invalid or no household. away = away, no home lot here.
        // held = its home lot is clouded or de-sim has it: a make now would land on a clouded lot or beside the record
        public static int Step(bool hasSim, bool gone, bool away, bool held, Make make)
        {
            if (hasSim || gone) return kDrop;
            if (away || held) return kKept;
            return make() ? kBuilt : kFailed;
        }

        // the save is refused only when the list cannot be written and a household Sim would be lost by that. canRefuse: a game save
        public static bool Refuses(bool canRefuse, bool written, int householdAtRisk) { return canRefuse && !written && householdAtRisk > 0; }
        public static string RefuseText(string names)
        {
            return "The game was not saved: " + names + " has no body and could not be noted down, so saving now would lose them. Free some disk space, check that the Documents folder can be written, and save again.";
        }

        public delegate bool Has(ulong id);

        // the ids with no body; one that cannot be read counts as without
        public static List<ulong> Bodiless(IEnumerable<ulong> ids, Has hasSim)
        {
            List<ulong> r = new List<ulong>();
            foreach (ulong id in ids) try { if (!hasSim(id)) r.Add(id); } catch (Exception) { r.Add(id); }
            return r;
        }

        // keep = travel or town move: the list in memory is the right one; any other load reads the loaded save's list
        public static string LoadLine(bool travelling, bool moving, string key) { return "lostload " + (travelling || moving ? "1 " : "0 ") + key; }

        // udPending: UdReinstate has not run yet (only ever cleared while the clouded task runs)
        public static bool Ready(bool live, bool travelling, bool household, bool udPending) { return live && !travelling && household && !udPending; }

        // readable: a later load can tell which save it loaded (needs the clouding native). null = nothing to tell
        public static string Notice(string names, bool noted, bool readable)
        {
            if (names.Length == 0 || (noted && readable)) return null;
            return "These Sims have no body and could not be noted down, so the game may not bring them back after loading: " + names + ".";
        }
        public const string kDamaged = "The list of Sims without a body is damaged. Sims on it are not brought back. Check your households.";
    }
}
