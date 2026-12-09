using System;
using System.Collections.Generic;
using Ts3Fixes;

// Self-check of the frozen page-out's pure half (mods/ts3fixes/src/CloudedFrozenPageOutCore.cs, docs/399 S1).
// Lines starting "LINE " are the log lines the runner matches against the queue regexes.
static class FrozenTest
{
    static int sFail;
    static void Check(bool ok, string what) { if (!ok) { sFail++; Console.WriteLine("FAIL " + what); } }
    static List<ulong> Ids(int n, ulong b) { List<ulong> l = new List<ulong>(); for (int i = 0; i < n; i++) l.Add(b + (ulong)i); return l; }

    static int Main()
    {
        // InsertAct: the whole truth table
        Check(FrozenPageOutCore.InsertAct(false, false, false) == FrozenPageOutCore.kActNone, "off + not frozen: none");
        Check(FrozenPageOutCore.InsertAct(false, true, false) == FrozenPageOutCore.kActNone, "switch off: none even when frozen");
        Check(FrozenPageOutCore.InsertAct(true, false, false) == FrozenPageOutCore.kActNone && FrozenPageOutCore.InsertAct(true, false, true) == FrozenPageOutCore.kActNone, "not frozen: none for NPC and household");
        Check(FrozenPageOutCore.InsertAct(true, true, false) == FrozenPageOutCore.kActRefuse, "frozen + NPC: refuse");
        Check(FrozenPageOutCore.InsertAct(true, true, true) == FrozenPageOutCore.kActFlush, "frozen + household / selected / unknown scope: vanilla insert (flush)");
        // cap: 30 s, strictly over
        Check(!FrozenPageOutCore.TimedOut(1000, 1000 + 30000000L) && FrozenPageOutCore.TimedOut(1000, 1001 + 30000000L) && !FrozenPageOutCore.TimedOut(5, 6), "cap: over 30 s only");
        Check(FrozenPageOutCore.kCapUs == 30000000L, "decision 4: 30 s");
        // shift / time left / out clock
        Check(FrozenPageOutCore.ShiftTicks(900, 400) == 500 && FrozenPageOutCore.ShiftTicks(400, 400) == 0 && FrozenPageOutCore.ShiftTicks(100, 400) == 0, "shift = frozen time, never negative");
        Check(FrozenPageOutCore.TimeLeft(1000, 400, 900, true) == 600 && FrozenPageOutCore.TimeLeft(1000, 400, 900, false) == 100, "time left counts from the freeze, not from now");
        Check(FrozenPageOutCore.OutClock(true, 400, 900) == 400 && FrozenPageOutCore.OutClock(false, 400, 900) == 900, "out clock = freeze ticks when frozen");
        // Hook A decision
        Check(FrozenPageOutCore.SkipManager(true, true, false), "frozen lot, not exempt: skip");
        Check(!FrozenPageOutCore.SkipManager(true, true, true), "household scope on the lot: the manager runs");
        Check(!FrozenPageOutCore.SkipManager(true, false, false) && !FrozenPageOutCore.SkipManager(false, true, false), "other lot / nothing frozen: runs");
        // end check
        FrozenPageOutCore.EndResult ok = FrozenPageOutCore.EndCheck(0x7D6F001A00D62480UL, Ids(5, 0x100), new List<ulong>());
        Check(ok.Ok && ok.Census == 5 && ok.Dropped == 5 && ok.Lines.Count == 1, "end check ok");
        Check(ok.Lines[0] == "recloud: frozen-check lot=0x7D6F001A00D62480 census=5 dropped=5 ok", "ok line text: " + ok.Lines[0]);
        Console.WriteLine("LINE " + ok.Lines[0]);
        FrozenPageOutCore.EndResult miss = FrozenPageOutCore.EndCheck(0x7D6F001A00D62480UL, Ids(5, 0x100), new List<ulong> { 0x102 });
        Check(!miss.Ok && miss.Missing.Count == 1 && miss.Extra.Count == 0 && miss.Dropped == 4, "a census id still on the lot = missing");
        Check(miss.Lines[0] == "recloud: FAIL frozen-check lot=0x7D6F001A00D62480 census=5 dropped=4 missing=[0000000000000102]", "missing line text: " + miss.Lines[0]);
        Console.WriteLine("LINE " + miss.Lines[0]);
        FrozenPageOutCore.EndResult extra = FrozenPageOutCore.EndCheck(0x7D6F001A00D62480UL, Ids(5, 0x100), new List<ulong> { 0x999 });
        Check(!extra.Ok && extra.Missing.Count == 0 && extra.Extra.Count == 1 && extra.Dropped == 5 && extra.Lines[0].Contains("extra=[0000000000000999]"), "an object not in the census = extra");
        Console.WriteLine("LINE " + extra.Lines[0]);
        FrozenPageOutCore.EndResult both = FrozenPageOutCore.EndCheck(0x7D6F001A00D62480UL, Ids(3, 0x100), new List<ulong> { 0x100, 0x999 });
        Check(!both.Ok && both.Lines.Count == 2 && both.Lines[0].Contains("missing=[") && both.Lines[1].StartsWith("recloud: FAIL frozen-check+ ") && both.Lines[1].Contains("extra=["), "missing and extra: two lines, the second a continuation");
        Console.WriteLine("LINE " + both.Lines[1]);
        Check(FrozenPageOutCore.EndCheck(1, new List<ulong>(), new List<ulong>()).Ok, "empty census, empty lot: ok");
        // duplicate ids in the census count once
        Check(FrozenPageOutCore.EndCheck(1, new List<ulong> { 5, 5, 6 }, new List<ulong>()).Census == 2, "census is a set");
        // splitting: a long id list stays under the cap, no id is cut, every id appears once
        FrozenPageOutCore.EndResult big = FrozenPageOutCore.EndCheck(0x7D6F001A00D62480UL, Ids(200, 0x1000), Ids(400, 0x1000 + 0x0));
        Check(big.Lines.Count > 3, "200 missing ids need several lines (" + big.Lines.Count + ")");
        int found = 0; bool under = true;
        foreach (string l in big.Lines)
        {
            if (l.Length > FrozenPageOutCore.kLineMax) under = false;
            if (!l.StartsWith("recloud: FAIL frozen-check")) under = false;
            int p = l.IndexOf("=[");
            if (p < 0 || !l.EndsWith("]")) { under = false; continue; }
            foreach (string id in l.Substring(p + 2, l.Length - p - 3).Split(',')) { if (id.Length == 16) found++; else under = false; }
        }
        Check(under, "every line under 480 characters, ids whole");
        Check(found == 400, "all 200 missing + 200 extra ids named once (found " + found + ")");
        Check(big.Lines[1].Contains("missing+=["), "a continuation names missing+");
        // line formats
        string done = FrozenPageOutCore.EndLine(false, 0x7D6F001A00D62480UL, "drop", 123.456, 9.94, null);
        string canc = FrozenPageOutCore.EndLine(true, 0x7D6F001A00D62480UL, "pre-write", 0.04, 0, "household");
        Console.WriteLine("LINE " + done); Console.WriteLine("LINE " + canc);
        Console.WriteLine("LINE " + FrozenPageOutCore.PathLine(0x7D6F001A00D62480UL));
        Check(done == "recloud: frozen done lot=0x7D6F001A00D62480 step=drop ms=123.5 max-slice-ms=9.9", "done line: " + done);
        Check(canc == "recloud: frozen cancel lot=0x7D6F001A00D62480 step=pre-write ms=0.0 max-slice-ms=0.0 why=household", "cancel line: " + canc);
        Check(FrozenPageOutCore.PathLine(0xABUL) == "recloud: frozen path=dirty lot=0x00000000000000AB", "path line");
        if (sFail == 0) Console.WriteLine("frozenpageout core ok");
        return sFail == 0 ? 0 : 1;
    }
}
