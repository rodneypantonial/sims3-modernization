using System;
using Ts3Agent;

static class MeteorTargetTest
{
    static void Is(bool ok, string what) { if (!ok) throw new Exception("FAIL: " + what); }

    static int Main()
    {
        // candidate filter: armed narrows to the set, disarmed is EA's own
        Is(MeteorTargetCore.FilterPass(true, true) && !MeteorTargetCore.FilterPass(true, false), "armed: only the set");
        Is(MeteorTargetCore.FilterPass(false, false) && MeteorTargetCore.FilterPass(false, true), "disarmed: any lot");
        // destroyed early: nothing left and within the deadline, well before the 3 min first lightning
        Is(MeteorTargetCore.DestroyedEarly(0, 0f) && MeteorTargetCore.DestroyedEarly(0, 0.99f), "destroyed in time");
        Is(!MeteorTargetCore.DestroyedEarly(0, 1.0f) && !MeteorTargetCore.DestroyedEarly(1, 0f) && !MeteorTargetCore.DestroyedEarly(0, -1f), "late, left over or clock went back");
        Is(MeteorTargetCore.DestroyDeadlineMin + 2f <= MeteorTargetCore.LightningMinMinutes, "at least 2 sim min of margin before lightning");
        // impact is refused
        Is(MeteorTargetCore.ImpactRefusal(true) == "blast spread unbounded" && MeteorTargetCore.ImpactRefusal(false) == "", "impact refused");
        // verdict rows: pickOk, probeLive, hookCalls, drawn, switchOn, counterRise, destroyedEarly
        Is(MeteorTargetCore.Verdict(false, true, 1, "target", true, 1, true) == "HOLLOW pick", "no pick");
        Is(MeteorTargetCore.Verdict(true, false, 1, "target", true, 1, true) == "HOLLOW filter not live", "probe not live");
        Is(MeteorTargetCore.Verdict(true, true, 1, "target", true, 1, false).StartsWith("FAIL"), "not destroyed early is FAIL");
        Is(MeteorTargetCore.Verdict(true, true, 1, "decoy", false, 0, false).StartsWith("FAIL"), "not destroyed early is FAIL on the off arm too");
        Is(MeteorTargetCore.Verdict(true, true, 0, "none", true, 1, true).StartsWith("HOLLOW"), "spawn call never reached our draw");
        Is(MeteorTargetCore.Verdict(true, true, 1, "target", true, 1, true) == "PASS", "on arm pass");
        Is(MeteorTargetCore.Verdict(true, true, 1, "decoy", true, 1, true).StartsWith("FAIL"), "decoy drawn with the switch on");
        Is(MeteorTargetCore.Verdict(true, true, 1, "target", true, 0, true) == "HOLLOW no counter rise", "no counter rise");
        Is(MeteorTargetCore.Verdict(true, true, 1, "target", true, 2, true) == "HOLLOW no counter rise", "counter rose twice");
        Is(MeteorTargetCore.Verdict(true, true, 1, "none", true, 1, true) == "HOLLOW no lot drawn", "nothing drawn");
        Is(MeteorTargetCore.Verdict(true, true, 1, "decoy", false, 0, true) == "PASS off arm drew a decoy", "off arm decoy shows the test can fail");
        Is(MeteorTargetCore.Verdict(true, true, 1, "target", false, 0, true).StartsWith("NOTE"), "off arm drew the target by chance");
        Console.WriteLine("meteor target core ok");
        return 0;
    }
}
