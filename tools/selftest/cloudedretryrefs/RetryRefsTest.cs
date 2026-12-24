// Offline self-check of kCloudedRetryRefs: the real CloudedRetryRefs.cs + Core against stubs, with a reader that loads as EA's does.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace ScriptCore
{
    public class FastStreamReader { public int Len; public byte[] ToArray() { return new byte[Len]; } }
    public class TaskStateCollection : Ts3Fixes.Obj { }
    public static class LoadSaveManager { }
    public class PersistReader
    {
        public int mObjectCount; public object[][] mObjectTables; public int[][] mObjectOffsetTables; public FastStreamReader mReader;
        public object this[int i] { get { return mObjectTables[i >> 8][i & 255]; } set { mObjectTables[i >> 8][i & 255] = value; } }
        public object GetObjectByType(Type t) { foreach (object o in mObjectTables[0]) if (o != null && o.GetType() == t) return o; return null; }
    }
}
namespace Sims3.SimIFace { public interface IScriptLogic { object Proxy { get; } } }
namespace Sims3.Gameplay.Interfaces { public interface IScriptObject { bool HasBeenDestroyed { get; } } }

namespace Ts3Fixes
{
    using ScriptCore;

    public class Obj : Sims3.SimIFace.IScriptLogic, Sims3.Gameplay.Interfaces.IScriptObject
    {
        public object Proxy { get; set; }
        public bool Gone; public bool HasBeenDestroyed { get { return Gone; } }
        public List<Obj> Refs = new List<Obj>(); public int PostLoads;
    }
    public static class Instantiator { public static bool kCloudedRetryRefs = true; }
    public static class CloudedSaveGuardCore { public const int kRcShort = -30, kShortLoads = 4; }

    public static partial class Fixes
    {
        static FieldInfo sRsGroupF, sRsCountF, sRsReaderF;
        static PersistReader sGroup;
        static bool sSaveBarrier;
        static readonly Dictionary<ulong, int> sSgPartial = new Dictionary<ulong, int>();
        static readonly Dictionary<ulong, string> sSgNoScript = new Dictionary<ulong, string>();
        static void SgNoScript(ulong id, string why) { sSgNoScript[id] = why; }
        static void ShortcutLog(string s) { }
        static void DiagLine(string s) { }

        const ulong kLot = 7;
        const int A = 1, B = 2, C = 3, T = 4, N = 5;
        static int sBad;
        static void Expect(bool ok, string what) { if (!ok) { Console.WriteLine("FAIL " + what); sBad++; } }

        // records: A <-> B, C -> A (A nested in another object's list), tasks T -> A
        static readonly int[][] kRefs = { new int[0], new[] { B }, new[] { A }, new[] { A }, new[] { A } };

        static Obj Load(PersistReader r, int i)
        {
            if (r.mObjectOffsetTables[0][i] < 0) return (Obj)r[i];
            r.mObjectOffsetTables[0][i] = -1;
            Obj o = i == T ? new TaskStateCollection() : new Obj();
            r[i] = o;
            foreach (int x in kRefs[i]) o.Refs.Add(Load(r, x));
            return o;
        }

        static PersistReader NewReader(int len)
        {
            PersistReader r = new PersistReader();
            r.mObjectCount = N; r.mReader = new FastStreamReader { Len = len };
            r.mObjectTables = new[] { new object[256] }; r.mObjectOffsetTables = new[] { new int[256] };
            return r;
        }

        // one page-in: ReadObjects hook, EA's read, the binds of `bind`, EndLoadObjects (post-loads what is left in the table), verdict
        static Obj[] PageIn(int rc, int[] bind, Action<PersistReader> mid, int len, bool noTasks)
        {
            PersistReader r = sGroup = NewReader(len);
            LrArm(kLot);
            LrRead(r);
            for (int i = 1; i < N; i++) if (!(noTasks && i == T)) Load(r, i);
            Obj[] got = new Obj[N];
            for (int i = 1; i < N; i++) got[i] = (Obj)r[i];
            foreach (int i in bind) { LrBind((uint)i); if (r[i] != null) ((Obj)r[i]).Proxy = new object(); }
            if (mid != null) mid(r);
            LrEnd();
            foreach (object o in r.mObjectTables[0]) if (o != null) ((Obj)o).PostLoads++;
            LrPageInEnd(kLot, rc);
            LrArm(0);
            return got;
        }

        static Obj[] First() { LrReset(); sSgNoScript.Clear(); sSgPartial.Clear(); sSaveBarrier = false; sLrNoRefuse = false; Instantiator.kCloudedRetryRefs = true; return PageIn(CloudedSaveGuardCore.kRcShort, new[] { B }, null, 100, false); }
        static Obj[] Retry(int rc, int[] bind, Action<PersistReader> mid) { return PageIn(rc, bind, mid, 100, false); }
        static bool Freed() { return sLrKept.Count == 0 && sLrLast == null; }

