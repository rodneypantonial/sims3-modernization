namespace Ts3Fixes
{
    // Pure decisions of FarSimSearch.cs (far-Sim must-fix M2, docs/handoff/far-search-1212.md): when EA's opportunity search may make
    // one far Sim live, and which far Sim fits. Fits repeats EA's own test per search type (SocialComponent.FindSimsOfRelationshipType
    // and GetAcquaintanceOrHigherSims) on the description; EA's method is asked again afterwards, so EA has the last word.
    // No game types: compiled offline by tools/selftest/farsimsearch.
    public static class FarSimSearchCore
    {
        // search types; KNone = not handled (roles, services, ghosts, travel, lot or source lookups)
        public const int KNone = 0, KAcquaintance = 1, KYaAcquaintance = 2, KNonFriendCoworker = 3, KInvitableCoworker = 4, KCelebrity = 5,
            KStranger = 6, KJoblessStranger = 7, KJobless = 8, KPregnant = 9, KNonHouseholdAdult = 10, KRandomAdult = 11,
            KChildTeenAcquaintance = 12, KChildTeen = 13, KChild = 14, KHasBoyfriend = 15, KHasGirlfriend = 16, KSpecific = 17, KSingle = 18, kK = 19;

        // facts of one candidate, asked only when needed
        public const int FOtherHousehold = 0, FHomeWorld = 1, FChildUp = 2, FYaUp = 3, FYaOrAdult = 4, FChild = 5, FTeen = 6, FMet = 7,
            FWrongLtr = 8, FSchoolCoworker = 9, FCoworker = 10, FStrangerOrAcquaintance = 11, FInvitable = 12, FCelebrity = 13, FFriends = 14,
            FStrangers = 15, FSkill = 16, FJobless = 17, FPregnant = 18, FHasHome = 19, FBlood = 20, FPartnerIsMale = 21, FPartnerIsFemale = 22,
            FNoPartner = 23, FNamed = 24, kF = 25;
        public delegate bool Probe(int fact);

        // FHomeWorld is asked for every type: FindSimOfRelationshipType drops a Sim of another world from its pick, so building one is a waste.
        public static bool Fits(int kind, Probe p)
        {
            if (kind <= KNone || kind >= kK || !p(FOtherHousehold) || !p(FHomeWorld)) return false;
            switch (kind)
            {
                case KAcquaintance: return p(FChildUp) && p(FMet) && !p(FWrongLtr);
                case KYaAcquaintance: return p(FYaUp) && p(FMet) && !p(FWrongLtr);
                case KNonFriendCoworker: return p(FSchoolCoworker) && p(FStrangerOrAcquaintance);
                case KInvitableCoworker: return p(FCoworker) && p(FInvitable);
                case KCelebrity: return p(FCelebrity) && !p(FFriends);
                case KStranger: return p(FYaUp) && p(FStrangers) && p(FSkill);
                case KJoblessStranger: return p(FYaUp) && p(FJobless) && p(FStrangers) && p(FSkill);
                case KJobless: return p(FYaUp) && p(FJobless);
                case KPregnant: return p(FPregnant) && !p(FWrongLtr);
                case KNonHouseholdAdult: return p(FYaUp) && p(FHasHome) && !p(FBlood) && !p(FWrongLtr);
                case KRandomAdult: return p(FYaUp) && !p(FWrongLtr);
                case KChildTeenAcquaintance: return (p(FChild) || p(FTeen)) && p(FMet) && !p(FWrongLtr);
                case KChildTeen: return (p(FChild) || p(FTeen)) && !p(FWrongLtr);
                case KChild: return p(FChild) && !p(FWrongLtr);
                case KHasBoyfriend: return p(FPartnerIsMale);
                case KHasGirlfriend: return p(FPartnerIsFemale);
                case KSpecific: return p(FNamed);
                case KSingle: return p(FYaOrAdult) && p(FNoPartner);
            }
            return false;
        }

        // Fewer than the caller asked for. FindAllSims passes int.MaxValue and some requirement checks pass a guid as max: above
        // kCounted (and for max <= 0, where EA stops at the first Sim) only an empty answer is too few. A named Sim is one Sim.
        public const int kCounted = 20;
        public static bool TooFew(int kind, int count, int max)
        {
            return kind == KSpecific || max < 1 || max > kCounted ? count == 0 : count < max;
        }

        // May this call make one Sim live? Order: the cheap "nobody is away" answer first, then scope, then EA's own answer.
        public const int AOff = 0, ANotHousehold = 1, AType = 2, AEnough = 3, ALimited = 4, ASearch = 5;
        public static int Decide(bool on, int away, bool askerPlayer, int kind, int count, int max, long now, long last, long gap)
        {
            if (!on || away <= 0) return AOff;
            if (!askerPlayer) return ANotHousehold;
            if (kind <= KNone || kind >= kK) return AType;
            if (!TooFew(kind, count, max)) return AEnough;
            if (last >= 0 && now >= last && now - last < gap) return ALimited;   // now < last: another world, the clock went back
            return ASearch;
        }

        // A candidate may be built: never household, selected or unknown scope; without a body; at a spot nobody sees.
        public static bool MayWake(bool player, bool hasSim, bool valid, bool spotUnseen) { return !player && !hasSim && valid && spotUnseen; }

        // Mutants (node tools/harness/run-mutants.ts mods/ts3fixes/src/FarSimSearchCore.cs --check "node tools/selftest/farsimsearch/run.ts")
        // mutant: ["searches with nobody away", "if (!on || away <= 0) return AOff;", "if (!on) return AOff;"]
        // mutant: ["searches with the switch off", "if (!on || away <= 0) return AOff;", "if (away <= 0) return AOff;"]
        // mutant: ["an NPC's search wakes Sims", "if (!askerPlayer) return ANotHousehold;", ""]
        // mutant: ["no rate limit", "now - last < gap) return ALimited;", "now - last < 0) return ALimited;"]
        // mutant: ["clock going back blocks for ever", "last >= 0 && now >= last &&", "last >= 0 &&"]
        // mutant: ["unlimited max is never enough", "max < 1 || max > kCounted ?", "max < 1 ?"]
        // mutant: ["counted search stops at one", "count == 0 : count < max", "count == 0 : count == 0"]
        // mutant: ["named Sim asked twice", "kind == KSpecific || max < 1", "max < 1"]
        // mutant: ["household candidate", "return !player && !hasSim", "return !hasSim"]
        // mutant: ["live candidate", "return !player && !hasSim && valid", "return !player && valid"]
        // mutant: ["built in view", "&& valid && spotUnseen;", "&& valid;"]
        // mutant: ["own household fits", "!p(FOtherHousehold) || ", ""]
        // mutant: ["acquaintance never met", "case KAcquaintance: return p(FChildUp) && p(FMet)", "case KAcquaintance: return p(FChildUp)"]
        // mutant: ["blood relative fits", "&& !p(FBlood)", ""]
        // mutant: ["friend celebrity fits", "p(FCelebrity) && !p(FFriends)", "p(FCelebrity)"]
        // mutant: ["employed stranger fits jobless", "case KJoblessStranger: return p(FYaUp) && p(FJobless)", "case KJoblessStranger: return p(FYaUp)"]
        // mutant: ["skill range ignored", "case KStranger: return p(FYaUp) && p(FStrangers) && p(FSkill);", "case KStranger: return p(FYaUp) && p(FStrangers);"]
    }
}
