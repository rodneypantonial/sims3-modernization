using System;
using Ts3Fixes;

static partial class SliceTest
{
    static int fails;
    // 40 records, two of them references, record 7 throws half written, record 5 adds two more (the list grows)
    class Fake : IRwsRecords
    {
        public System.IO.MemoryStream S = new System.IO.MemoryStream();
        public System.Collections.Generic.List<int> Table = new System.Collections.Generic.List<int>(), Objs = new System.Collections.Generic.List<int>();
        public long Now;
        public long HashCost;
        public bool Lose;
        public System.Collections.Generic.Dictionary<int, ulong> Changed = new System.Collections.Generic.Dictionary<int, ulong>();
        public int Unread = -1, HashCalls;
        public bool Hashes(int first, ulong[] into)
        {
            bool ok = true;
            HashCalls++;
            Now += HashCost;
            for (int i = 0; i < into.Length; i++)
            {
                if (first + i == Unread) ok = false;   // the values are still right: only the answer says no
                ulong v;
                into[i] = Changed.TryGetValue(first + i, out v) ? v : (ulong)(first + i);
            }
            return ok;
        }
        public Fake() { for (int i = 0; i < 40; i++) Objs.Add(i == 3 || i == 20 ? 1 : -1); }
        public int Count { get { return Objs.Count; } }
        public int Written { get { return Table.Count; } }
        public int Position { get { return (int)S.Position; } }
        public void AddPosition(int pos) { if (!Lose || Table.Count != 9) Table.Add(pos); }
        public void SetPosition(int i, int pos) { Table[i] = pos; }
        public Action<int> OnPre, OnSave;
        public bool NoPre;
        public bool PreSave(int i) { if (OnPre != null) OnPre(i); return !NoPre; }
        public int Reference(int i) { return Objs[i]; }
        public void WriteReference(int reference) { Now += 10; S.WriteByte(1); S.WriteByte((byte)reference); }
        public void Save(int i)
        {
            Now += 10;
            if (OnSave != null) OnSave(i);
            S.WriteByte(2); S.WriteByte((byte)i);
            if (i == 5) { Objs.Add(-1); Objs.Add(-1); }
            if (i == 7) { S.WriteByte(99); S.WriteByte(99); throw new InvalidOperationException(); }
        }
        public void SaveNull(int i) { S.WriteByte(0); }
        public void Rewind(int pos) { S.Position = pos; }
        public void WriteTables() { foreach (int p in Table) S.WriteByte((byte)p); }
        public string Bytes() { return BitConverter.ToString(S.ToArray()); }
    }

    // EA's loop as read in the IL, in one pass
    static string OnePass()
    {
        Fake f = new Fake();
        for (int i = 0; i < f.Count; i++)
        {
            int pos = f.Position;
            f.Table.Add(pos);
            if (f.Objs[i] >= 0) f.WriteReference(f.Objs[i]);
            else try { f.Save(i); } catch (Exception) { f.Rewind(pos); f.SaveNull(i); }
        }
        f.WriteTables();
        return f.Bytes();
    }

