using System;
using System.Collections.Generic;
using System.Reflection;
using Ts3Fixes;

namespace Sims3.SimIFace { public interface IPersistPreSave { void PersistPreSave(); } public struct ResourceKey { public uint TypeId, GroupId; public ulong InstanceId; } }

// the seal of our own page: late record, second writes, statics, refusals (CloudedPwRecords.cs)
static partial class SliceTest
{
    class Pre : Sims3.SimIFace.IPersistPreSave { public int Ran; public void PersistPreSave() { Ran++; } }
    struct Inner { public char C; }
    class Holder { public Inner In = new Inner(); }

    static object[] statics;
    static int sets;
    static RwsStatics swap;
    static int failSet = -1, failGet = -1;
    static PwRecordWrite Pw(Fake f, int late, out RwsDriver d)
    {
        f.Objs[7] = 1;      // the thrower is a reference here
        statics = new object[] { "ea0", "ea1", "ea2" };
        RwsSet set = (i, v) => { sets++; if (i == failSet && !(v is string)) throw new InvalidOperationException("set"); statics[i] = v; };
        d = new RwsDriver(f, () => f.Now);
        PwRecordWrite p = new PwRecordWrite(d, swap = new RwsStatics(i => { if (i == failGet) throw new InvalidOperationException("get"); return statics[i]; }, set), set);
        p.Open(new object[] { 10, 11, 12 }, () => { if (late == -9) throw new InvalidOperationException("seed"); return late; });
        return p;
    }
    static bool Theirs() { return (statics[0] as string) == "ea0" && (statics[1] as string) == "ea1" && (statics[2] as string) == "ea2"; }

    sealed class RecGame : IPwRecGame
    {
        public Fake F = new Fake(); public IRwsRecords Real; public Func<int> OnSeed; public Func<int[]> Pick; public int Freed; public int Names = 1; public bool NoType, NoBytes, Throws;
        public object[] Make(RwsHasher h, out IRwsRecords r) { F.Objs[7] = 1; r = Real ?? F; return new object[] { 10, 11, 12 }; }
        public int Seed(object[] o) { if (Throws) throw new InvalidOperationException("seed"); return OnSeed == null ? 10 : OnSeed(); }
        public int NamedStatics() { if (Names == 9) throw new InvalidOperationException("names"); return Names; }
        public int NamedStep(long us) { return NamedStatics(); }
        public int[] PreSave(object[] o) { return Pick != null ? Pick() : NoType ? null : new int[0]; }
        public int[] TaskCodes(object[] o) { return new int[] { -1 }; }
        public byte[] Bytes(object[] o) { return NoBytes ? null : new byte[] { 1 }; }
        public void Free(object[] o) { Freed++; }
        public System.Collections.Generic.List<object> Trapped; public bool NoTrap; public int Dropped;
        public object[] Trap() { if (NoTrap) throw new MissingMemberException("trap"); Trapped = new System.Collections.Generic.List<object>(); return new object[] { Trapped, "trap-tasks" }; }
        public int Held(object[] trap) { return ((System.Collections.Generic.List<object>)trap[0]).Count; }
        public void Drop(object[] trap) { Dropped++; }
    }
    static PwRec Rec(RecGame g)
    {
        statics = new object[] { "ea0", "ea1", "ea2" };
        return new PwRec(g, i => statics[i], (i, v) => statics[i] = v, () => g.F.Now);
    }
    static void Recs()
    {
        RecGame g = new RecGame(); PwRec p = Rec(g); string no;
        Check("rec: closed", p.Count == -1 && p.Seal() == "records-closed" && !p.Run(() => { }) && !p.Step(1, out no) && no == "records-closed");
        Check("rec: open, theirs in the statics", p.Open(null) == null && Theirs() && p.Open(null) == "records-open" && g.Freed == 0);
        bool mine = false;
        Check("rec: run has ours", p.Run(() => mine = statics[1].Equals(11)) && mine && Theirs());
        while (!p.Step(30, out no)) Check("rec: between steps", no == null && Theirs());
        Check("rec: sealed with a page", p.Stale() == "unknown" && p.Seal() == null && p.Page == null && p.Stale() == "same" && p.Page != null && Theirs() && p.Count == g.F.Count);
        p.Close(); p.Close();
        Check("rec: freed once", g.Freed == 1 && p.Count == -1);
        RecGame two = new RecGame(); int part = 0; bool ourSecond = false;
        two.OnSeed = () => { if (part++ == 0) return PwRecordWrite.kSeedMore; ourSecond = statics[1].Equals(11); return 10; };
        PwRec q = Rec(two);
        Check("rec: seed says more, theirs between", q.Open(null) == "more" && Theirs() && two.Freed == 0);
        Check("rec: seed ends in ours, then theirs", q.Open(null) == null && ourSecond && Theirs() && part == 2);
        q.Close();
        g = new RecGame(); g.Throws = true; p = Rec(g);
        Check("rec: failed seed frees", p.Open(null) != null && g.Freed == 1 && Theirs());
        g.Throws = false; g.F = new Fake();
        Check("rec: opens after a failure", p.Open(null) == null);
        Check("rec: failed run", !p.Run(() => { throw new InvalidOperationException("native"); }) && Theirs() && p.Seal() != null);
        foreach (string want in new string[] { "presave-type", "records-bytes" })
        {
            g = new RecGame(); g.NoType = want == "presave-type"; g.NoBytes = want == "records-bytes"; p = Rec(g);
            p.Open(null);
            while (!p.Step(1000, out no) && no == null) { }
            string got = p.Seal(); p.Close();
            Check("rec: " + want, got == want && p.Stale() == "unknown" && p.Page == null && Theirs() && g.Freed == 1);
        }
        foreach (int names in new int[] { -1, 0, 9 })
        {
            g = new RecGame(); g.Names = names; p = Rec(g); p.Open(null);
            while (!p.Step(1000, out no) && no == null) { }
            Check("rec: statics " + names, p.Seal() == null && p.Stale() == (names == -1 ? "changed" : "unknown") && p.Page == null && Theirs());
            g.Names = 1; p.Close();
            Check("rec: no compare after the close " + names, p.Stale() == "unknown" && p.Page == null);
        }
    }

