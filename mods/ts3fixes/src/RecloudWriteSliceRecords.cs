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
        // ChunkedList.Count is a field. Every member is looked up in the constructor, which the selftest runs on EA's own types.
        readonly FieldInfo orderCount, tableCount, keyCount, fClasses, fInOrder, fObj, fGroup, fRef, fMarshaler;
        readonly FieldInfo fFormatter, fFields, fFast, fFastSize, fIndex, fCode, fInfo;
        readonly PropertyInfo orderItem, tableItem, keyItem, position, handle;
        readonly MethodInfo tableAdd, save, saveAs, w8, w32, wu32, wu64, flush, seek, getClass, writeClass, typeCode, fastWrite;
        readonly object keys;
        const int kObjectInst = 16;
        delegate object RwsGetClass(Type type, bool requireClassReference);
        readonly RwsGetClass getClassOn;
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
            keys = Field(writer, "mResourceKeyTable").GetValue(writer);
            orderCount = Field(order, "Count"); tableCount = Field(table, "Count"); keyCount = Field(keys, "Count");
            orderItem = order.GetType().GetProperty("Item");   // swapped-ok: EA's chunked list; get_Item is swapped on ReferenceHashtable
            tableItem = table.GetType().GetProperty("Item");   // swapped-ok: chunked int list
            keyItem = keys.GetType().GetProperty("Item");   // swapped-ok: chunked key list
            tableAdd = table.GetType().GetMethod("Add");   // swapinvoke-ok: chunked int list, no Add swap on it
            Type w = writer.GetType(), s = stream.GetType();
            save = w.GetMethod("SaveBaseObject", kAll);
            saveAs = w.GetMethod("SaveObjectAsType", kAll);
            Type entry = w.GetNestedType("ObjectEntry", BindingFlags.Public | BindingFlags.NonPublic);
            fObj = Field(entry, "mObjectToSerialize"); fGroup = Field(entry, "mObjectGroup");
            fRef = Field(entry, "mReference"); fMarshaler = Field(entry, "mGroupMarshaler");
            fClasses = Field(db, "mClasses"); fInOrder = Field(db, "mClassesInOrder");
            getClass = db.GetType().GetMethod("GetPersistedClass", kAll);
            if (getClass == null) throw new MissingMemberException("PersistedClassDB shape");
            // CachedReflection swaps GetPersistedClass, so Invoke throws TargetException: a bound delegate runs the swapped body
            getClassOn = (RwsGetClass)Delegate.CreateDelegate(typeof(RwsGetClass), db, getClass);
            Type pc = getClass.ReturnType;
            fFormatter = Field(pc, "mCustomFormatter"); fFields = Field(pc, "mFields"); fFast = Field(pc, "mFastFields");
            fFastSize = Field(pc, "mMaxFastFieldsSize"); fIndex = Field(pc, "mIndex");
            Type pfi = fFields.FieldType.GetElementType();
            fCode = Field(pfi, "mCode"); fInfo = Field(pfi, "mFieldInfo");
            writeClass = pc.GetMethod("Write", kAll, null, new Type[] { s }, null);     // there is a second one with three arguments. swapinvoke-ok: PersistedClass.Write is not swapped
            const BindingFlags st = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            typeCode = w.Assembly.GetType("ScriptCore.Persist", true).GetMethod("GetPersistedTypeCode", st, null, new Type[] { typeof(Type), db.GetType() }, null);
            fastWrite = w.Assembly.GetType("ScriptCore.PersistImports", true).GetMethod("Serializer_WriteFastFields", st);
            handle = s.GetProperty("Handle");
            position = s.GetProperty("Position");   // swapped-ok: our stream; get_Position is swapped on MapTag
            w8 = s.GetMethod("Write", new Type[] { typeof(byte) });
            w32 = s.GetMethod("Write", new Type[] { typeof(int) });
            wu32 = s.GetMethod("Write", new Type[] { typeof(uint) });
            wu64 = s.GetMethod("Write", new Type[] { typeof(ulong) });
            flush = s.GetMethod("Flush", Type.EmptyTypes);
            seek = s.GetMethod("Seek");
            if (orderItem == null || tableItem == null || keyItem == null || tableAdd == null || save == null || saveAs == null || position == null
                || writeClass == null || typeCode == null || fastWrite == null || handle == null
                || w8 == null || w32 == null || wu32 == null || wu64 == null || flush == null || seek == null)
                throw new MissingMemberException("PersistWriter shape");
        }

        static FieldInfo Field(object o, string name) { return Field(o.GetType(), name); }
        static FieldInfo Field(Type t, string name)
        {
            FieldInfo f = t.GetField(name, kAll);
            if (f == null) throw new MissingFieldException(t.Name, name);
            return f;
        }

        void Call(MethodInfo m, object a) { at[0] = a; m.Invoke(stream, at); }
        void W8(byte v) { Call(w8, v); }
        void W32(int v) { Call(w32, v); }
        void Flush() { flush.Invoke(stream, null); }
        void Seek(long pos) { seek.Invoke(stream, new object[] { Convert.ChangeType(pos, seek.GetParameters()[0].ParameterType, null), SeekOrigin.Begin }); }

        object Entry(int i)
        {
            at[0] = i;
            return orderItem.GetValue(order, at);
        }

        public int Count { get { return (int)orderCount.GetValue(order); } }
        public int Written { get { return (int)tableCount.GetValue(table); } }
        public int Position { get { return Convert.ToInt32(position.GetValue(stream, null)); } }
        public void AddPosition(int pos) { tableAdd.Invoke(table, new object[] { pos }); }
        public void SetPosition(int i, int pos) { tableItem.SetValue(table, pos, new object[] { i }); }
        public bool PreSave(int i)
        {
            Sims3.SimIFace.IPersistPreSave p; object e = Entry(i); p = fObj.GetValue(e) as Sims3.SimIFace.IPersistPreSave;
            if (p == null) return false;
            p.PersistPreSave();
            return true;
        }
        // the records PreSave accepts; null: one of a type that must not be saved twice
        public int[] PreSaveRecords(Predicate<Type> allowed)
        {
            List<int> found = new List<int>();
            for (int i = 0, n = Count; i < n; i++)
            {
                object e = Entry(i), o = fObj.GetValue(e);
                if ((int)fRef.GetValue(e) >= 0 || !(o is Sims3.SimIFace.IPersistPreSave)) continue;
                if (!allowed(o.GetType())) return null;
                found.Add(i);
            }
            return found.ToArray();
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
            if (Checked && o != null && fMarshaler.GetValue(e) == null && Convert.ToInt32(typeCode.Invoke(null, new object[] { o.GetType(), db })) == kObjectInst)
            {
                W8(kObjectInst);
                WriteObject(o);
            }
            else save.Invoke(writer, new object[] { i + 1, o, fGroup.GetValue(e), fMarshaler.GetValue(e) });
            if (!Checked || o == null) return;
            Type t = o.GetType();
            // after the write: only then is the field list of its class made
            if (HasChar(t, 0)) { CharType = t.FullName; throw new InvalidOperationException("char-field type=" + CharType); }
            // code, length, element code, elements: EA ignores the result of Serializer_WritePrimitiveArray
            if (t.IsArray && t.GetElementType().IsPrimitive && Position - start != 6 + Buffer.ByteLength((Array)o))
                throw new InvalidOperationException("array bytes type=" + t.FullName);
        }

        // PersistWriter.SaveObjectAsType(o, ObjectInst), with the result of Serializer_WriteFastFields read: EA drops it
        void WriteObject(object o)
        {
            object pc = getClassOn(o.GetType(), true);
            if (fFormatter.GetValue(pc) != null)
            {
                saveAs.Invoke(writer, new object[] { o, Enum.ToObject(saveAs.GetParameters()[1].ParameterType, kObjectInst) });
                return;
            }
            W32((int)fIndex.GetValue(pc));
            Array fast = (Array)fFast.GetValue(pc), fields = (Array)fFields.GetValue(pc);
            int k = 0;
            if (fast != null)
            {
                Flush();
                long end = Position + (uint)fFastSize.GetValue(pc);
                // the native code returns a bool, so only the low byte counts. It skips a field it cannot write: hence the size.
                uint done = (uint)fastWrite.Invoke(null, new object[] { o, fast, handle.GetValue(stream, null) });
                if ((done & 0xFF) == 0 || Position != end) throw new InvalidOperationException("fast-fields type=" + o.GetType().FullName);
                k = fast.Length;                // the fast fields come first in mFields
            }
            for (; k < fields.Length; k++)
            {
                object f = fields.GetValue(k), code = fCode.GetValue(f), v = ((FieldInfo)fInfo.GetValue(f)).GetValue(o);
                if (Convert.ToInt32(code) == kObjectInst) WriteObject(v);
                else saveAs.Invoke(writer, new object[] { v, code });
            }
        }

        bool HasChar(Type t, int depth)
        {
            if (t == typeof(char) || depth > 16) return true;
            if (t.IsArray) return t.GetElementType() == typeof(char);
            if (t.IsGenericType) foreach (Type a in t.GetGenericArguments()) if (a == typeof(char)) return true;
            object pc = ((Hashtable)fClasses.GetValue(db))[t];
            IEnumerable fields = pc == null || fFormatter.GetValue(pc) != null ? null : (IEnumerable)fFields.GetValue(pc);
            if (fields == null) return false;
            foreach (object f in fields)
            {
                int code = Convert.ToInt32(fCode.GetValue(f));
                if (code == 4) return true;
                // a struct inside the record, 22: with its length in front
                if ((code == 16 || code == 22) && HasChar(((FieldInfo)fInfo.GetValue(f)).FieldType, depth + 1)) return true;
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
            for (int i = 0, n = Written; i < n; i++) W32((int)tableItem.GetValue(table, new object[] { i }));
            int classList = Position;
            ICollection classes = (ICollection)fInOrder.GetValue(db);
            foreach (object c in classes) writeClass.Invoke(c, new object[] { stream });
            int keyList = Position;
            int n2 = (int)keyCount.GetValue(keys);
            W32(n2);
            for (int i = 0; i < n2; i++)
            {
                Sims3.SimIFace.ResourceKey k = (Sims3.SimIFace.ResourceKey)keyItem.GetValue(keys, new object[] { i });
                Call(wu32, k.TypeId); Call(wu32, k.GroupId); Call(wu64, k.InstanceId);
            }
            Flush();
            Seek(8);
            W32(classes.Count); W32(Count); W32(classList); W32(objectTable); W32(keyList);
            Flush();
            fWriter.SetValue(writer, null);
        }

        // 0 plain, 1 string, 2 a checked container formatter, 3 a formatter that was not read (the hasher refuses it),
        // 4 a type, 5 a method (records of their own, tags 26 and 24): the hasher reads what their runtime handle points to
        int Format(object o)
        {
            if (o is string) return 1;
            if (o is Array) return 0;
            if (o is Type) return 4;
            if (o is MethodInfo) return 5;
            if (o is Delegate || o is ArrayList || o is Hashtable) return 2;
            Type t = o.GetType();
            if (t.IsGenericType)
            {
                Type d = t.GetGenericTypeDefinition();
                if (d == typeof(List<>) || d == typeof(Stack<>) || d == typeof(Queue<>) || d == typeof(Dictionary<,>) || d == typeof(SortedList<,>)) return 2;
            }
            object pc = ((Hashtable)fClasses.GetValue(db))[t];
            if (pc == null) return t.IsPrimitive || t.IsEnum ? 0 : 3;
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

        // Stand-in until WP4's PwCheckNative::Stamp is merged: hash is CloudedIc.RecHash, which leaves out the object's class.
        public static RwsHasher WithClass(RwsHasher hash)
        {
            return delegate(object[] objs, int[] fmts, long[] hashes, int[] status, int[] bytes, int[] arrlen, int from, int to, int threads)
            {
                int rc = hash(objs, fmts, hashes, status, bytes, arrlen, from, to, threads);
                if (rc == 0) for (int i = from; i < to; i++) hashes[i] = hashes[i] * 31 + objs[i].GetType().TypeHandle.Value.ToInt64();
                return rc;
            };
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

        // The same question with "not known" kept apart: 1 = the same, -1 = a name was added, removed or is on another object,
        // 0 = a map is missing, empty or not fully read (unread = failed reads), also when the two differ.
        public static int NamedStatics(IDictionary seed, int seedUnread, IDictionary now, int nowUnread, RwsName name)
        {
            if (seed == null || now == null || seed.Count == 0 || now.Count == 0 || seedUnread != 0 || nowUnread != 0) return 0;
            return SameStatics(seed, now, name) ? 1 : -1;
        }
    }
}
