// Behaviour tests of mods/ts3fixes/src/CloudedPwCheckCore.cs on a made-up world (run.ts).
using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Ts3Fixes;

struct Guid1 { ulong id; public Guid1(ulong v) { id = v; } }
struct Wrap { public float F; public object O; }

class World : IPwWorld
{
    public int Version = 22, Contexts, Count = 2, StampRc, Named = 1, HashRc, Threads;
    public long Sim = 5, Gen = 7;
    public string Type = "None";
    public bool ThrowType, ThrowSim, ThrowVersion, NoTasks;
    public int[] Info = new int[5];
    public bool HashStub;
    public object[] Tasks = { 1, "x", new byte[] { 1, 2 } };
    public List<string> Calls = new List<string>();
    public int IcVersion() { if (ThrowVersion) throw new Exception(); return Version; }
    public int Cap = 0x50574331;
    public bool CapAsked;
    public int PwCap() { CapAsked = true; if (Version < 7) Calls.Add("icall 0"); return Cap; }
    public long Now, Tick;
    public long NowUs() { return Now += Tick; }
    public string ExecuteType(ulong id) { Calls.Add("type"); if (ThrowType) throw new Exception(); return id == 12 ? Type : "None"; }
    public int TaskContexts(ulong[] ids) { Calls.Add("ctx"); return Contexts; }
    public int RecordCount() { Calls.Add("count"); return Count; }
    public long SimStamp() { Calls.Add("sim"); if (ThrowSim) throw new Exception(); return Sim; }
    public long RecloudGen() { Calls.Add("gen"); return Gen; }
    public object[] TaskStates() { Calls.Add("tasks"); return NoTasks ? null : Tasks; }
    public int Stamp(object[] r, byte[] f, ulong[] was, ulong[] loc, int from, int n) { Calls.Add("stamp"); return StampRc; }
    public int NamedStatics() { Calls.Add("statics"); Now += NamedUs; return Named; }
    public long NamedUs;
    public int Hash(object[] r, byte[] f, ulong[] was, ulong[] loc, int threads, int[] info) { Calls.Add("hash"); Threads = threads; if (HashStub) return 0; Array.Copy(Info, info, 5); if (InHash != null) InHash(); return HashRc; }

    // objects: ids 11 and 12 are the page, 12 is held by 11 and not in the lot's list
    public const ulong Ours = 0x77, Other = 0x88;
    public ulong OwnLot = Ours;
    public Dictionary<ulong, ulong[]> Kids = new Dictionary<ulong, ulong[]> { { 11, new ulong[] { 12 } } };
    public Dictionary<ulong, PwChild[]> Filled = new Dictionary<ulong, PwChild[]>();   // children with a place, instead of Kids
    public Dictionary<ulong, bool> Plan = new Dictionary<ulong, bool>();   // kept children: true = in an inventory
    public static PwChild Child(ulong id, bool inv, uint place, int order, object o) { return new PwChild { Id = id, Inventory = inv, Place = place, Order = order, Obj = o }; }
    public PwChild[] Children(ulong id)
    {
        PwChild[] f; ulong[] k;
        if (Filled.TryGetValue(id, out f)) return (PwChild[])f.Clone();
        return !Kids.TryGetValue(id, out k) ? new PwChild[0] : k == null ? null : Array.ConvertAll(k, i => Child(i, false, 1, 0, this));
    }
    public bool Kept(ulong id, bool inventory) { bool inv; return Plan.TryGetValue(id, out inv) && inv == inventory; }
    public int Armed = 1, Creates0 = 1000, Destroys0 = 1000, Capacity = 4096;
    public bool CreatesOff, DestroysOff;
    public Action InHash;
    public ulong[] OnLot = { 11 };
    public List<ulong> Made = new List<ulong>(), Destroyed = new List<ulong>();   // ring records from Creates0 / Destroys0 on
    public Dictionary<ulong, ulong> Holders = new Dictionary<ulong, ulong>(), Lots = new Dictionary<ulong, ulong>();
    static ulong Ring(List<ulong> r, int from, int seq, int capacity)
    {
        int head = from + r.Count;
        return seq < 0 || seq >= head || seq < head - capacity ? 0 : seq < from ? 5000 + (ulong)seq : r[seq - from];
    }
    static ulong Of(Dictionary<ulong, ulong> d, ulong id) { ulong x; return d.TryGetValue(id, out x) ? x : 0; }
    public ulong LotId() { return OwnLot; }
    public object Live = new object();
    public object LotObject() { return Live; }
    public ulong[] LotIds() { Calls.Add("lot"); return OnLot; }
    public int ArmCreates() { return Armed; }
    public int CreateHead() { return CreatesOff ? -1 : Creates0 + Made.Count; }
    public int DestroyHead() { return DestroysOff ? -1 : Destroys0 + Destroyed.Count; }
    public ulong CreatedId(int seq) { return Ring(Made, Creates0, seq, Capacity); }
    public ulong DestroyedId(int seq) { return Ring(Destroyed, Destroys0, seq, Capacity); }
    public ulong Holder(ulong id) { return Of(Holders, id); }
    public ulong LotOf(ulong id) { return Of(Lots, id); }
}

