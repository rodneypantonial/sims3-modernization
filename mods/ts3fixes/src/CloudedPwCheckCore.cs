// Own page writer, work package 4: the final check before a page is swapped in, without the game (tools/selftest/pwcheck).
// Any doubt, missing data or unknown answers TaskHit, Changed or Unknown, never Same. Sim thread only.
using System;


namespace Ts3Fixes
{
    public enum PwResult { Same, TaskHit, Changed, Unknown }

    // What the writer and the game answer. A throw or a "no answer" value never passes.
    public interface IPwWorld
    {
        int IcVersion();
        long NowUs();
        string ExecuteType(ulong id);           // ScriptExecuteType by name; throws when the object cannot be read
        int TaskContexts(ulong[] ids);          // native script task contexts held for these ids; < 0 = unknown
        int RecordCount();                      // records the writer holds now; <= 0 = unknown
        long SimStamp();                        // throws when unknown
        long RecloudGen();                      // 0 or -1 = unknown
        IntPtr[] Statics(out IntPtr[] slots);   // value of each static slot, null = unknown
        object[] TaskStates();                  // null = unknown
        int Stamp(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int from, int n);   // 0 = all read
        int StaticsDiffer(IntPtr[] slots, IntPtr[] was);   // 0 = every slot holds the same pointer
        // 0 = equal, > 0 records changed, < 0 no answer; info: why, status, field, first record, changed records
        int Hash(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int threads, int[] info);
    }

    // Taken by Seal. Records holds the objects themselves: a pointer list in native would keep none of them alive.
    public sealed class PwSnapshot
    {
        public object[] Records; public byte[] Fmts; public ulong[] Was, Loc, PageIds;
        public IntPtr[] Slots, Statics; public object[] Tasks;
        public long SimStamp, RecloudGen;
        public int Stamped; public bool Bad;
    }

    public sealed class PwVerdict
    {
        public PwResult Answer = PwResult.Unknown;
        public string Reason = "?", ClassName = "-";
        public int Record = -1, Offset = -1, Threads;
        public long UsGate, UsFacts, UsValues, UsHash;
        public override string ToString()
        {
            return "result=" + Answer + " reason=" + Reason + " record=" + Record + " offset=" + Offset + " class=" + ClassName + " threads=" + Threads
                + " us gate=" + UsGate + " facts=" + UsFacts + " values=" + UsValues + " hash=" + UsHash;
        }
    }

    public static class PwCheckCore
    {
        public const int kIcVersion = 23;   // clouded.cpp CL_IC_VERSION with the PwCheckNative icalls; a missing one jumps to address 0

        public static bool Usable(IPwWorld w) { try { return w != null && w.IcVersion() >= kIcVersion; } catch (Exception) { return false; } }

        // The writer keeps the snapshot until Check has run. null: not usable, or why (a task hit means EA writes this lot).
        public static PwSnapshot Seal(IPwWorld w, object[] records, byte[] fmts, ulong[] pageIds, PwVerdict v)
        {
            if (!Usable(w)) { v.Reason = "ic-version"; return null; }
            try
            {
                if (records == null || records.Length == 0 || fmts == null || fmts.Length != records.Length || pageIds == null || pageIds.Length == 0
                    || Array.IndexOf(records, null) >= 0) { v.Reason = "input"; return null; }
                if (!Gate(w, pageIds, v)) return null;
                PwSnapshot s = new PwSnapshot();
                s.Records = (object[])records.Clone(); s.Fmts = (byte[])fmts.Clone(); s.PageIds = (ulong[])pageIds.Clone();
                s.Was = new ulong[records.Length]; s.Loc = new ulong[records.Length];
                if (w.RecordCount() != records.Length) { v.Reason = "record-count"; return null; }
                s.SimStamp = w.SimStamp();
                s.RecloudGen = w.RecloudGen();
                if (s.RecloudGen == 0 || s.RecloudGen == -1) { v.Reason = "recloud-gen"; return null; }
                IntPtr[] slots;
                IntPtr[] values = w.Statics(out slots);
                if (values == null || slots == null || values.Length == 0 || slots.Length != values.Length) { v.Reason = "statics"; return null; }
                s.Slots = (IntPtr[])slots.Clone(); s.Statics = (IntPtr[])values.Clone();
                s.Tasks = Copy(w.TaskStates());
                if (s.Tasks == null) { v.Reason = "task-states"; return null; }
                v.Answer = PwResult.Same; v.Reason = "sealed";
                return s;
            }
            catch (Exception x) { v.Answer = PwResult.Unknown; v.Reason = "threw " + x.GetType().Name; return null; }
        }

        // the hash of the records [from, from + n), in order, in the slices that wrote them
        public static bool Stamp(IPwWorld w, PwSnapshot s, int from, int n)
        {
            if (s == null || !Usable(w)) return false;
            try
            {
                if (!s.Bad && from == s.Stamped && n > 0 && n <= s.Records.Length - from && w.Stamp(s.Records, s.Fmts, s.Was, s.Loc, from, n) == 0)
                { s.Stamped += n; return true; }
            }
            catch (Exception) { }
            s.Bad = true;
            return false;
        }

