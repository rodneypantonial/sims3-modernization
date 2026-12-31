using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Ts3Fixes;

// RwsWriterRecords on a fake writer with EA's member names; the fake hasher reads an object's fields and one level of arrays.
static partial class SliceTest
{
    public class Stream1
    {
        readonly MemoryStream m = new MemoryStream();
        readonly BinaryWriter w;
        public Stream1() { w = new BinaryWriter(m); }
        public long Position { get { return m.Position; } }
        public void Write(byte v) { w.Write(v); }
        public void Write(int v) { w.Write(v); }
        public void Write(uint v) { w.Write(v); }
        public void Write(ulong v) { w.Write(v); }
        public void Flush() { w.Flush(); }
        public void Seek(long p, SeekOrigin o) { m.Seek(p, o); }
        public uint Handle { get { Open = this; return 77; } }
        public static Stream1 Open;
        public string Bytes() { return BitConverter.ToString(m.ToArray()); }
        public byte[] ToArray() { return m.ToArray(); }
    }
    class Obj { public int Field; public int[] Items = new int[] { 1, 2 }; }
    class Bad { }
    class Twin { public int Field; public int[] Items = new int[] { 1, 2 }; }
    class Fast { public int A = 5; public Sub In = new Sub { B = 6 }; public object Ref; }
    struct Sub { public int B; }
    class Token { public int Id = 3; }
    internal enum Ptc : byte { }
    internal class Pfi { public Ptc mCode; public int Code { set { mCode = (Ptc)value; } } public FieldInfo mFieldInfo; }
    internal class Persisted { public object mCustomFormatter = null; public Pfi[] mFields; public int[] mFastFields; public uint mMaxFastFieldsSize; public int mIndex = 0;
        public void Write(Stream1 s) { s.Write(7); } public void Write(object o, Stream1 s, object w) { s.Write(8); } }
    internal class Db { public ArrayList mClassesInOrder = new ArrayList(); public Hashtable mClasses = new Hashtable(); public Persisted GetPersistedClass(Type t, bool create) { return (Persisted)mClasses[t]; } }
    // ScriptCore.Utility.ChunkedList: Count is a field
    internal class Chunked<T>
    {
        readonly List<T> l = new List<T>();
        public int Count;
        public T this[int i] { get { return l[i]; } set { l[i] = value; } }
        public void Add(T v) { l.Add(v); Count++; }
    }
    class Writer
    {
        public struct ObjectEntry { public object mObjectToSerialize, mObjectGroup; public int mReference; public object mGroupMarshaler; }
        public Stream1 mWriter;
        public int ShortArray;
        public Db mClassDB = new Db();
        public Chunked<ObjectEntry> mObjectsInOrder = new Chunked<ObjectEntry>();
        public Chunked<int> mObjectTable = new Chunked<int>();
        public Chunked<Sims3.SimIFace.ResourceKey> mResourceKeyTable = new Chunked<Sims3.SimIFace.ResourceKey>();
        void SaveObjectAsType(object obj, Ptc ptc) { mWriter.Write((byte)(100 + (byte)ptc)); }
        void SaveBaseObject(int baseidx, object obj, object group, object marshaler)
        {
            if (obj is int[]) { mWriter.Write((byte)17); mWriter.Write(((int[])obj).Length); mWriter.Write((byte)9); for (int i = ShortArray; i < ((int[])obj).Length; i++) mWriter.Write(((int[])obj)[i]); return; }
            Obj o = obj as Obj;
            if (o == null) { mWriter.Write((byte)0); return; }
            mWriter.Write((byte)9); mWriter.Write(o.Field); foreach (int v in o.Items) mWriter.Write(v);
        }
    }

    static int FakeHash(object[] objs, int[] fmts, long[] hashes, int[] status, int[] bytes, int[] arrlen, int from, int to, int threads)
    {
        for (int i = from; i < to; i++)
        {
            if (objs[i] is Bad) { status[i] = 3; continue; }
            if (fmts[i] < 0 || fmts[i] == 3 || fmts[i] > 5) { status[i] = 1; continue; }   // as ClRwhHashBody
            long h = 17;
            foreach (FieldInfo f in objs[i].GetType().GetFields())
            {
                int[] a = f.GetValue(objs[i]) as int[];
                if (a != null) { foreach (int v in a) h = h * 31 + v; }
                else h = h * 31 + Convert.ToInt64(f.GetValue(objs[i]));
            }
            hashes[i] = h;
        }
        return 0;
    }

