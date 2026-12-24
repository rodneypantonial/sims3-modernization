namespace Ts3Fixes
{
    // Pure half of cloudedleftovers (docs/2016 part 3, docs/1024): who owns a thing that could be the household's, and what is done
    // with one that is. No game types: tools/selftest/cloudedleftovers compiles this file alone.
    public static class CloudedLeftoversCore
    {
        public const int kWhoHousehold = 0, kWhoOther = 1, kWhoUnknown = 2, kWhos = 3;
        public static string WhoName(int w) { return w == kWhoHousehold ? "household" : w == kWhoOther ? "other" : "unknown"; }

        // Only household refuses or is acted on; other and unknown page out with the lot and are not touched (Rodney 2026-12-24).
        // taken: out of an inventory of the active household. ownerOurs: the owner lot is the active household's home or property.
        // made: new on the lot while a household Sim was there, which other Sims' food and trash are too, so no proof.
        public static int Who(bool grave, bool taken, bool ownerKnown, bool onOwnLot, bool ownerHasHousehold, bool activeKnown, bool ownerOurs, bool made, bool unknownOrigin)
        {
            if (grave) return kWhoHousehold;
            if (ownerKnown && !onOwnLot && activeKnown && ownerOurs) return kWhoHousehold;
            if (taken) return kWhoHousehold;
            if (!ownerKnown) return kWhoUnknown;
            if (!onOwnLot) return ownerHasHousehold && !activeKnown ? kWhoUnknown : kWhoOther;
            return made || unknownOrigin ? kWhoUnknown : kWhoOther;
        }
    }
}
