using System;
using Ts3Agent;

class AutonomyTest
{
    static int sFail;
    static void Check(bool ok, string what) { if (!ok) { sFail++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        // counters of four Sims: free, off by the game, ours already, ours taken back by the game
        int[] count = { 0, 1, 1, 0 }, ours = { 0, 0, 1, 1 };
        int changed = 0;
        for (int i = 0; i < count.Length; i++) { int d = AutonomyCore.Delta(false, ours[i], count[i] > 0); if (d > 0) { count[i]++; ours[i] = 1; changed++; } }
        Check(changed == 3, "all off changes 3");
        for (int i = 0; i < count.Length; i++) Check(count[i] > 0 && ours[i] == 1, "off " + i);
        for (int i = 0; i < count.Length; i++) Check(AutonomyCore.Delta(false, ours[i], true) == 0, "second call adds nothing " + i);
        for (int i = 0; i < count.Length; i++) { count[i] += AutonomyCore.Delta(true, ours[i], count[i] > 0); ours[i] = 0; }
        Check(count[0] == 0 && count[1] == 1 && count[2] == 0 && count[3] == 0, "way back: only ours taken");
        Check(AutonomyCore.Delta(true, 0, true) == 0, "not ours: kept");
        Console.WriteLine(sFail == 0 ? "autonomyall ok" : "autonomyall FAIL " + sFail);
        return sFail == 0 ? 0 : 1;
    }
}
