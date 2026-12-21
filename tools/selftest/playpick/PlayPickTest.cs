using System;
using Ts3Fixes;
class PlayPickTest
{
    static int bad;
    static void Eq<T>(T a, T b, string n) { if (!Equals(a, b)) { Console.WriteLine("FAIL " + n + ": " + a + " != " + b); bad++; } }
    static int Main()
    {
        var C = typeof(CloudedPlayPickCore);
        Eq(CloudedPlayPickCore.Action(true, true, true), CloudedPlayPickCore.kNone, "has a Sim: nothing");
        Eq(CloudedPlayPickCore.Action(false, true, true), CloudedPlayPickCore.kWake, "far held: wake");
        Eq(CloudedPlayPickCore.Action(false, true, false), CloudedPlayPickCore.kWake, "far held, not eligible: still wake (record is ours)");
        Eq(CloudedPlayPickCore.Action(false, false, true), CloudedPlayPickCore.kMake, "queued / simless: make");
        Eq(CloudedPlayPickCore.Action(false, false, false), CloudedPlayPickCore.kNone, "away, dead, odd: not made");
        Eq(CloudedPlayPickCore.MakeAfterWake(false, true), true, "wake left no Sim: make");
        Eq(CloudedPlayPickCore.MakeAfterWake(true, true), false, "wake made it: no second make");
        Eq(CloudedPlayPickCore.MakeAfterWake(false, false), false, "wake, not eligible: no make");
        Eq(CloudedPlayPickCore.Owed(false, true), true, "owed");
        Eq(CloudedPlayPickCore.Owed(true, true), false, "has Sim: not owed");
        Eq(CloudedPlayPickCore.Owed(false, false), false, "away: not owed");
        Eq(CloudedPlayPickCore.On(true, true, true, true), true, "on");
        Eq(CloudedPlayPickCore.On(false, true, true, true), false, "switch off");
        Eq(CloudedPlayPickCore.On(true, false, true, true), false, "cloudedborn off");
        Eq(CloudedPlayPickCore.On(true, true, false, true), false, "native not live");
        Eq(CloudedPlayPickCore.On(true, true, true, false), false, "no lot");
        Eq(CloudedPlayPickCore.Line(0xAB, true, true, 4, 0), "cloudedborn: play pick lot=0x00000000000000AB born=1 paged=1 made=4 left=0", "line");
        Eq(CloudedPlayPickCore.Line(1, false, false, 0, 2), "cloudedborn: play pick lot=0x0000000000000001 born=0 paged=0 made=0 left=2", "line, failure");
        Eq(CloudedPlayPickCore.WaitMore(true, 0), true, "born: wait");
        Eq(CloudedPlayPickCore.WaitMore(false, 0), false, "in: no wait");
        Eq(CloudedPlayPickCore.WaitMore(true, CloudedPlayPickCore.kCeilingMs - 1), true, "born below ceiling: wait");
        Eq(CloudedPlayPickCore.WaitMore(true, CloudedPlayPickCore.kCeilingMs), false, "ceiling: stop");
        Eq(CloudedPlayPickCore.kCeilingMs >= 30000, true, "ceiling is long");
        Console.WriteLine(bad == 0 ? "playpick: all cases passed" : "playpick: " + bad + " FAILED");
        return bad == 0 ? 0 : 1;
    }
}
