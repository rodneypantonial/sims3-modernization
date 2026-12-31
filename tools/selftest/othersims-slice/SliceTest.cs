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
        object car = new object(), other = new object();
        Check(OsSliceCore.InCar(car, car, null), "parent");
        Check(OsSliceCore.InCar(car, other, car), "posture container");
        Check(!OsSliceCore.InCar(car, other, other), "elsewhere");
        Check(!OsSliceCore.InCar(null, null, null), "no car");
        return fail == 0 ? 0 : 1;
    }
}
