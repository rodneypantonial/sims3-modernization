// Own page writer, work package 4: the final check before a page is swapped in, without the game (tools/selftest/pwcheck).
// Any doubt, missing data or unknown answers TaskHit, Changed or Unknown, never Same. Sim thread only.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace Ts3Fixes
{
    public enum PwResult { Unknown, TaskHit, Changed, Same }   // 0 is never a pass

    // What the writer and the game answer. A throw or a "no answer" value never passes.
    public interface IPwWorld
    {
        int IcVersion();
        int PwCap();                            // CloudedIc.DestroyRec(4, 0); only asked when IcVersion() >= kIcVersion
        long NowUs();
        string ExecuteType(ulong id);           // ScriptExecuteType by name; throws when the object cannot be read
        int TaskContexts(ulong[] ids);          // native script task contexts held for these ids; < 0 = unknown
        int RecordCount();                      // records the writer holds now; <= 0 = unknown
        long SimStamp();                        // throws when unknown
        long RecloudGen();                      // 0 or -1 = unknown
        int NamedStatics();                     // the named statics now against those of the record seed: 1 same, -1 changed, else unknown
        object[] TaskStates();                  // null = unknown
        int Stamp(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int from, int n);   // 0 = all read
        // 0 = equal, > 0 records changed, < 0 no answer; info: why, status, field, first record, changed records
        int Hash(object[] records, byte[] fmts, ulong[] was, ulong[] loc, int threads, int[] info);
        ulong LotId();
        ulong[] LotIds();                       // the lot's object list now; null = unknown
        int ArmCreates();                       // 1 = the game's object-created events are written to the create ring
        int CreateHead();                       // next number of the ring; < 0 = unknown
        int DestroyHead();
        ulong CreatedId(int seq);               // 0 = not written yet or overwritten
        ulong DestroyedId(int seq);
        ulong Holder(ulong id);                 // slot parent or inventory owner, 0 = none
        ulong LotOf(ulong id);                  // 0 = no live object, or its lot is unknown
        PwChild[] Children(ulong id);           // what its slots and inventory hold now; null = unknown
        bool Kept(ulong id, bool inventory);    // the page set the records are written from names this child a kept one (a token) of that kind
        object LotObject();                     // the live Lot of LotId(), a new one after a world load; null = unknown
    }

    // One child of a page object. Place: slot name or inventory stack key; Order: index in the slot or stack; Obj: the live object, null = none
    public struct PwChild { public ulong Id; public bool Inventory; public uint Place; public int Order; public object Obj; }

    // Taken by Seal. Records holds the objects themselves: a pointer list in native would keep none of them alive.
    public sealed class PwSnapshot
    {
        public object[] Records; public byte[] Fmts; public ulong[] Was, Loc, PageIds;
        public object[] Tasks;
        public long SimStamp, RecloudGen;
        public int Stamped; public bool Bad;
        public ulong Lot; public object World;   // whose snapshot this is
        public ulong[] LotIds; public Dictionary<ulong, bool> Known;   // Known: PageIds as a set
        public PwChild[][] Kids; public int Held, KidTotal;   // Kids: sorted children of PageIds[i], filled by Hold
        public Dictionary<ulong, bool> Kept = new Dictionary<ulong, bool>();   // children in Kids that stay alive outside the page
        public Dictionary<ulong, bool> Dead = new Dictionary<ulong, bool>();   // every destroy read, also one asked before Seal
        public int CreateFrom, DestroyFrom, DestroyAt;   // DestroyAt: the destroy ring's head at Seal, DestroyFrom: kPending before it
        public int CreateRead, DestroyRead;   // the rings are read up to here (Drain)
        public List<ulong> Made = new List<ulong>();   // creates since Seal, judged at Check
        public Dictionary<ulong, int> Gone = new Dictionary<ulong, int>();   // destroys since Seal: an older one is not of an object made since
        public long UsSeal, UsHold, UsStamp;   // work time of the passes the last compare repeats, in this process
        public long UsNamed;   // work time of the last NamedStatics; 0 until a Check has run it or the writer sets it
        public string Lost; public PwResult LostAs;   // set once by Drain: every later Check answers this
    }

    public sealed class PwVerdict
    {
        public PwResult Answer = PwResult.Unknown;
        public string Reason = "?", ClassName = "-";
        public int Record = -1, Offset = -1, Threads, MadeGone;   // MadeGone: objects made and destroyed during the take, not a difference
        public long UsGate, UsFacts, UsValues, UsHash, UsExpected;
        public override string ToString()
        {
            return "result=" + Answer + " reason=" + Reason + " record=" + Record + " offset=" + Offset + " class=" + ClassName + " made-gone=" + MadeGone + " threads=" + Threads
                + " us gate=" + UsGate + " facts=" + UsFacts + " values=" + UsValues + " hash=" + UsHash + " expect=" + UsExpected;
        }
    }

    public static class PwCheckCore
    {
        public const int kIcVersion = 7;         // clouded.cpp CL_IC_VERSION with the DestroyRec icall; a missing one jumps to address 0
        public const int kPwCap = 0x50574331;    // ClPwCap (clouded-pw-check.inl): the PwCheckNative icalls are in this build
        public const int kPending = 256;    // a destroy is written at the request, the object dies at a later ScriptTick (as RecloudCore.RingStart)
        const int kHolders = 8;
        public const int kLastUs = 200000;   // the longest step in play
        public const int kKids = 4096, kKidsAll = 65536;   // children of one object, of the whole page; more refuses

        public static bool Usable(IPwWorld w) { try { return w != null && w.IcVersion() >= kIcVersion && w.PwCap() == kPwCap; } catch (Exception) { return false; } }

        // The writer keeps the snapshot until Check has run. null: not usable, or why (a task hit means EA writes this lot).
        public static PwSnapshot Seal(IPwWorld w, object[] records, byte[] fmts, ulong[] pageIds, PwVerdict v)
        {
            return Seal(w, records, fmts, pageIds, v, null);
        }

        // tasks: TaskStates() read earlier by the caller (type, context count per page id), null = read here
        public static PwSnapshot Seal(IPwWorld w, object[] records, byte[] fmts, ulong[] pageIds, PwVerdict v, object[] tasks)
        {
            if (!Usable(w)) { v.Reason = "ic-version"; return null; }
            try
            {
                long t0 = w.NowUs();
                if (records == null || records.Length == 0 || fmts == null || fmts.Length != records.Length || pageIds == null || pageIds.Length == 0
                    || Array.IndexOf(records, null) >= 0) { v.Reason = "input"; return null; }
                if (!Gate(w, pageIds, v, tasks)) return null;
                PwSnapshot s = new PwSnapshot();
                s.Records = (object[])records.Clone(); s.Fmts = (byte[])fmts.Clone(); s.PageIds = (ulong[])pageIds.Clone();
                s.Was = new ulong[records.Length]; s.Loc = new ulong[records.Length];
                if (w.RecordCount() != records.Length) { v.Reason = "record-count"; return null; }
                s.SimStamp = w.SimStamp();
                s.RecloudGen = w.RecloudGen();
                if (s.RecloudGen == 0 || s.RecloudGen == -1) { v.Reason = "recloud-gen"; return null; }
                // no statics here: the record seed runs later and keeps the named baseline
                s.Tasks = Copy(tasks ?? w.TaskStates());
                if (s.Tasks == null) { v.Reason = "task-states"; return null; }
                s.Lot = w.LotId(); s.World = w.LotObject();
                if (s.Lot == 0 || s.World == null) { v.Reason = "lot"; return null; }
                if (w.ArmCreates() != 1) { v.Reason = "create-ring"; return null; }
                s.CreateFrom = w.CreateHead(); s.DestroyAt = w.DestroyHead();   // before the lot list: nothing falls between the two
                if (s.CreateFrom < 0 || s.DestroyAt < 0) { v.Reason = "ring-head"; return null; }
                s.DestroyFrom = Math.Max(0, s.DestroyAt - kPending);
                s.CreateRead = s.CreateFrom; s.DestroyRead = s.DestroyFrom;
                s.Known = new Dictionary<ulong, bool>();
                foreach (ulong id in s.PageIds) s.Known[id] = true;
                s.Kids = new PwChild[s.PageIds.Length][];
                s.LotIds = w.LotIds();
                if (s.LotIds == null) { v.Reason = "lot-ids"; return null; }
                foreach (ulong id in s.LotIds)
                    if (!s.Known.ContainsKey(id)) { v.Reason = "not-in-page id=" + id.ToString("X"); return null; }
                int c, d;
                if (!Objects(w, s, v, out c, out d)) return null;   // a page object whose destroy is pending
                s.UsSeal = w.NowUs() - t0;
                v.Answer = PwResult.Same; v.Reason = "sealed";
                return s;
            }
            catch (Exception x) { v.Answer = PwResult.Unknown; v.Reason = "threw " + x.GetType().Name; return null; }
        }

        // the snapshot holds `child` under `parent`: in its inventory, or in the slot `place`. No stack key for inventory: RcKept has
        // none, the detach empties the whole inventory, and KeptLayout and SameChild read stack and order at the swap
        public static bool HasKid(PwSnapshot s, ulong parent, ulong child, bool inventory, uint place)
        {
            int i = s == null || s.Kids == null ? -1 : Array.IndexOf(s.PageIds, parent);
            if (i < 0 || s.Kids[i] == null) return false;
            foreach (PwChild c in s.Kids[i])
                if (c.Id == child && c.Inventory == inventory && (inventory || c.Place == place)) return true;
            return false;
        }

        // Reads what the rings gained. The writer calls it (or Stamp or Hold, which do) in every slice: the rings hold 4096 records
        // and only an overflow between two reads is lost, which answers Unknown. false: Check can no longer answer Same.
        public static bool Drain(IPwWorld w, PwSnapshot s)
        {
            if (s == null || !Usable(w)) return false;
            PwVerdict v = new PwVerdict();
            try { int c, d; return s.Lost == null && Read(w, s, v, out c, out d); }
            catch (Exception x) { s.Lost = "threw " + x.GetType().Name; s.LostAs = PwResult.Unknown; return false; }
        }

        static bool Read(IPwWorld w, PwSnapshot s, PwVerdict v, out int creates, out int destroys)
        {
            creates = w.CreateHead(); destroys = w.DestroyHead();
            if (creates < s.CreateRead || destroys < s.DestroyRead || destroys < s.DestroyAt) return Lose(s, v, PwResult.Unknown, "ring-head");
            for (int q = s.DestroyRead; q < destroys; q++)
            {
                ulong id = w.DestroyedId(q);
                if (id == 0) return Lose(s, v, PwResult.Unknown, "destroy-ring");
                s.Dead[id] = true;
                if (s.Known.ContainsKey(id) || s.Kept.ContainsKey(id)) return Lose(s, v, PwResult.Changed, "destroyed id=" + id.ToString("X"));   // also when the id lives again
                int n;
                if (q >= s.DestroyAt) { s.Gone.TryGetValue(id, out n); s.Gone[id] = n + 1; }
            }
            s.DestroyRead = destroys;
            for (int q = s.CreateRead; q < creates; q++)
            {
                ulong id = w.CreatedId(q);
                if (id == 0) return Lose(s, v, PwResult.Unknown, "create-ring");
                if (s.Known.ContainsKey(id)) return Lose(s, v, PwResult.Changed, "id-reused id=" + id.ToString("X"));
                s.Made.Add(id);
            }
            s.CreateRead = creates;
            return true;
        }

        static bool Lose(PwSnapshot s, PwVerdict v, PwResult a, string reason) { s.Lost = reason; s.LostAs = a; return No(v, a, reason); }

        // the hash of the records [from, from + n), in order, in the slices that wrote them
        public static bool Stamp(IPwWorld w, PwSnapshot s, int from, int n)
        {
            if (!Drain(w, s)) return false;
            try
            {
                long t = w.NowUs();
                if (!s.Bad && from == s.Stamped && n > 0 && n <= s.Records.Length - from && w.Stamp(s.Records, s.Fmts, s.Was, s.Loc, from, n) == 0)
                { s.Stamped += n; s.UsStamp += w.NowUs() - t; return true; }
            }
            catch (Exception) { }
            s.Bad = true;
            return false;
        }

        // The children of PageIds [from, from + n). The writer takes them before it reads those objects: a move into or out of a
        // slot or inventory fires no ring record and leaves the lot's list as it was. A child is in the page, or the plan keeps it.
        public static bool Hold(IPwWorld w, PwSnapshot s, int from, int n)
        {
            if (!Drain(w, s)) return false;
            try
            {
                if (!s.Bad && from == s.Held && n > 0 && n <= s.PageIds.Length - from)
                {
                    int i = from;
                    long t = w.NowUs();
                    for (; i < from + n; i++)
                    {
                        PwChild[] k = Sorted(w.Children(s.PageIds[i]));
                        if (k == null || k.Length > kKids || (s.KidTotal += k.Length) > kKidsAll || !Array.TrueForAll(k, delegate (PwChild c) { return Take(w, s, c); })) break;
                        s.Kids[i] = k;
                    }
                    if (i == from + n) { s.Held = i; s.UsHold += w.NowUs() - t; return true; }
                }
            }
            catch (Exception) { }
            s.Bad = true;
            return false;
        }

        static bool Take(IPwWorld w, PwSnapshot s, PwChild c)
        {
            if (s.Known.ContainsKey(c.Id)) return true;
            if (c.Obj == null || s.Dead.ContainsKey(c.Id) || s.Kept.ContainsKey(c.Id) || !w.Kept(c.Id, c.Inventory)) return false;   // held twice = unknown
            s.Kept[c.Id] = true;
            return true;
        }

        // a child in the page counts by its id only; a kept one is no record of ours, so its place and object count here
        static bool SameChild(PwSnapshot s, PwChild a, PwChild b)
        {
            return a.Id == b.Id && (!s.Kept.ContainsKey(a.Id)
                || (a.Inventory == b.Inventory && a.Place == b.Place && a.Order == b.Order && ReferenceEquals(a.Obj, b.Obj)));
        }

        static PwChild[] Sorted(PwChild[] a)
        {
            if (a == null) return null;
            PwChild[] c = (PwChild[])a.Clone();
            Array.Sort(c, delegate (PwChild x, PwChild y) { return x.Id.CompareTo(y.Id); });
            return c;
        }

        public static PwVerdict Check(IPwWorld w, PwSnapshot s, int threads)
        {
            PwVerdict v = new PwVerdict();
            v.Threads = threads < 1 ? 1 : threads > 8 ? 8 : threads;
            if (!Usable(w)) { v.Reason = "ic-version"; return v; }
            if (s == null) { v.Reason = "no-snapshot"; return v; }
            try
            {
                // before the gate: another lot's or world's ids mean nothing here
                if (w.LotId() != s.Lot) return Say(v, PwResult.Unknown, "other-lot");
                if (!ReferenceEquals(w.LotObject(), s.World)) return Say(v, PwResult.Unknown, "other-world");
                long t = w.NowUs();
                bool gate = Gate(w, s.PageIds, v, null);   // first: a task changes the objects the other compares read
                v.UsGate = Us(w, ref t);
                if (!gate) return v;
                if (s.Lost != null) return Say(v, s.LostAs, s.Lost);
                if (s.Bad || s.Stamped != s.Records.Length) return Say(v, PwResult.Unknown, "not-stamped");
                if (s.Held != s.PageIds.Length) return Say(v, PwResult.Unknown, "not-held");
                // The compare cannot be sliced (a write between two slices goes unseen), so a page too big for one step is not taken.
                v.UsExpected = s.UsSeal + s.UsHold + s.UsStamp + s.UsNamed;
                if (v.UsExpected > kLastUs) return Say(v, PwResult.Unknown, "over-budget");

                int count = w.RecordCount();
                if (count <= 0) return Say(v, PwResult.Unknown, "record-count");
                if (count != s.Records.Length) return Say(v, PwResult.Changed, "record-count");
                if (w.SimStamp() != s.SimStamp) return Say(v, PwResult.Changed, "sim-stamp");
                long gen = w.RecloudGen();
                if (gen == 0 || gen == -1) return Say(v, PwResult.Unknown, "recloud-gen");
                if (gen != s.RecloudGen) return Say(v, PwResult.Changed, "recloud-gen");
                int creates, destroys;
                if (!Objects(w, s, v, out creates, out destroys)) return v;
                for (int i = 0; i < s.PageIds.Length; i++)   // one call: a slice would leave the earlier ones open to a move
                {
                    PwChild[] k = Sorted(w.Children(s.PageIds[i]));
                    if (k == null) return Say(v, PwResult.Unknown, "children id=" + s.PageIds[i].ToString("X"));
                    bool same = k.Length == s.Kids[i].Length;
                    for (int j = 0; same && j < k.Length; j++) same = SameChild(s, s.Kids[i][j], k[j]);
                    if (!same) return Say(v, PwResult.Changed, "children id=" + s.PageIds[i].ToString("X"));
                }
                v.UsFacts = Us(w, ref t);

                int named = w.NamedStatics();
                s.UsNamed = w.NowUs() - t;
                if (named == -1) return Say(v, PwResult.Changed, "statics");
                if (named != 1) return Say(v, PwResult.Unknown, "named-statics unknown");
                object[] now = w.TaskStates();
                if (now == null) return Say(v, PwResult.Unknown, "task-states");
                if (now.Length != s.Tasks.Length) return Say(v, PwResult.Changed, "task-states");
                for (int i = 0; i < now.Length; i++)
                    if (!SameValue(s.Tasks[i], now[i])) { v.Record = i; return Say(v, PwResult.Changed, "task-states"); }
                v.UsValues = Us(w, ref t);

                int[] info = new int[] { -1, 0, 0, 0, 0 };   // the native side overwrites it: a stub leaves -1
                int rc = w.Hash(s.Records, s.Fmts, s.Was, s.Loc, v.Threads, info);
                v.UsHash = Us(w, ref t);
                if (rc < 0 || info[0] < 0) return Say(v, PwResult.Unknown, "hash why=" + info[0]);
                if (w.CreateHead() != creates || w.DestroyHead() != destroys) return Say(v, PwResult.Changed, "ring-moved");   // other threads write it too
                if (rc == 0 && info[0] == 0) return Say(v, PwResult.Same, "equal");
                v.Offset = info[2]; v.Record = info[3];
                if (v.Record >= 0 && v.Record < s.Records.Length) v.ClassName = s.Records[v.Record].GetType().FullName;
                return Say(v, PwResult.Changed, "hash why=" + info[0] + " status=" + info[1] + " records=" + info[4]);
            }
            catch (Exception x) { return Say(v, PwResult.Unknown, "threw " + x.GetType().Name); }
        }

        // After the releases, in the same call as a Check that answered Same: only the task gate, the lot's ids and the rings.
        // A release may change a hashed record, so records, statics and stamps are not compared again.
        public static PwVerdict Again(IPwWorld w, PwSnapshot s)
        {
            PwVerdict v = new PwVerdict();
            if (!Usable(w)) { v.Reason = "ic-version"; return v; }
            if (s == null) { v.Reason = "no-snapshot"; return v; }
            try
            {
                int creates, destroys;
                if (!Gate(w, s.PageIds, v, null) || !Objects(w, s, v, out creates, out destroys)) return v;
                if (w.CreateHead() != creates || w.DestroyHead() != destroys) return Say(v, PwResult.Changed, "ring-moved");
                return Say(v, PwResult.Same, "equal-again");
            }
            catch (Exception x) { return Say(v, PwResult.Unknown, "threw " + x.GetType().Name); }
        }

        // Objects made, destroyed or moved since Seal, by the net result. The rings are read from their oldest needed record on, so an
        // overwritten record (overflow) answers 0 at once. Both rings stand still while the clouding world gate is closed (ClDrQuit):
        // a take must not outlive its world, the rings cannot tell.
        static bool Objects(IPwWorld w, PwSnapshot s, PwVerdict v, out int creates, out int destroys)
        {
            v.MadeGone = 0; creates = destroys = 0;
            ulong[] now = w.LotIds();
            if (now == null) return No(v, PwResult.Unknown, "lot-ids");
            if (now.Length != s.LotIds.Length) return No(v, PwResult.Changed, "lot-ids");
            for (int i = 0; i < now.Length; i++)
                if (now[i] != s.LotIds[i]) return No(v, PwResult.Changed, "lot-ids");

            if (!Read(w, s, v, out creates, out destroys)) return false;
            Dictionary<ulong, int> gone = new Dictionary<ulong, int>(s.Gone);   // a copy: a second Check counts again
            foreach (ulong id in s.Made)
            {
                ulong at = id, up;
                int steps = 0;
                while ((up = w.Holder(at)) != 0)
                {
                    if (s.Known.ContainsKey(up)) return No(v, PwResult.Changed, "made id=" + id.ToString("X"));   // held here, so not in the lot's list
                    if (++steps > kHolders) return No(v, PwResult.Unknown, "holders id=" + id.ToString("X"));
                    at = up;
                }
                ulong lot = w.LotOf(at);
                if (lot == w.LotId()) return No(v, PwResult.Changed, "made id=" + id.ToString("X"));
                if (lot != 0) continue;
                int left;
                // each destroy accounts for one create: the same id made once more is alive
                if (at != id || !gone.TryGetValue(id, out left) || left == 0) return No(v, PwResult.Unknown, "made-where id=" + id.ToString("X"));
                gone[id] = left - 1; v.MadeGone++;
            }
            return true;
        }

        static bool No(PwVerdict v, PwResult a, string reason) { Say(v, a, reason); return false; }

        // addendum sec. 3: no page object has a script task, by type and by the native context count
        static bool Gate(IPwWorld w, ulong[] ids, PwVerdict v, object[] tasks)
        {
            v.Answer = PwResult.TaskHit;
            try
            {
                for (int i = 0; i < ids.Length; i++)
                {
                    string type = tasks == null ? w.ExecuteType(ids[i]) : (string)tasks[2 * i];
                    if (type != "None" && type != "InitFailed") { v.Reason = "task-type " + type + " id=" + ids[i].ToString("X"); return false; }
                }
                int n = w.TaskContexts(ids);
                if (n != 0) { v.Reason = "task-contexts " + n; return false; }
            }
            catch (Exception x) { v.Reason = "task-gate threw " + x.GetType().Name; return false; }
            v.Answer = PwResult.Unknown;
            return true;
        }

        // The task states of a page: per id the execute type and the native context count; null = unknown. No stacks: Gate passes only
        // None or InitFailed with 0 contexts, so no page object holds a running task whose stack could change under these two values.
        public static object[] TaskStatesOf(IPwWorld w, ulong[] ids)
        {
            try
            {
                object[] a = new object[2 * ids.Length];
                for (int i = 0; 2 * i < a.Length; i++)
                {
                    string type = w.ExecuteType(ids[i]);
                    int n = w.TaskContexts(new ulong[] { ids[i] });
                    if (type == null || n < 0) return null;
                    a[2 * i] = type;
                    a[2 * i + 1] = n;
                }
                return a;
            }
            catch (Exception) { return null; }   // task states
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
            if (!t.IsValueType || t.IsPrimitive) return false;
            // a struct (ObjectGuid) or an enum: field by field under these rules. An array in it is shared with the snapshot, so it cannot show a change
            foreach (FieldInfo f in t.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic))
            {
                object x = f.GetValue(a);
                if (x is Array || !SameValue(x, f.GetValue(b))) return false;
            }
            return true;
        }

        static PwVerdict Say(PwVerdict v, PwResult a, string reason) { v.Answer = a; v.Reason = reason; return v; }
        static long Us(IPwWorld w, ref long t) { long now = w.NowUs(), us = now - t; t = now; return us; }
    }
}
