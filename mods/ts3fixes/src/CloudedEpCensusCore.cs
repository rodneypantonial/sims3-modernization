using System.Collections.Generic;

namespace Ts3Fixes
{
    // docs/370 §162: pure rules of the EP census fixes (compiles alone in tools/selftest/epcensus). No game types.
    public static class CloudedEpCensusCore
    {
        public const int kOriginNone = 0, kOriginSpawnerSpirit = 1, kOriginSocialJig = 2;
        public const uint kRowPaged = 0x00800000u;   // = CloudedCore.kFlagPaged (re-cloud page row)

        // A: Spirit / D: social jig out of the census only when its class matches the recorded origin (made this session by
        // SpiritMaker.MakeSpiritFromSpawner, or a SocialJig started after EA's world start); a saved or class-only match counts.
        public static bool TransientOut(int origin, bool isSpirit, bool isSocialJig)
        {
            return (origin == kOriginSpawnerSpirit && isSpirit) || (origin == kOriginSocialJig && isSocialJig);
        }

        // B: EA's TravelComplete treasure roll, replayed only on a born row's page-in after this world's TravelComplete. A re-cloud
        // row (kRowPaged) comes back from its page as saved: looted chests and empty spawn points stay so (no second roll).
        public static bool TreasureRollDue(bool travelDone, bool lifted, uint rowFlags)
        {
            return travelDone && lifted && (rowFlags & kRowPaged) == 0;
        }

        // B: the objects the roll made (on the lot after it, not before), to the kept list
        public static List<ulong> Made(List<ulong> before, List<ulong> after)
        {
            Dictionary<ulong, bool> had = new Dictionary<ulong, bool>();
            foreach (ulong v in before) had[v] = true;
            List<ulong> r = new List<ulong>();
            foreach (ulong v in after) if (!had.ContainsKey(v)) { had[v] = true; r.Add(v); }
            return r;
        }

        // C: a no-argument void instance method is called through a bound delegate (MethodInfo.Invoke on a method we swapped
        // throws TargetException: the swap moves the class word to the hook class); anything else keeps Invoke
        public static bool BindCall(bool isStatic, bool returnsVoid, int paramCount, bool hasTarget)
        {
            return !isStatic && returnsVoid && paramCount == 0 && hasTarget;
        }
    }
}
