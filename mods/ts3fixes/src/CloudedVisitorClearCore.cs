// docs/12387: pure rules of kCloudedVisitorClear (CloudedVisitorClear.cs). Offline check: tools/selftest/visitorclear/run.ts
using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    public static class CloudedVisitorClearCore
    {
        public const int kMay = 0, kHh = 1, kOdd = 2, kTied = 3, kSeen = 4, kKind = 5, kFade = 6, kNoHome = 7, kFarRule = 8, kAgain = 9, kExt = 10, kPool = 11, kItems = 12, kKnown = 13, kNoHh = 14, kLeaving = 15, kNeeded = 16, kNotReady = 17, kN = 18;
        static readonly string[] sNames = { "may", "household", "odd", "tied", "seen", "kind", "fade", "no-home", "far-rule", "again", "other-method", "pool-rule", "items", "known", "no-household", "leaving", "needed-no-rebuild", "type-not-ready" };
        public static string Name(int why) { return why >= 0 && why < sNames.Length ? sNames[why] : "?"; }
        public const int kMaxSims = 20;
        public const double kAgainS = 3600;

        // Phase 1: our own answer (the far take). hh is not here: the caller asks it first, before any other method is asked.
        // odd: carried, rider, role, genie, imaginary, opportunity, situation; tied: pregnant, guest, romance, phone, acts with a household Sim;
        // a townie the far rule refuses leaves by the fade when fadeOk (VcFadeable); holds blocks it too; a relationship does not
        // kind: deer, raccoon, unicorn; pool: stray, wild horse, service Sim: they leave by EA's fade (kFade) when their pool rule
        // holds, they hold nothing and have no relationship with a household Sim (known)
        public static int Ask(bool odd, bool tied, bool seen, bool kind, bool pool, bool poolOk, bool holds, bool known, bool hasHome, bool farRuleOk, bool fadeOk, bool again)
        {
            if (odd) return kOdd;
            if (tied) return kTied;
            if (seen) return kSeen;
            if (kind) return kKind;
            if (pool) return !poolOk ? kPool : holds ? kItems : known ? kKnown : again ? kAgain : kFade;
            if (!hasHome) return kNoHome;
            if (farRuleOk) return again ? kAgain : kMay;
            return !fadeOk ? kFarRule : holds ? kItems : again ? kAgain : kFade;
        }

        // a Sim without a household that is not ours: it stays only while in use, or while something needs what cannot be rebuilt
        public static int AskNoHh(bool odd, bool tied, bool seen, bool holds, bool needed, bool again)
        {
            return odd ? kOdd : tied ? kTied : seen ? kSeen : holds ? kItems : needed ? kNeeded : again ? kAgain : kFade;
        }

        // a household that just went null may come back (move); game minutes
        public const float kNoHhMin = 60;
        public static bool NoHhFresh(float since, float now) { return !(now - since >= kNoHhMin); }
        // Real time, as the scans are: at ultra speed two scans are hours of game time apart.
        public const long kNoHhAskUs = 60000000;
        // the start of the grace; one not asked about for kNoHhAskUs may have had a household in between, so it starts again
        public static float NoHhSince(bool known, float since, long askedUs, float now, long nowUs) { return known && nowUs - askedUs <= kNoHhAskUs ? since : now; }

        // off-duty service Sims that may leave, by ServiceType name
        static readonly string[] sServices = { "Maid", "PizzaDelivery", "Babysitter", "Repairman", "Burglar", "Police", "Repoman", "Firefighter" };
        // bed records in the per-save file, and the test op: never a household, selected or unknown-scope Sim (player = one of those)
        public static bool BedKeep(bool player) { return !player; }
        public static bool Allowed(string service) { return Array.IndexOf(sServices, service) >= 0; }

        public static bool Again(bool cleared, double sinceS) { return cleared && sinceS < kAgainS; }

        // when each lot or Sim was last acted on; a full table drops its oldest entry only (returned, 0 = none)
        public const int kKeep = 256;
        public static ulong Stamp(Dictionary<ulong, long> t, ulong key, long nowUs)
        {
            ulong old = 0; long at = long.MaxValue;
            if (t.Count >= kKeep && !t.ContainsKey(key))
            {
                foreach (KeyValuePair<ulong, long> e in t) if (e.Value < at) { old = e.Key; at = e.Value; }
                t.Remove(old);
            }
            t[key] = nowUs;
            return old;
        }
        public static bool Blocked(Dictionary<ulong, long> t, ulong key, long nowUs)
        {
            long at; bool had = t.TryGetValue(key, out at);
            return Again(had, (nowUs - at) / 1e6);
        }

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