    static void Driver()
    {
        string want = OnePass();
        Fake f = new Fake();
        RwsDriver d = new RwsDriver(f, () => f.Now);
        Check("no step before begin", !d.Step(30) && f.Written == 0);
        Check("begin once", d.Begin() && !d.Begin() && d.IsOpen);
        int steps = 1;
        while (!d.Step(30)) steps++;
        Check("budget kept: 3 records of 10 us a slice", d.LongestUs == 30 && d.Slices == steps && steps == 14 && d.TotalUs == 420);
        Check("one hash call per slice", f.HashCalls == steps);
        Check("all written, not yet a page", d.AllWritten && d.IsOpen);
        Check("sliced bytes equal the one pass", d.Finish(() => false) && f.Bytes() == want && !d.IsOpen && !d.Begin());

        f = new Fake { HashCost = 5 };
        d = new RwsDriver(f, () => f.Now);
        d.Begin();
        while (!d.Step(30)) { }
        Check("hash time is in the slice and by itself", d.LongestUs == 35 && d.HashUs == 14 * 5 && d.Finish(() => false) && d.FinishHashUs == 5 && f.HashCalls == 15);

        f = new Fake();
        d = new RwsDriver(f, () => f.Now);
        d.Begin();
        d.Step(0);
        Check("a zero budget still moves one record", f.Written == 1);
        Check("finish writes the rest", d.Finish(() => false) && f.Bytes() == want);

        for (int at = 0; at <= 14; at++)
            for (int why = 1; why <= RecloudWriteSliceCore.kWhyThrow; why <<= 1)
            {
                f = new Fake();
                d = new RwsDriver(f, () => f.Now);
                d.Begin();
                for (int k = 0; k < at; k++) d.Step(30);
                int n = f.Written;
                bool ok = d.Abort(why) == RecloudWriteSliceCore.AbortWhy(why) && !d.IsOpen;
                ok &= !d.Step(30) && !d.Finish(() => false) && f.Written == n && d.Abort(why) == null;
                Check("abort after " + at + " slices, why " + why, ok);
            }

        foreach (RwsStale stale in new RwsStale[] { null, () => true })
        {
            f = new Fake();
            d = new RwsDriver(f, () => f.Now);
            d.Begin();
            d.Step(30);
            Check("changed or unknown: no page", !d.Finish(stale) && !d.IsOpen && f.Written == 3);
        }

        // the change check: a written record that differs, or cannot be hashed, is no page
        foreach (int at in new int[] { 0, 2 })
        {
            f = new Fake();
            d = new RwsDriver(f, () => f.Now);
            d.Begin();
            d.Step(30);
            f.Changed[at] = 1000;
            d.Step(30);
            Check("written record " + at + " changed between slices: no page", !d.Finish(() => false) && !d.IsOpen && f.Written == 6);
        }

        f = new Fake();
        d = new RwsDriver(f, () => f.Now);
        d.Begin();
        d.Step(30);
        f.Changed[3] = 1000;
        Check("a record changed before it is written is in the page", d.Finish(() => false) && f.Bytes() == want);

        foreach (bool late in new bool[] { false, true })
        {
            f = new Fake();
            d = new RwsDriver(f, () => f.Now);
            d.Begin();
            if (!late) f.Unread = 2;   // the last of the slice: only the blind flag can refuse
            d.Step(30);
            f.Unread = late ? 1 : -1;
            Check("a record that cannot be hashed (" + (late ? "at the end" : "when written") + "): no page", !d.Finish(() => false));
        }

        f = new Fake();
        f.Lose = true;
        d = new RwsDriver(f, () => f.Now);
        d.Begin();
        Check("a missing table entry is not a page", !d.Finish(() => false));
    }

    static void Check(string name, bool ok) { if (!ok) { fails++; Console.WriteLine("FAIL " + name); } }

    class D : IDisposable
    {
        public int N; public bool Throws;
        public void Dispose() { N++; if (Throws) throw new InvalidOperationException(); }
    }

    static int released;
    static uint relHandle;
    static void Rel(uint h) { released++; relHandle = h; }

    // parked, then the event: what the event's own code finds when AbortIf returns
    static void Reasons()
    {
        string[] names = { "another-write", "save", "load", "travel", "quit", "edit-town", "lot-edit", "family-switch", "lot-entered", "lot-gone", "rounds", "throw" };
        object t0 = new object(), t1 = new object(), t2 = new object();
        for (int i = 0; i < names.Length; i++)
        {
            RwsStatics s = New();
            f[0] = t0; f[1] = t1; f[2] = t2;
            D w = new D(), k = new D();
            s.Begin(); f[0] = new object(); f[1] = w; f[2] = k; s.Leave();
            released = 0;
            bool inside = false;
            string why = s.AbortIf(1 << i, () => { inside = s.Abort(2, 7u, Rel); });
            Check(names[i] + ": reason", why == names[i]);
            Check(names[i] + ": statics restored", inside && !s.IsOpen && Is(t0, t1, t2));
            Check(names[i] + ": write ended, handle back once", w.N == 1 && k.N == 1 && released == 1 && relHandle == 7u);
            Check(names[i] + ": nothing left to end", s.AbortIf(1 << i, () => { Check("no second cancel", false); }) == null);
        }
    }

    static object[] f = new object[3];
    static RwsStatics New() { f = new object[3]; return new RwsStatics(i => f[i], (i, v) => f[i] = v); }
    static bool Is(object a, object b, object c) { return f[0] == a && f[1] == b && f[2] == c; }

    // code under test that throws is a failed check with its name, not a silent crash (run.ts counts only FAIL lines)
    static int Main(string[] ea)
    {
        try { return Checks(ea); }
        catch (Exception x) { Console.WriteLine("FAIL threw " + x.GetType().Name + " " + x.Message + "\n" + x.StackTrace); return 1; }
    }

