// docs/12392 section 1.2: the household test for the clouding question only (pure; game reads in CloudedScope.cs).
namespace Ts3Fixes
{
    public static class CloudScopeCore
    {
        // household answers (0..10), then the two non-household answers
        public const int kGone = 0, kThrew = 1, kNotLive = 2, kNoActive = 3, kSelected = 4, kNoDesc = 5, kActiveHh = 6,
                         kWasHh = 7, kKin = 8, kLinked = 9, kRecord = 10, kOtherHh = 11, kNoHh = 12;

        // first hit decides, in the order of docs/12392 1.2; kThrew is the caller's catch
        public static int Decide(bool gone, bool live, bool activeNull, bool selected, bool descNull, bool hhNull,
                                 bool sameHh, bool wasHh, bool kin, bool linked, bool record)
        {
            if (gone) return kGone;
            if (!live) return kNotLive;
            if (activeNull) return kNoActive;
            if (selected) return kSelected;
            if (descNull) return kNoDesc;
            if (sameHh) return kActiveHh;
            if (!hhNull) return kOtherHh;
            if (wasHh) return kWasHh;
            if (kin) return kKin;
            if (linked) return kLinked;
            if (record) return kRecord;
            return kNoHh;
        }

        public static bool Household(int code) { return code <= kRecord; }

        static readonly string[] sNames = { "gone", "threw", "not-live", "no-active", "selected", "no-desc", "active-hh",
                                            "was-hh", "kin", "linked", "record", "other-hh", "no-hh" };
        // an unknown code reads as a failed read: household
        public static string Name(int code) { return code < 0 || code >= sNames.Length ? sNames[kThrew] : sNames[code]; }

        // row 12: a dead Sim without a clear grave owner and a lamp genie count as the player's
        public static bool Record(bool dead, bool graveFound, bool graveMoveable, bool graveIdOwn, bool lampGenie)
        {
            return lampGenie || (dead && (!graveFound || graveMoveable || graveIdOwn));
        }
    }
}
