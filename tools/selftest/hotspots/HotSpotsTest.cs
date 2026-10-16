// Usage: node tools/selftest/hotspots/run.ts  (compiles this with mods/ts3fixes/src/TickMemo.cs)
// Offline self-check of TickMemo.cs: the per-tick stamp rules shared by the docs/74 memos, the reference set behind
// the detail-priority lot set, checked against a plain model on random call sequences. Exit code 1 on failure.
using System;
using System.Collections.Generic;
using Ts3Fixes;

static class HotSpotsTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL: " + what); } }

    static void StampRules()
    {
        TickStamp s = new TickStamp();
        object a = new object(), b = new object();
        Check(s.Renew(5, a, 1000), "first use is stale");
        Check(!s.Renew(5, a, 1050), "same tick, owner, 50 ms: fresh");
        Check(!s.Renew(5, a, 1100), "100 ms: still fresh");
        Check(s.Renew(5, a, 1101), "101 ms: stale (time cap)");
        Check(s.Renew(6, a, 1102), "next tick: stale");
        Check(s.Renew(6, b, 1103), "owner changed: stale");
        Check(!s.Renew(6, b, 1104), "same again: fresh");
        Check(s.Renew(6, b, 1000), "clock went back: stale");
        s.Reset();
        Check(s.Renew(6, b, 1001), "after Reset: stale");
        Check(s.Renew(6, null, 1002), "owner null after b: stale");
        Check(!s.Renew(6, null, 1003), "owner null twice: fresh");
        // TickCount wraps after ~25 days: the age is taken modulo 2^32
        Check(s.Renew(7, null, int.MaxValue - 10), "wrap: new tick");
        Check(!s.Renew(7, null, unchecked(int.MaxValue + 50)), "wrap: 60 ms later is fresh");
    }

    static void RefSetModel()
    {
        Random r = new Random(74);
        object[] pool = new object[40];
        for (int i = 0; i < pool.Length; i++) pool[i] = i % 3 == 0 ? (object)("lot" + (i % 6)) : new object(); // equal text, distinct refs
        RefSet set = new RefSet();
        List<object> model = new List<object>();
        for (int step = 0; step < 20000; step++)
        {
            int op = r.Next(10);
            if (op == 0) { set.Clear(); model.Clear(); }
            else if (op < 5)
            {
                object o = r.Next(20) == 0 ? null : pool[r.Next(pool.Length)];
                set.Add(o);
                if (o != null && !model.Exists(x => ReferenceEquals(x, o))) model.Add(o);
            }
            else
            {
                object o = pool[r.Next(pool.Length)];
                Check(set.Contains(o) == model.Exists(x => ReferenceEquals(x, o)), "RefSet.Contains at step " + step);
            }
            Check(set.Count == model.Count, "RefSet.Count at step " + step);
            if (sFails > 10) return;
        }
    }

    static int Main()
    {
        StampRules();
        RefSetModel();
        Console.WriteLine(sFails == 0 ? "hotspots selftest: PASS" : "hotspots selftest: FAIL (" + sFails + ")");
        return sFails == 0 ? 0 : 1;
    }
}