    static int Checks(string[] ea)
    {
        foreach (string dir in ea) EaShape(dir);
        Check("slice needs the switch", !RecloudWriteSliceCore.UseSlice(false, true, false));
        Check("slice needs the hook", !RecloudWriteSliceCore.UseSlice(true, false, false));
        Check("world lot keeps the whole path", !RecloudWriteSliceCore.UseSlice(true, true, true));
        Check("slice", RecloudWriteSliceCore.UseSlice(true, true, false));
        Check("names", RecloudWriteSliceCore.EndName(0) == "normal" && RecloudWriteSliceCore.EndName(1) == "ours" && RecloudWriteSliceCore.EndName(2) == "ours-abort" && RecloudWriteSliceCore.EndName(3) == "unknown");

        object t0 = new object(), t1 = new object(), t2 = new object();
        D a = new D(), b = new D(), c = new D();
        RwsStatics s = New();
        f[0] = t0; f[1] = t1; f[2] = t2;
        Check("not open: EA body", !s.Abort(2, 7u, Rel) && Is(t0, t1, t2));
        s.Begin();
        Check("begin: ours start empty", s.IsOpen && Is(null, null, null));
        f[0] = a; f[1] = b; f[2] = c;   // BeginSaveObjects
        s.Enter();
        s.Leave();
        Check("nested leave keeps ours", Is(a, b, c));
        s.Leave();
        Check("parked: theirs back", Is(t0, t1, t2));
        s.Leave();
        Check("extra leave is a no-op", Is(t0, t1, t2));
        s.Enter();
        Check("resume: ours back", Is(a, b, c));
        s.Leave();
        Check("our own end: EA body", !s.Abort(1, 7u, Rel));
        Check("normal end: EA body", !s.Abort(0, 7u, Rel));
        Check("abort while parked is handled", s.Abort(2, 7u, Rel));
        Check("abort restores theirs", Is(t0, t1, t2));
        Check("abort leaves the native writer alone", a.N == 0);
        Check("abort disposes writer and task states", b.N == 1 && c.N == 1);
        s.Enter();
        Check("abort clears ours", Is(null, null, null));
        s.Leave();
        s.End();
        Check("end: theirs, closed", !s.IsOpen && Is(t0, t1, t2) && !s.Abort(2, 7u, Rel));

        s = New();
        s.Begin();
        b = new D { Throws = true }; c = new D();
        f[1] = b; f[2] = c;
        bool handled = false;
        try { handled = s.Abort(2, 7u, Rel); } catch (Exception) { }
        Check("a throwing Dispose does not stop the abort", handled && c.N == 1 && Is(null, null, null));
        f[0] = a;
        s.End();
        Check("end without an abort restores", Is(null, null, null));
        s.Begin();
        Check("next write starts empty", Is(null, null, null));
        s.End();

        // a Leave that never ran
        s = New();
        f[0] = t0;
        s.Begin(); s.Enter(); s.Enter();
        s.End();
        Check("end gets theirs back from any depth", Is(t0, null, null));

        Reasons();

        s = New();
        f[0] = t0;
        Check("nothing open: no cancel", s.AbortIf(2, () => { Check("cancel without a write", false); }) == null && Is(t0, null, null));
        Check("one open write at a time", s.Begin() && !s.Begin());
        f[0] = a;
        Check("refused begin keeps ours", Is(a, null, null));
        Check("no reason: stays open", s.AbortIf(0, () => { }) == null && s.IsOpen);
        int cancels = 0;
        s.AbortIf(2, () => { cancels++; s.AbortIf(2, () => { cancels++; }); });
        Check("cancel is not re-entered", cancels == 1);
        s.Begin();
        string threw = s.AbortIf(2, () => { throw new InvalidOperationException(); });
        Check("a throwing cancel still restores", threw != null && threw.StartsWith("save cancel-threw") && !s.IsOpen);
        s.Begin();
        Check("cancel works again after a throw", s.AbortIf(2, () => { }) == "save");

        s = New();
        s.Begin();
        released = 0;
        s.Abort(2, 0u, Rel);
        Check("handle 0 is not opened", released == 0);
        s.Abort(2, 7u, Rel);
        s.Abort(2, 7u, Rel);
        Check("no double release", released == 1);
        bool ok2 = false;
        s.End(); s.Begin();
        try { ok2 = s.Abort(2, 7u, h => { released++; throw new InvalidOperationException(); }); } catch (Exception) { }
        Check("next write releases again, a throwing release does not stop the abort", ok2 && released == 2);
        s.End();

        Driver();
        Adapter();
        Pw();

        Console.WriteLine(fails == 0 ? "recloudwriteslice: ok" : "recloudwriteslice: " + fails + " FAIL");
        return fails == 0 ? 0 : 1;
    }
}
