using System;
using Ts3Fixes;

// Offline self-check of CompatResolveCore (docs/328 §7): the runtime precedence table, its hook slots, the loaded-assembly
// match and the survey stop test.
static class CompatResolveTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    static void Main()
    {
        CompatResolveCore.Target[] t = CompatResolveCore.Targets;
        // every entry has a hook slot, slots are unique per kind, no entry twice
        for (int i = 0; i < t.Length; i++)
        {
            int s = CompatResolveCore.Slot(t, i);
            Check(s >= 0, "slot for " + t[i].Type);
            for (int k = 0; k < i; k++)
            {
                Check(!(t[k].Kind == t[i].Kind && CompatResolveCore.Slot(t, k) == s), "unique slot " + t[i].Type);
                Check(!(t[k].Asm == t[i].Asm && t[k].Type == t[i].Type && t[k].Method == t[i].Method), "listed once " + t[i].Type);
            }
            string fix = new string[] { "cleanupvfx", "lifeguardquit", "stairwaitend", "harvestextras", "wishupdatelost", "doorgen", "doorgen", "boatroamcap" }[t[i].Kind];
            Check(t[i].Fix == fix, "fix name matches kind " + t[i].Type);
            string m = new string[] { "Cleanup", "SurveyLot", "OnPortalStart", "DoHarvest", "Update", "AddOccultType", "Remove", "Run" }[t[i].Kind];
            Check(t[i].Method == m, "method matches kind " + t[i].Type);
        }
        // a fixture table: more entries of a kind than slots -> the extra one gets -1
        CompatResolveCore.Target[] many = new CompatResolveCore.Target[3];
        for (int i = 0; i < 3; i++) many[i] = new CompatResolveCore.Target(CompatResolveCore.SurveyLot, "lifeguardquit", "A" + i, "T" + i, "SurveyLot", "fixture");
        Check(CompatResolveCore.Slot(many, 0) == 0 && CompatResolveCore.Slot(many, 1) == -1 && CompatResolveCore.Slot(many, 2) == -1, "slots run out: -1");

        // loaded match: only listed assemblies, table order, each entry once even if the name repeats
        CompatResolveCore.Target[] fx = {
            new CompatResolveCore.Target(CompatResolveCore.Cleanup, "cleanupvfx", "ModA", "A.X", "Cleanup", "fixture"),
            new CompatResolveCore.Target(CompatResolveCore.Cleanup, "cleanupvfx", "ModB", "B.Y", "Cleanup", "fixture"),
            new CompatResolveCore.Target(CompatResolveCore.Cleanup, "cleanupvfx", "ModA", "A.Z", "Cleanup", "fixture") };
        int[] l = CompatResolveCore.Loaded(fx, new string[] { "mscorlib", "Sims3GameplaySystems", "ModA", "ModA", "ts3fixes" });
        Check(l.Length == 2 && l[0] == 0 && l[1] == 2, "loaded: ModA entries only, in order (" + string.Join(",", Array.ConvertAll(l, x => x.ToString())) + ")");
        Check(CompatResolveCore.Loaded(fx, new string[] { "mscorlib", "Sims3GameplaySystems" }).Length == 0, "no mod loaded: nothing");
        Check(CompatResolveCore.Loaded(fx, new string[] { "moda" }).Length == 0, "assembly names match case-sensitively");
        Check(CompatResolveCore.Loaded(t, new string[] { "Sims3GameplaySystems", "Sims3GameplayObjects", "Sims3StoreObjects", "ts3fixes" }).Length == 0, "game assemblies alone: no target");

        // survey stop: the mod's own exit test (no occupation or no job), not EA's Lifeguard class test
        Check(CompatResolveCore.SurveyStop(false, false), "no occupation: stop");
        Check(CompatResolveCore.SurveyStop(true, false), "occupation without a job (quit or fired mid-shift): stop");
        Check(!CompatResolveCore.SurveyStop(true, true), "on the job: the mod's loop runs");

        string line = CompatResolveCore.Line(fx[0], "1234abcd", "ok");
        Check(line == "compat precedence: cleanupvfx on A.X.Cleanup (ModA 1234abcd): ok", "log line format (" + line + ")");

        Console.WriteLine(sFails == 0 ? "compatresolve selftest: ok" : "compatresolve selftest: " + sFails + " FAIL");
        Environment.Exit(sFails == 0 ? 0 : 1);
    }
}
