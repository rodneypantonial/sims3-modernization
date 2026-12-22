using System;
using System.Collections.Generic;
using C = Ts3Fixes.ClearNpcCore;

static class ClearNpcTest
{
    static int sBad;
    static void Is(string what, object got, object want) { if (!Equals(got, want)) { sBad++; Console.WriteLine("FAIL " + what + ": got " + (got ?? "null") + ", want " + (want ?? "null")); } }
    static readonly C.ScopeFn Npc = i => C.kNpc, Player = i => C.kPlayer, Unknown = i => { throw new NullReferenceException(); };
    static readonly C.BlockFn Free = i => null;
    static readonly ulong[] One = { 7 }, None = { };
    static C Failed(int n) { C c = new C(); for (int a = 1; a <= n; a++) c.Note(a, One); return c; }

    static int Main()
    {
        // passing error: a good read starts the count again
        C c = Failed(2); c.Note(3, None); c.Note(4, One); Is("passing error", c.Fails(7), 1);
        c = Failed(2); c.Good(7); Is("made again between two saves", c.Fails(7), 0);
        c = new C(); c.Note(1, One); c.Note(1, One); Is("written again in one attempt", c.Fails(7), 1);

        // permanent NPC failure
        c = Failed(3);
        Is("read threw", c.Blocked(7, C.kReadThrew, Npc, Free), null);
        Is("make failed", c.Blocked(7, C.kMakeFailed, Npc, Free), null);
        Is("fade stuck", c.Blocked(7, C.kFadeStuck, Npc, Free), "its body cannot be ended");
        // household and selected are one answer of the scope; unknown scope is a throw or its own reason
        Is("household, selected", c.Blocked(7, C.kMakeFailed, Player, Free), "household");
        Is("scope throws", c.Blocked(7, C.kReadThrew, Unknown, Free), "household");
        Is("scope unreadable", c.Blocked(7, C.kScopeUnreadable, Npc, Free), "scope unreadable");
        Is("pregnant", c.Blocked(7, C.kMakeFailed, Npc, i => "pregnant"), "pregnant");
        Is("check throws", c.Blocked(7, C.kMakeFailed, Npc, i => { throw new InvalidOperationException(); }), "check threw InvalidOperationException");

        // copy first
        string[] ok = { null }, mixed = { null, "household" };
        Is("no copy yet", c.Plan(true, true, "A", ok), C.kCopy);
        Is("copy failed", c.Copied("A", true, -1, 11), false); Is("after a failed copy", c.Plan(true, true, "A", ok), C.kCopy);
        Is("copy not reached", c.Copied("A", true, 0, 11), false);
        Is("not armed", c.Copied("A", false, 1, 11), false);
        Is("the game wrote", c.Copied("A", true, 1, 0), false);
        Is("copied", c.Copied("A", true, 1, 11), true); Is("clear", c.Plan(true, true, "A", ok), C.kClear);
        Is("other save name", c.Plan(true, true, "B", ok), C.kCopy);
        Is("one household Sim too", c.Plan(true, true, "A", mixed), C.kRefuse);
        Is("off", c.Plan(false, true, "A", ok), C.kRefuse); Is("trip", c.Plan(true, false, "A", ok), C.kRefuse); Is("no name", c.Plan(true, true, null, ok), C.kRefuse);
        c.Written(); Is("copy is old after a write", c.Plan(true, true, "A", ok), C.kCopy);
        Is("first save, no old file", c.Copied("A", true, 2, 11), false); c.Sure("A", true); Is("native finds no file, but the list had one", c.Copied("A", true, 2, 11), false);
        c.Sure("N", false); Is("missing for the first time", c.Copied("N", true, 2, 11), false); c.Sure("N", false); Is("missing at two saves", c.Copied("N", true, 2, 11), true); Is("no old save: clear", c.Plan(true, true, "N", ok), C.kClear);

        // refusal 1 copies, save 2 clears
        c = Failed(1); Is("first refusal copies", c.Plan(true, true, "A", ok), C.kCopy); c.Copied("A", true, 1, 11);
        Is("same save again", c.Plan(true, true, "A", ok), C.kCopy);
        c.Note(2, new ulong[] { 7, 8 }); Is("a second Sim lost for the first time", c.Plan(true, true, "A", ok), C.kCopy);
        c.Note(3, One); Is("next save clears", c.Plan(true, true, "A", ok), C.kClear);
        c = Failed(1); c.Copied("A", true, 1, 11); c.Note(2, None); c.Note(3, One); Is("read well in between", c.Plan(true, true, "A", ok), C.kCopy);
        c = Failed(2); Is("second save, no copy proven", c.Plan(true, true, "A", ok), C.kCopy);

        // the copy-only save: 12, EA, 13, in that order; anything but 2 never reaches EA
        bool done; List<string> seq = new List<string>();
        Func<int, int, C.Carry> nat = (arm, res) => (op, lo, hi) => { seq.Add(op + ":" + lo); return op == 12 ? arm : res; };
        C.Write refuse = () => { seq.Add("ea"); return 11u; }, wrote = () => 0u, bad = () => { throw new InvalidOperationException(); };
        c = Failed(3); Is("copy run", c.CopyRun("A", nat(2, 1), refuse, out done), 11u); Is("copy run done", done, true); Is("order", string.Join(",", seq.ToArray()), "12:2,ea,13:0"); Is("then clear", c.Plan(true, true, "A", ok), C.kClear);
        foreach (int arm in new[] { -1, 0, 1 }) { seq.Clear(); Is("not 2", c.CopyRun("A", nat(arm, 1), refuse, out done), 11u); Is("not 2: EA not called", string.Join(",", seq.ToArray()), "12:2"); Is("not 2: no clear", done || c.Plan(true, true, "A", ok) == C.kClear, false); }
        seq.Clear(); Is("arm throws", c.CopyRun("A", (op, lo, hi) => { throw new MissingMethodException(); }, refuse, out done), 11u); Is("arm throws: EA not called", seq.Count, 0);
        foreach (int res in new[] { -1, 0 }) { c.CopyRun("A", nat(2, res), refuse, out done); Is("no copy " + res, done || c.Plan(true, true, "A", ok) == C.kClear, false); }
        Is("the game wrote anyway", c.CopyRun("A", nat(2, 1), wrote, out done), 0u); Is("written: no clear", done, false);
        seq.Clear(); bool threw = false; try { c.CopyRun("A", nat(2, 1), bad, out done); } catch (InvalidOperationException) { threw = true; }
        Is("EA throws: passed on", threw, true); Is("EA throws: request ended", seq[seq.Count - 1], "13:0"); Is("EA throws: no clear", c.Plan(true, true, "A", ok), C.kCopy);

        // Save As over an old name: its file is deleted before our hook
        c = Failed(3); Is("old save there", c.Sure("A", true), true); Is("just deleted", c.Sure("A", false), false); Is("missing twice", c.Sure("A", false), true);
        Is("another name", c.Sure("B", false), false); c.Written(); Is("written between", c.Sure("B", false), false);
        c.CopyRun("A", nat(2, 1), refuse, out done); Is("deleted, but copied", c.Sure("A", false), true);

        // no copy made, no copy promised
        c = Failed(1); Is("lost now", c.Lost, 1); c.Copied("A", true, 1, 11); Is("has a copy", c.HasCopy, true); c.Sure("N", false); c.Sure("N", false); c.Copied("N", true, 2, 11); Is("no old save, no copy", c.HasCopy, false);
        Is("text: name", C.AskText(1, "Ann Lee", true).Contains("one neighborhood Sim (Ann Lee)"), true); Is("text: name unreadable", C.AskText(2, "Ann Lee, ?", true).Contains("Ann"), false);
        Is("text: copy", C.AskText(1, "", true).Contains("backup copy"), true); Is("text: no copy", C.AskText(1, "", false).Contains("backup"), false);

        // the clear
        List<string> did = new List<string>();
        C.Step kill = i => did.Add("kill"), finish = i => did.Add("finish"), boom = i => { did.Add("kill"); throw new NullReferenceException(); };
        Is("changed to household", c.Clear(7, Player, Free, kill, i => false, finish, i => true), "household");
        Is("scope throws now", c.Clear(7, Unknown, Free, kill, i => false, finish, i => true), "household");
        Is("pregnant now", c.Clear(7, Npc, i => "pregnant", kill, i => false, finish, i => true), "pregnant");
        // the scope changes between the decision (Blocked) and the call: household or selected is the same answer
        int scope = C.kNpc; C.ScopeFn now = i => scope;
        Is("decision", c.Blocked(7, C.kMakeFailed, now, Free), null); scope = C.kPlayer; Is("household since the decision", c.Clear(7, now, Free, kill, i => false, finish, i => true), "household");
        Is("kill not found", c.Clear(7, Npc, Free, null, i => false, finish, i => true), "kill not found");
        Is("nothing touched", did.Count, 0); Is("not broken", c.Broken, null);
        Is("cleared", c.Clear(7, Npc, Free, kill, i => false, finish, i => true), null); Is("kill only", string.Join(",", did.ToArray()), "kill"); Is("count gone", c.Fails(7), 0);
        did.Clear(); Is("early return", c.Clear(7, Npc, Free, kill, i => true, finish, i => true), null); Is("finished", string.Join(",", did.ToArray()), "kill,finish");

        c = Failed(3); c.Copied("A", true, 1, 11);
        Is("throw midway", c.Clear(7, Npc, Free, boom, i => false, finish, i => true), "kill threw NullReferenceException");
        Is("later saves refused", c.Plan(true, true, "A", ok), C.kRefuse);
        did.Clear(); c.Clear(8, Npc, Free, kill, i => false, finish, i => true); Is("no second clear", did.Count, 0);
        c.Reset(true); Is("a trip keeps it", c.Broken != null, true); c.Reset(false); Is("a load ends it", c.Broken, null);
        c = Failed(3); Is("still there", c.Clear(7, Npc, Free, kill, i => false, finish, i => false), "still there after the clear"); Is("still there = broken", c.Broken != null, true);
        c = Failed(3); Is("finish throws", c.Clear(7, Npc, Free, kill, i => true, boom, i => true), "finish threw NullReferenceException");
        c = Failed(3); c.Copied("A", true, 1, 11); c.Reset(false); Is("world reset: count", c.Fails(7), 0); Is("world reset: copy", c.Plan(true, true, "A", ok), C.kCopy);

        Console.WriteLine(sBad == 0 ? "clearnpc ok" : "clearnpc: " + sBad + " failed");
        return sBad == 0 ? 0 : 1;
    }
}
