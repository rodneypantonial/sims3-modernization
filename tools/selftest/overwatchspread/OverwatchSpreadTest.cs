using System;
using Ts3Fixes;

// Offline self-check of OverwatchSpreadCore (docs/145): who runs the nightly cleanups, the upstream marker, slots, slices.
static class OverwatchSpreadTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    // Stand-ins for NRaas.Overwatch with and without the upstream marker.
    class OverwatchWithMarker { public static readonly int StaggeredCleanupVersion = 1; }
    class OverwatchWithoutMarker { public static readonly int kSomethingElse = 1; }
    class OverwatchWrongMarker { public static readonly string StaggeredCleanupVersion = "1"; }
    class OverwatchPrivateMarker { static readonly int StaggeredCleanupVersion = 1; }

    static int Main()
    {
        OverwatchSpreadCore.Mode ours = OverwatchSpreadCore.Mode.Ours, theirs = OverwatchSpreadCore.Mode.Theirs, up = OverwatchSpreadCore.Mode.Upstream;
        // yield path: the marker (real or faked) wins over everything, also over a switch that is on
        Check(OverwatchSpreadCore.Decide(true, true, true, false) == up, "marker present, switch on -> upstream");
        Check(OverwatchSpreadCore.Decide(true, true, false, true) == up, "faked marker, switch on -> upstream");
        Check(OverwatchSpreadCore.Decide(false, false, true, false) == up, "marker present, hook absent -> upstream");
        Check(OverwatchSpreadCore.Decide(true, true, false, false) == ours, "switch on, hook in -> ours");
        Check(OverwatchSpreadCore.Decide(false, true, false, false) == theirs, "switch off -> theirs");
        Check(OverwatchSpreadCore.Decide(true, false, false, false) == theirs, "hook missing -> theirs");

        Check(OverwatchSpreadCore.HasMarker(typeof(OverwatchWithMarker)), "public static int marker found");
        Check(!OverwatchSpreadCore.HasMarker(typeof(OverwatchWithoutMarker)), "no marker");
        Check(!OverwatchSpreadCore.HasMarker(typeof(OverwatchWrongMarker)), "marker of another type ignored");
        Check(!OverwatchSpreadCore.HasMarker(typeof(OverwatchPrivateMarker)), "non-public marker ignored");
        Check(!OverwatchSpreadCore.HasMarker(null), "no Overwatch type");

        // every cleanup type gets its own slot, gap apart, the first at once
        for (int i = 1; i < 30; i++)
            Check(OverwatchSpreadCore.SlotMinutes(i, OverwatchSpreadCore.kGapMinutes) - OverwatchSpreadCore.SlotMinutes(i - 1, OverwatchSpreadCore.kGapMinutes) == OverwatchSpreadCore.kGapMinutes, "slot " + i + " gap");
        Check(OverwatchSpreadCore.SlotMinutes(0, OverwatchSpreadCore.kGapMinutes) == 0f, "first slot at once");
        Check(OverwatchSpreadCore.SlotMinutes(19, OverwatchSpreadCore.kGapMinutes) < 24 * 60, "20 types fit in one sim-day");

        Check(!OverwatchSpreadCore.SliceFull(0, 0), "empty slice");
        Check(OverwatchSpreadCore.SliceFull(OverwatchSpreadCore.kMaxPerSlice, 0), "slice full by count");
        Check(OverwatchSpreadCore.SliceFull(1, OverwatchSpreadCore.kSliceUs), "slice full by time");

        Console.WriteLine(sFails == 0 ? "overwatchspread selftest: PASS" : "overwatchspread selftest: " + sFails + " FAIL");
        return sFails == 0 ? 0 : 1;
    }
}
