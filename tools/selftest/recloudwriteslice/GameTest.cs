using System;
using System.Collections.Generic;
using System.Reflection;
using Ts3Fixes;

// PwRecGame (CloudedPwRecGame.cs) and PwPort's Rec* and NatSlice (cut out of CloudedPwAdapter.cs by run.ts) on fakes of the game.
static partial class SliceTest
{
    class VisualEffect : Sims3.SimIFace.IPersistPreSave { public void PersistPreSave() { } }
    class PersistableStopWatch : Sims3.SimIFace.IPersistPreSave { public void PersistPreSave() { } }

    static List<string> Calls = Fixes.Calls;

    static void GameReset()
    {
        Calls.Clear(); ScriptCore.LoadSaveManager.Reset(); Sims3.SimIFace.FastStreamWriter.Made = null;
        ScriptCore.PersistWriter.Made = null; ScriptCore.PersistWriter.Throws = false; ScriptCore.PersistWriter.NoEntry = false; ScriptCore.TaskStateCollection.Made = null;
        PwNat.OnSlice = () => 0; Fixes.SeedThrows = Fixes.SeedThrowsLate = false; Fixes.Live.Clear(); Fixes.Unread = 0; Fixes.BuildThrows = false;
    }
    static string Threw(Action a) { try { a(); return null; } catch (Exception x) { while (x.InnerException != null) x = x.InnerException; return x.Message; } }
    static bool Closed(uint native)
    {
        return ScriptCore.LoadSaveManager.Destroyed.Count == (native == 0 ? 0 : 1) && (native == 0 || ScriptCore.LoadSaveManager.Destroyed[0] == native)
            && ScriptCore.PersistWriter.Made.Disposed == 1 && Sims3.SimIFace.FastStreamWriter.Made.Disposed == 1;
    }

    // PwRec.Trapped over PwRecGame's own Trap, Held and Drop
    static void GameTrap()
    {
        foreach (bool idle in new bool[] { true, false })
        {
            object a = idle ? null : "ea1", b = idle ? null : "ea2";
            GameReset(); Fixes.SetStatic(1, a); Fixes.SetStatic(2, b);
            IPwRecGame g = Fixes.NewRecGame(7, new Dictionary<ulong, int>());
            PwRec p = new PwRec(g, Fixes.GetStatic, Fixes.SetStatic, delegate { return 0; });
            string what = idle ? " (none before)" : " (set before)", stood = null; int began = 0;
            Func<bool> theirs = () => Fixes.GetStatic(1) == a && Fixes.GetStatic(2) == b;
            Func<bool> dropped = () => ScriptCore.PersistWriter.Made.Disposed == 1 && ScriptCore.TaskStateCollection.Made.Disposed == 1;
            int rc = p.Trapped(() => { stood = ScriptCore.LoadSaveManager.Now(); began = ScriptCore.PersistWriter.Made.Began; return 1; }, false);
            Check("game trap: stands, then theirs" + what, rc == 1 && stood.EndsWith(" writer tasks") && began == 1 && theirs() && dropped());
            Action[] spoil = {
                () => Fixes.SetStatic(1, "other"),
                () => Fixes.SetStatic(2, "other"),
                () => ((ScriptCore.PersistWriter)Fixes.GetStatic(1)).AddObject(new object()),
                () => { Chunked<int> t = new Chunked<int>(); t.Add(1); ScriptCore.TaskStateCollection.Made.Set(t); },
                () => ScriptCore.TaskStateCollection.Made.Set(42) };
            for (int i = 0; i < spoil.Length; i++)
                Check("game trap: refused " + i + what, p.Trapped(() => { spoil[i](); return 0; }, false) == PwRec.kTrapUsed && theirs() && dropped());
            bool threw = false;
            try { p.Trapped(() => { Fixes.SetStatic(1, "other"); throw new InvalidOperationException("native"); }, false); }
            catch (InvalidOperationException) { threw = true; }
            Check("game trap: theirs after an exception" + what, threw && theirs() && dropped());
            Check("game trap: a failed dispose does not stop the other" + what, p.Trapped(() => { ScriptCore.PersistWriter.Made.DisposeThrows = true; return 0; }, false) == 0 && theirs() && dropped());
        }
    }

