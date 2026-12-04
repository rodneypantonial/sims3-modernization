using System;
using Ts3Fixes;

// Self-check of the clouded lever 3 world-type rules (mods/ts3fixes/src/CloudedWorldTypesCore.cs, docs/370 §45).
static class CloudedWorldTypesTest
{
    static int sFail;
    static void Check(bool ok, string what) { if (!ok) { sFail++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        // rule 12: off (or no hook) = every future-world lot; on = residential only; other worlds never
        Check(CloudedWorldTypes.FutureRefuses(true, false, true, false), "off refuses a future commercial lot");
        Check(CloudedWorldTypes.FutureRefuses(true, true, false, false), "no hook refuses a future commercial lot");
        Check(!CloudedWorldTypes.FutureRefuses(true, true, true, false), "on lets a future commercial lot be born");
        Check(CloudedWorldTypes.FutureRefuses(true, true, true, true), "on keeps a future residential lot (descendant pick)");
        Check(!CloudedWorldTypes.FutureRefuses(false, true, true, true) && !CloudedWorldTypes.FutureRefuses(false, false, false, true), "no rule 12 off future worlds");

        // spawner quiet: vacation always pinned (first-arrival rolls); future only with the lever; warnings always pinned
        Check(CloudedWorldTypes.SpawnerQuiet(false, false, false, false, false), "home world quiet");
        Check(!CloudedWorldTypes.SpawnerQuiet(false, true, false, true, true), "vacation pinned even with the lever");
        Check(!CloudedWorldTypes.SpawnerQuiet(true, false, false, false, true), "future pinned with the lever off");
        Check(!CloudedWorldTypes.SpawnerQuiet(true, false, false, true, false), "future pinned without the hook");
        Check(CloudedWorldTypes.SpawnerQuiet(true, false, false, true, true), "future quiet with the lever");
        Check(!CloudedWorldTypes.SpawnerQuiet(true, false, true, true, true), "warnings pin");

        // pins on a future world with the lever
        Check(CloudedWorldTypes.Pin(true, true, false) == CloudedWorldTypes.kPinCauseEffect, "cause-effect spawner pins");
        Check(CloudedWorldTypes.Pin(true, false, true) == CloudedWorldTypes.kPinTimeStatue, "time statue pins");
        Check(CloudedWorldTypes.Pin(true, false, false) == null, "plain object no pin");
        Check(CloudedWorldTypes.Pin(false, true, true) == null, "no lever pin off future / lever off");

        // arrival-pass replay
        Check(CloudedWorldTypes.Replay(-1, true) == 0, "pass not run: no replay");
        Check(CloudedWorldTypes.Replay(0, true) == 0, "clean pass: no replay");
        Check(CloudedWorldTypes.Replay(1, false) == 0 && CloudedWorldTypes.Replay(2, false) == 0, "lot paged in before the pass: EA covered it");
        Check(CloudedWorldTypes.Replay(1, true) == (CloudedWorldTypes.kReplayClean | CloudedWorldTypes.kReplayMeteor), "dirty non-dystopia: meteor + clean");
        Check(CloudedWorldTypes.Replay(2, true) == CloudedWorldTypes.kReplayClean, "dirty dystopia: clean only");

        Console.WriteLine(sFail == 0 ? "cloudedworldtypes ok" : sFail + " FAIL");
        return sFail == 0 ? 0 : 1;
    }
}
