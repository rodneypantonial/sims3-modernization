using System;
using Ts3Fixes;

// Group C pattern (docs/1016 §20): Put -> token in the frame -> try { sleeping call } catch/finally { Get, Drop }.
// Mirrors FwBegin/FwEnd, PenStep and CtAfterHeld: a missing token falls back and never throws.
static class T
{
    sealed class Rec { public int N; }
    static int fails;
    static void Ok(bool c, string w) { if (!c) { fails++; Console.WriteLine("FAIL " + w); } }

    static long Begin(Rec r) { return SaveHold.Put(r); }
    static int End(long t) { Rec r = SaveHold.Get<Rec>(t); SaveHold.Drop(t); return r == null ? -1 : r.N; }
    static int Run(Rec r, Func<int> sleepingCall, bool clearDuring)
    {
        long t = Begin(r);
        try { sleepingCall(); if (clearDuring) SaveHold.Clear(); }
        catch { SaveHold.Drop(t); throw; }
        return End(t);
    }

    static int Main()
    {
        Ok(SaveHold.Put(null) == 0 && SaveHold.Get<Rec>(0) == null, "null record gives token 0, Get(0) null");
        Ok(Run(new Rec { N = 7 }, () => 0, false) == 7 && SaveHold.Count == 0, "normal path returns the record and drops the token");
        Ok(Run(new Rec { N = 7 }, () => 0, true) == -1 && SaveHold.Count == 0, "token lost to a load: Get answers null, no throw, nothing left");
        // nested calls on one hook
        int inner = 0;
        int outer = Run(new Rec { N = 1 }, () => { inner = Run(new Rec { N = 2 }, () => 0, false); return 0; }, false);
        Ok(outer == 1 && inner == 2 && SaveHold.Count == 0, "nested calls keep their own records");
        // two Sims on one hook, interleaved
        long a = Begin(new Rec { N = 10 }), b = Begin(new Rec { N = 20 });
        Ok(a != b && End(b) == 20 && End(a) == 10 && SaveHold.Count == 0, "two Sims on one hook do not collide");
        // exception path
        bool threw = false;
        try { Run(new Rec { N = 3 }, () => { throw new InvalidOperationException(); }, false); } catch (InvalidOperationException) { threw = true; }
        Ok(threw && SaveHold.Count == 0, "exception path rethrows and releases the token");
        // a stale token after Clear never names a new record
        long old = Begin(new Rec { N = 1 }); SaveHold.Clear(); long fresh = Begin(new Rec { N = 2 });
        Ok(SaveHold.Get<Rec>(old) == null && old != fresh && End(fresh) == 2, "old token does not name a new record");
        Ok(SaveHold.Get<string>(Begin(new Rec())) == null, "wrong type gives null");
        SaveHold.Clear();
        Console.WriteLine(fails == 0 ? "savehold OK" : "savehold FAILED " + fails);
        return fails == 0 ? 0 : 1;
    }
}