    static void Game()
    {
        GameTrap();
        GameReset();
        IPwRecGame g = Fixes.NewRecGame(7, new Dictionary<ulong, int>());
        IRwsRecords r; object[] o = g.Make(FakeHash, out r);
        ScriptCore.PersistWriter w = ScriptCore.PersistWriter.Made;
        Check("game: make, ours in statics order", o.Length == 3 && ((ScriptCore.NativePersistWriter)o[0]).Id == 55 && o[1] == w && o[2] == ScriptCore.TaskStateCollection.Made && w.Began == 1);
        Check("game: make, checked records with our token", ((RwsWriterRecords)r).Checked && ((RwsWriterRecords)r).OwnToken == typeof(RcToken));

        int late = g.Seed(o);
        Stream1 want = new Stream1();
        foreach (int v in new int[] { 1280, 1397375567, 0, 0, 0, 0, 0 }) want.Write(v);
        Check("game: seed, header into the writer's stream", w.mWriter == Sims3.SimIFace.FastStreamWriter.Made && w.mWriter.Bytes() == want.Bytes());
        Check("game: seed, lot, tokens, task states last", string.Join(",", Calls.FindAll(c => !c.StartsWith("diag ")).ToArray()) == "tkp 7,seed" && late == 1 && w.mObjectsInOrder[late].mObjectToSerialize == o[2]);
        Check("game: unknown staleness", g.NamedStatics() == 0);
        Check("game: bytes are the stream's", BitConverter.ToString(g.Bytes(o)) == want.Bytes());

        w.AddObject(new ScriptCore.VisualEffect()); w.AddObject(new Sims3.Gameplay.Core.PersistableStopWatch());
        int[] pre = g.PreSave(o);
        Check("game: the two presave types", pre != null && pre.Length == 2 && pre[0] == 2 && pre[1] == 3);
        w.AddObject(new Pre());
        Check("game: another presave type", g.PreSave(o) == null);

        ScriptCore.TaskStateCollection t = ScriptCore.TaskStateCollection.Made;
        int[] codes = g.TaskCodes(o);
        Check("game: no task", codes != null && codes.Length == 0);
        t.Set(Count(1)); Check("game: a task is unknown", g.TaskCodes(o) == null);
        t.Set(null); Check("game: no task list", g.TaskCodes(o) == null);
        t.Set("x"); Check("game: a list without a count", g.TaskCodes(o) == null);

        g.Free(o); g.Free(o);
        Check("game: free closes all once", Closed(55) && t.Disposed == 1 && Calls.FindAll(c => c == "idle").Count == 2);

        foreach (string part in new string[] { "native", "writer", "stream", "tasks", "idle" })
        {
            GameReset(); g = Fixes.NewRecGame(7, new Dictionary<ulong, int>()); o = g.Make(FakeHash, out r);
            ScriptCore.LoadSaveManager.DestroyThrows = part == "native";
            ScriptCore.PersistWriter.Made.DisposeThrows = part == "writer";
            Sims3.SimIFace.FastStreamWriter.Made.DisposeThrows = part == "stream";
            ScriptCore.TaskStateCollection.Made.DisposeThrows = part == "tasks";
            Fixes.IdleThrows = part == "idle";
            string threw = Threw(() => g.Free(o));
            Fixes.IdleThrows = false;
            Check("game: free goes on past " + part, threw == null && Closed(55) && ScriptCore.TaskStateCollection.Made.Disposed == 1
                && Calls.Contains("idle") && Calls.Exists(c => c.StartsWith("diag pw-own records free ")));
        }

        for (int i = 0; i < 3; i++) Fixes.SetStatic(i, null);
        Check("game: no EA session, the take is not refused", Fixes.EaQueued() == 0);
        Fixes.SetStatic(1, new ScriptCore.PersistWriter()); Check("game: EA writer without its task list", Fixes.EaQueued() == -1);
        ScriptCore.PersistWriter ea = new ScriptCore.PersistWriter(); ScriptCore.TaskStateCollection eaTasks = new ScriptCore.TaskStateCollection();
        Fixes.SetStatic(1, ea); Fixes.SetStatic(2, eaTasks); eaTasks.Set(Count(0));
        Check("game: EA queued nothing", Fixes.EaQueued() == 0);
        ea.AddObject(new object()); eaTasks.Set(Count(2));
        Check("game: EA queued objects and tasks", Fixes.EaQueued() == 3);
        eaTasks.Set("x");
        Check("game: EA queued, no count", Fixes.EaQueued() == -1);
        GameReset(); g = Fixes.NewRecGame(7, null); o = g.Make(FakeHash, out r);
        Check("game: no page set", Threw(() => g.Seed(o)) == "no page set" && Calls.Count == 0);
        GameReset(); ScriptCore.LoadSaveManager.Next = 0;
        g = Fixes.NewRecGame(7, null);
        Check("game: no native writer, freed", Threw(() => g.Make(FakeHash, out r)) == "no native writer" && Closed(0));
        GameReset(); ScriptCore.LoadSaveManager.CreateThrows = true;
        g = Fixes.NewRecGame(7, null);
        Check("game: create throws, freed", Threw(() => g.Make(FakeHash, out r)) == "create" && Closed(0));

        GameReset();
        for (int i = 0; i < 3; i++) Fixes.SetStatic(i, "s" + i);
        foreach (object foreign in new object[] { new VisualEffect(), new PersistableStopWatch() })     // a mod type of the same short name
        {
            GameReset(); IPwRecGame f = Fixes.NewRecGame(7, new Dictionary<ulong, int>()); IRwsRecords fr; object[] fo = f.Make(FakeHash, out fr);
            ScriptCore.PersistWriter.Made.AddObject(foreign);
            Check("game: same short name, " + foreign.GetType().Name, f.PreSave(fo) == null);
            f.Free(fo);
        }
        Named();
        ShadowSeed();
        SlicedSeed();
        GameReset(); for (int i = 0; i < 3; i++) Fixes.SetStatic(i, "s" + i);
        Check("game: the three statics", ScriptCore.LoadSaveManager.Now() == "s0 s1 s2" && (string)Fixes.GetStatic(0) == "s0" && (string)Fixes.GetStatic(1) == "s1" && (string)Fixes.GetStatic(2) == "s2");
        Port();
    }
    static Chunked<int> Count(int n) { Chunked<int> c = new Chunked<int>(); c.Count = n; return c; }

