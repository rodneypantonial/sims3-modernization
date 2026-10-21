using System;
using System.Reflection;

namespace Ts3Fixes
{
    // Game-independent parts of OverwatchSpread.cs (docs/145), kept apart for the offline self-check
    // (tools/selftest/overwatchspread).
    public static class OverwatchSpreadCore
    {
        // Public static int on NRaas.Overwatch in Overwatch builds that spread the nightly cleanups themselves
        // (docs/data/upstream/nraas-overwatch-staggered-cleanup.patch). Present = their spreading wins, ours stays off.
        public const string MarkerField = "StaggeredCleanupVersion";

        public const int kGapMinutes = 10;   // sim-minutes between two cleanup types (same default as the upstream patch)
        public const int kSliceUs = 2000;    // inventory pass: sleep one tick after this much work...
        public const int kMaxPerSlice = 25;  // ...or after this many inventories, whichever comes first

        public enum Mode { Theirs, Ours, Upstream }

        // Who runs tonight's cleanups. Ours only with the switch on, our hook in place and no spreading Overwatch build.
        public static Mode Decide(bool switchOn, bool hookReady, bool upstreamMarker, bool fakeUpstream)
        {
            if (upstreamMarker || fakeUpstream) return Mode.Upstream;
            return switchOn && hookReady ? Mode.Ours : Mode.Theirs;
        }

        // Only looks for the field: reading its value would run Overwatch's static constructor before the game does.
        public static bool HasMarker(Type overwatch) { return HasMarker(overwatch, MarkerField); }

        public static bool HasMarker(Type owner, string field)
        {
            if (owner == null) return false;
            FieldInfo f = owner.GetField(field, BindingFlags.Public | BindingFlags.Static);
            return f != null && f.FieldType == typeof(int);
        }

        public static float SlotMinutes(int index, int gapMinutes) { return index * (float)gapMinutes; }

        public static bool SliceFull(int inventories, long elapsedUs) { return inventories >= kMaxPerSlice || elapsedUs >= kSliceUs; }
    }
}