static class Test
{
    static int bad, total;
    static void Need(bool ok, string what) { total++; if (!ok) { bad++; Console.WriteLine("FAIL: " + what); } }

    static PwSnapshot Sealed(World w)
    {
        PwVerdict v = new PwVerdict();
        PwSnapshot s = PwCheckCore.Seal(w, new object[] { new int[] { 1 }, "a" }, new byte[] { 0, 1 }, new ulong[] { 11, 12 }, v);
        if (s != null) { PwCheckCore.Hold(w, s, 0, 2); PwCheckCore.Stamp(w, s, 0, 2); }
        return s;
    }

    // seal and stamp on a fresh world, change it, check
    static void After(string what, Action<World> change, PwResult want, string reason)
    {
        World w = new World();
        PwSnapshot s = Sealed(w);
        Need(s != null, what + ": sealed");
        change(w);
        PwVerdict v = PwCheckCore.Check(w, s, 4);
        Need(v.Answer == want && v.Reason.StartsWith(reason), what + ": " + v);
    }

    static void NoSeal(string what, Action<World> change, string reason)
    {
        World w = new World();
        change(w);
        PwVerdict v = new PwVerdict();
        PwSnapshot s = PwCheckCore.Seal(w, new object[] { new int[1], "a" }, new byte[2], new ulong[] { 11, 12 }, v);
        Need(s == null && v.Answer != PwResult.Same && v.Reason.StartsWith(reason), what + ": " + v);
    }

    static void Value(object a, object b, bool same, string what) { Need(PwCheckCore.SameValue(a, b) == same, "value " + what); }

    static readonly object kMilk = new object(), kEgg = new object(), kLamp = new object();
    // a fridge (11) with two kept items in one stack and page object 12, which has a kept lamp in a slot
    static World Filled()
    {
        World w = new World();
        w.Filled[11] = new PwChild[] { World.Child(41, true, 7, 0, kMilk), World.Child(40, true, 7, 1, kEgg), World.Child(12, false, 1, 0, w) };
        w.Filled[12] = new PwChild[] { World.Child(42, false, 3, 0, kLamp) };
        w.Plan[40] = w.Plan[41] = true; w.Plan[42] = false;
        return w;
    }
    static void AfterKept(string what, Action<World> change, PwResult want, string reason)
    {
        World w = Filled();
        PwSnapshot s = Sealed(w);
        Need(s != null && !s.Bad && s.Kept.Count == 3, what + ": held");
        change(w);
        PwVerdict v = PwCheckCore.Check(w, s, 4);
        Need(v.Answer == want && v.Reason.StartsWith(reason), what + ": " + v);
    }
    static void KeptRefused(string what, Action<World> change)
    {
        World w = Filled();
        change(w);
        PwSnapshot s = Sealed(w);
        Need(s != null && s.Bad && PwCheckCore.Check(w, s, 4).Answer == PwResult.Unknown, what + " refuses");
    }
    static void Kept()
    {
        AfterKept("filled container", w => { }, PwResult.Same, "equal");
        AfterKept("listed in another order", w => Array.Reverse(w.Filled[11]), PwResult.Same, "equal");
        AfterKept("kept child added", w => { w.Plan[43] = false; w.Filled[12] = new PwChild[] { w.Filled[12][0], World.Child(43, false, 4, 0, w) }; }, PwResult.Changed, "children id=C");
        AfterKept("kept child removed", w => w.Filled[12] = new PwChild[0], PwResult.Changed, "children id=C");
        AfterKept("moved to another parent", w => { w.Filled[11] = new PwChild[] { w.Filled[11][0], w.Filled[11][2] }; w.Filled[12] = new PwChild[] { w.Filled[12][0], World.Child(40, true, 7, 0, kEgg) }; }, PwResult.Changed, "children id=B");
        AfterKept("moved to another slot", w => w.Filled[12][0].Place = 4, PwResult.Changed, "children id=C");
        AfterKept("moved from the slot to the inventory", w => w.Filled[12][0].Inventory = true, PwResult.Changed, "children id=C");
        AfterKept("moved to another stack", w => w.Filled[11][0].Place = 8, PwResult.Changed, "children id=B");
        AfterKept("two items changed places", w => { w.Filled[11][0].Order = 1; w.Filled[11][1].Order = 0; }, PwResult.Changed, "children id=B");
        AfterKept("replaced by another id", w => w.Filled[12][0].Id = 44, PwResult.Changed, "children id=C");
        AfterKept("replaced under the same id", w => w.Filled[12][0].Obj = new object(), PwResult.Changed, "children id=C");
        AfterKept("kept child dead in its place", w => w.Filled[12][0].Obj = null, PwResult.Changed, "children id=C");
        AfterKept("destroy of a kept child asked", w => w.Destroyed.Add(42), PwResult.Changed, "destroyed id=2A");
        KeptRefused("a child the plan does not know", w => w.Plan.Remove(42));
        KeptRefused("a kept child of the other kind", w => w.Plan[42] = true);
        KeptRefused("a kept child without an object", w => w.Filled[12][0].Obj = null);
        KeptRefused("a kept child held twice", w => w.Filled[12] = new PwChild[] { World.Child(40, true, 7, 0, kEgg) });
        {
            World w = Filled();
            PwVerdict v = new PwVerdict();
            PwSnapshot s = PwCheckCore.Seal(w, new object[] { "a", "b" }, new byte[2], new ulong[] { 11, 12 }, v);
            w.Destroyed.Add(42);
            Need(!PwCheckCore.Hold(w, s, 0, 2) && s.Bad, "a kept child whose destroy is pending refuses");
        }
        // nested: a kept box (42) holds 50. The page names the box only; what is in it stays with the live box
        AfterKept("change inside a kept box", w => w.Filled[42] = new PwChild[] { World.Child(50, true, 1, 0, w) }, PwResult.Same, "equal");
        AfterKept("out of a kept box into the page", w => { w.Plan[50] = true; w.Filled[12] = new PwChild[] { w.Filled[12][0], World.Child(50, true, 1, 0, w) }; }, PwResult.Changed, "children id=C");
        AfterKept("made inside a kept box", w => { w.Made.Add(50); w.Holders[50] = 42; w.Holders[42] = 12; }, PwResult.Changed, "made id=32");
        // rabbit hole lot: the kept hole (60) is in the native list, not in the page
        Dictionary<ulong, bool> keep = new Dictionary<ulong, bool> { { 60, true } };
        NoSeal("rabbit hole in the lot list", w => w.OnLot = new ulong[] { 11, 60 }, "not-in-page id=3C");
        List<ulong> list = new List<ulong> { 11, 60 };
        CloudedRhCloudCore.Trim(list, keep);
        World r = new World { OnLot = list.ToArray() };
        PwSnapshot rs = Sealed(r);
        Need(rs != null && PwCheckCore.Check(r, rs, 4).Answer == PwResult.Same, "rabbit hole lot with the trimmed list");
    }