    static RcToken Tok(string field, string key) { return new RcToken { Kind = 5, Type = "T", Field = field, Key = key }; }

    static string SealAll(IPortSlice p) { string s; while ((s = p.RecSeal(9)) == "more") { } return s; }
    static string StaleAll(IPortSlice p) { string s; while ((s = p.RecStale(9)) == "more") { } return s; }
    // what NamedStatics says after the game's statics change; the seed's map has A and B
    static void NamedCase(string what, int want, Action before, Action after)
    {
        GameReset();
        object a = "a", b = "b";
        Fixes.Live[a] = Tok("A", null); Fixes.Live[b] = Tok("B", "k");
        if (before != null) before();
        IRwsRecords r; IPwRecGame g = Fixes.NewRecGame(7, new Dictionary<ulong, int>()); object[] o = g.Make(FakeHash, out r);
        g.Seed(o);
        string shared = Fixes.Shared();
        if (after != null) after();
        int first = Fixes.Named(g), again = Fixes.Named(g);     // twice: a build must not become the baseline
        Check("named: " + what, first == want && again == want);
        Check("named: shared map, counter and timers put back, " + what, Fixes.Shared() == shared);
        g.Free(o);
        Check("named: no baseline after free, " + what, Fixes.Named(g) == 0);
    }
    static void Named()
    {
        NamedCase("same", 1, null, null);
        NamedCase("same names in new tokens", 1, null, () => { Fixes.Live["a"] = Tok("A", null); });
        NamedCase("changed object", -1, null, () => { Fixes.Live.Remove("b"); Fixes.Live["b2"] = Tok("B", "k"); });
        NamedCase("swapped names", -1, null, () => { Fixes.Live["a"] = Tok("B", "k"); Fixes.Live["b"] = Tok("A", null); });
        NamedCase("changed key", -1, null, () => { Fixes.Live["b"] = Tok("B", "k2"); });
        NamedCase("added name", -1, null, () => { Fixes.Live["c"] = Tok("C", null); });
        NamedCase("missing name", -1, null, () => { Fixes.Live.Remove("b"); });
        NamedCase("unreadable now", 0, null, () => { Fixes.Unread = 1; });
        NamedCase("unreadable at the seed", 0, () => { Fixes.Unread = 1; }, () => { Fixes.Unread = 0; });
        NamedCase("unreadable plus difference", 0, null, () => { Fixes.Unread = 1; Fixes.Live["c"] = Tok("C", null); });
        NamedCase("empty now", 0, null, () => { Fixes.Live.Clear(); });
        NamedCase("empty at the seed", 0, () => { Fixes.Live.Clear(); }, () => { Fixes.Live["a"] = Tok("A", null); });
        NamedCase("build throws", 0, null, () => { Fixes.BuildThrows = true; });
        Dictionary<object, RcToken> m = new Dictionary<object, RcToken>(); m["a"] = Tok("A", null);
        RwsName name = t => ((RcToken)t).Field;
        Check("named: null map", RwsWriterRecords.NamedStatics(null, 0, m, 0, name) == 0 && RwsWriterRecords.NamedStatics(m, 0, null, 0, name) == 0);
    }

