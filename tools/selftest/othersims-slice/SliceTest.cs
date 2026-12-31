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
        // a walk over more ticks restarts at 0 and keeps the verdicts: 7 Sims, 20 ms each new one; done only in a tick that reached all
        OsSliceCore.Memo<int> memo = new OsSliceCore.Memo<int>();
        int asks = 0, passes = 0, at = 0;
        bool all = false;
        OsSliceCore.Item<int> route = delegate(int s) { asks++; t += 20000; return s == 3; };
        while (!all && passes < 20) { passes++; at = 0; all = OsSliceCore.Walk(7, ref at, OsSliceCore.kLimitUs, delegate { return t; }, delegate(int i) { memo.Get(i, "a", route); return true; }); }
        Check(all && asks == 7 && passes == 3, "resumes from the kept verdicts, got " + asks + " in " + passes);
        Check(memo.Get(3, "a", route) && asks == 7, "same sign keeps the verdict");
        Check(memo.Get(3, "b", route) && asks == 8, "a changed sign asks again");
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