    static Writer NewWriter(object second)
    {
        Writer w = new Writer();
        Persisted p = new Persisted();
        w.mClassDB.mClasses[typeof(Obj)] = p; w.mClassDB.mClassesInOrder.Add(p);
        w.mObjectsInOrder.Add(new Writer.ObjectEntry { mObjectToSerialize = new Obj(), mReference = -1 });
        w.mObjectsInOrder.Add(new Writer.ObjectEntry { mObjectToSerialize = second, mReference = -1 });
        w.mObjectsInOrder.Add(new Writer.ObjectEntry { mReference = 1 });
        w.mResourceKeyTable.Add(new Sims3.SimIFace.ResourceKey { TypeId = 2, GroupId = 3, InstanceId = 4 });
        return w;
    }

    // one record a slice, `between` runs after the first slice
    static bool Sliced(Writer w, Stream1 s, RwsStale stale, Action between)
    {
        RwsWriterRecords r = new RwsWriterRecords(w, s, FakeHash, 1);
        MethodInfo format = typeof(RwsWriterRecords).GetMethod("Format", BindingFlags.Instance | BindingFlags.NonPublic);
        Check("adapter: a type and a method have a format the hasher reads", (int)format.Invoke(r, new object[] { typeof(Obj) }) == 4 && (int)format.Invoke(r, new object[] { format }) == 5);
        Check("adapter: a class not in the table stays refused", (int)format.Invoke(r, new object[] { new Version(1, 2) }) == 3 && (int)format.Invoke(r, new object[] { typeof(Obj).GetConstructor(Type.EmptyTypes) }) == 3);
        r.OwnToken = typeof(Token);
        long now = 0;
        RwsDriver d = new RwsDriver(r, () => now++);
        r.WriteHeader(); d.Begin(); d.Step(1);
        if (between != null) between();
        while (!d.Step(1)) { }
        return d.Finish(stale);
    }

    static void Adapter()
    {
        Writer w = NewWriter(new Obj()); Stream1 s = new Stream1();
        bool ok = Sliced(w, s, () => false, null);
        // 28 header, 2 x 13 records, 5 reference, 12 object table (54+5), class list, key list
        Stream1 want = new Stream1();
        foreach (int v in new int[] { 0x500, 0x534A424F, 1, 3, 71, 59, 75 }) want.Write(v);
        for (int i = 0; i < 2; i++) { want.Write((byte)9); want.Write(0); want.Write(1); want.Write(2); }
        want.Write((byte)1); want.Write(1);
        want.Write(28); want.Write(41); want.Write(54);
        want.Write(7);
        want.Write(1); want.Write(2u); want.Write(3u); want.Write(4UL);
        Check("adapter: EA's page layout", ok && s.Bytes() == want.Bytes() && w.mWriter == null);

        w = NewWriter(new Obj());
        Check("adapter: changed field", !Sliced(w, new Stream1(), () => false, () => ((Obj)w.mObjectsInOrder[0].mObjectToSerialize).Field++));
        w = NewWriter(new Obj());
        Check("adapter: changed array entry", !Sliced(w, new Stream1(), () => false, () => ((Obj)w.mObjectsInOrder[0].mObjectToSerialize).Items[1]++));
        Check("adapter: unreadable record", !Sliced(NewWriter(new Bad()), new Stream1(), () => false, null));
        w = NewWriter(new Obj());
        Writer.ObjectEntry m = w.mObjectsInOrder[1]; m.mGroupMarshaler = new object(); w.mObjectsInOrder[1] = m;
        Check("adapter: marshaled record", !Sliced(w, new Stream1(), () => false, null));

        w = NewWriter(new Token()); m = w.mObjectsInOrder[1]; m.mGroupMarshaler = new object(); w.mObjectsInOrder[1] = m;
        Check("adapter: our marshaled token is hashed", Sliced(w, new Stream1(), () => false, null));
        w = NewWriter(new Obj());
        w.mObjectsInOrder[0] = new Writer.ObjectEntry { mObjectToSerialize = new Token(), mReference = -1, mGroupMarshaler = new object() };
        Check("adapter: changed token", !Sliced(w, new Stream1(), () => false, () => ((Token)w.mObjectsInOrder[0].mObjectToSerialize).Id++));

        object a = new object(), b = new object();
        Hashtable seed = new Hashtable(); seed[a] = "T.f";
        Hashtable live = new Hashtable(seed);
        RwsName name = t => (string)t;
        RwsStale stale = () => !RwsWriterRecords.SameStatics(seed, live, name);
        Check("adapter: same statics", Sliced(NewWriter(new Obj()), new Stream1(), stale, null));
        Check("adapter: static now another object", !Sliced(NewWriter(new Obj()), new Stream1(), stale, () => { live.Remove(a); live[b] = "T.f"; }));
        live = new Hashtable(seed);
        Check("adapter: static now under another name", !Sliced(NewWriter(new Obj()), new Stream1(), stale, () => live[a] = "T.g"));
        live = new Hashtable(seed);
        Check("adapter: added static", !Sliced(NewWriter(new Obj()), new Stream1(), stale, () => live[b] = "T.g"));
        FastFields();
        long[] h1 = new long[2];
        RwsWriterRecords.WithClass(FakeHash)(new object[] { new Obj(), new Twin() }, new int[2], h1, new int[2], new int[2], new int[2], 0, 2, 1);
        Check("adapter: same fields, another class", h1[0] != h1[1]);
        Check("adapter: no statics is a difference", !RwsWriterRecords.SameStatics(null, live, name));
    }