    // the shadow take leaves the ten shared fields of RcSeed as it found them; the normal take changes them
    static void ShadowSeed()
    {
        foreach (bool shadow in new bool[] { true, false })
        foreach (bool throws in new bool[] { false, true })
        {
            GameReset(); Fixes.SharedReset();
            IRwsRecords r; IPwRecGame g = Fixes.NewRecGame(7, new Dictionary<ulong, int>()); object[] o = g.Make(FakeHash, out r);
            Fixes.SetShadow(g, shadow); Fixes.SeedThrowsLate = throws;
            string before = Fixes.Ten();
            bool threw = Threw(() => g.Seed(o)) != null;
            string after = Fixes.Ten(), what = (shadow ? " shadow" : " normal") + (throws ? ", seed throws" : "");
            Check("shadow seed: ran," + what, threw == throws && Calls.Contains("seed"));
            Check("shadow seed: the ten fields," + what, shadow ? after == before : after != before);
            Check("shadow seed: prune call," + what, Calls.Contains("tkp 7") != shadow);
            g.Free(o);
            Check("shadow seed: free," + what, Calls.Contains("idle") != shadow && (!shadow || Fixes.Ten() == before));
        }
    }

    // a seed in two parts: "more" first, the shared fields whole between the parts, the take's own maps carried to the second
    static void SlicedSeed()
    {
        foreach (bool shadow in new bool[] { true, false })
        {
            GameReset(); Fixes.SharedReset();
            IRwsRecords r; IPwRecGame g = Fixes.NewRecGame(7, new Dictionary<ulong, int>()); object[] o = g.Make(FakeHash, out r);
            Fixes.SetShadow(g, shadow); Fixes.SeedThrowsLate = false; Fixes.SeedTwoParts = true; Fixes.SecondPartSawFirst = false;
            string before = Fixes.Ten(), what = shadow ? " shadow" : " normal";
            Check("sliced seed: first part says more," + what, g.Seed(o) == PwRecordWrite.kSeedMore);
            Check("sliced seed: the ten fields between parts," + what, !shadow || Fixes.Ten() == before);
            Check("sliced seed: second part ends," + what, g.Seed(o) != PwRecordWrite.kSeedMore && Calls.FindAll(c => c == "seed").Count == 1);
            Check("sliced seed: maps carried," + what, Fixes.SecondPartSawFirst);
            Check("sliced seed: cut to the slice budget," + what, Fixes.SeedBudget == RecloudCore.kSliceBudgetUs);
            Check("sliced seed: the ten fields after," + what, !shadow || Fixes.Ten() == before);
            Check("sliced seed: the log line," + what, Calls.Exists(c => c.StartsWith("diag pw-own seed ") && c.Contains(" slices=2 longest=") && c.Contains(" total=") && c.Contains(" final=")));
            Check("sliced seed: one prune call," + what, Calls.FindAll(c => c == "tkp 7").Count == (shadow ? 0 : 1));
            g.Free(o);
            Fixes.SeedTwoParts = false;
        }
        SeedWorld.Cases();
    }

