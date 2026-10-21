using System;

namespace Ts3Fixes
{
    // Game-independent parts of ErrorTrapSpread.cs (docs/146), kept apart for the offline self-check
    // (tools/selftest/errortrapspread). Who runs the check: OverwatchSpreadCore.Decide (same rule).
    public static class ErrorTrapSpreadCore
    {
        // Public static int on NRaas.ErrorTrap in ErrorTrap builds that spread their load-up scan themselves
        // (docs/data/upstream/nraas-errortrap-spread-scan.patch). Present = their spreading wins, ours stays off.
        public const string MarkerField = "SpreadScanVersion";

        public const int kSliceUs = 2000;  // inventory pass: sleep one tick after this much work

        // Only looks for the field: reading it would run ErrorTrap's static constructor before the game does.
        public static bool HasMarker(Type errorTrap) { return OverwatchSpreadCore.HasMarker(errorTrap, MarkerField); }

        public static bool SliceFull(long elapsedUs) { return elapsedUs >= kSliceUs; }
    }
}