    static void Traps()
    {
        RecGame g = new RecGame(); PwRec p = Rec(g);
        foreach (string idle in new string[] { "ea", null })
        {
            object a = idle == null ? null : "ea1", b = idle == null ? null : "ea2";
            statics[1] = a; statics[2] = b; g.Dropped = 0;
            bool stood = false;
            Check("trap: stands, then theirs", p.Trapped(() => { stood = statics[1] == g.Trapped && statics[2].Equals("trap-tasks"); return 1; }, false) == 1 && stood && statics[1] == a && statics[2] == b && g.Dropped == 1);
            Action[] spoil = { () => g.Trapped.Add(1), () => statics[1] = "other", () => statics[2] = "other", () => statics[1] = null, () => { statics[1] = null; statics[2] = null; } };
            for (int i = 0; i < spoil.Length; i++)
                Check("trap: refused " + i, p.Trapped(() => { spoil[i](); return 0; }, i < spoil.Length - 1) == PwRec.kTrapUsed && statics[1] == a && statics[2] == b);
            Check("trap: a counted session ends both", p.Trapped(() => { statics[1] = null; statics[2] = null; return 0; }, true) == 0 && statics[1] == a && statics[2] == b);
            Check("trap: queued before a counted session", p.Trapped(() => { g.Trapped.Add(1); statics[1] = null; statics[2] = null; return 0; }, true) == PwRec.kTrapUsed);
            bool threw = false;
            try { p.Trapped(() => { statics[1] = "other"; throw new InvalidOperationException("native"); }, false); } catch (InvalidOperationException) { threw = true; }
            Check("trap: theirs after an exception", threw && statics[1] == a && statics[2] == b);
        }
        bool called = false;
        g.NoTrap = true;
        Check("trap: cannot be made", p.Trapped(() => { called = true; return 0; }, false) == PwRec.kTrapNone && !called);
        string no;
        g = new RecGame(); p = Rec(g); p.Open(null);
        g.F.OnSave = i => statics[1] = "other";
        while (!p.Step(1000, out no) && no == null) { }
        Check("rec: swap inside a step", no != null && no.EndsWith("statics-swapped") && Theirs() && !p.Run(() => { }));
        p.Close();
    }