    static void Port()
    {
        GameReset();
        foreach (string n in new string[] { "ea0", "ea1", "ea2" }) Fixes.SetStatic(Array.IndexOf(new string[] { "ea0", "ea1", "ea2" }, n), n);
        IPortSlice p = Fixes.NewPort(new Dictionary<ulong, int>());
        string no;
        int ran = 0; bool ours = false;
        PwNat.OnSlice = () => { ran++; ours = ScriptCore.LoadSaveManager.Now() == "native writer tasks"; return 1; };
        Check("port: no writer", p.NatSlice() == -100 && ran == 0 && p.RecCount() == -1);
        p.RecClose();
        no = p.RecOpen(9, FakeHash);
        Check("port: open for the lot", no == null && Calls.Contains("tkp 9") && p.RecCount() == 2 && ScriptCore.LoadSaveManager.Now() == "ea0 ea1 ea2");
        Check("port: native step with ours", p.NatSlice() == 1 && ran == 1 && ours && ScriptCore.LoadSaveManager.Now() == "ea0 ea1 ea2");
        Check("port: a second open is refused", p.RecOpen(9, FakeHash) == "records-open" && p.RecCount() == 2);
        int steps = 0;
        while (!p.RecStep(out no) && no == null && steps++ < 100) { }
        Check("port: stepped", no == null);
        Check("port: sealed, statics unknown", SealAll(p) == null && StaleAll(p) == "unknown");
        p.RecClose();
        Check("port: closed", p.RecSeal(9) == "records-closed" && p.RecCount() == -1 && ScriptCore.LoadSaveManager.Destroyed.Count == 1 && ran == 1);
        no = p.RecOpen(9, FakeHash);
        PwNat.OnSlice = () => { throw new InvalidOperationException("slice"); };
        Check("port: a thrown native step ends it", no == null && p.NatSlice() == -100 && ScriptCore.LoadSaveManager.Now() == "ea0 ea1 ea2");
        Check("port: a step after that says why", !p.RecStep(out no) && no != null);
        p.RecClose();
        for (int i = 0; i < 3; i++)
        {
            int at = i;
            no = p.RecOpen(9, FakeHash);
            PwNat.OnSlice = () => { Fixes.SetStatic(at, "new"); return 1; };
            int sliced = p.NatSlice();
            Check("port: a replaced native step is named " + at, sliced == -100);
            Check("port: statics replaced in a native step " + at, no == null && !p.RecStep(out no) && no != null && no.EndsWith("statics-swapped")
                && ScriptCore.LoadSaveManager.Now() == "ea0 ea1 ea2");
            p.RecClose();
        }
        ScriptCore.PersistWriter.NoEntry = true;
        no = p.RecOpen(9, FakeHash);
        steps = 0;
        while (no == null && !p.RecStep(out no) && no == null && steps++ < 100) { }
        Check("port: a record that cannot be hashed gives no page", no == null && SealAll(p) == "changed" && p.RecStale(9) == "unknown");
        p.RecClose();
        ScriptCore.PersistWriter.NoEntry = false;
        Fixes.SeedThrows = true;
        Check("port: failed open says why", p.RecOpen(9, FakeHash) != null && p.RecCount() == -1);
    }
}

namespace Sims3.SimIFace
{
    class FastStreamWriter : SliceTest.Stream1, System.IDisposable
    {
        public static FastStreamWriter Made; public int Disposed; public bool DisposeThrows;
        public FastStreamWriter() { Made = this; }
        public void Dispose() { Disposed++; if (DisposeThrows) throw new System.InvalidOperationException("stream"); }
    }
}

namespace Sims3.Gameplay.Core
{
    class PersistableStopWatch : Sims3.SimIFace.IPersistPreSave { public void PersistPreSave() { } }
}

namespace ScriptCore
{
    class VisualEffect : Sims3.SimIFace.IPersistPreSave { public void PersistPreSave() { } }
    class PersistWriter : IDisposable
    {
        public struct ObjectEntry { public object mObjectToSerialize, mObjectGroup; public int mReference; public object mGroupMarshaler; }
        public static PersistWriter Made; public static bool Throws; public int Began, Disposed; public bool DisposeThrows;
        public Sims3.SimIFace.FastStreamWriter mWriter;
        public SliceTest.Db mClassDB = new SliceTest.Db();
        public SliceTest.Chunked<ObjectEntry> mObjectsInOrder = new SliceTest.Chunked<ObjectEntry>();
        public SliceTest.Chunked<int> mObjectTable = new SliceTest.Chunked<int>();
        public SliceTest.Chunked<Sims3.SimIFace.ResourceKey> mResourceKeyTable = new SliceTest.Chunked<Sims3.SimIFace.ResourceKey>();
        public PersistWriter() { Made = this; }
        public void Begin() { Began++; }
        public int AddObject(object o) { mObjectsInOrder.Add(new ObjectEntry { mObjectToSerialize = o, mObjectGroup = null, mReference = -1, mGroupMarshaler = null }); return mObjectsInOrder.Count - 1; }
        public void Dispose() { Disposed++; if (DisposeThrows) throw new InvalidOperationException("writer"); }
        void SaveObjectAsType(object obj, SliceTest.Ptc ptc) { mWriter.Write((byte)(100 + (byte)ptc)); }
        public static bool NoEntry;
        // EA makes the class entry when it writes the object; without one the hasher refuses the record
        void SaveBaseObject(int baseidx, object obj, object group, object marshaler)
        {
            if (obj != null && !NoEntry) mClassDB.mClasses[obj.GetType()] = new SliceTest.Persisted();
            mWriter.Write((byte)9);
        }
    }
    class NativePersistWriter { public uint Id; public NativePersistWriter(uint id) { Id = id; } }
    class TaskStateCollection : IDisposable
    {
        public static TaskStateCollection Made; public int Disposed; public bool DisposeThrows;
        object mTasks = new SliceTest.Chunked<int>();
        public TaskStateCollection() { Made = this; }
        public void Set(object list) { mTasks = list; }
        public void Dispose() { Disposed++; if (DisposeThrows) throw new InvalidOperationException("tasks"); }
    }
    class LoadSaveManager
    {
        static object sNativeWriter, mObjectGroupWriter, sTaskStates;
        public static uint Next; public static bool CreateThrows, DestroyThrows; public static List<uint> Destroyed = new List<uint>();
        public static void Reset() { Next = 55; CreateThrows = DestroyThrows = false; Destroyed.Clear(); }
        static uint LoadSaveManager_CreateNativeWriter() { if (CreateThrows) throw new InvalidOperationException("create"); return Next; }
        static void LoadSaveManager_DestroyNativeWriter(uint w) { Destroyed.Add(w); if (DestroyThrows) throw new InvalidOperationException("destroy"); }
        public static string Now() { return Show(sNativeWriter) + " " + Show(mObjectGroupWriter) + " " + Show(sTaskStates); }
        static string Show(object o) { return o is string ? (string)o : o is NativePersistWriter ? "native" : o is PersistWriter ? "writer" : o is TaskStateCollection ? "tasks" : "none"; }
    }
}

