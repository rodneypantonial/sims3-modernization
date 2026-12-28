// docs/12387: pure rules of kCloudedVisitorClear (CloudedVisitorClear.cs). Offline check: tools/selftest/visitorclear/run.ts
namespace Ts3Fixes
{
    public static class CloudedVisitorClearCore
    {
        public const int kMay = 0, kHh = 1, kOdd = 2, kTied = 3, kSeen = 4, kKind = 5, kFadeNotBuilt = 6, kNoHome = 7, kFarRule = 8, kAgain = 9, kExt = 10, kN = 11;
        static readonly string[] sNames = { "may", "household", "odd", "tied", "seen", "kind", "fade-not-built", "no-home", "far-rule", "again", "other-method" };
        public static string Name(int why) { return why >= 0 && why < sNames.Length ? sNames[why] : "?"; }
        public const int kMaxSims = 20;
        public const double kAgainS = 3600;

        // Phase 1: our own answer (the far take). hh is not here: the caller asks it first, before any other method is asked.
        // odd: carried, rider, role, genie, imaginary, opportunity, situation; tied: pregnant, guest, romance, phone, acts with a household Sim;
        // kind: deer, raccoon, unicorn; pool: stray, wild horse, service Sim (they need the fade path, not built)
        public static int Ask(bool odd, bool tied, bool seen, bool kind, bool pool, bool hasHome, bool farRuleOk, bool again)
        {
            return odd ? kOdd : tied ? kTied : seen ? kSeen : kind ? kKind : pool ? kFadeNotBuilt : !hasHome ? kNoHome : !farRuleOk ? kFarRule : again ? kAgain : kMay;
        }

        public static bool Again(bool cleared, double sinceS) { return cleared && sinceS < kAgainS; }

        // all or nobody: every answer must be kMay and the lot holds at most kMaxSims of them
        public static bool All(int[] whys, int n)
        {
            if (n <= 0 || n > kMaxSims) return false;
            for (int i = 0; i < n; i++) if (whys[i] != kMay) return false;
            return true;
        }

        public static bool LotOut(bool removedThere, bool isOut) { return removedThere && isOut; }
    }
}
