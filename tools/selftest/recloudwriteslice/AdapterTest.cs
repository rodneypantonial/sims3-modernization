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
        public string Bytes() { return BitConverter.ToString(m.ToArray()); }
    }
    struct Entry { public object mObjectToSerialize, mObjectGroup; public int mReference; public object mGroupMarshaler; }
    class Obj { public int Field; public int[] Items = new int[] { 1, 2 }; }
    class Bad { }
    class Token { public int Id = 3; }
    class Pfi { public int mCode; public FieldInfo mFieldInfo; }
    class Persisted { public object mCustomFormatter = null; public Pfi[] mFields; public void Write(Stream1 s) { s.Write(7); } }
    class Db { public ArrayList mClassesInOrder = new ArrayList(); public Hashtable mClasses = new Hashtable(); }
    struct Key { public uint TypeId, GroupId; public ulong InstanceId; }
    class Writer
    {
        public Stream1 mWriter;
        public int ShortArray;
        public Db mClassDB = new Db();
        public List<Entry> mObjectsInOrder = new List<Entry>();
        public List<int> mObjectTable = new List<int>();
        public List<Key> mResourceKeyTable = new List<Key>();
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
        w.mObjectsInOrder.Add(new Entry { mObjectToSerialize = new Obj(), mReference = -1 });
        w.mObjectsInOrder.Add(new Entry { mObjectToSerialize = second, mReference = -1 });
        w.mObjectsInOrder.Add(new Entry { mReference = 1 });
        w.mResourceKeyTable.Add(new Key { TypeId = 2, GroupId = 3, InstanceId = 4 });
        return w;
    }

    // one record a slice, `between` runs after the first slice
    static bool Sliced(Writer w, Stream1 s, RwsStale stale, Action between)
    {
        RwsWriterRecords r = new RwsWriterRecords(w, s, FakeHash, 1);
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
        Entry m = w.mObjectsInOrder[1]; m.mGroupMarshaler = new object(); w.mObjectsInOrder[1] = m;
        Check("adapter: marshaled record", !Sliced(w, new Stream1(), () => false, null));

        w = NewWriter(new Token()); m = w.mObjectsInOrder[1]; m.mGroupMarshaler = new object(); w.mObjectsInOrder[1] = m;
        Check("adapter: our marshaled token is hashed", Sliced(w, new Stream1(), () => false, null));
        w = NewWriter(new Obj());
        w.mObjectsInOrder[0] = new Entry { mObjectToSerialize = new Token(), mReference = -1, mGroupMarshaler = new object() };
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
        Check("adapter: no statics is a difference", !RwsWriterRecords.SameStatics(null, live, name));
    }
}