namespace Ts3Fixes
{
    public class RcToken { public int Kind; public string Type, Field, Key; }
    static class RecloudCore { public const long kSliceBudgetUs = 1000000; public static uint Hash(List<string> census) { return 0; } }
    static class PwNat
    {
        public static Func<int> OnSlice;
        public static int Slice(long budgetUs) { return OnSlice(); }
        public static int Seal(int take) { return 0; }
        public static bool Hand(int take, byte[] script, byte[] doors, int count, uint census) { return true; }
        public static void Abort() { }
    }
    public interface IPortSlice { int NatSlice(); string RecOpen(ulong lot, RwsHasher hash); bool RecStep(out string refused); string RecSeal(ulong lot); string RecStale(ulong lot); int RecCount(); void RecClose(); }
    public static partial class Fixes
    {
        public static List<string> Calls = new List<string>();
        public static bool SeedThrows, SeedThrowsLate, IdleThrows;
        static long sNow;
        static long CbNowUs() { return sNow++; }
        // the game's named statics; as in RcBuildStatics, a missing dictionary counts as an unreadable read
        public static Dictionary<object, RcToken> Live = new Dictionary<object, RcToken>();
        public static int Unread;
        public static bool BuildThrows;
        static Dictionary<object, RcToken> sRcStatics;
        static int sRcStaticsUnread;
        static long sRcStaticsUs, sRcScanUs;
        static string RcBuildStatics()
        {
            sRcStatics = new Dictionary<object, RcToken>(Live); sRcStaticsUnread = Unread; sRcStaticsUs++; sRcScanUs++;
            if (BuildThrows) throw new InvalidOperationException("build");
            return null;
        }
        sealed class RcStaticsMap { public Dictionary<object, RcToken> Map = new Dictionary<object, RcToken>(Live); public int Unread; }
        static IEnumerator<int> RcStaticsSteps(RcStaticsMap m) { m.Unread = Fixes.Unread; if (BuildThrows) throw new InvalidOperationException("build"); yield return 1; yield return 2; }
        public static int Named(IPwRecGame g) { return ((PwRecGame)g).NamedStatics(); }
        public static string Shared() { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(sRcStatics) + " " + sRcStaticsUnread + " " + sRcStaticsUs + " " + sRcScanUs; }
        static void TkpSeedLot(ulong lot) { Calls.Add("tkp " + lot); }
        public static bool SeedTwoParts, SecondPartSawFirst;
        public static long SeedBudget;
        static IEnumerator<bool> RcSeedSteps(Dictionary<ulong, int> kinds, long[] tm, string[] ans, long budgetUs)
        {
            if (SeedThrows) throw new InvalidOperationException("seed");
            SeedBudget = budgetUs;
            RcBuildStatics(); Calls.Add("seed"); ScriptCore.PersistWriter.Made.AddObject(new object());
            if (sRcTokObject == null)
            {
                sRcTokObject = new Dictionary<ulong, object>(); sRcTokSim = new Dictionary<ulong, object>(); sRcTokDesc = new Dictionary<ulong, object>();
                sRcTokHh = new Dictionary<ulong, object>(); sRcTokLot = new Dictionary<ulong, object>(); sRcTokPruned = new Dictionary<ulong, object>();
            }
            object moved;
            if (sRcTokObject.TryGetValue(1, out moved)) { sRcTokPruned[1] = moved; sRcTokObject.Remove(1); }
            sRcTokObject[2] = new object();
            if (SeedTwoParts)
            {
                object mine = sRcTokObject[2];
                yield return true;
                SecondPartSawFirst = sRcTokObject != null && sRcTokObject.ContainsKey(2) && ReferenceEquals(sRcTokObject[2], mine);
            }
            if (SeedThrowsLate) throw new InvalidOperationException("seed late");
        }
        static Dictionary<ulong, object> sRcTokObject, sRcTokSim, sRcTokDesc, sRcTokHh, sRcTokLot, sRcTokPruned;
        public static void SharedReset()
        {
            sRcTokObject = new Dictionary<ulong, object>(); sRcTokSim = new Dictionary<ulong, object>(); sRcTokDesc = new Dictionary<ulong, object>();
            sRcTokHh = new Dictionary<ulong, object>(); sRcTokLot = new Dictionary<ulong, object>(); sRcTokPruned = new Dictionary<ulong, object>();
            sRcTokObject[1] = "one"; sRcTokSim[3] = "sim"; sRcTokDesc[4] = "desc"; sRcTokHh[5] = "hh"; sRcTokLot[6] = "lot";
            sRcStatics = new Dictionary<object, RcToken>(); sRcStatics["was"] = new RcToken();
            sRcStaticsUnread = 9; sRcStaticsUs = 100; sRcScanUs = 200;
        }
        static int Ref(object o) { return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o); }
        static string Dump<K, V>(Dictionary<K, V> m)
        {
            if (m == null) return "null;";
            string s = Ref(m) + ":";
            foreach (KeyValuePair<K, V> e in m) s += e.Key + "=" + Ref(e.Value) + ",";
            return s + ";";
        }
        public static string Ten()
        {
            return Dump(sRcTokObject) + Dump(sRcTokSim) + Dump(sRcTokDesc) + Dump(sRcTokHh) + Dump(sRcTokLot) + Dump(sRcTokPruned) + Dump(sRcStatics)
                + sRcStaticsUnread + " " + sRcStaticsUs + " " + sRcScanUs;
        }
        public static void SetShadow(IPwRecGame g, bool on) { ((PwRecGame)g).Shadow = on; }
        static void RcDropTokensIdle() { Calls.Add("idle"); if (IdleThrows) throw new InvalidOperationException("idle"); }
        static bool DiagLine(string s) { Calls.Add("diag " + s); return true; }
        public static IPwRecGame NewRecGame(ulong lot, Dictionary<ulong, int> kinds) { return new PwRecGame { Lot = lot, Kinds = kinds }; }
        public static object GetStatic(int i) { return PwRecGame.Get(i); }
        public static void SetStatic(int i, object v) { PwRecGame.Set(i, v); }
        public static int EaQueued() { return PwRecGame.EaQueued(); }
        public static IPortSlice NewPort(Dictionary<ulong, int> kinds) { PortSlice p = new PortSlice(); p.L.Kinds = kinds; return p; }
        class PortLot { public Dictionary<ulong, int> Kinds; public object Vector = null; }
        static List<string> RcCensus(ulong lot, object vector) { return new List<string>(); }
    }
}