        public static PwVerdict Check(IPwWorld w, PwSnapshot s, int threads)
        {
            PwVerdict v = new PwVerdict();
            v.Threads = threads < 1 ? 1 : threads > 8 ? 8 : threads;
            if (!Usable(w)) { v.Reason = "ic-version"; return v; }
            if (s == null) { v.Reason = "no-snapshot"; return v; }
            try
            {
                long t = w.NowUs();
                bool gate = Gate(w, s.PageIds, v);   // first: a task changes the objects the other compares read
                v.UsGate = Us(w, ref t);
                if (!gate) return v;
                if (s.Bad || s.Stamped != s.Records.Length) return Say(v, PwResult.Unknown, "not-stamped");

                int count = w.RecordCount();
                if (count <= 0) return Say(v, PwResult.Unknown, "record-count");
                if (count != s.Records.Length) return Say(v, PwResult.Changed, "record-count");
                if (w.SimStamp() != s.SimStamp) return Say(v, PwResult.Changed, "sim-stamp");
                long gen = w.RecloudGen();
                if (gen == 0 || gen == -1) return Say(v, PwResult.Unknown, "recloud-gen");
                if (gen != s.RecloudGen) return Say(v, PwResult.Changed, "recloud-gen");
                v.UsFacts = Us(w, ref t);

                int slot = w.StaticsDiffer(s.Slots, s.Statics);
                if (slot < 0) return Say(v, PwResult.Unknown, "statics");
                if (slot > 0) { v.Record = slot - 1; return Say(v, PwResult.Changed, "statics"); }
                object[] now = w.TaskStates();
                if (now == null) return Say(v, PwResult.Unknown, "task-states");
                if (now.Length != s.Tasks.Length) return Say(v, PwResult.Changed, "task-states");
                for (int i = 0; i < now.Length; i++)
                    if (!SameValue(s.Tasks[i], now[i])) { v.Record = i; return Say(v, PwResult.Changed, "task-states"); }
                v.UsValues = Us(w, ref t);

                int[] info = new int[5];
                int rc = w.Hash(s.Records, s.Fmts, s.Was, s.Loc, v.Threads, info);
                v.UsHash = Us(w, ref t);
                if (rc < 0) return Say(v, PwResult.Unknown, "hash why=" + info[0]);
                if (rc == 0 && info[0] == 0) return Say(v, PwResult.Same, "equal");
                v.Offset = info[2]; v.Record = info[3];
                if (v.Record >= 0 && v.Record < s.Records.Length) v.ClassName = s.Records[v.Record].GetType().FullName;
                return Say(v, PwResult.Changed, "hash why=" + info[0] + " status=" + info[1] + " records=" + info[4]);
            }
            catch (Exception x) { return Say(v, PwResult.Unknown, "threw " + x.GetType().Name); }
        }

        // addendum sec. 3: no page object has a script task, by type and by the native context count
        static bool Gate(IPwWorld w, ulong[] ids, PwVerdict v)
        {
            v.Answer = PwResult.TaskHit;
            try
            {
                for (int i = 0; i < ids.Length; i++)
                {
                    string type = w.ExecuteType(ids[i]);
                    if (type != "None" && type != "InitFailed") { v.Reason = "task-type " + type + " id=" + ids[i].ToString("X"); return false; }
                }
                int n = w.TaskContexts(ids);
                if (n != 0) { v.Reason = "task-contexts " + n; return false; }
            }
            catch (Exception x) { v.Reason = "task-gate threw " + x.GetType().Name; return false; }
            v.Answer = PwResult.Unknown;
            return true;
        }

        static object[] Copy(object[] a)
        {
            if (a == null) return null;
            object[] c = (object[])a.Clone();
            for (int i = 0; i < c.Length; i++)
                if (c[i] is byte[]) c[i] = ((byte[])c[i]).Clone();   // an array written in place would equal itself
            return c;
        }

        // same type and value; a type not listed counts as changed
        public static bool SameValue(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            Type t = a.GetType();
            if (b.GetType() != t) return false;
            if (t == typeof(float)) return BitConverter.ToInt32(BitConverter.GetBytes((float)a), 0) == BitConverter.ToInt32(BitConverter.GetBytes((float)b), 0);
            if (t == typeof(double)) return BitConverter.DoubleToInt64Bits((double)a) == BitConverter.DoubleToInt64Bits((double)b);
            if (t == typeof(byte[]))
            {
                byte[] x = (byte[])a, y = (byte[])b;
                if (x.Length != y.Length) return false;
                for (int i = 0; i < x.Length; i++)
                    if (x[i] != y[i]) return false;
                return true;
            }
            if (t == typeof(int) || t == typeof(uint) || t == typeof(long) || t == typeof(ulong) || t == typeof(short) || t == typeof(ushort)
                || t == typeof(byte) || t == typeof(sbyte) || t == typeof(char) || t == typeof(bool) || t == typeof(string) || t == typeof(IntPtr))
                return a.Equals(b);
            return false;
        }

        static PwVerdict Say(PwVerdict v, PwResult a, string reason) { v.Answer = a; v.Reason = reason; return v; }
        static long Us(IPwWorld w, ref long t) { long now = w.NowUs(), us = now - t; t = now; return us; }
    }
}
