using System;
using Ts3Agent;

// Offline checks of RhInsideCore (rh_inside check, mods/ts3agent/src/plugin/RhInsideCore.cs).
static class RhInsideTest
{
    static int sFail, sRun;
    static void Check(string got, string want, string what)
    {
        sRun++;
        if (got != want) { sFail++; Console.WriteLine("FAIL " + what + ": got '" + got + "', want '" + want + "'"); }
    }

    // snapped: interaction "Work", target 3, start 5
    static string V(bool works, string type, ulong target, long start, bool inside, bool due)
    {
        return RhInsideCore.Verdict(false, true, "Work", 3, 5, works, type, target, start, inside, due);
    }

    static int Main()
    {
        Check(V(true, "Work", 3, 5, true, true), "same", "untouched worker");
        Check(V(false, "Work", 3, 5, false, false), "same", "same interaction wins over being outside");
        Check(V(true, "none", 0, 0, false, false), "shiftend", "NPC whose shift ended");
        Check(V(true, "Walk", 9, 8, true, false), "shiftend", "shift over, doing something else");
        Check(V(false, "none", 0, 0, false, false), "left", "visitor who left, never a fail");
        Check(V(false, "Walk", 9, 8, false, false), "left", "visitor who left and does something else");
        Check(RhInsideCore.Verdict(false, false, "Work", 3, 5, false, "Work", 3, 5, false, false), "lost", "Sim gone");
        Check(V(false, "none", 0, 0, true, false), "lost", "visitor inside without an interaction");
        Check(V(true, "none", 0, 0, false, true), "lost", "household worker dropped during the shift");
        Check(V(true, "Walk", 3, 5, true, true), "changed", "another interaction type");
        Check(V(false, "Work", 4, 5, true, false), "changed", "same type, new target");
        Check(V(false, "Work", 3, 6, true, false), "restarted", "same interaction, later start");
        Check(V(true, "Work", 3, 6, true, true), "restarted", "household worker restarted during the shift");
        Check(RhInsideCore.Verdict(true, false, "Work", 3, 5, true, "none", 0, 0, false, true), "", "skipped ejected Sim");
        ulong[] snapped = { 1, 2 };
        Check(RhInsideCore.New(new ulong[] { 1, 2 }, snapped, 0).ToString(), "0", "nobody new");
        Check(RhInsideCore.New(new ulong[] { 1, 7, 8 }, snapped, 0).ToString(), "2", "Sims that came in after the snap");
        Check(RhInsideCore.New(new ulong[] { 7 }, snapped, 7).ToString(), "0", "a skipped Sim is not new");
        Console.WriteLine((sFail == 0 ? "ok " : "FAILED ") + (sRun - sFail) + "/" + sRun);
        return sFail == 0 ? 0 : 1;
    }
}
