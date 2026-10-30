using System;

namespace Ts3Fixes
{
    // Game-independent rules of the aggressive save cleanup (SaveCleanupSpread.cs, docs/14 §8). Self-check:
    // tools/selftest/savecleanup.
    public static class SaveCleanupCore
    {
        // Outfit categories a dead, non-instantiated human loses (values of Sims3.SimIFace.CAS.OutfitCategories): what
        // stays is Naked (base), Everyday (urnstone thumbnail, ghost fallback), Special and Supernatural (occult forms
        // a resurrected Sim can still need); the description's default outfit is kept in any category.
        public static readonly uint[] kDeadRemovableOutfits = {
            4u,      // Formalwear
            8u,      // Sleepwear
            16u,     // Swimwear
            32u,     // Athletic
            64u,     // Singed
            128u,    // MartialArts
            256u,    // Career
            512u,    // AuxCareer
            1024u,   // Makeover
            2048u,   // SkinnyDippingTowel
            32768u,  // Massage
            65536u,  // ChildImagination
            262144u, // Outerwear
        };

        public static bool DeadOutfitRemovable(uint category)
        {
            return Array.IndexOf(kDeadRemovableOutfits, category) >= 0;
        }

        // Quiet long enough for the aggressive relationship rule: days since the last talk, or since the state began when
        // the pair never talked (WhenLastTalked unset). A clock that went back counts as not quiet.
        public static bool QuietFor(bool neverTalked, double daysSinceTalk, double daysInState, double quietDays)
        {
            double days = neverTalked ? daysInState : daysSinceTalk;
            return quietDays > 0 && days >= quietDays;
        }
    }
}
