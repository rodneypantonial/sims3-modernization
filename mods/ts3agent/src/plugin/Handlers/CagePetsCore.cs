using System;
using System.Collections.Generic;

namespace Ts3Agent
{
    // one cage of the cagepets command as "read" finds it; no game types (tools/selftest/cagepets)
    public sealed class CageRow
    {
        public string Cage, Pet;     // Pet null = the cage was left empty
        public bool CageFound, PetFound, InCage;
        public int Inside, World;    // pets attached to this cage; captured pets of its species anywhere
        public int State = -1;       // MinorPet.mBehaviorSMCState: ping writes 1, only the pet's own script writes 2
        public int Tick = -1;        // bird cage: 1 its script wrote a new time since ping, 0 not; -1 no script to test
    }

    public static class CagePetsCore
    {
        // mutant: ["a doubled pet passes", "r.World > 1 || r.Inside > 1", "false"]
        // mutant: ["a missing pet passes", "if (!r.PetFound || r.World == 0)", "if (false)"]
        // mutant: ["a pet beside its cage passes", "if (!r.InCage || r.Inside != 1)", "if (false)"]
        // mutant: ["a dead pet script passes", "if (r.State != 2)", "if (false)"]
        // mutant: ["a dead cage script passes", "if (r.Tick == 0)", "if (false)"]
        // mutant: ["a pet in the empty cage passes", "if (r.Inside != 0)", "if (false)"]
        public static string Fault(CageRow r)
        {
            if (!r.CageFound) return "missing cage " + r.Cage;
            if (r.Tick == 0) return "dead script cage " + r.Cage;
            if (r.Pet == null)
            {
                if (r.Inside != 0) return "doubled pet in empty cage " + r.Cage;
                return null;
            }
            if (r.World > 1 || r.Inside > 1) return "doubled pet " + r.Pet + " world " + r.World + " in cage " + r.Inside;
            if (!r.PetFound || r.World == 0) return "missing pet " + r.Pet;
            if (!r.InCage || r.Inside != 1) return "pet " + r.Pet + " not in its cage " + r.Cage;
            if (r.State != 2) return "dead script pet " + r.Pet + " state " + r.State;
            return null;
        }

        public static string Verdict(List<CageRow> rows, bool pinged)
        {
            if (!pinged) return "cagepets: FAIL no ping before read";
            int pets = 0;
            foreach (CageRow r in rows)
            {
                string f = Fault(r);
                if (f != null) return "cagepets: FAIL " + f;
                if (r.Pet != null) pets++;
            }
            return pets == 0 ? "cagepets: FAIL no pet under test" : "cagepets: PASS cages " + rows.Count + " pets " + pets + " alive";
        }
    }
}
