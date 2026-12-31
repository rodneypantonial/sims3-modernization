using System;
using System.Collections.Generic;
using Ts3Fixes;

static class SliceTest
{
    static long t;
    static int fail;
    static void Check(bool ok, string what) { if (!ok) { fail++; Console.WriteLine("FAIL " + what); } }

    static int Main()
    {
        // each theft once over several ticks: 7 objects, 20 ms each, 50 ms a tick
        List<int> taken = new List<int>();
        int next = 0, ticks = 0, calls = 0;
        bool done = false;
        while (!done && ticks < 20)
        {
            ticks++;
            done = OsSliceCore.Walk(100, ref next, OsSliceCore.kLimitUs, delegate { return t; },
                delegate(int n) { calls++; if (taken.Count == 7) return false; Check(!taken.Contains(n), "twice " + n); taken.Add(n); t += 20000; return true; });
            if (ticks == 1) Check(!done && taken.Count == 3, "unfinished tick gives no result");
        }
        Check(done && taken.Count == 7 && ticks == 3, "all taken over 3 ticks, got " + taken.Count + " in " + ticks);
        Check(calls == 8, "no step after the end, calls " + calls);
        // a finished walk does nothing more
        Check(OsSliceCore.Walk(100, ref next, OsSliceCore.kLimitUs, delegate { return t; }, delegate(int n) { Check(false, "after end"); return true; }), "finished stays finished");
        // a big town where one step cannot finish: 100 dear verdicts of 20 ms in 50 ms steps, then a household Sim and a new route
        OsSliceCore.LotWalk<int> walk = new OsSliceCore.LotWalk<int>();
        List<int> town = new List<int>(); for (int i = 0; i < 100; i++) town.Add(i);
        int asks = 0, steps = 0, home = -1, moved = -1;
        bool refused = false, all = false;
        long until = 0;
        OsSliceCore.Clock clk = delegate { return t; };
        OsSliceCore.Item<int> route = delegate(int s) { asks++; t += 20000; return false; };
        OsSliceCore.Item<int> one = delegate(int i)
        {
            if (town[i] == home) { refused = true; return false; }
            walk.Verdict(town[i], town[i] == moved ? "new" : "a", until, clk, route);
            return !walk.Late;
        };
        while (!all && steps < 100) { steps++; until = t + OsSliceCore.kLimitUs; long t0 = t; all = walk.Step(town.Count, one); Check(t - t0 <= 60000, "step cost " + (t - t0)); }
        Check(all && asks == 100 && steps <= 34, "ends in a bounded number of steps, got " + asks + " in " + steps);
        until = t; moved = 7;
        Check(walk.Step(town.Count, one) && asks == 101, "a changed route is asked again, only it");
        moved = 8; town.Add(100);
        Check(!walk.Step(town.Count, one) && asks == 102, "changed back and changed route: not known yet");
        until = t + OsSliceCore.kLimitUs;
        Check(walk.Step(town.Count, one) && asks == 104, "then known");
        home = 100;
        Check(walk.Step(town.Count, one) && refused, "a household Sim that came is seen by the finishing step");
        // the scan alone used the whole budget: still one verdict a step
        walk = new OsSliceCore.LotWalk<int>(); home = moved = -1; town.RemoveRange(5, town.Count - 5); asks = steps = 0; all = false;
        while (!all && steps < 100) { steps++; until = t - 1; all = walk.Step(town.Count, one); }
        Check(all && asks == 5 && steps == 5, "one verdict a step, got " + asks + " in " + steps);
        // a big town whose scan alone eats the budget (until past in every step): the final answer comes in round 1,
        // one step a Sim. A given-up lot starts the next round with an empty walk
        town.Clear(); for (int i = 0; i < 120; i++) town.Add(i);
        int rounds = 0; asks = 0; all = false;
        while (!all && rounds < 3)
        {
            rounds++; walk = new OsSliceCore.LotWalk<int>(); steps = 0;
            while (!all && !walk.GiveUp && steps < 200) { steps++; until = t - 1; all = walk.Step(town.Count, one); }
        }
        Check(all && rounds == 1 && asks == 120 && steps == 120, "120 Sims, scan used the budget, got " + asks + " asks, round " + rounds + " step " + steps);
        // cheap verdicts get kMinUs of a late step: 1 ms each, 10 a step
        walk = new OsSliceCore.LotWalk<int>(); steps = 0; all = false;
        while (!all && steps < 200) { steps++; until = t - 1; all = walk.Step(town.Count, delegate(int i) { walk.Verdict(i, "a", until, clk, delegate(int s) { t += 1000; return false; }); return !walk.Late; }); }
        Check(all && steps == 12, "cheap verdicts in a late step, steps " + steps);
        // signs that change every step: given up after kTries
        walk = new OsSliceCore.LotWalk<int>(); steps = 0; all = false;
        while (!all && !walk.GiveUp && steps < 100) { steps++; until = t; all = walk.Step(2, delegate(int i) { walk.Verdict(i, steps.ToString(), until, clk, route); return !walk.Late; }); }
        Check(!all && walk.GiveUp && steps == OsSliceCore.LotWalk<int>.kTries + 1, "gives the lot up, steps " + steps);
        // act pass: 7 Sims, 20 ms each; one tick each asks 3, a Sim that left or came is seen by the next scan
        OsSliceCore.ActQueue<string, int> q = new OsSliceCore.ActQueue<string, int>();
        q.Add("a"); q.Add("b"); q.Add("a");
        Check(q.Lots.Count == 2, "a lot waits once");
        List<int> asked = new List<int>(), on = new List<int>(new int[] { 1, 2, 3, 4, 5, 6, 7 });
        OsSliceCore.Act<int> ask = delegate(int s) { Check(!asked.Contains(s), "asked twice " + s); asked.Add(s); t += 20000; };
        Check(!q.Tick(on, OsSliceCore.kLimitUs, delegate { return t; }, ask) && asked.Count == 3 && q.Lots[0] == "a", "unfinished head stays");
        on.Remove(1); on.Remove(5); on.Add(8);
        Check(!q.Tick(on, OsSliceCore.kLimitUs, delegate { return t; }, ask) && asked.Count == 6, "goes on where it stood");
        Check(q.Tick(on, OsSliceCore.kLimitUs, delegate { return t; }, ask) && asked.Count == 7 && !asked.Contains(5) && asked.Contains(8), "gone not asked, newcomer asked");
        Check(q.Lots.Count == 1 && q.Lots[0] == "b", "head dropped");
        asked.Clear();
        Check(!q.Tick(on, OsSliceCore.kLimitUs, delegate { return t; }, ask) && asked.Count == 3, "next lot starts fresh");
        q.Clear();
        Check(q.Lots.Count == 0, "cleared");
        // a left body: only our broken, ended, not exempt death, later passes, no reaper on it, not in a slot
        OsDeathCore.In d = new OsDeathCore.In(); d.Ended = true; d.PassesSinceAct = 2;
        Check(OsDeathCore.Leftover(d, false), "left body cleared");
        Check(!OsDeathCore.Leftover(d, true), "in a slot stays");
        d.Exempt = true; Check(!OsDeathCore.Leftover(d, false), "household stays"); d.Exempt = false;
        d.Ended = false; Check(!OsDeathCore.Leftover(d, false), "not ended stays"); d.Ended = true;
        d.PassesSinceAct = 1; Check(!OsDeathCore.Leftover(d, false), "EA's cleanup gets a pass"); d.PassesSinceAct = 2;
        d.Reaping = true; Check(!OsDeathCore.Leftover(d, false), "under the reaper stays");
        object car = new object(), other = new object();
        Check(OsSliceCore.InCar(car, car, null), "parent");
        Check(OsSliceCore.InCar(car, other, car), "posture container");
        Check(!OsSliceCore.InCar(car, other, other), "elsewhere");
        Check(!OsSliceCore.InCar(null, null, null), "no car");
        // burglar hand-over: 7 objects, 20 ms each; object 5 destroyed, a load between slices keeps only the list
        List<int> goods = new List<int>(new int[] { 1, 2, 3, 4, 5, 6, 7 }), got = new List<int>();
        OsSliceCore.Item<int> gone = delegate(int o) { return o == 5; };
        OsSliceCore.Item<int> give = delegate(int o) { got.Add(o); t += 20000; return true; };
        OsSliceCore.Clock clock = delegate { return t; };
        Check(OsSliceCore.HandOver(goods, gone, give, OsSliceCore.kLimitUs, clock) == OsSliceCore.kMoreLater && goods.Count == 4, "one slice, rest stays listed");
        goods = new List<int>(goods);   // as loaded again
        Check(OsSliceCore.HandOver(goods, gone, give, OsSliceCore.kLimitUs, clock) == OsSliceCore.kAllGiven && goods.Count == 0, "rest on a later pass");
        Check(string.Join(",", got.ConvertAll<string>(delegate(int o) { return o.ToString(); }).ToArray()) == "1,2,3,4,6,7", "each once, destroyed skipped");
        goods.Add(8); goods.Add(9);
        Check(OsSliceCore.HandOver(goods, gone, delegate(int o) { return false; }, OsSliceCore.kLimitUs, clock) == OsSliceCore.kRefused && goods.Count == 2, "refused stays");
        Check(OsSliceCore.HandOver(goods, gone, delegate(int o) { throw new InvalidOperationException(); }, OsSliceCore.kLimitUs, clock) == OsSliceCore.kRefused
            && goods.Count == 2 && OsSliceCore.HandOverThrew == "InvalidOperationException", "throw holds");
        return fail == 0 ? 0 : 1;
    }
}