    static ulong[] Many(int n) { ulong[] a = new ulong[n]; for (int i = 0; i < n; i++) a[i] = 12; return a; }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static PwSnapshot Held(World w, out WeakReference r)
    {
        object[] records = { new int[] { 1 }, new int[] { 2 } };
        r = new WeakReference(records[0]);
        PwSnapshot s = PwCheckCore.Seal(w, records, new byte[2], new ulong[] { 11 }, new PwVerdict());
        records[0] = null;   // the writer's own list is gone
        return s;
    }

    static void States(string what, string type, int contexts, Action<World> change, PwResult want)
    {
        ulong[] ids = { 11, 12 };
        World src = new World { Type = type, Contexts = contexts }, w = new World();
        w.Tasks = PwCheckCore.TaskStatesOf(src, ids);
        PwSnapshot s = Sealed(w);
        change(src);
        w.Tasks = PwCheckCore.TaskStatesOf(src, ids);
        w.NoTasks = w.Tasks == null;
        PwVerdict v = s == null ? null : PwCheckCore.Check(w, s, 4);
        Need(v != null && v.Answer == want && (want == PwResult.Same || v.Reason == "task-states"), "task states, " + what + ": " + v);
    }

    static void HasKid()
    {
        PwSnapshot s = new PwSnapshot(); s.PageIds = new ulong[] { 11, 12 }; s.Kids = new PwChild[2][];
        PwChild slot = new PwChild(), inv = new PwChild(); slot.Id = 30; slot.Place = 5; inv.Id = 31; inv.Inventory = true; inv.Place = 9;
        s.Kids[0] = new PwChild[] { slot, inv };
        if (!PwCheckCore.HasKid(s, 11, 30, false, 5) || !PwCheckCore.HasKid(s, 11, 31, true, 0)) throw new Exception("FAIL HasKid: held child not found");
        if (PwCheckCore.HasKid(s, 12, 30, false, 5) || PwCheckCore.HasKid(s, 99, 30, false, 5) || PwCheckCore.HasKid(s, 11, 30, false, 6)
            || PwCheckCore.HasKid(s, 11, 30, true, 5) || PwCheckCore.HasKid(s, 11, 32, false, 5)) throw new Exception("FAIL HasKid: moved child passed");
    }
    static int Main()
    {
        HasKid();
        After("nothing changed", w => { }, PwResult.Same, "equal");

        // task gate
        foreach (string t in new string[] { "OneShot", "Threaded", "Task", "7" })
        {
            string type = t;
            After("context planted: " + type, w => w.Type = type, PwResult.TaskHit, "task-type " + type);
        }
        After("InitFailed is no task", w => w.Type = "InitFailed", PwResult.Same, "equal");
        After("type throws", w => w.ThrowType = true, PwResult.TaskHit, "task-gate threw");
        After("native context", w => w.Contexts = 1, PwResult.TaskHit, "task-contexts 1");
        After("native context unknown", w => w.Contexts = -1, PwResult.TaskHit, "task-contexts -1");
        {
            World w = new World();
            PwSnapshot s = Sealed(w);
            w.Contexts = 1; w.Count = 3; w.Calls.Clear();
            PwCheckCore.Check(w, s, 4);
            Need(string.Join(",", w.Calls.ToArray()) == "type,type,ctx", "gate is first and ends the check: " + string.Join(",", w.Calls.ToArray()));
        }
        NoSeal("task at seal", w => w.Type = "Task", "task-type");

        // each compare
        After("record count", w => w.Count = 3, PwResult.Changed, "record-count");
        After("record count unknown", w => w.Count = -1, PwResult.Unknown, "record-count");
        After("sim stamp", w => w.Sim = 6, PwResult.Changed, "sim-stamp");
        After("sim stamp throws", w => w.ThrowSim = true, PwResult.Unknown, "threw");
        After("recloud gen", w => w.Gen = 8, PwResult.Changed, "recloud-gen");
        After("recloud gen 0", w => w.Gen = 0, PwResult.Unknown, "recloud-gen");
        After("recloud gen -1", w => w.Gen = -1, PwResult.Unknown, "recloud-gen");
        After("named statics changed", w => w.Named = -1, PwResult.Changed, "statics");
        After("named statics unknown, or no source", w => w.Named = 0, PwResult.Unknown, "named-statics unknown");
        After("named statics odd answer", w => w.Named = 2, PwResult.Unknown, "named-statics unknown");
        {
            World w = new World { Named = 0 };   // no seed yet
            PwSnapshot s = Sealed(w);
            Need(s != null && !w.Calls.Contains("statics"), "seal, hold and stamp do not ask for the named statics");
            w.Named = 1; w.NamedUs = 300;
            Need(PwCheckCore.Check(w, s, 4).Answer == PwResult.Same && s.UsNamed == 300, "named statics same, and timed: " + s.UsNamed);
            w.Named = -1;
            PwVerdict v = PwCheckCore.Check(w, s, 4);
            Need(v.Answer == PwResult.Changed && v.Reason == "statics", "named statics changed only at the final check: " + v);
            s.UsNamed = PwCheckCore.kLastUs + 1;
            Need(PwCheckCore.Check(w, s, 4).Reason == "over-budget", "the named statics count for the budget");
        }
        After("task value", w => w.Tasks = new object[] { 2, "x", new byte[] { 1, 2 } }, PwResult.Changed, "task-states");
        After("last task value", w => w.Tasks = new object[] { 1, "x", new byte[] { 1, 3 } }, PwResult.Changed, "task-states");
        After("task bytes written in place", w => ((byte[])w.Tasks[2])[0] = 9, PwResult.Changed, "task-states");
        After("task count", w => w.Tasks = new object[] { 1, "x" }, PwResult.Changed, "task-states");
        After("task states unknown", w => w.NoTasks = true, PwResult.Unknown, "task-states");
        // the task states source: its values go through Seal and Check as the game's do; the gate of this world stays clean
        States("unchanged", "None", 0, s => { }, PwResult.Same);
        States("unchanged with a task", "Yield", 1, s => { }, PwResult.Same);
        States("task started", "None", 0, s => { s.Type = "Yield"; s.Contexts = 1; }, PwResult.Changed);
        States("task ended", "Yield", 1, s => { s.Type = "None"; s.Contexts = 0; }, PwResult.Changed);
        States("execute type changed", "Yield", 1, s => s.Type = "Sleep", PwResult.Changed);
        States("context count changed", "Yield", 1, s => s.Contexts = 2, PwResult.Changed);
        States("context count unknown", "None", 0, s => s.Contexts = -1, PwResult.Unknown);
        States("execute type unknown", "None", 0, s => s.Type = null, PwResult.Unknown);
        States("execute type throws", "None", 0, s => s.ThrowType = true, PwResult.Unknown);
        After("hash", w => { w.HashRc = 1; w.Info = new int[] { 1, 0, 12, 1, 1 }; }, PwResult.Changed, "hash why=1");
        After("hash no answer", w => { w.HashRc = -1; }, PwResult.Unknown, "hash");
        After("hash 0 with a reason", w => w.Info = new int[] { 6, 0, 0, 0, 0 }, PwResult.Changed, "hash why=6");
        {
            World w = new World();
            PwSnapshot s = Sealed(w);
            w.HashRc = 2; w.Info = new int[] { 1, 0, 12, 1, 2 };
            PwVerdict v = PwCheckCore.Check(w, s, 4);
            Need(v.Record == 1 && v.Offset == 12 && v.ClassName == "System.String" && v.Threads == 4 && w.Threads == 4, "hit is named, threads passed: " + v);
            Need(PwCheckCore.Check(w, s, 99).Threads == 8 && PwCheckCore.Check(w, s, 0).Threads == 1, "threads 1..8");
        }

        // the last compare cannot be sliced: a page whose passes took too long is not compared at all
        {
            World w = new World(); w.Tick = 1000;
            PwSnapshot s = Sealed(w);
            Need(s.UsSeal > 0 && s.UsHold > 0 && s.UsStamp > 0, "passes are timed");
            w.Tick = 0; s.UsHold = PwCheckCore.kLastUs - s.UsSeal - s.UsStamp;
            Need(PwCheckCore.Check(w, s, 4).Answer == PwResult.Same, "at the budget");
            s.UsHold++; w.Calls.Clear();
            PwVerdict v = PwCheckCore.Check(w, s, 4);
            Need(v.Answer == PwResult.Unknown && v.Reason == "over-budget" && !w.Calls.Contains("hash"), "over the budget: " + v);
        }

        // objects made, destroyed or moved: the lot's list
        After("object added to the lot", w => w.OnLot = new ulong[] { 11, 20 }, PwResult.Changed, "lot-ids");
        After("object left the lot", w => w.OnLot = new ulong[0], PwResult.Changed, "lot-ids");
        After("object swapped", w => w.OnLot = new ulong[] { 12 }, PwResult.Changed, "lot-ids");
        After("lot list unknown", w => w.OnLot = null, PwResult.Unknown, "lot-ids");
        // inventory and slot children (no ring record, the lot's list is the same)
        After("existing object moved into a page object", w => w.Kids[12] = new ulong[] { 30 }, PwResult.Changed, "children id=C");
        After("page object moved out of its holder", w => w.Kids[11] = new ulong[0], PwResult.Changed, "children id=B");
        After("children in another order", w => { w.Kids[11] = new ulong[] { 12 }; }, PwResult.Same, "equal");
        After("children unknown", w => w.Kids[11] = null, PwResult.Unknown, "children");
        {
            World w = new World { Count = 1 };
            PwSnapshot s = PwCheckCore.Seal(w, new object[] { "a" }, new byte[1], new ulong[] { 11, 12 }, new PwVerdict());
            PwCheckCore.Stamp(w, s, 0, 1);
            Need(PwCheckCore.Hold(w, s, 0, 1) && PwCheckCore.Check(w, s, 4).Reason == "not-held", "half held is unknown");
            Need(!PwCheckCore.Hold(w, s, 0, 1) && !PwCheckCore.Hold(w, s, 1, 1) && s.Bad, "a hold gap or repeat is sticky");
        }
        foreach (ulong[] kids in new ulong[][] { null, new ulong[] { 30 }, Many(PwCheckCore.kKids + 1) })
        {
            World w = new World { Count = 1 };
            PwSnapshot s = PwCheckCore.Seal(w, new object[] { "a" }, new byte[1], new ulong[] { 11, 12 }, new PwVerdict());
            w.Kids[11] = kids;
            Need(!PwCheckCore.Hold(w, s, 0, 2) && s.Bad, "hold refuses " + (kids == null ? "unknown" : kids.Length == 1 ? "a child outside the page" : "too many children"));
        }
        Need(default(PwResult) == PwResult.Unknown && new PwVerdict().Answer == PwResult.Unknown, "the zero value is not Same");
        After("hash stub that answers 0", w => w.HashStub = true, PwResult.Unknown, "hash");
        After("same count, other child", w => w.Kids[11] = new ulong[] { 30 }, PwResult.Changed, "children id=B");
        {
            World w = new World();
            w.Kids[11] = new ulong[] { 12, 11 };
            PwSnapshot s = Sealed(w);
            w.Kids[11] = new ulong[] { 11, 12 };
            Need(PwCheckCore.Check(w, s, 4).Answer == PwResult.Same, "two children in another order");
        }
        Kept();
        // the destroy ring
        After("page object destroyed", w => w.Destroyed.Add(12), PwResult.Changed, "destroyed id=C");
        After("page object destroyed, id lives again", w => { w.Destroyed.Add(12); w.Made.Add(12); w.Lots[12] = World.Ours; }, PwResult.Changed, "destroyed id=C");
        After("page id made, no destroy seen", w => { w.Made.Add(12); w.Lots[12] = World.Other; }, PwResult.Changed, "id-reused id=C");
        After("last destroy record counts", w => { w.Destroyed.Add(20); w.Destroyed.Add(11); }, PwResult.Changed, "destroyed id=B");
        After("object of another lot destroyed", w => w.Destroyed.Add(20), PwResult.Same, "equal");
        // the create ring, net result
        After("made on another lot", w => { w.Made.Add(20); w.Lots[20] = World.Other; }, PwResult.Same, "equal");
        After("made on this lot, not in its list", w => { w.Made.Add(20); w.Lots[20] = World.Ours; }, PwResult.Changed, "made id=14");
        After("last create record counts", w => { w.Made.Add(20); w.Lots[20] = World.Other; w.Made.Add(21); w.Lots[21] = World.Ours; }, PwResult.Changed, "made id=15");
        After("made into a page object", w => { w.Made.Add(20); w.Holders[20] = 12; w.Lots[20] = World.Other; }, PwResult.Changed, "made id=14");
        After("made into a holder in a page object", w => { w.Made.Add(20); w.Holders[20] = 30; w.Holders[30] = 12; }, PwResult.Changed, "made id=14");
        After("made into a holder on another lot", w => { w.Made.Add(20); w.Holders[20] = 30; w.Lots[30] = World.Other; }, PwResult.Same, "equal");
        After("holders in a ring", w => { w.Made.Add(20); w.Holders[20] = 30; w.Holders[30] = 20; }, PwResult.Unknown, "holders id=14");
        After("made, cannot be found, not destroyed", w => w.Made.Add(20), PwResult.Unknown, "made-where id=14");
        After("destroy asked, still in a page object", w => { w.Made.Add(20); w.Destroyed.Add(20); w.Holders[20] = 12; }, PwResult.Changed, "made id=14");
        After("destroy asked, still on this lot", w => { w.Made.Add(20); w.Destroyed.Add(20); w.Lots[20] = World.Ours; }, PwResult.Changed, "made id=14");
        After("destroy asked, still in an object nobody can place", w => { w.Made.Add(20); w.Destroyed.Add(20); w.Holders[20] = 30; }, PwResult.Unknown, "made-where id=14");
        After("made, destroyed and made again", w => { w.Made.Add(20); w.Destroyed.Add(20); w.Made.Add(20); }, PwResult.Unknown, "made-where id=14");
        {
            World w = new World();
            PwSnapshot s = Sealed(w);
            for (ulong id = 20; id < 23; id++) { w.Made.Add(id); w.Destroyed.Add(id); }
            w.Made.Add(20); w.Destroyed.Add(20);   // one id twice
            PwVerdict v = PwCheckCore.Check(w, s, 4);
            Need(v.Answer == PwResult.Same && v.MadeGone == 4 && v.ToString().Contains(" made-gone=4 "), "made and destroyed is no difference, counted: " + v);
            w.HashRc = 1; w.Info = new int[] { 1, 0, 12, 1, 1 };
            Need(PwCheckCore.Check(w, s, 4).Answer == PwResult.Changed, "made and destroyed, but it wrote a page object: the hash sees it");
        }
        // the rings themselves
        After("create ring overflow", w => { w.Capacity = 300; for (int i = 0; i < 301; i++) { w.Made.Add(20); w.Lots[20] = World.Other; } }, PwResult.Unknown, "create-ring");
        After("destroy ring overflow", w => { w.Capacity = 300; for (int i = 0; i < 301; i++) w.Destroyed.Add(20); }, PwResult.Unknown, "destroy-ring");
        After("destroy ring just holds", w => { w.Capacity = 300; for (int i = 0; i < 300; i++) w.Destroyed.Add(20); }, PwResult.Same, "equal");
        After("create ring gone", w => w.CreatesOff = true, PwResult.Unknown, "ring-head");
        After("destroy ring gone", w => w.DestroysOff = true, PwResult.Unknown, "ring-head");
        After("create ring went back", w => w.Creates0 = 999, PwResult.Unknown, "ring-head");
        After("destroy ring went back", w => w.Destroys0 = 999, PwResult.Unknown, "ring-head");
        After("made during the hash", w => w.InHash = () => w.Made.Add(20), PwResult.Changed, "ring-moved");
        After("destroyed during the hash", w => w.InHash = () => w.Destroyed.Add(20), PwResult.Changed, "ring-moved");
        // at the seal
        NoSeal("lot object not in the page", w => w.OnLot = new ulong[] { 11, 13 }, "not-in-page id=D");
        NoSeal("unreadable lot entry", w => w.OnLot = new ulong[] { 0 }, "not-in-page id=0");
        // 600 destroys through a ring of 300, read in three slices
        {
        World w = new World { Capacity = 300 };
        PwSnapshot s = Sealed(w);
        for (int k = 0; k < 3; k++) { for (int i = 0; i < 200; i++) w.Destroyed.Add(30); Need(PwCheckCore.Drain(w, s), "slice " + k + " drains"); }
        Need(PwCheckCore.Check(w, s, 1).Answer == PwResult.Same, "rings read in slices do not overflow");
        }
        // a destroy seen by a slice stays seen when the ring has moved past it
        {
        World w = new World { Capacity = 300 };
        PwSnapshot s = Sealed(w);
        w.Destroyed.Add(11); Need(!PwCheckCore.Drain(w, s), "slice with a destroyed page object");
        for (int i = 0; i < 400; i++) w.Destroyed.Add(30);
        Need(PwCheckCore.Check(w, s, 1).Answer == PwResult.Changed, "a destroy read in a slice is kept");
        }
        // an overflow between two slices: Unknown, also after a later slice reads fine
        {
        World w = new World { Capacity = 300 };
        PwSnapshot s = Sealed(w);
        for (int i = 0; i < 301; i++) w.Destroyed.Add(30);
        Need(!PwCheckCore.Drain(w, s) && !PwCheckCore.Drain(w, s), "overflowed slice");
        w.Capacity = 4096;
        Need(PwCheckCore.Check(w, s, 1).Answer == PwResult.Unknown, "an overflowed ring never answers Same");
        }
        NoSeal("no lot list", w => w.OnLot = null, "lot-ids");
        NoSeal("no lot", w => w.OwnLot = 0, "lot");
        NoSeal("no lot object", w => w.Live = null, "lot");
        After("another lot", w => w.OwnLot = World.Other, PwResult.Unknown, "other-lot");
        After("another world", w => w.Live = new object(), PwResult.Unknown, "other-world");
        NoSeal("create events refused", w => w.Armed = 0, "create-ring");
        NoSeal("create events off", w => w.Armed = -1, "create-ring");
        NoSeal("no create ring", w => w.CreatesOff = true, "ring-head");
        NoSeal("no destroy ring", w => w.DestroysOff = true, "ring-head");
        NoSeal("page object with a pending destroy", w => { w.Destroys0 = 0; w.Destroyed.Add(12); }, "destroyed id=C");
        NoSeal("the oldest pending destroy", w => { w.Destroyed.Add(12); for (int i = 1; i < 256; i++) w.Destroyed.Add(20); }, "destroyed id=C");
        {
            World w = new World();
            w.Destroyed.Add(12);
            for (int i = 0; i < 256; i++) w.Destroyed.Add(20);
            PwSnapshot s = Sealed(w);
            Need(s != null, "an old destroy of a used id does not refuse");
            w.Made.Add(20);
            PwVerdict v = PwCheckCore.Check(w, s, 4);
            Need(v.Answer == PwResult.Unknown && v.Reason.StartsWith("made-where"), "a destroy before the seal is not of an object made since: " + v);
        }

        // nothing to compare with
        NoSeal("sim stamp throws", w => w.ThrowSim = true, "threw");
        NoSeal("no record count", w => w.Count = 0, "record-count");
        NoSeal("gen 0", w => w.Gen = 0, "recloud-gen");
        NoSeal("gen -1", w => w.Gen = -1, "recloud-gen");
        NoSeal("no tasks", w => w.NoTasks = true, "task-states");
        {
            World w = new World();
            Need(PwCheckCore.Seal(w, null, new byte[1], new ulong[] { 11 }, new PwVerdict()) == null, "no records");
            Need(PwCheckCore.Seal(w, new object[] { "a", null }, new byte[2], new ulong[] { 11 }, new PwVerdict()) == null, "a null record");
            Need(PwCheckCore.Seal(w, new object[] { "a", "b" }, new byte[1], new ulong[] { 11 }, new PwVerdict()) == null, "formats short");
            Need(PwCheckCore.Seal(w, new object[] { "a", "b" }, new byte[2], new ulong[0], new PwVerdict()) == null, "no page ids");
            Need(PwCheckCore.Check(w, null, 4).Answer == PwResult.Unknown, "no snapshot");
        }

        // icalls only with a ts3native that has them
        {
            World w = new World();
            PwSnapshot s = Sealed(w);
            w.Version = 6; w.Calls.Clear();
            PwVerdict v = PwCheckCore.Check(w, s, 4);
            Need(v.Answer == PwResult.Unknown && v.Reason == "ic-version" && w.Calls.Count == 0, "old ts3native: check " + v);
            Need(!PwCheckCore.Stamp(w, s, 0, 2) && w.Calls.Count == 0, "old ts3native: stamp");
            NoSeal("old ts3native", x => x.Version = 6, "ic-version");
            World old = new World(); old.Version = 6;
            Need(!PwCheckCore.Usable(old) && !old.CapAsked, "old ts3native: the icall is not called");
            NoSeal("asi without the check icalls", x => x.Cap = -1, "ic-version");
        NoSeal("version throws", x => x.ThrowVersion = true, "ic-version");
        }

        // stamping in slices
        {
            World w = new World();
            PwVerdict v = new PwVerdict();
            PwSnapshot s = PwCheckCore.Seal(w, new object[] { "a", "b" }, new byte[] { 1, 1 }, new ulong[] { 11 }, v); w.Kids.Clear(); PwCheckCore.Hold(w, s, 0, 1);
            Need(PwCheckCore.Stamp(w, s, 0, 1) && PwCheckCore.Check(w, s, 4).Reason == "not-stamped", "half stamped");
            Need(PwCheckCore.Stamp(w, s, 1, 1) && PwCheckCore.Check(w, s, 4).Answer == PwResult.Same, "two slices");
            s = PwCheckCore.Seal(w, new object[] { "a", "b" }, new byte[] { 1, 1 }, new ulong[] { 11 }, v);
            w.StampRc = 1;
            Need(!PwCheckCore.Stamp(w, s, 0, 1), "unreadable record");
            w.StampRc = 0;
            Need(!PwCheckCore.Stamp(w, s, 0, 2) && PwCheckCore.Check(w, s, 4).Answer == PwResult.Unknown, "a failed take stays failed");
            s = PwCheckCore.Seal(w, new object[] { "a", "b" }, new byte[] { 1, 1 }, new ulong[] { 11 }, v);
            Need(!PwCheckCore.Stamp(w, s, 1, 1), "a gap");
        }

        // the records stay alive for as long as the writer keeps the snapshot
        {
            WeakReference r;
            PwSnapshot s = Held(new World(), out r);
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            Need(s != null && r.IsAlive && s.Records[0] != null, "records held");
            GC.KeepAlive(s);
        }

        object o = new object();
        object[][] pairs = {
            new object[] { 1, 2 }, new object[] { 1u, 2u }, new object[] { 1L, 2L }, new object[] { 1UL, 2UL }, new object[] { (short)1, (short)2 },
            new object[] { (ushort)1, (ushort)2 }, new object[] { (byte)1, (byte)2 }, new object[] { (sbyte)1, (sbyte)2 }, new object[] { 'a', 'b' },
            new object[] { true, false }, new object[] { "a", "b" }, new object[] { (IntPtr)1, (IntPtr)2 }, new object[] { 1f, 2f },
            new object[] { 1d, 2d }, new object[] { new byte[] { 1 }, new byte[] { 2 } } };
        foreach (object[] p in pairs)
        {
            Value(p[0], p[0], true, p[0].GetType().Name + " equal");
            Value(p[0], p[1], false, p[0].GetType().Name + " differs");
        }
        Value(0f, -0f, false, "float by bits");
        Value(0d, -0d, false, "double by bits");
        Value(float.NaN, float.NaN, true, "float NaN");
        Value(double.NaN, double.NaN, true, "double NaN");
        Value(new byte[] { 1 }, new byte[] { 1 }, true, "byte[] by content");
        Value(new byte[] { 1 }, new byte[] { 1, 0 }, false, "byte[] length");
        Value(1, 1L, false, "other type");
        Value(new byte[] { 1 }, new sbyte[] { 1 }, false, "other array type");
        Value(o, o, false, "unlisted type");
        Value(DayOfWeek.Monday, DayOfWeek.Monday, true, "enum equal");
        Value(DayOfWeek.Monday, DayOfWeek.Friday, false, "enum differs");
        Value(new Guid1(7), new Guid1(7), true, "struct equal");
        Value(new Guid1(7), new Guid1(8), false, "struct differs");
        Value(new Wrap { F = 0f }, new Wrap { F = -0f }, false, "struct float by bits");
        Value(new Wrap { O = o }, new Wrap { O = o }, false, "struct with an unlisted field");
        byte[] shared = { 1 };
        Value(new Wrap { O = shared }, new Wrap { O = shared }, false, "struct with an array");
        Value(null, null, true, "null");
        Value(null, 1, false, "null against value");
        Value(1, null, false, "value against null");

        Console.WriteLine("pwcheck managed: " + (total - bad) + "/" + total);
        return bad == 0 ? 0 : 1;
    }
}