    class PreThrow : Sims3.SimIFace.IPersistPreSave { public void PersistPreSave() { throw new InvalidOperationException("boom"); } }

    // PreSaveRecords over the real adapter, one record a slice: entry 1 is under test, entry 3 the late one
    static string PreRec(object second, bool allow, bool remove, out int[] found, out PwRec p)
    {
        statics = new object[] { "ea0", "ea1", "ea2" };
        Writer w = NewWriter(second); Stream1 s = new Stream1();
        foreach (Type t in new Type[] { typeof(Pre), typeof(PreThrow) }) w.mClassDB.mClasses[t] = new Persisted();   // EA makes the entry when it writes the object
        w.mObjectsInOrder.Add(new Writer.ObjectEntry { mObjectToSerialize = new Obj(), mReference = -1 });
        RwsWriterRecords r = new RwsWriterRecords(w, s, FakeHash, 1);
        int[] got = null; long now = 0; string no = null;
        RecGame g = new RecGame { Real = r, OnSeed = () => { r.WriteHeader(); return 3; } };
        g.Pick = () => got = r.PreSaveRecords(t => allow);
        p = new PwRec(g, i => statics[i], (i, v) => statics[i] = v, () => now++);
        if ((no = p.Open(null)) == null)
        {
            p.Step(1, out no); p.Step(1, out no);       // entries 0 and 1 are written and hashed
            if (remove) w.mObjectsInOrder[1] = new Writer.ObjectEntry { mReference = -1 };
            for (int n = 0; no == null && !p.Step(1, out no) && n < 100; n++) { }
            if (no == null && (no = p.Seal()) == null && p.Stale() != "same") no = "stale";
        }
        bool back = Theirs();           // before Close: every way out of a call leaves theirs
        p.Close(); found = got;
        Check("presave: statics and one free " + no, back && Theirs() && g.Freed == 1);
        return no;
    }
    static void PreSaves()
    {
        int[] found; PwRec p; Pre pre = new Pre();
        string no = PreRec(pre, true, false, out found, out p);
        Check("presave: the record found, run once, page", no == null && found.Length == 1 && found[0] == 1 && pre.Ran == 1 && p.Page != null);
        no = PreRec(new Obj(), false, false, out found, out p);
        Check("presave: nothing to run", no == null && found.Length == 0);
        pre = new Pre();
        no = PreRec(pre, false, false, out found, out p);
        Check("presave: type not allowed", no == "presave-type" && found == null && pre.Ran == 0 && p.Page == null);
        no = PreRec(new PreThrow(), true, false, out found, out p);
        Check("presave: PersistPreSave throws", no != null && no.EndsWith("boom") && p.Page == null);
        pre = new Pre();
        no = PreRec(pre, true, true, out found, out p);
        Check("presave: removed after it was written", no == "changed" && pre.Ran == 0 && p.Page == null);
    }

