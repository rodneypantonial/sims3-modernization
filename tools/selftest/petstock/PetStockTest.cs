using System;
using Ts3Fixes;

static class PetStockTest
{
    static int sBad;
    static void Is(string what, object got, object want) { if (!Equals(got, want)) { sBad++; Console.WriteLine("FAIL " + what + ": got " + (got ?? "null") + ", want " + (want ?? "null")); } }

    // has[s] = the step whose candidates exist; cc = a step whose result fails the check
    static string Run(bool healthy, int[] counts, ulong seed, int cc, int throwing, out int step)
    {
        return PetStockCore.Pick<string>(healthy, counts, seed,
            delegate(int s, int i) { if (s == throwing) throw new Exception(); return s + ":" + i; },
            delegate(int s, string made) { return s != cc; },
            delegate(int s, Exception x) { }, out step);
    }

    static string Join(System.Collections.ArrayList l) { return l == null ? null : string.Join(",", (string[])l.ToArray(typeof(string))); }

    static int Main()
    {
        int step;
        for (int s = 1; s <= 5; s++)
        {
            int[] c = new int[5];
            for (int k = s - 1; k < 5; k++) c[k] = 1;
            Run(false, c, 0, 0, 0, out step);
            Is("step " + s, step, s);
        }
        int[] all = { 1, 1, 1, 1, 4 };
        Is("healthy untouched", Run(true, all, 0, 0, 0, out step), null);
        Is("CC part rejected", Run(false, all, 0, 1, 0, out step), "2:0");
        Is("a throwing step goes on", Run(false, all, 0, 0, 1, out step), "2:0");
        Is("EP5 missing", Run(false, new int[5], 7, 0, 0, out step), null);
        Is("EP5 missing step", step, 0);
        int[] only5 = { 0, 0, 0, 0, 4 };
        Is("seed picks", Run(false, only5, 6, 0, 0, out step), "5:2");
        ulong seed = PetStockCore.Seed(123, 2, 3, 4);
        Is("same pet same seed", PetStockCore.Seed(123, 2, 3, 4), seed);
        Is("other pet other seed", PetStockCore.Seed(124, 2, 3, 4) != seed, true);
        PetStockCore.OkFn ok = delegate(object o) { return ((string)o)[0] == 'v'; };
        Is("valid outfits survive", Join(PetStockCore.Mend(new[] { "v1", "v2" }, "new", ok)), "v1,v2");
        Is("unreadable replaced in place", Join(PetStockCore.Mend(new[] { "x", "v2", "x" }, "new", ok)), "new,v2");
        Is("unreadable dropped", Join(PetStockCore.Mend(new[] { "x", "v2" }, null, ok)), "v2");
        Is("empty gets made", Join(PetStockCore.Mend(null, "new", ok)), "new");
        Is("nothing left", PetStockCore.Mend(new[] { "x" }, null, ok), null);
        Console.WriteLine("petstock: " + (sBad == 0 ? "PASS" : sBad + " FAIL"));
        return sBad == 0 ? 0 : 1;
    }
}
