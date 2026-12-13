using System;
using Ts3Fixes;

// Offline cases of CloudedAlarmCarryCore (docs/clouded-mutations-objtime.md §4). Prints PASS/FAIL lines; exit 1 on any FAIL.
static class AlarmCarryTest
{
    static int sFail;
    static void Ok(bool c, string m) { Console.WriteLine((c ? "PASS " : "FAIL ") + m); if (!c) sFail++; }

    static int Main()
    {
        // capture: only on, live, paged, non-Sim, AlwaysPersisted, yielding or not
        Ok(CloudedAlarmCarryCore.Capture(true, false, true, false, 0), "persisted alarm of a paged object is captured");
        Ok(!CloudedAlarmCarryCore.Capture(false, false, true, false, 0), "switch off: nothing");
        Ok(!CloudedAlarmCarryCore.Capture(true, true, true, false, 0), "cleared timer skipped");
        Ok(!CloudedAlarmCarryCore.Capture(true, false, false, false, 0), "owner not paged (kept / outside): it keeps its own alarm");
        Ok(!CloudedAlarmCarryCore.Capture(true, false, true, true, 0), "Sim owner never captured");
        Ok(!CloudedAlarmCarryCore.Capture(true, false, true, false, 1), "DeleteOnReset not carried");
        Ok(!CloudedAlarmCarryCore.Capture(true, false, true, false, 2), "NeverPersisted not carried");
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
        // kCloudedAlarmCarryAll (§4.2): what a save keeps, on the lot manager and Global, owner-less by anchor, never Sims
        Ok(CloudedAlarmCarryCore.CaptureAll(true, false, true, 0), "wide: AlwaysPersisted captured");
        Ok(CloudedAlarmCarryCore.CaptureAll(true, false, true, 1), "wide: DeleteOnReset captured (a save keeps it)");
        Ok(!CloudedAlarmCarryCore.CaptureAll(true, false, true, 2), "wide: NeverPersisted never");
        Ok(!CloudedAlarmCarryCore.CaptureAll(true, true, true, 0), "wide: cleared never");
        Ok(!CloudedAlarmCarryCore.CaptureAll(false, false, true, 0), "wide: off nothing");
        Ok(!CloudedAlarmCarryCore.CaptureAll(true, false, false, 0), "wide: not mine never");
        Ok(CloudedAlarmCarryCore.Mine(false, true, false, false, false), "mine: paged object owner");
        Ok(!CloudedAlarmCarryCore.Mine(false, true, true, true, false), "mine: Sim owner never (selected Sim, household)");
        Ok(!CloudedAlarmCarryCore.Mine(false, false, false, true, false), "mine: owner outside the page set keeps its alarm even if the target is paged");
        Ok(CloudedAlarmCarryCore.Mine(true, false, false, true, false), "mine: owner-less, anchor paged");
        Ok(!CloudedAlarmCarryCore.Mine(true, false, false, true, true), "mine: owner-less, Sim anchor never");
        Ok(!CloudedAlarmCarryCore.Mine(true, false, false, false, false), "mine: owner-less, anchor outside");
        Ok(CloudedAlarmCarryCore.RemoveStale(true, false), "Global stale removed at capture (no double fire)");
        Ok(CloudedAlarmCarryCore.RemoveStale(false, true), "owner-less lot stale removed at capture");
        Ok(!CloudedAlarmCarryCore.RemoveStale(false, false), "lot owner timer: Dispose clears it, nothing removed");
        Ok(CloudedAlarmCarryCore.ClosureField(true, false, false, false) == CloudedAlarmCarryCore.kFieldCopy, "closure null field copied");
        Ok(CloudedAlarmCarryCore.ClosureField(false, true, false, false) == CloudedAlarmCarryCore.kFieldCopy, "closure value field copied");
        Ok(CloudedAlarmCarryCore.ClosureField(false, false, true, false) == CloudedAlarmCarryCore.kFieldRemap, "closure object field remapped");
        Ok(CloudedAlarmCarryCore.ClosureField(false, false, true, true) == CloudedAlarmCarryCore.kFieldReject, "closure Sim field rejects");
        Ok(CloudedAlarmCarryCore.ClosureField(false, false, false, false) == CloudedAlarmCarryCore.kFieldReject, "closure interaction field rejects");
        Ok(CloudedAlarmCarryCore.TargetAll(false, false, false, false, true, false) == CloudedAlarmCarryCore.kTargetComponent, "component target");
        Ok(CloudedAlarmCarryCore.TargetAll(false, false, false, false, false, true) == CloudedAlarmCarryCore.kTargetClosure, "closure target");
        Ok(CloudedAlarmCarryCore.TargetAll(false, false, false, false, false, false) == CloudedAlarmCarryCore.kTargetOther, "helper target stays skip");
        Ok(CloudedAlarmCarryCore.TargetAll(false, false, true, true, false, true) == CloudedAlarmCarryCore.kTargetOther, "Sim target never, even with closure flag");
        Ok(CloudedAlarmCarryCore.TargetAll(false, true, true, false, false, false) == CloudedAlarmCarryCore.kTargetOwner, "wide keeps the owner kind");
        Ok(CloudedAlarmCarryCore.TargetAll(true, false, false, false, false, false) == CloudedAlarmCarryCore.kTargetOwner, "wide keeps the static kind");
        // full input tables: each rule against its sentence in docs/clouded-mutations-objtime.md §4 / §4.4
        bool[] B = { false, true };
        int bad = 0;
        foreach (bool on in B) foreach (bool cl in B) foreach (bool pg in B) foreach (bool sim in B) for (int ty = -1; ty <= 3; ty++)
        {
            bool want = false; if (on) if (!cl) if (pg) if (!sim) want = ty == 0;
            if (CloudedAlarmCarryCore.Capture(on, cl, pg, sim, ty) != want) bad++;
            want = false; if (on) if (!cl) if (pg) want = ty == 0 || ty == 1;
            if (CloudedAlarmCarryCore.CaptureAll(on, cl, pg, ty) != want) bad++;
        }
        Ok(bad == 0, "capture table, " + bad + " wrong");
        bad = 0;
        foreach (bool gl in B) foreach (bool ow in B) foreach (bool tk in B) for (int data = 0; data < 256; data++)
        {
            bool yields = (data / 64) % 2 == 1, want = false;   // Timer.mData bit 6
            if (!gl && ow && tk) want = !yields;
            if (CloudedAlarmCarryCore.Replays(gl, ow, data, tk) != want) bad++;
        }
        Ok(bad == 0, "replay table (a yielding alarm is never shifted: the catch-up does not fire it), " + bad + " wrong");
        bad = 0;
        for (int cap = 0; cap < 5; cap++) for (int back = 0; back < 5; back++) for (int nv = 0; nv < 3; nv++) for (int kl = 0; kl < 3; kl++)
            if (CloudedAlarmCarryCore.Unequal(cap, back, nv, kl) != (back + nv + kl != cap)) bad++;
        Ok(bad == 0, "unequal table, " + bad + " wrong");
        Ok(!CloudedAlarmCarryCore.PlaceholderRearm(true, false, false), "placeholder: no description, left alone (EA's callback would throw)");
        Ok(!CloudedAlarmCarryCore.PlaceholderRearm(false, true, false), "placeholder: the child still has its body, EA's swap is running");
        Ok(!CloudedAlarmCarryCore.PlaceholderRearm(false, false, true), "placeholder: alarm live, nothing (idempotent)");
        Ok(CloudedAlarmCarryCore.PlaceholderRearm(false, false, false), "placeholder: alarm missing, EA's alarm again");
        bad = 0;
        foreach (bool a in B) foreach (bool b in B) foreach (bool c in B) if ((a || b || c) && CloudedAlarmCarryCore.PlaceholderRearm(a, b, c)) bad++;
        for (int m = 0; m < 128; m++)
            if (CloudedAlarmCarryCore.ChildLost((m & 1) != 0, (m & 2) != 0, (m & 4) != 0, (m & 8) != 0, (m & 16) != 0, (m & 32) != 0, (m & 64) != 0) != (m == 1)) bad++;
        Ok(bad == 0, "placeholder and lost-child tables, " + bad + " wrong");
        Console.WriteLine(sFail == 0 ? "cloudedalarmcarry: PASS" : "cloudedalarmcarry: " + sFail + " FAIL");
        return sFail == 0 ? 0 : 1;
    }
}