    static void Pw()
    {
        Recs();
        Traps();
        PreSaves();
        Game();
        int[] none = { -1, -1 };
        RwsDriver d; Fake f = new Fake(); bool ours = true, between = true;
        PwRecordWrite p = Pw(f, 10, out d);
        f.Unread = 10;                              // the late record is never hashed
        List<int> order = new List<int>();
        f.OnSave = i => { order.Add(i); ours &= statics[0].Equals(10) && statics[1].Equals(11) && statics[2].Equals(12); };
        between &= Theirs();
        while (!p.Step(30)) between &= Theirs();
        Check("pw: late record not in the slices", !order.Contains(10) && f.Table[10] == 0 && f.Written == f.Count);
        bool grown = false;
        f.OnPre = i => f.Changed[i] = 777;          // PersistPreSave changes what the record is made of
        Action<int> log = f.OnSave;
        f.OnSave = i => { log(i); if (i == 10 && !grown) { grown = true; f.Objs.Add(-1); } };
        int old = f.Table[4];
        bool ok = p.Seal(() => false, new int[] { 4 }, none);
        int c = f.Count;
        Check("pw: seal", ok && p.Refused == null && f.Written == c);
        Check("pw: order again, late, its child", order[order.Count - 3] == 4 && order[order.Count - 2] == 10 && order[order.Count - 1] == c - 1);
        Check("pw: entries moved", f.Table[4] > old && f.Table[10] == f.Table[4] + 2 && f.Table[c - 1] == f.Table[10] + 2);
        Check("pw: statics ours inside, theirs outside", ours && between && Theirs());

        f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
        f.OnPre = i => f.Changed[2] = 5;            // the code of one record changes another
        Check("pw: another record changed at the seal", !p.Seal(() => false, new int[] { 4 }, none) && p.Refused == "changed" && Theirs());
        foreach (int at in new int[] { -1, 2, 30 })   // in parts: before its compare a change refuses here, the abort between two parts gives the statics back
        {
            f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
            if (at >= 0) f.Changed[at] = 5;
            bool ok2 = false; int parts = 0; do { ok2 = p.Seal(() => false, null, parts == 0 ? none : null, 1); parts++; } while (p.More && parts < 50);
            Check("pw: seal in parts " + at, ok2 == (at < 0) && (at == 2 || parts >= 2) && Theirs() && p.Refused == (at < 0 ? null : "changed"));
        }
        f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
        Check("pw: abort between two parts of the seal", !p.Seal(() => false, null, none, 1) && p.More && p.Abort(RecloudWriteSliceCore.kWhySave) == "save" && !p.More && Theirs());
        f = new Fake(); f.Lose = true; p = Pw(f, 4, out d); while (!p.Step(30)) { }
        Check("pw: a lost table entry: no page", !p.Seal(() => false, null, none) && f.Written == 9 && Theirs());
        foreach (int at in new int[] { 2, 30 })
        {
            f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
            f.Changed[at] = 5;
            Check("pw: changed record " + at + " around the late one", !p.Seal(() => false, null, none));
        }
        foreach (int bad in new int[] { -1, 3, 10, 99 })
        {
            f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
            int end = f.Position;
            Check("pw: cannot write again " + bad, !p.Seal(() => false, new int[] { bad }, none) && p.Refused == "changed" && f.Position == end && Theirs());
        }
        f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
        int asked = 0;
        Check("pw: staleness asked once, after the seal's own code", p.Seal(() => { asked++; return false; }, null, none) && asked == 1);
        f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
        Check("pw: unknown staleness refuses", !p.Seal(null, null, none) && p.Refused == "changed");
        f = new Fake(); p = Pw(f, 99, out d); while (!p.Step(30)) { }
        Check("pw: late number out of range", !p.Seal(() => false, null, none) && p.Refused == "changed");

        f = new Fake(); p = Pw(f, 10, out d); p.Step(30);
        f.OnSave = i => { throw new TargetInvocationException(new InvalidOperationException("char-field type=X")); };
        Check("pw: a throw ends the write, no null record", p.Step(30) && p.Refused.EndsWith("char-field type=X") && Theirs() && !p.Seal(() => false, null, none));
        f = new Fake(); p = Pw(f, 10, out d); p.Step(30);
        Check("pw: abort between slices", p.Abort(RecloudWriteSliceCore.kWhySave) == "save" && p.Refused == "save" && Theirs() && p.Step(30) && Theirs() && !p.Seal(() => false, null, none) && f.Written == 3);
        f = new Fake(); p = Pw(f, 10, out d); p.Step(30);
        failSet = 1; p.Step(30);
        Check("pw: half swapped statics go back", p.Refused.EndsWith("set") && Theirs() && f.Written == 3);
        failSet = -1; f = new Fake(); p = Pw(f, 10, out d); p.Step(30);
        failGet = 1; sets = 0; p.Step(30); failGet = -1;
        Check("pw: unread statics are not cleared", p.Refused.EndsWith("get") && sets == 0 && Theirs());
        p = Pw(new Fake(), -9, out d); Check("pw: seed throws", p.Refused.EndsWith("seed") && Theirs());
        p = Pw(new Fake(), -1, out d); Check("pw: no late record", p.Refused == "seed" && Theirs());

        foreach (int[] codes in new int[][] { new int[] { -1, 28 }, new int[] { 0, -1 }, null })
        {
            f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
            int had = f.Position;
            Check("pw: task body refuses", !p.Seal(() => false, null, codes) && p.Refused == "task-body" && !swap.IsOpen && Theirs() && f.Position == had);
        }
        f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
        f.NoPre = true;
        Check("pw: only PersistPreSave types are written again", !p.Seal(() => false, new int[] { 4 }, none));

        d = new RwsDriver(f = new Fake(), () => f.Now);
        statics = new object[] { "ea0", "ea1", "ea2" };
        RwsSet put = (i, v) => statics[i] = v;
        p = new PwRecordWrite(d, new RwsStatics(i => statics[i], put), put);
        p.Open(new object[] { 10, 11, 12 }, () => { statics[2] = "new"; return 10; });
        Check("pw: statics replaced in the seed", p.Refused != null && p.Refused.EndsWith("statics-swapped") && Theirs());
        f = new Fake(); p = Pw(f, 10, out d); while (!p.Step(30)) { }
        bool saved = false;
        f.OnSave = i => { if (i == 10) { saved = true; statics[1] = "new"; } };
        Check("pw: statics replaced at the seal", !p.Seal(() => false, new int[0], new int[0]) && saved && p.Refused.EndsWith("statics-swapped") && Theirs());

        // the adapter's checks
        Check("pw: char in a nested struct", Refuse(new Holder(), 0) == "SliceTest+Holder");
        Check("pw: char array", Refuse(new char[1], 0) == "System.Char[]");
        Check("pw: char list", Refuse(new Dictionary<char, int>(), 0) == typeof(Dictionary<char, int>).FullName);
        Check("pw: plain object passes", Refuse(new Obj(), 0) == "");
        Check("pw: whole array passes", Refuse(new int[] { 1, 2 }, 0) == "");
        Check("pw: short array refused", Refuse(new int[] { 1, 2 }, 1) == null);
        Pre pre = new Pre(); Writer w = NewWriter(pre);
        RwsWriterRecords r = new RwsWriterRecords(w, new Stream1(), FakeHash, 1);
        r.WriteHeader(); r.AddPosition(5); bool no = r.PreSave(0), yes = r.PreSave(1); r.SetPosition(0, 8);
        Check("pw: PreSave runs, entry set", pre.Ran == 1 && !no && yes && w.mObjectTable[0] == 8);
    }

    // "" written, null refused without a char type
    static string Refuse(object o, int shortBy)
    {
        Writer w = NewWriter(o); w.ShortArray = shortBy;
        w.mClassDB.mClasses[typeof(Holder)] = new Persisted { mFields = new Pfi[] { new Pfi { Code = 9 }, new Pfi { Code = 16, mFieldInfo = typeof(Holder).GetField("In") } } };
        w.mClassDB.mClasses[typeof(Inner)] = new Persisted { mFields = new Pfi[] { new Pfi { Code = 4 } } };
        RwsWriterRecords r = new RwsWriterRecords(w, new Stream1(), FakeHash, 1);
        r.Checked = true; r.WriteHeader(); r.Save(0);
        try { r.Save(1); return ""; } catch (InvalidOperationException) { return r.CharType; }
    }
}
