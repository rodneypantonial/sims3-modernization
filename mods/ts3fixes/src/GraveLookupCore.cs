namespace Ts3Fixes
{
    // Game-independent rules of GraveLookup.cs (docs/370 sec. 229.2). Self-check with mutants: tools/selftest/gravelookup.
    public static class GraveLookupCore
    {
        public const string kPageIn = "page-in", kBind = "bind";
        public const double kBudgetMs = 2000, kWindowMs = 10000;   // page-in time one burst of lookups may spend (Reconstitute The Dead asks for every dead Sim)

        // What a lookup (or the create step) that found no loaded grave does. null = no grave of this Sim is out: the caller goes on
        // as without clouding. kPageIn / kBind = bring the lot in / its lot came in, give the grave its Sim back now. Anything else
        // = refused, with this reason: no grave is returned and none may be made.
        public static string Decide(bool on, bool held, bool lotKnown, bool busy, bool saving, bool travelling, bool lotOut, bool awaitsCheck, bool urnLoaded, bool backedOff, double spentMs)
        {
            if (!on || !held) return null;
            if (saving) return "save-running";
            if (travelling) return "travelling";
            if (busy) return "page-in-running";
            if (!lotKnown) return "lot-unknown";
            if (lotOut) return backedOff ? "page-in-failed-before" : spentMs >= kBudgetMs ? "time-budget" : kPageIn;
            if (awaitsCheck) return kBind;
            return urnLoaded ? "page-out-running" : null;   // lot in, checked, and the urn is not there: that grave is gone, the player may repair it
        }

        public static bool Refused(string step) { return step != null && step != kPageIn && step != kBind; }

        public static bool NewWindow(double sinceMs) { return sinceMs < 0 || sinceMs > kWindowMs; }

        public static string Line(ulong lot, ulong sim, bool pagedIn, string reason, double ms)
        {
            return "gravelookup: lot=0x" + lot.ToString("X16") + " sim=0x" + sim.ToString("X16") + " result=" + (pagedIn ? "paged-in" : "refused") + " reason=" + reason + " ms=" + ms.ToString("F1", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