// The sliced seed against the one-call seed while the world changes between two parts: the real RwsSeed.Steps, and gone(), the
// marshaler's answer and RcOwnRecheck cut out of CloudedRecloud.cs by run.ts. name() and rest() here stand for the game's.
static partial class SliceTest
{
static class SeedWorld
{
    static List<SeedSrc.GameObject> World;
    static List<List<string>> Houses;   // each: the household's name, then its descriptions

    sealed class Result
    {
        public Dictionary<SeedSrc.GameObject, SeedSrc.RcToken> Given = new Dictionary<SeedSrc.GameObject, SeedSrc.RcToken>();
        public string Households = "";
        public int Parts;
    }

    static SeedSrc.GameObject Obj(ulong id) { return new SeedSrc.GameObject { Id = id }; }
    static void Destroy(SeedSrc.GameObject o) { o.HasBeenDestroyed = true; World.Remove(o); }
    static void Reset()
    {
        World = new List<SeedSrc.GameObject> { Obj(1), Obj(2), Obj(3), Obj(4) };
        Houses = new List<List<string>> { new List<string> { "hh", "sim" } };
        SeedSrc.Fixes.Reset();
    }

    // between(n) runs after the n-th part that said more; budget 1 on a clock that always moves: one object per part
    static Result Run(long budget, Action<int> between)
    {
        Result res = new Result(); long now = 0;
        RwsSeedName name = delegate (object item)
        {
            SeedSrc.GameObject o = (SeedSrc.GameObject)item;
            if (o.HasBeenDestroyed) return;
            SeedSrc.RcToken k = new SeedSrc.RcToken { Kind = SeedSrc.RecloudCore.kTokObject, Id = o.Id };
            res.Given[o] = k; SeedSrc.Fixes.sRcTokObject[o.Id] = o;
        };
        RwsRest rest = delegate { foreach (List<string> h in Houses) res.Households += string.Join(",", h.ToArray()) + ";"; };
        IEnumerator<bool> it = RwsSeed.Steps(new List<int>().GetEnumerator(), delegate { return World.ToArray(); }, name,
            SeedSrc.Fixes.Gone(res.Given), rest, delegate { return now++; }, budget);
        while (it.MoveNext()) between(++res.Parts);
        return res;
    }

