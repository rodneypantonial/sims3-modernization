using System;
using Ts3Fixes;

// Offline self-check of SaveCleanupCore (docs/14 §8).
static class SaveCleanupTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    static void Main()
    {
        // Sims3.SimIFace.CAS.OutfitCategories: Naked 1, Everyday 2, Special 131072, Supernatural 524288 must stay.
        foreach (uint keep in new uint[] { 1u, 2u, 131072u, 524288u })
            Check(!SaveCleanupCore.DeadOutfitRemovable(keep), "kept category " + keep);
        uint seen = 0;
        foreach (uint c in SaveCleanupCore.kDeadRemovableOutfits)
        {
            Check(c != 0 && (c & (c - 1)) == 0, "single flag " + c);         // one category each, no masks
            Check((c & 1048575u) == c, "inside CategoryMask " + c);
            Check((seen & c) == 0, "listed once " + c);
            seen |= c;
            Check(SaveCleanupCore.DeadOutfitRemovable(c), "removable " + c);
        }
        Check(SaveCleanupCore.kDeadRemovableOutfits.Length == 13, "13 categories");

        Check(SaveCleanupCore.QuietFor(false, 56, 0, 56), "talked 56 days ago");
        Check(!SaveCleanupCore.QuietFor(false, 55.9, 999, 56), "talked recently, old state");
        Check(SaveCleanupCore.QuietFor(true, 0, 60, 56), "never talked, old state");
        Check(!SaveCleanupCore.QuietFor(true, 999, 10, 56), "never talked, new state");
        Check(!SaveCleanupCore.QuietFor(false, -5, 999, 56), "clock went back");
        Check(!SaveCleanupCore.QuietFor(false, 999, 999, 0), "rule off at 0 days");

        Console.WriteLine(sFails == 0 ? "savecleanup selftest: ok" : "savecleanup selftest: " + sFails + " failures");
        Environment.Exit(sFails == 0 ? 0 : 1);
    }
}
