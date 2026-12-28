using System;
using System.Collections.Generic;
using Ts3Fixes;

static class ResortStaffTest
{
    static int sFail;
    static void Eq(string name, object got, object want) { if (!Equals(got, want)) { sFail++; Console.WriteLine("FAIL " + name + ": got " + got + " want " + want); } }

    static int Main()
    {
        const ulong lotA = 1, lotB = 2, lotC = 3;
        ResortStaffCore c = new ResortStaffCore();
        Eq("nothing out: a missing object's record goes", c.KeepOnPass(false, false), false);
        c.Out(lotA, new List<ulong> { 10, 11 });
        Eq("cloud-out keeps", c.KeepOnDispose(lotA, 10), true);
        Eq("sale on a loaded lot while A is out", c.KeepOnDispose(0, 20), false);
        Eq("object of another lot destroyed inside A's drop", c.KeepOnDispose(lotA, 20), false);
        Eq("drop of an unnoted lot", c.KeepOnDispose(lotB, 10), false);
        Eq("pass while A is out keeps", c.KeepOnPass(false, false), true);
        Eq("pass on a found object without a post deletes", c.KeepOnPass(true, true), false);
        c.Out(lotC, null);   // left out at world load, ids unknown
        Eq("unknown ids: dispose deletes", c.KeepOnDispose(lotC, 10), false);
        Eq("page-in of A gives its ids", c.In(lotA).Count, 2);
        Eq("only once", c.In(lotA).Count, 0);
        Eq("after A is in, C still protects", c.KeepOnPass(false, false), true);
        Eq("unknown ids: nothing to check", c.In(lotC).Count, 0);
        Eq("all in: a missing object's record goes", c.KeepOnPass(false, false), false);
        Eq("the native list alone protects", c.KeepOnPass(false, true), true);
        c.Out(lotB, new List<ulong> { 1 }); c.Clear();
        Eq("quit clears", c.Count, 0);

        Dictionary<ulong, string> r = new Dictionary<ulong, string> { { 10, "hired" }, { 30, "empty" } };
        string old;
        Eq("new id takes the record", ResortStaffCore.Move(r, 10ul, 30ul, out old), true);
        Eq("replaced record handed back", old, "empty");
        Eq("record under the new id", r[30], "hired");
        Eq("old id gone", r.ContainsKey(10), false);
        Eq("no record, no move", ResortStaffCore.Move(r, 77ul, 30ul, out old), false);
        Eq("and nothing lost", r[30], "hired");
        Eq("move to a free id", ResortStaffCore.Move(r, 30ul, 31ul, out old) && old == null && r[31] == "hired", true);
        Console.WriteLine(sFail == 0 ? "PASS resortstaff" : "FAIL resortstaff " + sFail);
        return sFail == 0 ? 0 : 1;
    }
}
