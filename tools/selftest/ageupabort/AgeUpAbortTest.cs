using System;
using Ts3Fixes;

// Offline self-check of AgeUpAbortCore (issue #166 build 32, docs/512): every exception kind x task field x deferred flag x switch.
static class AgeUpAbortTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    // Model of EA's PreInstantiateSim [EA 1.69 IL]: a deferred flag ages the Sim with no age check; the regular age-up leaves the flag.
    static int AgeAfterAbort(bool on)
    {
        int age = 0; bool deferred = true;
        int d = AgeUpAbortCore.Decide(new NullReferenceException(), true, deferred, on);
        if (AgeUpAbortCore.ClearDeferred(d)) deferred = false;
        age++;                  // regular age-up of the made Sim
        if (deferred) age++;    // next creation
        return age;
    }

    static void Main()
    {
        Exception[] es = { new NullReferenceException(), new InvalidOperationException(), new OperationCanceledException(), null };
        bool[] tf = { false, true };
        foreach (Exception e in es)
            foreach (bool taskNull in tf)
                foreach (bool deferred in tf)
                    foreach (bool on in tf)
                    {
                        bool ours = e is NullReferenceException && taskNull && deferred;
                        int want = !ours ? AgeUpAbortCore.kPass : on ? AgeUpAbortCore.kCaught : AgeUpAbortCore.kSeen;
                        Check(AgeUpAbortCore.Decide(e, taskNull, deferred, on) == want,
                            (e != null ? e.GetType().Name : "null") + " taskNull=" + taskNull + " deferred=" + deferred + " on=" + on);
                    }
        Check(AgeUpAbortCore.Decide(new NullReferenceException(), false, true, true) == AgeUpAbortCore.kPass, "a null reference with the builder still there is not ours");
        Check(AgeUpAbortCore.Decide(new NullReferenceException(), true, false, true) == AgeUpAbortCore.kPass, "after the wait (deferred already cleared) it is not ours");
        // 2026-11-12 report (paparazzo role NPC, InstantiateOffScreen, rc1111c): NRE on the Done read after Simulator.Sleep(0),
        // task field null. Decide takes no scope, so an off-screen role NPC decides like any Sim.
        Check(AgeUpAbortCore.Decide(new NullReferenceException(), true, true, true) == AgeUpAbortCore.kCaught, "11-12 paparazzo: aborted during the wait, still deferred, switch on: caught");
        Check(AgeUpAbortCore.Decide(new NullReferenceException(), true, false, true) == AgeUpAbortCore.kPass, "11-12 paparazzo: a second instantiation finished the age-up (deferred cleared): rethrown, else Instantiate makes a duplicate Sim");
        Check(AgeAfterAbort(true) == 1, "a caught Sim ages once");
        Check(AgeAfterAbort(false) == 2, "switch off: the flag stays (EA throws there in game)");
        Check(!AgeUpAbortCore.ClearDeferred(AgeUpAbortCore.kPass) && !AgeUpAbortCore.ClearDeferred(AgeUpAbortCore.kSeen), "flag untouched when not caught");
        foreach (bool failed in tf) foreach (bool sim in tf)
            Check(AgeUpAbortCore.DropPartial(failed, sim) == (failed && !sim), "DropPartial " + failed + sim);
        // docs/1024 §4: both faults are fixed in every scope; the scope only picks the counter. PlayerDesc args: descNull,
        // householdNull, activeNull, sameHousehold, selectedOrSelectable.
        string[] names = { "household", "selected", "unknown scope", "NPC" };
        bool[] scopes = { PlayerScopeCore.PlayerDesc(false, false, false, true, false), PlayerScopeCore.PlayerDesc(false, false, false, false, true),
            PlayerScopeCore.PlayerDesc(false, true, false, false, false), PlayerScopeCore.PlayerDesc(false, false, false, false, false) };
        for (int i = 0; i < 4; i++)
        {
            bool player = scopes[i];
            Check(player == (i < 3), names[i] + " scope");
            Check(AgeAfterAbort(true) == 1, names[i] + ": second age-up fixed");
            Check(AgeUpAbortCore.DropPartial(true, false), names[i] + ": late failed build, partial outfits dropped");
            Check(!AgeUpAbortCore.DropPartial(false, false) && !AgeUpAbortCore.DropPartial(false, true), names[i] + ": healthy age-up untouched");
            Check(!AgeUpAbortCore.ClearDeferred(AgeUpAbortCore.kPass), names[i] + ": no abort, flag untouched");
            Check(AgeUpAbortCore.ActedSlot(AgeUpAbortCore.kAbortSlots, player) == (i < 3 ? 9846 : 9847), names[i] + ": abort counter");
            Check(AgeUpAbortCore.ActedSlot(AgeUpAbortCore.kDropSlots, player) == (i < 3 ? 9849 : 9850), names[i] + ": drop counter");
        }
        Console.WriteLine(sFails == 0 ? "ageupabort selftest: ok" : "ageupabort selftest: " + sFails + " FAIL");
        Environment.Exit(sFails == 0 ? 0 : 1);
    }
}
