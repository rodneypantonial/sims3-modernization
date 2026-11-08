namespace Ts3Fixes
{
    // Game-independent parts of the H4 goal-validation work (docs/250), checked offline by tools/selftest/h4core.
    public static class H4Core
    {
        // docs/250 §7.0 gvattr: source class of a plan for ts3native's [GoalValidRO] Attr (UserDiag op 35), in ts3native's order:
        // 0 none (no script task), 1 the watchdog's idle check, 2 the stuck check, 3 the route's own Sim task, 4 another task,
        // 5 another of our own checks (SafeSpot, routable checks, unseen fallback legs)
        public const int kSrcNone = 0, kSrcWatchdog = 1, kSrcStuck = 2, kSrcOwn = 3, kSrcForeign = 4, kSrcOwnCheck = 5;
        public static int SrcClass(bool watchdogCheck, bool stuckCheck, bool ownCheck, bool simTask, bool anyTask)
        {
            if (watchdogCheck) return kSrcWatchdog;
            if (stuckCheck) return kSrcStuck;
            if (ownCheck) return kSrcOwnCheck;
            if (simTask) return kSrcOwn;
            return anyTask ? kSrcForeign : kSrcNone;
        }

        // scope for the same message: 2 = unseen non-household (UfWhy 0 only), 1 = a seen NPC, 0 = household, selected or unknown
        public static int Scope(int ufWhy, bool seenNpc) { return ufWhy == 0 ? 2 : seenNpc ? 1 : 0; }

        public static uint Message(int cls, int scope) { return (uint)(cls & 0xFF) | (uint)(scope & 0xFF) << 8; }
    }
}
