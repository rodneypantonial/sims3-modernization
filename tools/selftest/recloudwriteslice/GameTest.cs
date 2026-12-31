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
        ScriptCore.PersistWriter.Made = null; ScriptCore.PersistWriter.Throws = false; ScriptCore.TaskStateCollection.Made = null;
        PwNat.OnSlice = () => 0; Fixes.SeedThrows = false;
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
        Check("game: seed, lot, tokens, task states last", string.Join(",", Calls.ToArray()) == "tkp 7,seed" && late == 1 && w.mObjectsInOrder[late].mObjectToSerialize == o[2]);
        Check("game: unknown staleness", g.Stale());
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
        Check("game: the three statics", ScriptCore.LoadSaveManager.Now() == "s0 s1 s2" && (string)Fixes.GetStatic(0) == "s0" && (string)Fixes.GetStatic(1) == "s1" && (string)Fixes.GetStatic(2) == "s2");
        Port();
    }
    static Chunked<int> Count(int n) { Chunked<int> c = new Chunked<int>(); c.Count = n; return c; }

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
        Check("port: seal refuses, staleness unknown", p.RecSeal(9) == "changed");
        p.RecClose();
        Check("port: closed", p.RecCount() == -1 && ScriptCore.LoadSaveManager.Destroyed.Count == 1 && ran == 1);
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
        void SaveBaseObject(int baseidx, object obj, object group, object marshaler) { mWriter.Write((byte)9); }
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
    public class RcToken { }
    static class RecloudCore { public const long kSliceBudgetUs = 1000000; }
    static class PwNat
    {
        public static Func<int> OnSlice;
        public static int Slice(long budgetUs) { return OnSlice(); }
        public static int Seal() { return 0; }
        public static void Abort() { }
    }
    public interface IPortSlice { int NatSlice(); string RecOpen(ulong lot, RwsHasher hash); bool RecStep(out string refused); string RecSeal(ulong lot); int RecCount(); void RecClose(); }
    public static partial class Fixes
    {
        public static List<string> Calls = new List<string>();
        public static bool SeedThrows, IdleThrows;
        static long sNow;
        static long CbNowUs() { return sNow++; }
        static void TkpSeedLot(ulong lot) { Calls.Add("tkp " + lot); }
        static string RcSeed(Dictionary<ulong, int> kinds, long[] tm)
        {
            if (SeedThrows) throw new InvalidOperationException("seed");
            Calls.Add("seed"); ScriptCore.PersistWriter.Made.AddObject(new object()); return null;
        }
        static void RcDropTokensIdle() { Calls.Add("idle"); if (IdleThrows) throw new InvalidOperationException("idle"); }
        static bool DiagLine(string s) { Calls.Add("diag " + s); return true; }
        public static IPwRecGame NewRecGame(ulong lot, Dictionary<ulong, int> kinds) { return new PwRecGame { Lot = lot, Kinds = kinds }; }
        public static object GetStatic(int i) { return PwRecGame.Get(i); }
        public static void SetStatic(int i, object v) { PwRecGame.Set(i, v); }
        public static int EaQueued() { return PwRecGame.EaQueued(); }
        public static IPortSlice NewPort(Dictionary<ulong, int> kinds) { PortSlice p = new PortSlice(); p.L.Kinds = kinds; return p; }
        class PortLot { public Dictionary<ulong, int> Kinds; }
    }
}
