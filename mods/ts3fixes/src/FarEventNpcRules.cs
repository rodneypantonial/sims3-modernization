namespace Ts3Fixes
{
    // Far events lane F3: pure decision, checked offline (tools/selftest/farevents).
    static class FevNpcRules
    {
        // Is EA's party (stage alarm and pulse) still stopped for this record? Staging: the core is building it under a view.
        // Held: the lot is clouded, or the core keeps a loaded lot after a load (Far). Past the ceiling EA runs on, so a
        // party the core never ends does not live forever.
        // mutant: ["a resumed party stays stopped", "phase != FevPhase.Held && phase != FevPhase.Staging", "false"]
        // mutant: ["a household party stopped", "if (hh || ", "if ("]
        // mutant: ["no ceiling", "|| now >= ceiling", ""]
        // mutant: ["a shown lot stays stopped", "!shown || far", "true"]
        // mutant: ["a loaded lot after a load runs on", "|| far", ""]
        // mutant: ["a party being built runs on", "phase == FevPhase.Staging || ", ""]
        public static bool Stopped(FevPhase phase, bool hh, bool shown, bool far, long now, long ceiling)
        {
            if (hh || now >= ceiling || (phase != FevPhase.Held && phase != FevPhase.Staging)) return false;
            return phase == FevPhase.Staging || !shown || far;
        }
    }
}
