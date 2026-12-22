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
        Is("two failures", Failed(2).Blocked(7, C.kReadThrew, Npc, Free), "try 2 of 3");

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
        Is("first save, no old file", c.Copied("A", true, 2, 11), true);

        // the clear
        List<string> did = new List<string>();
        C.Step kill = i => did.Add("kill"), finish = i => did.Add("finish"), boom = i => { did.Add("kill"); throw new NullReferenceException(); };
        Is("changed to household", c.Clear(7, Player, Free, kill, i => false, finish, i => true), "household");
        Is("scope throws now", c.Clear(7, Unknown, Free, kill, i => false, finish, i => true), "household");
        Is("pregnant now", c.Clear(7, Npc, i => "pregnant", kill, i => false, finish, i => true), "pregnant");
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
