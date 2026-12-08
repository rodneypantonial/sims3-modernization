namespace Ts3Fixes
{
    // CloudedVenues.cs VnDestPass, pure (test audit 12-08 gap 7; tools/selftest/cloudinggates area VEN). A destination on a born
    // (clouded) lot pages in: with the venue lever for everyone; without it only for a household / selected / unknown-scope actor
    // (docs/391 MP-2 cloudedhhdest, IsPlayerSim: unknown scope counts as household). A lot the sliced page-in already owns with its
    // ETA (docs/384 P3) or that backed off is left to that path.
    public static class CloudedVenuesCore
    {
        public const int kSkip = 0, kPageIn = 1, kHhPageIn = 2;
        // bornHere = listed in the clouded index (CbIndex >= 0); player = IsPlayerSim(actor), read only without the lever
        public static int Dest(bool leverOn, bool hasActor, bool cloudedBorn, bool bornHere, bool backedOff, bool sliceOwns, bool player)
        {
            if (!leverOn && (!hasActor || !cloudedBorn)) return kSkip;
            if (!bornHere || backedOff || sliceOwns) return kSkip;
            if (leverOn) return kPageIn;
            return player ? kHhPageIn : kSkip;
        }
    }
}
