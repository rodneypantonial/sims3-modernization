using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace Ts3Fixes
{
    // the shape of CloudedIc.RecHash
    public delegate int RwsHasher(object[] objs, int[] fmts, long[] hashes, int[] status, int[] bytes, int[] arrlen, int from, int to, int threads);
    public delegate string RwsName(object token);

    // docs/12390: IRwsRecords over EA's PersistWriter. Members are reached by name only, so tools/selftest/recloudwriteslice
    // runs it on a fake writer. Record loop and tables follow PersistWriter.End (EA 1.69). Not connected to the game yet.
    public sealed class RwsWriterRecords : IRwsRecords
    {
        const BindingFlags kAll = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        readonly object writer, stream, db, order, table;
        readonly RwsHasher hasher;
        readonly int threads;
        readonly FieldInfo fWriter;
        readonly PropertyInfo orderCount, orderItem, tableCount, position;
        readonly MethodInfo tableAdd, save, w8, w32, wu32, wu64, flush, seek;
        FieldInfo fObj, fGroup, fRef, fMarshaler, fFormatter;
        readonly object[] at = new object[1];
        // a marshaled type whose marshaler reads the record object only (our RcToken): hashed as plain. Any other is refused.
        public Type OwnToken;
        public int Marshaled;       // records refused because another group marshaler writes them (it may read more than we hash)
        public string MarshaledType;
        public int Unreadable;      // records the hasher refused
        public bool Checked;        // our own page: refuse chars (EA writes them one byte short) and test the array icall's effect
        public string CharType;     // the type refused for a char

        public RwsWriterRecords(object persistWriter, object privateStream, RwsHasher hash, int hashThreads)
        {
            writer = persistWriter; stream = privateStream; hasher = hash; threads = hashThreads;
            fWriter = Field(writer, "mWriter");
            db = Field(writer, "mClassDB").GetValue(writer);
            order = Field(writer, "mObjectsInOrder").GetValue(writer);
            table = Field(writer, "mObjectTable").GetValue(writer);
            orderCount = order.GetType().GetProperty("Count");
            orderItem = order.GetType().GetProperty("Item");
            tableCount = table.GetType().GetProperty("Count");
            tableAdd = table.GetType().GetMethod("Add");
            save = writer.GetType().GetMethod("SaveBaseObject", kAll);
            Type s = stream.GetType();
            position = s.GetProperty("Position");
            w8 = s.GetMethod("Write", new Type[] { typeof(byte) });
            w32 = s.GetMethod("Write", new Type[] { typeof(int) });
            wu32 = s.GetMethod("Write", new Type[] { typeof(uint) });
            wu64 = s.GetMethod("Write", new Type[] { typeof(ulong) });
            flush = s.GetMethod("Flush", Type.EmptyTypes);
            seek = s.GetMethod("Seek");
            if (orderCount == null || orderItem == null || tableCount == null || tableAdd == null || save == null || position == null
                || w8 == null || w32 == null || wu32 == null || wu64 == null || flush == null || seek == null)
                throw new MissingMemberException("PersistWriter shape");
        }

        static FieldInfo Field(object o, string name)
        {
            FieldInfo f = o.GetType().GetField(name, kAll);
            if (f == null) throw new MissingFieldException(o.GetType().Name, name);
            return f;
        }

        static object Member(object o, string name)
        {
            FieldInfo f = o.GetType().GetField(name, kAll);
            return f != null ? f.GetValue(o) : o.GetType().GetProperty(name, kAll).GetValue(o, null);
        }

        void Call(MethodInfo m, object a) { at[0] = a; m.Invoke(stream, at); }
        void W8(byte v) { Call(w8, v); }
        void W32(int v) { Call(w32, v); }
        void Flush() { flush.Invoke(stream, null); }
        void Seek(long pos) { seek.Invoke(stream, new object[] { Convert.ChangeType(pos, seek.GetParameters()[0].ParameterType, null), SeekOrigin.Begin }); }

        object Entry(int i)
        {
            at[0] = i;
            object e = orderItem.GetValue(order, at);
            if (fObj == null)
            {
                Type t = e.GetType();
                fObj = t.GetField("mObjectToSerialize", kAll); fGroup = t.GetField("mObjectGroup", kAll);
                fRef = t.GetField("mReference", kAll); fMarshaler = t.GetField("mGroupMarshaler", kAll);
            }
            return e;
        }

        public int Count { get { return (int)orderCount.GetValue(order, null); } }
        public int Written { get { return (int)tableCount.GetValue(table, null); } }
        public int Position { get { return Convert.ToInt32(position.GetValue(stream, null)); } }
        public void AddPosition(int pos) { tableAdd.Invoke(table, new object[] { pos }); }
        public void SetPosition(int i, int pos) { table.GetType().GetProperty("Item").SetValue(table, pos, new object[] { i }); }
        public bool PreSave(int i)
        {
            Sims3.SimIFace.IPersistPreSave p; object e = Entry(i); p = fObj.GetValue(e) as Sims3.SimIFace.IPersistPreSave;
            if (p == null) return false;
            p.PersistPreSave();
            return true;
        }
        public int Reference(int i) { object e = Entry(i); return (int)fRef.GetValue(e); }
        public void WriteReference(int reference) { W8(1); W32(reference); }
        public void SaveNull(int i) { save.Invoke(writer, new object[] { i + 1, null, null, null }); }
        public void Rewind(int pos) { Flush(); Seek(pos); }

        public void Save(int i)
        {
            object e = Entry(i);
            object o = fObj.GetValue(e);
            int start = Checked ? Position : 0;
            save.Invoke(writer, new object[] { i + 1, o, fGroup.GetValue(e), fMarshaler.GetValue(e) });
            if (!Checked || o == null) return;
            Type t = o.GetType();
            // after the write: only then is the field list of its class made
            if (HasChar(t, 0)) { CharType = t.FullName; throw new InvalidOperationException("char-field type=" + CharType); }
            // code, length, element code, elements: EA ignores the result of Serializer_WritePrimitiveArray
            if (t.IsArray && t.GetElementType().IsPrimitive && Position - start != 6 + Buffer.ByteLength((Array)o))
                throw new InvalidOperationException("array bytes type=" + t.FullName);
        }

        bool HasChar(Type t, int depth)
        {
            if (t == typeof(char) || depth > 16) return true;
            if (t.IsArray) return t.GetElementType() == typeof(char);
            if (t.IsGenericType) foreach (Type a in t.GetGenericArguments()) if (a == typeof(char)) return true;
            object pc = ((Hashtable)Member(db, "mClasses"))[t];
            IEnumerable fields = pc == null || Field(pc, "mCustomFormatter").GetValue(pc) != null ? null : (IEnumerable)Field(pc, "mFields").GetValue(pc);
            if (fields == null) return false;
            foreach (object f in fields)
            {
                int code = Convert.ToInt32(Member(f, "mCode"));
                if (code == 4) return true;
                // a struct inside the record, 22: with its length in front
                if ((code == 16 || code == 22) && HasChar(((FieldInfo)Member(f, "mFieldInfo")).FieldType, depth + 1)) return true;
            }
            return false;
        }

        // once, before the first record
        public void WriteHeader()
        {
            fWriter.SetValue(writer, stream);
            W32(0x500); W32(0x534A424F);
            for (int i = 0; i < 5; i++) W32(0);
        }

        public void WriteTables()
        {
            int objectTable = Position;
            PropertyInfo item = table.GetType().GetProperty("Item");
            for (int i = 0, n = Written; i < n; i++) W32((int)item.GetValue(table, new object[] { i }));
            int classList = Position;
            ICollection classes = (ICollection)Member(db, "mClassesInOrder");
            foreach (object c in classes) c.GetType().GetMethod("Write", kAll).Invoke(c, new object[] { stream });
            int keyList = Position;
            object keys = Field(writer, "mResourceKeyTable").GetValue(writer);
            int keyCount = (int)keys.GetType().GetProperty("Count").GetValue(keys, null);
            PropertyInfo key = keys.GetType().GetProperty("Item");
            W32(keyCount);
            for (int i = 0; i < keyCount; i++)
            {
                object k = key.GetValue(keys, new object[] { i });
                Call(wu32, Member(k, "TypeId")); Call(wu32, Member(k, "GroupId")); Call(wu64, Member(k, "InstanceId"));
            }
            Flush();
            Seek(8);
            W32(classes.Count); W32(Count); W32(classList); W32(objectTable); W32(keyList);
            Flush();
            fWriter.SetValue(writer, null);
        }

        // 0 plain, 1 string, 2 a checked container formatter, 3 a formatter that was not read (the hasher refuses it)
        int Format(object o)
        {
            if (o is string) return 1;
            if (o is Array) return 0;
            if (o is Delegate || o is ArrayList || o is Hashtable) return 2;
            Type t = o.GetType();
            if (t.IsGenericType)
            {
                Type d = t.GetGenericTypeDefinition();
                if (d == typeof(List<>) || d == typeof(Stack<>) || d == typeof(Queue<>) || d == typeof(Dictionary<,>) || d == typeof(SortedList<,>)) return 2;
            }
            object pc = ((Hashtable)Member(db, "mClasses"))[t];
            if (pc == null) return t.IsPrimitive || t.IsEnum ? 0 : 3;
            if (fFormatter == null) fFormatter = Field(pc, "mCustomFormatter");
            return fFormatter.GetValue(pc) == null ? 0 : 3;
        }

        // one hash per record [first, first + into.Length). False (no page): any record that cannot be hashed.
        public bool Hashes(int first, ulong[] into)
        {
            List<object> objs = new List<object>();
            List<int> fmts = new List<int>(), slot = new List<int>();
            for (int i = 0; i < into.Length; i++)
            {
                object e = Entry(first + i);
                int reference = (int)fRef.GetValue(e);
                if (reference >= 0) { into[i] = (1UL << 32) | (uint)reference; continue; }
                object o = fObj.GetValue(e);
                bool token = o != null && o.GetType() == OwnToken;
                if (fMarshaler.GetValue(e) != null && !token) { Marshaled++; MarshaledType = o == null ? "null" : o.GetType().Name; return false; }
                into[i] = 0;                    // a null record
                if (o == null) continue;
                objs.Add(o); fmts.Add(token ? 0 : Format(o)); slot.Add(i);
            }
            int n = objs.Count;
            if (n == 0) return true;
            long[] hashes = new long[n];
            int[] status = new int[n];
            if (hasher(objs.ToArray(), fmts.ToArray(), hashes, status, new int[n], new int[n], 0, n, threads) != 0) return false;
            for (int i = 0; i < n; i++)
            {
                if (status[i] != 0) { Unreadable++; return false; }
                into[slot[i]] = (ulong)hashes[i];
            }
            return true;
        }

        // the named statics a write refers to, at the seed and again at Finish: the same objects under the same names.
        // Anything missing is a difference.
        public static bool SameStatics(IDictionary seed, IDictionary now, RwsName name)
        {
            if (seed == null || now == null || seed.Count != now.Count) return false;
            foreach (DictionaryEntry e in seed)
                if (!now.Contains(e.Key) || name(now[e.Key]) != name(e.Value)) return false;
            return true;
        }
    }
}
