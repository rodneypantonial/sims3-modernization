using System;
using System.Collections.Generic;
using Ts3Fixes;
using A = Ts3Fixes.FarSceneActCore;

// Offline self-check of FarSceneActCore (farsceneact F7, farscenepacks F8 of the far-Sim liveness design 2026-12-18): row gates
// (switches, packs, ages, hours, household, stubs, off after 3 fails), the fade rule, name lists, the table's own shape, the line.
static partial class FarSceneActTest
{
    static int sFail;
    static void Eq(string what, object want, object got)
    {
        if (!Equals(want, got)) { sFail++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); }
    }

    static partial void Rule3Cases();   // go-live rule 3, table allow-list (Rule3Test.cs)

    static int Main()
    {
        // switches and packs: base rows need farsceneact; pack rows also farscenepacks and the pack
        Eq("base on", true, A.RowOn(A.PBase, true, false, false));
        Eq("base off", false, A.RowOn(A.PBase, false, true, true));
        Eq("pack on", true, A.RowOn(A.PLateNight, true, true, true));
        Eq("pack not installed", false, A.RowOn(A.PLateNight, true, true, false));
        Eq("pack switch off", false, A.RowOn(A.PLateNight, true, false, true));
        Eq("pack without the table", false, A.RowOn(A.PLateNight, false, true, true));

        // ages
        Eq("age teen in teen-up", true, A.AgeOk(A.ATeenUp, A.AT));
        Eq("age child not in teen-up", false, A.AgeOk(A.ATeenUp, A.AC));
        Eq("age unknown", false, A.AgeOk(A.AChildUp, 0));

        // hours: any, a window, a window past midnight
        Eq("any hour", true, A.HourOk(0, 0, 13.5f));
        Eq("ice cream 10", true, A.HourOk(10, 18, 10f));
        Eq("ice cream 18", false, A.HourOk(10, 18, 18f));
        Eq("ice cream 9.9", false, A.HourOk(10, 18, 9.9f));
        Eq("night 22", true, A.HourOk(20, 3, 22f));
        Eq("night 2", true, A.HourOk(20, 3, 2f));
        Eq("night 3", false, A.HourOk(20, 3, 3f));
        Eq("night 19", false, A.HourOk(20, 3, 19f));

        // Why: usable, pack, stub, unresolved, age or hour, household, off after 3 fails
        A c = new A();
        int fish = A.Find("fishing"), pic = A.Find("picnic"), ocean = A.Find("ocean"), bar = A.Find("ln-bar"), swing = A.Find("swing");
        Eq("fishing usable", null, c.Why(fish, true, false, true, A.AY, 12f, true, true));
        Eq("fishing table off", "packoff", c.Why(fish, false, true, true, A.AY, 12f, true, true));
        Eq("fishing unresolved", "unresolved", c.Why(fish, true, false, true, A.AY, 12f, true, false));
        Eq("fishing child", "age-hour", c.Why(fish, true, false, true, A.AC, 12f, true, true));
        Eq("swing adult", "age-hour", c.Why(swing, true, false, true, A.AA, 12f, true, true));
        Eq("ocean stub", "stub", c.Why(ocean, true, false, true, A.AY, 12f, true, true));
        Eq("picnic no household", "nohh", c.Why(pic, true, false, true, A.AY, 12f, false, true));
        Eq("picnic household", null, c.Why(pic, true, false, true, A.AY, 12f, true, true));
        Eq("bar day", "age-hour", c.Why(bar, true, true, true, A.AY, 12f, true, true));
        Eq("bar night", null, c.Why(bar, true, true, true, A.AY, 23f, true, true));
        Eq("bar no pack", "packoff", c.Why(bar, true, true, false, A.AY, 23f, true, true));
        Eq("bar packs off", "packoff", c.Why(bar, true, false, true, A.AY, 23f, true, true));
        Eq("fail 1", false, c.Fail(fish));
        Eq("fail 2", false, c.Fail(fish));
        Eq("fail 2 still usable", null, c.Why(fish, true, false, true, A.AY, 12f, true, true));
        Eq("fail 3 off", true, c.Fail(fish));
        Eq("fail 3 off why", "off", c.Why(fish, true, false, true, A.AY, 12f, true, true));
        Eq("fail 4 not off again", false, c.Fail(fish));
        Eq("rowoff once", 1L, c.K[A.RowOff]);
        Eq("failed counted", 4L, c.K[A.Failed]);
        Eq("other row still on", null, c.Why(pic, true, false, true, A.AY, 12f, true, true));
        c.Show(pic);
        Eq("shown", 1, c.RowShown[pic]);

        // fade: outfit, the row's own state, not routing
        Eq("fade", true, A.LooksRight(true, true, false));
        Eq("fade routing", false, A.LooksRight(true, true, true));
        Eq("fade other activity", false, A.LooksRight(true, false, false));
        Eq("fade outfit loading", false, A.LooksRight(false, true, false));

        // names: exact members of a '|' list
        Eq("name in", true, A.NameIn("PlayPoolAlone|PlayPool", "PlayPool"));
        Eq("name prefix", false, A.NameIn("PlayPoolAlone|PlayPool", "Play"));
        Eq("name longer", false, A.NameIn("WorkOut", "WorkOutX"));
        Eq("name empty", false, A.NameIn("", "WorkOut"));
        Eq("find none", -1, A.Find("nope"));

        // start rotates over all rows
        A r = new A();
        int s0 = r.Start(), s1 = r.Start();
        Eq("start rotates", (s0 + 1) % A.kRows.Length, s1);
        for (int i = 2; i < A.kRows.Length; i++) r.Start();
        Eq("start wraps", s0, r.Start());

        // the table: names unique, the design's 9 base rows (ocean not built), object rows complete, packs and ages sane
        HashCheck();
        string[] baseRows = { "fishing", "pool", "ocean", "grill", "picnic", "chess", "reading", "workout", "swing" };
        foreach (string b in baseRows) { int i = A.Find(b); Eq("base row " + b, true, i >= 0 && A.kRows[i].Pack == A.PBase); }
        int nBase = 0;
        foreach (A.Row x in A.kRows)
        {
            if (x.Pack == A.PBase) nBase++;
            Eq(x.Name + " pack", true, Array.IndexOf(new int[] { A.PBase, A.PLateNight, A.PGen, A.PPets, A.PShow, A.PSeasons, A.PUni, A.PIsland }, x.Pack) >= 0);
            Eq(x.Name + " ages", true, x.Ages != 0 && (x.Ages & ~A.AChildUp) == 0);
            Eq(x.Name + " def", true, x.Def.StartsWith("Sims3.") && x.Def.IndexOf(' ') < 0);
            Eq(x.Name + " fade", true, x.Fade.Length > 0 && x.Fade.IndexOf(' ') < 0);
            Eq(x.Name + " object", x.Target == A.TObject, x.Obj.Length > 0);
            Eq(x.Name + " hours", true, x.From >= 0 && x.From < 24 && x.To >= 0 && x.To < 24);
            if (x.Pack == A.PGen) Eq(x.Name + " children only", A.AC, x.Ages);
            if (x.Pack == A.PLateNight && x.Name != "ln-foodtruck") Eq(x.Name + " at night", true, A.HourOk(x.From, x.To, 23f) && !A.HourOk(x.From, x.To, 12f));
        }
        Eq("base rows", baseRows.Length, nBase);
        Eq("dance floor not autonomous (tuning)", false, A.kRows[A.Find("ln-dancefloor")].Auto);
        Eq("busker not built (a Sim target)", A.TSim, A.kRows[A.Find("st-busker")].Target);

        // counters and the line
        Eq("names", A.kK, A.kName.Length);
        A l = new A();
        Eq("line idle", "farsceneact: x live=0 asked=0 norow=0 stub=0 packoff=0 unresolved=0 placed=0 nospot=0 pushed=0 refused=0 farsimForgedPush=0 shown=0 failed=0 rowoff=0 nohh=0 errors=0", l.Line("x", 0));
        l.RowTried[fish] = 2; l.Show(fish); l.Fail(fish);
        Eq("line row", true, l.Line("x", 1).EndsWith(" fishing=1/1/2"));
        l.Clear();
        Eq("clear", 0L, l.K[A.Shown]);
        Eq("clear row", 0, l.RowShown[fish]);

        Rule3Cases();
        Console.WriteLine(sFail == 0 ? "farsceneact: all checks passed" : "farsceneact: " + sFail + " FAILED");
        return sFail == 0 ? 0 : 1;
    }

    static void HashCheck()
    {
        Dictionary<string, bool> seen = new Dictionary<string, bool>();
        foreach (A.Row x in A.kRows) { Eq("unique " + x.Name, false, seen.ContainsKey(x.Name)); seen[x.Name] = true; }
    }
}
