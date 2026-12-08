using System;
using Ts3Fixes;

// Offline cases of CloudedAlarmCarryCore (docs/clouded-mutations-objtime.md §4). Prints PASS/FAIL lines; exit 1 on any FAIL.
static class AlarmCarryTest
{
    static int sFail;
    static void Ok(bool c, string m) { Console.WriteLine((c ? "PASS " : "FAIL ") + m); if (!c) sFail++; }

    static int Main()
    {
        // capture: only on, live, paged, non-Sim, AlwaysPersisted, not yielding
        Ok(CloudedAlarmCarryCore.Capture(true, false, true, false, 0, false), "persisted alarm of a paged object is captured");
        Ok(!CloudedAlarmCarryCore.Capture(false, false, true, false, 0, false), "switch off: nothing");
        Ok(!CloudedAlarmCarryCore.Capture(true, true, true, false, 0, false), "cleared timer skipped");
        Ok(!CloudedAlarmCarryCore.Capture(true, false, false, false, 0, false), "owner not paged (kept / outside): it keeps its own alarm");
        Ok(!CloudedAlarmCarryCore.Capture(true, false, true, true, 0, false), "Sim owner never captured");
        Ok(!CloudedAlarmCarryCore.Capture(true, false, true, false, 1, false), "DeleteOnReset not carried");
        Ok(!CloudedAlarmCarryCore.Capture(true, false, true, false, 2, false), "NeverPersisted not carried");
        Ok(!CloudedAlarmCarryCore.Capture(true, false, true, false, 0, true), "yielding alarm not carried");
        // targets
        Ok(CloudedAlarmCarryCore.Target(true, false, false, false) == CloudedAlarmCarryCore.kTargetOwner, "static callback = owner kind");
        Ok(CloudedAlarmCarryCore.Target(false, true, true, false) == CloudedAlarmCarryCore.kTargetOwner, "owner target");
        Ok(CloudedAlarmCarryCore.Target(false, false, true, false) == CloudedAlarmCarryCore.kTargetObject, "other object target");
        Ok(CloudedAlarmCarryCore.Target(false, false, true, true) == CloudedAlarmCarryCore.kTargetOther, "Sim target never remapped");
        Ok(CloudedAlarmCarryCore.Target(false, false, false, false) == CloudedAlarmCarryCore.kTargetOther, "component / helper target skipped");
        // decide: owner, target, then startup wins (no double fire)
        Ok(CloudedAlarmCarryCore.Decide(true, true, false) == CloudedAlarmCarryCore.kRestore, "restore");
        Ok(CloudedAlarmCarryCore.Decide(true, true, true) == CloudedAlarmCarryCore.kSkipStartup, "startup armed the same callback: skip");
        Ok(CloudedAlarmCarryCore.Decide(false, true, true) == CloudedAlarmCarryCore.kSkipOwnerGone, "owner gone first");
        Ok(CloudedAlarmCarryCore.Decide(true, false, false) == CloudedAlarmCarryCore.kSkipTarget, "target gone");
        // time: replayed alarms keep their time left from the page-out, others keep their own time
        Ok(CloudedAlarmCarryCore.At(1000, 5000, 900, true) == 1000 + 4100, "replayed: shifted by the time out");
        Ok(CloudedAlarmCarryCore.At(1000, 5000, 900, false) == 1000, "not replayed: own time (EA's late fire)");
        Ok(CloudedAlarmCarryCore.At(1000, 800, 900, true) == 1000, "clock behind the page-out: unchanged");
        Ok(CloudedAlarmCarryCore.At(1000, 5000, 0, true) == 1000, "no page-out clock: unchanged");
        Console.WriteLine(sFail == 0 ? "cloudedalarmcarry: PASS" : "cloudedalarmcarry: " + sFail + " FAIL");
        return sFail == 0 ? 0 : 1;
    }
}