    static string Live(Result r)
    {
        List<string> l = new List<string>();
        foreach (KeyValuePair<SeedSrc.GameObject, SeedSrc.RcToken> e in r.Given)
            if (e.Value.Kind != SeedSrc.RecloudCore.kTokGone) l.Add(e.Value.Kind + ":" + e.Value.Id);
        l.Sort(string.CompareOrdinal);
        List<ulong> byRef = new List<ulong>(SeedSrc.Fixes.sRcTokObject.Keys); byRef.Sort();
        return string.Join(" ", l.ToArray()) + " | " + string.Join(" ", byRef.ConvertAll(i => i.ToString()).ToArray()) + " | " + r.Households;
    }

    static void Case(string what, Action<int> between, int gone, string households = "hh,sim;")
    {
        Reset(); Result cut = Run(1, between); string got = Live(cut);
        SeedSrc.Fixes.Reset(); string want = Live(Run(long.MaxValue, delegate { }));
        int dropped = 0;
        foreach (SeedSrc.RcToken k in cut.Given.Values)
            if (k.Kind == SeedSrc.RecloudCore.kTokGone)
            {
                dropped++;
                int read = SeedSrc.Fixes.sRead, unresolved = SeedSrc.Fixes.sUnresolved;
                Check(what + ": a gone token reads null", SeedSrc.Fixes.Read(k.Kind, k.Id) == null);
                Check(what + ": a gone token is not unresolved", SeedSrc.Fixes.sRead == read + 1 && SeedSrc.Fixes.sUnresolved == unresolved);
            }
        Check(what + ": cut in parts", cut.Parts >= 3);
        Check(what + ": as the one-call seed", got == want && got.EndsWith("| " + households));
        Check(what + ": gone tokens", dropped == gone);
    }

    public static void Cases()
    {
        Case("seed a, created", n => { if (n == 2) World.Insert(0, Obj(9)); }, 0);
        Case("seed b, destroyed", n => { if (n == 2) Destroy(World[0]); }, 1);
        SeedSrc.GameObject brief = Obj(9);
        Case("seed c, created and destroyed", n => { if (n == 1) World.Add(brief); if (n == 2) Destroy(brief); }, 0);
        Case("seed e, household and description added", n => { if (n == 2) { Houses[0].Add("baby"); Houses.Add(new List<string> { "hh2", "sim2" }); } }, 0, "hh,sim,baby;hh2,sim2;");

        SeedSrc.Fixes.Now = new List<ulong> { 1, 2 };
        Check("seed d: nothing moved, the page goes on", SeedSrc.Fixes.Recheck(new List<ulong> { 1, 2 }) == null);
        Check("seed d: moved onto the lot", SeedSrc.Fixes.Recheck(new List<ulong> { 1 }) != null);
        Check("seed d: moved off the lot", SeedSrc.Fixes.Recheck(new List<ulong> { 1, 2, 3 }) != null);
    }

}
}