    // a record with fast fields, a struct with its own, and a reference
    static string FastRun(uint answer, int cut, int size, object formatter)
    {
        Writer w = NewWriter(new Fast()); Stream1 s = new Stream1();
        ScriptCore.PersistImports.Answer = answer; ScriptCore.PersistImports.Cut = cut;
        w.mClassDB.mClasses[typeof(Fast)] = new Persisted { mIndex = 3, mCustomFormatter = formatter, mFastFields = new int[1], mMaxFastFieldsSize = 4, mFields = new Pfi[] {
            new Pfi { Code = 9, mFieldInfo = typeof(Fast).GetField("A") }, new Pfi { Code = 16, mFieldInfo = typeof(Fast).GetField("In") }, new Pfi { Code = 1, mFieldInfo = typeof(Fast).GetField("Ref") } } };
        w.mClassDB.mClasses[typeof(Sub)] = new Persisted { mIndex = 4, mFastFields = new int[1], mMaxFastFieldsSize = (uint)size, mFields = new Pfi[] { new Pfi { Code = 9, mFieldInfo = typeof(Sub).GetField("B") } } };
        RwsWriterRecords r = new RwsWriterRecords(w, s, FakeHash, 1);
        r.Checked = true; w.mWriter = s;
        try { r.Save(1); return s.Bytes(); } catch (InvalidOperationException x) { return x.Message; }
    }

    static void FastFields()
    {
        Stream1 want = new Stream1();
        want.Write((byte)16); want.Write(3); want.Write(5); want.Write(4); want.Write(6); want.Write((byte)101);
        Check("adapter: fast fields as EA writes them", FastRun(0xCC01, 0, 4, null) == want.Bytes());
        Check("adapter: fast fields failed, only the low byte counts", FastRun(0xCC00, 0, 4, null) == "fast-fields type=SliceTest+Fast");
        Check("adapter: a skipped fast field", FastRun(1, 1, 4, null) == "fast-fields type=SliceTest+Fast");
        Check("adapter: a skipped fast field in a struct", FastRun(1, 0, 8, null) == "fast-fields type=SliceTest+Sub");
        want = new Stream1(); want.Write((byte)16); want.Write((byte)116);
        Check("adapter: a formatter class stays with EA's code", FastRun(0, 0, 4, new object()) == want.Bytes());
    }

    // the constructor and the list calls on EA's own classes: every member name and kind the adapter uses
    static void EaShape(string dir)
    {
        Assembly sc = Assembly.LoadFrom(Path.Combine(dir, "ScriptCore.dll")), si = Assembly.LoadFrom(Path.Combine(dir, "SimIFace.dll"));
        object w = Activator.CreateInstance(sc.GetType("ScriptCore.PersistWriter", true));
        object s = System.Runtime.Serialization.FormatterServices.GetUninitializedObject(si.GetType("Sims3.SimIFace.FastStreamWriter", true));
        GC.SuppressFinalize(s);
        RwsWriterRecords r = new RwsWriterRecords(w, s, FakeHash, 1);
        for (int i = 0; i < 70; i++) r.AddPosition(i);
        r.SetPosition(66, 9);
        Check("ea: writer shape, list count and setter " + dir, r.Written == 70 && r.Count == 0);
    }
}

namespace ScriptCore
{
    static class Persist
    {
        internal static byte GetPersistedTypeCode(Type t, object db) { return (byte)(t.Name == "Fast" ? 16 : 9); }
        internal static byte GetPersistedTypeCode(Type t, ref int flags, object db) { return 0; }
    }
    static class PersistImports
    {
        public static uint Answer; public static int Cut;
        public static uint Serializer_WriteFastFields(object o, int[] fast, uint handle)
        {
            if (handle == 77 && Cut == 0) SliceTest.Stream1.Open.Write((int)o.GetType().GetFields()[0].GetValue(o));
            return Answer;
        }
    }
}
