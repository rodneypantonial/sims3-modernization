using System;
using System.Collections.Generic;
using Ts3Fixes;
using D = Ts3Fixes.DirectSaveCore;
using U = Ts3Fixes.UnloadDesimCore;

static class DirectSaveTest
{
    static int bad;
    static void Is(object got, object want, string what) { if (!got.Equals(want)) { Console.WriteLine("FAIL " + what + ": " + got + ", want " + want); bad++; } }
    static string L(IEnumerable<ulong> l) { List<string> s = new List<string>(); foreach (ulong x in l) s.Add(x.ToString()); return string.Join(",", s.ToArray()); }

    static int Main()
    {
        // 1..4 ours, 5 household, 6 unknown scope (both kRsScope), 7 mid-fade, 8 the add fails, 9 the add does not stick; 2 twice
        Dictionary<ulong, int> armed = new Dictionary<ulong, int>();
        D c = new D();
        List<ulong> ids = new List<ulong>(new ulong[] { 1, 2, 2, 3, 4, 5, 6, 7, 8, 9 });
        D.Rule rule = delegate(ulong id) { return id == 5 || id == 6 ? U.kRsScope : U.kRsYes; };
        D.ArmedFn isArmed = delegate(ulong id) { return armed.ContainsKey(id); };
        D.RemoveFn remove = delegate(ulong id) { armed.Remove(id); };
        D.AddFn add = delegate(ulong id, double m)
        {
            if (id == 8) { armed[id] = 1; return false; }
            if (id == 9) return true;
            Is(armed.ContainsKey(id), false, "one alarm per NPC " + id);
            armed[id] = 1; return true;
        };
        c.Arm(ids, rule, delegate(ulong id) { return id == 7 ? D.kMidFade : D.kDirect; }, add, isArmed, remove);
        Is(L(c.Ids), "1,2,3,4", "armed");
        Is(L(armed.Keys), "1,2,3,4", "alarms: no household Sim, no leftover of a failed add");
        Is(L(ids), "5,6,7,8,9", "the rest goes to the fallback");
        Is(c.Held, 7, "held"); Is(c.Why[D.kDirect], 4, "direct"); Is(c.Why[D.kMidFade], 1, "midfade"); Is(c.Why[D.kError], 2, "error");

        // before the write: 2 got a Sim (no second one), 3's alarm vanished (made now), 4 became the player's
        armed.Remove(3);
        List<ulong> make = c.Recheck(delegate(ulong id) { return id == 2 ? U.kRsHasSim : id == 4 ? U.kRsScope : U.kRsYes; }, isArmed, remove);
        Is(L(make), "3", "missed NPC made"); Is(L(c.Ids), "1", "kept"); Is(L(armed.Keys), "1", "no duplicate, no player alarm");

        // after the write: one removal throws, the others still go, and it is tried again
        armed[2] = 1; c.Ids.Add(2);
        Is(c.Clear(delegate(ulong id) { if (id == 1) throw new Exception(); armed.Remove(id); }, isArmed), 1, "left after a throw");
        Is(L(armed.Keys), "1", "the other alarm is gone");
        Is(c.Clear(delegate(ulong id) { }, isArmed), 1, "a removal that did not take is left");
        Is(c.Clear(remove, isArmed), 0, "left"); Is(armed.Count, 0, "alarm left behind");

        Is(D.FireMin(0, 1), 2.0, "first"); Is(D.FireMin(3, 4), 2.75, "spread"); Is(D.FireMin(999, 1000) < 32, true, "span"); Is(D.FireMin(1, 1000) > D.FireMin(0, 1000), true, "order");
        Is(D.Sort(false, false, false, false, false, false), D.kDirect, "direct sort");
        for (int i = 1; i < 7; i++) Is(D.Sort(i == 1, i == 2, i == 3, i == 4, i == 5, i == 6), i, "sort " + i);

        // load: player/unknown scope with no Sim is EA's; a Sim already there is never sent home; gone ones drop
        Is(D.LoadRule(true, false, false), D.kLeave, "load household"); Is(D.LoadRule(true, true, false), D.kDrop, "load household with a Sim");
        Is(D.LoadRule(false, true, false), D.kDrop, "load has a Sim"); Is(D.LoadRule(false, false, true), D.kDrop, "load gone"); Is(D.LoadRule(false, false, false), D.kTake, "load take");

        // clouding on: held, never built here
        Is(D.HoldRule(U.kRsYes, true, true, false), D.kHoldFar, "far-held"); Is(D.HoldRule(U.kRsYes, true, true, true), D.kHoldFar, "far-held late");
        Is(D.HoldRule(U.kRsYes, true, false, false), D.kHoldWait, "waits for the far model"); Is(D.HoldRule(U.kRsYes, true, false, true), D.kHoldLater, "far model never came");
        Is(D.HoldRule(U.kRsYes, false, true, false), D.kHoldLater, "far-Sim cannot hold it"); Is(D.HoldRule(U.kRsAway, true, true, false), D.kHoldLater, "away");
        Is(D.HoldRule(U.kRsScope, true, true, false), D.kHoldEa, "hold household"); Is(D.HoldRule(U.kRsHasSim, true, true, false), D.kHoldDone, "hold has a Sim");
        Is(D.HoldRule(U.kRsDead, true, true, false), D.kHoldDone, "hold dead"); Is(D.HoldRule(U.kRsOdd, true, true, false), D.kHoldDone, "hold odd");
        Console.WriteLine(bad == 0 ? "directsave: all cases pass" : "directsave: " + bad + " FAIL");
        return bad == 0 ? 0 : 1;
    }
}