        static void Guard(string what, Action<Obj[]> spoil, int len, bool noTasks)
        {
            Obj[] a = First(); spoil(a);
            Obj[] b = PageIn(0, new[] { A }, null, len, noTasks);
            Expect(sSgNoScript.ContainsKey(kLot), what + ": failed repair");
            Expect(noTasks || b[A] != a[A], what + ": nothing seeded");
            Expect(Freed(), what + ": freed");
        }

        static int Main()
        {
            sRsGroupF = typeof(Fixes).GetField("sGroup", BindingFlags.Static | BindingFlags.NonPublic);
            sRsCountF = typeof(PersistReader).GetField("mObjectCount"); sRsReaderF = typeof(PersistReader).GetField("mReader");
            sLrTablesF = typeof(PersistReader).GetField("mObjectTables"); sLrOffsetsF = typeof(PersistReader).GetField("mObjectOffsetTables");
            sLrHooked = true;

            Obj[] a = First();
            Expect(sLrKept.Count == 1 && sLrKept[kLot] != null && sLrKept[kLot].Objects == 3, "short lot keeps 3 objects, not the task states");
            Obj[] b = Retry(0, new[] { A }, null);
            Expect(b[A] == a[A] && b[B] == a[B] && b[C] == a[C], "the retry gets the first objects");
            Expect(b[A].Proxy != null && b[A].Refs[0] == a[B], "new object points to the live neighbour");
            Expect(a[B].Refs[0] == b[A], "live neighbour points to the new object");
            Expect(b[C].Refs[0] == b[A], "nested reference in a list");
            Expect(b[T] != a[T] && b[T].Refs[0] == a[A], "task states are fresh and point at the kept object");
            Expect(a[A].PostLoads == 1 && a[B].PostLoads == 1 && a[C].PostLoads == 1 && b[T].PostLoads == 1, "post-load once");
            Expect(sSgNoScript.Count == 0 && Freed(), "whole: no failure, freed");

            a = First();
            bool ignored = false, other = true;
            Retry(0, new int[0], r => { ignored = LrDisposeSeeded(B); other = LrDisposeSeeded(T); });
            Expect(ignored && !a[B].Gone && !other, "dispose of a seeded entry ignored, of an unseeded one not");
            Expect(sSgNoScript.ContainsKey(kLot) && Freed(), "dropped script: failed repair, freed");

            a = First(); object live = a[B].Proxy;
            Retry(0, new[] { B }, null);
            Expect(a[B].Proxy == live && sSgNoScript.ContainsKey(kLot), "a live script is not bound again");

            Guard("disposed since", x => x[B].Gone = true, 100, false);
            Guard("proxy gone since", x => x[B].Proxy = null, 100, false);
            Guard("bound since", x => x[A].Proxy = new object(), 100, false);
            Guard("another load", x => { }, 101, false);
            Guard("table missing", x => sLrKept[kLot] = null, 100, false);
            Guard("task states unreadable", x => { }, 100, true);

            foreach (bool barrier in new[] { true, false })
            {
                First(); sSaveBarrier = barrier; sLrNoRefuse = true; sLrKept[kLot] = null;
                Retry(0, new[] { A }, null);
                Expect(sSgNoScript.ContainsKey(kLot) != barrier, barrier ? "travel / town-move save: not refused" : "outside that save the flag means nothing");
            }

            a = First(); Retry(CloudedSaveGuardCore.kRcShort, new int[0], null);
            Expect(sLrKept[kLot] != null && sLrKept[kLot].Objects == 3 && a[A].PostLoads == 1, "short again: kept for the next try");
            Retry(-22, new int[0], null); Expect(sLrKept.ContainsKey(kLot), "not-yet keeps the table");
            sSgPartial[kLot] = CloudedSaveGuardCore.kShortLoads; Retry(CloudedSaveGuardCore.kRcShort, new int[0], null);
            Expect(sLrKept[kLot] == null && sLrLast == null, "given up: objects freed");
            First(); LrReset(); Expect(Freed(), "world quit frees");
            First(); Instantiator.kCloudedRetryRefs = false; LrArm(kLot); Expect(Freed(), "switch off frees");
            a = PageIn(CloudedSaveGuardCore.kRcShort, new[] { B }, null, 100, false); b = Retry(0, new[] { A }, null);
            Expect(b[A] != a[A] && sSgNoScript.Count == 0 && Freed(), "switch off: today's retry");

            Console.WriteLine(sBad == 0 ? "retry-refs: all checks PASS" : "retry-refs: " + sBad + " FAIL");
            return sBad == 0 ? 0 : 1;
        }
    }
}
