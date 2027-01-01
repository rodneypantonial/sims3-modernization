// Offline test of the adapter (CloudedPwAdapterCore.cs) with the real take and the real final check on a fake game.
using System;
using System.Collections.Generic;
using Ts3Fixes;

namespace Ts3Fixes { public delegate int RwsHasher(object[] objs, int[] fmts, long[] hashes, int[] status, int[] bytes, int[] arrlen, int from, int to, int threads); }   // as in RecloudWriteSliceRecords.cs, which needs the game

sealed class ResetException : Exception { }   // the game's, known by its name

sealed class Port : IPwPort, IPwWorld
{
    public List<string> Calls = new List<string>(), Lines = new List<string>();
    public long Ms, Sim = 5; public bool Out, House, IsDirty, NoScripts, Slow, SeedTwice; public string NotReady, GateNo, RecNo, SealNo, ReleaseNo;
    public PwScript[] Script = new PwScript[0];
    public int DoorsRc = 1, NatRc, DetachRc = 1, DropLeft = 1, DropRc, PackRc = 1, Ids, StampRc, Ctx, Extra, Halves;
    public byte[] Packed; public ulong HashOf = 7; public Action InGates, InRec, InRelease; public ulong[] Page = { 11 }; public int Creates; public bool DetachThrows;
    RwsHasher mHash; PwSnapCount mCount; int mRec; bool mOpen;
    readonly object[] mObjs = { "a", "b", "c" };
    public string ThrowAt; public bool Still;
    public bool Reset; public string ThrowLog; int mFacts;
    public void C(string s)
    {
        Calls.Add(s);
        // a take that never ends: the fake clock stands still there, so no time bound of the product stops it
        if (Calls.Count > 200000) { Console.WriteLine("FAIL endless take at " + s); Environment.Exit(1); }
        if (s == ThrowAt) throw Reset ? (Exception)new ResetException() : new InvalidOperationException(s);
    }
    public void Run1() { PwPlay y = new PwPlay(this); y.Begin(1); y.Step(); y.Step(); }
    public long LiveMs() { return Still ? 0 : Ms; } public long NowUs() { return Ms * 1000; }
    public bool Exempt(ulong l) { return House; } public bool Gone(ulong l) { return false; } public bool Dirty(ulong l) { return IsDirty; }
    public string Ready(ulong l) { return NotReady; }
    public IPwWorld World(ulong l, PwSnapCount c) { mCount = c; return this; }
    public object BaseRecord(ulong l) { return this; } public ulong[] Ids2; public ulong[] PageIds(ulong l) { return Ids2 ?? new ulong[] { 11 }; }
    public PwScript[] Scripts(ulong l, ulong[] ids, int from, int n, object[] st) { C("scripts"); if (st != null) for (int i = from; i < from + n; i++) { st[2 * i] = ExecuteType(ids[i]); st[2 * i + 1] = TaskContexts(new ulong[] { ids[i] }); } Ms += ScanMs; return NoScripts ? null : OnlyFirst && from > 0 ? new PwScript[0] : Script; }
    public int ScanMs, KidMs; public bool OnlyFirst;
    public int Doors(ulong l, byte[] b) { C("doors"); b[0] = 5; BitConverter.GetBytes(DoorA).CopyTo(b, 8); BitConverter.GetBytes(DoorB).CopyTo(b, 16); return DoorsRc; }
    public ulong DoorA, DoorB; public bool Door = true; public bool IsDoor(ulong i) { return Door; }
    public ulong? EaA, EaB; public ulong EaDoor(ulong l, int at) { return at == 8 ? EaA ?? (DoorsRc == 0 ? 0 : DoorA) : EaB ?? (DoorsRc == 0 ? 0 : DoorB); }
    public int NatOpen(ulong l) { C("natopen"); return NatRc; } public int NatStart(ulong[] i) { C(i.Length == 1 && i[0] == 11 ? "natstart" : "natstart-ids"); return StartRc; }
    public int NatSlice() { C("natslice"); Ms += 3; Creates += Ring; return SliceNo != 0 ? SliceNo : NatLeft-- > 0 ? 1 : 0; }
    // the temp page: complete after a good seal, gone after a close, the page after the swap
    public int SliceNo, StartRc, NatLeft = 1, SealRc, Lost; public bool Temp;
    public int Queued; public int EaQueued() { return Queued; }
    public void ProvenPass() { C("types"); } public string List; PwKeep mKeep; public bool Proven(Type t) { return List == null || (mKeep ?? (mKeep = new PwKeep(List))).Proven(t); }
    public int[] Seals; int sealAt; public bool NatHand(int t, ulong l, byte[] d) { C("hand"); Packed = d; return true; } public int NatSeal(int t) { C("natseal"); int rc = Seals != null ? Seals[sealAt++] : SealRc; Temp = rc == 0; return rc; }
    public void NatClose() { C("natclose"); if (Temp && !Out) Lost++; Temp = false; }
    public string RecOpen(ulong l, RwsHasher h) { C("recopen"); mHash = h; mRec = 0; mOpen = true; return RecNo; }
    public int H(object o) { int[] st = new int[1]; long[] hs = new long[1]; return mHash(new object[] { o }, new int[1], hs, st, null, null, 0, 1, 1); }
    public bool RecStep(out string no) { C("read"); Creates += Ring; no = H(mObjs[mRec]) == 0 ? null : "stamp"; mRec++; if (InRec != null) InRec(); return mRec == mObjs.Length; }
    public string RecSeal(ulong l) { C("recseal"); if (SealParts-- > 0) { if (Between != null && SealParts == 0) Between(); return "more"; } if (SeedTwice) { Of["b"] = 8; H(mObjs[1]); } if (Late != null) { H(Late); Extra++; } return SealNo; } public object Late;
    public int SealParts, StaleParts, NamedNow = 1; public Action Between, BetweenNames; public Dictionary<object, ulong> Of = new Dictionary<object, ulong>();   // a value of its own per record
    ulong Val(object o) { ulong v; return Of.TryGetValue(o, out v) ? v : HashOf; }
    public int RecCount() { return mRec + 1 + Extra; } public void RecClose() { if (mOpen) C("recclose"); mOpen = false; }
    public void FreeBuffers() { C("free"); NatClose(); }   // as in the game: both are PwNatAbort
    public bool PackPost(int t) { C("packpost"); return true; }
    public int PackPoll(int t, out int b) { b = 1234; C("packpoll"); if (PackWait-- > 0) { Creates += Ring; return 0; } return PackRc; } public void PackCancel(int t) { C("packcancel"); }
    public string Gates(ulong l) { C("gates"); if (InGates != null) InGates(); return GateNo; }
    public string Release(ulong l) { C("release"); Ids = 2; if (InRelease != null) InRelease(); return ReleaseNo; } public string ConfirmGate(ulong l) { return null; }
    public bool Swap(int t, ulong l, PwSnapshot s) { C("swap"); Out = Temp; return Temp; }
    public int Detach(ulong l) { C("detach"); if (DetachThrows) { DetachThrows = false; throw new Exception("half way"); } return DetachRc; }
    public int Drop(ulong l, bool now) { C("drop"); return DropRc != 0 ? DropRc : now || DropLeft-- <= 0 ? 1 : 0; }
    public bool HalfNo; public bool HalfOut(ulong l) { Halves++; return !HalfNo; }
    public bool Play = true; public bool OutOfPlay() { return !Play; }
    public PwEvent Compare(int t, out string c) { c = null; return PwEvent.Unknown; }
    public PwFacts Facts(ulong l) { if (++mFacts == 2) C("facts"); return new PwFacts(); } /* 1: the begin of the take, 2: the shadow driver */ public void Tasks(ulong l, out int a, out int b) { a = b = -1; }
    public void Reattach(ulong l) { C("reattach"); Ids = 0; Dangle += ReattachLoses; } public int IdsHeld(ulong l) { return Ids; } public long Dangle; public int ReattachLoses; public long IdsLost() { return Dangle; } public bool LotOut(ulong l) { return Out; }
    public void Log(string s) { if (ThrowLog != null && s.Contains(ThrowLog)) throw new InvalidOperationException("log"); Lines.Add(s); }
    // the world of the final check
    public ulong[] LastWas = new ulong[0];   // no check yet: a named check fails, not a null reference
    public int Ring, PackWait, HashRc; public bool SlowKids;
    public int IcVersion() { return PwCheckCore.kIcVersion; } public int PwCap() { return PwCheckCore.kPwCap; } public string ExecuteType(ulong id) { return "None"; } public int TaskContexts(ulong[] ids) { return Ctx; }
    public int RecordCount() { return mCount(); } public long SimStamp() { C("base"); return Sim; } public long RecloudGen() { return 7; }
    public int NamedStatics() { return NamedNow; } public string Names = "same"; public long NameMs = 1; public string RecStale(ulong l) { C("recstale"); Ms += NameMs; if (StaleParts-- > 0) { if (BetweenNames != null && StaleParts == 0) BetweenNames(); return "more"; } return Names; } public object[] TaskStates() { return PwCheckCore.TaskStatesOf(this, PageIds(1)); }
    public int Stamp(object[] r, byte[] f, ulong[] was, ulong[] loc, int from, int n) { C("stamp"); for (int i = from; i < from + n; i++) was[i] = Val(r[i]); return StampRc; }
    public int Hash(object[] r, byte[] f, ulong[] was, ulong[] loc, int t, int[] info) { C("hash"); LastWas = was; bool same = HashRc == 0; for (int i = 0; i < r.Length; i++) same &= was[i] == Val(r[i]); info[0] = same ? 0 : 1; return same ? 0 : 1; }
    public ulong LotId() { return 1; } public ulong[] LotIds() { C("lotids"); return Page; } public int ArmCreates() { return 1; }
    public int CreateHead() { return Creates; } public int DestroyHead() { return 0; } public ulong CreatedId(int s) { return Ring != 0 && s >= Creates - 1 ? (ulong)(100 + s) : 0; } public ulong DestroyedId(int s) { return 0; }
    public ulong Holder(ulong i) { return 0; } public ulong LotOf(ulong i) { return 2; }
    public ulong[] Kids = new ulong[0]; public ulong Keep; public bool Kept(ulong i, bool inv) { return inv && i == Keep; }
    public PwChild[] Children(ulong i) { C("children"); Ms += KidMs; if (SlowKids) Ms += 300; return Kids == null ? null : Array.ConvertAll(Kids, delegate(ulong k) { PwChild c = new PwChild(); c.Id = k; c.Inventory = true; c.Obj = this; return c; }); } public object LotObject() { return this; }
}

static class T
{
    static int sBad, sN;
    static void Ok(bool b, string what) { sN++; if (!b) { sBad++; Console.WriteLine("FAIL " + what); } }
    static PwPlay Run(Port p) { PwPlay y = new PwPlay(p); Ok(y.Begin(1) == null, "begin"); for (int i = 0; i < 60 && y.Open; i++) { p.Ms += 10; p.C("step"); y.Step(); } Ok(!y.Open, "ends"); return y; }
    static int Count(Port p, string c) { return p.Calls.FindAll(delegate(string s) { return s == c; }).Count; }
    static string Last(Port p) { return p.Lines.FindLast(delegate(string s) { return s.StartsWith("pw-own "); }) ?? ""; }
    // 24 page objects, a chunk of 8 over the slice budget in both per-object loops
    static Port Big() { Port p = new Port(); p.Ids2 = new ulong[24]; for (int i = 0; i < 24; i++) p.Ids2[i] = (ulong)(11 + i); p.Page = p.Ids2; p.ScanMs = 6; p.KidMs = 1; return p; }
    static PwEvent Open(PwAdapter a, Port p, Action<Port> atHold)
    {
        PwEvent e = PwEvent.More;
        for (int i = 0; i < 20 && e == PwEvent.More; i++)
        {
            if (atHold != null && Count(p, "children") > 0) { atHold(p); atHold = null; }
            e = a.Slice(PwPhase.Open, 1);
        }
        return e;
    }
    static void Sliced()
    {
        Port p = Big(); PwAdapter a = new PwAdapter(p);
        Ok(a.Slice(PwPhase.Open, 1) == PwEvent.More && Count(p, "scripts") == 1 && Count(p, "children") == 0, "open: one chunk a slice");
        Ok(Open(a, p, null) == PwEvent.Done && Count(p, "scripts") == 3 && Count(p, "children") == 24 && Count(p, "natopen") == 1, "open: each object once, native open last");
        Ok(p.Lines.Exists(delegate(string s) { return s == "pw-own open lot=0x0000000000000001 objects=24 slices=6 longest=8.0 total=42.0"; }), "open: line " + p.Lines[p.Lines.Count - 1]);
        Action<Port>[] changes = { delegate(Port q) { ulong[] x = new ulong[25]; q.Page.CopyTo(x, 0); x[24] = 99; q.Page = x; },
            delegate(Port q) { ulong[] x = new ulong[23]; Array.Copy(q.Page, x, 23); q.Page = x; },
            delegate(Port q) { ulong[] x = (ulong[])q.Ids2.Clone(); x[0] = 99; q.Ids2 = x; },
            delegate(Port q) { q.Ctx = 1; } };
        for (int i = 0; i < changes.Length; i++)
        {
            p = Big(); a = new PwAdapter(p);
            Ok(Open(a, p, changes[i]) == (i == 3 ? PwEvent.TaskCtx : PwEvent.Refused) && Count(p, "natopen") == 0, "open: changed between slices " + i);
        }
        p = Big(); p.OnlyFirst = true; p.Script = new PwScript[] { new PwScript { Id = 11, Class = "X", Assembly = "mod", Base = "-", Script = "Script", Reason = "execute-type" } }; a = new PwAdapter(p);
        Ok(Open(a, p, null) == PwEvent.TaskCtx && Count(p, "children") == 0, "open: a script in the first slice is not forgotten");
        string[] stops = { "save", "page-in", "travel" };
        for (int at = 1; at <= 4; at += 3)
            foreach (string stop in stops)
            {
                p = Big(); PwPlay y = new PwPlay(p); y.Begin(1); for (int i = 0; i < at; i++) y.Step();
                Ok(y.Open && y.Run.Phase == PwPhase.Open, "open: still open after slice " + at);
                if (stop == "page-in") y.PageIn(); else y.Abort(1, stop == "save" ? PwEvent.Save : PwEvent.Travel, stop);
                Ok(!y.Open && y.Result == "stays" && Count(p, "natopen") == 0 && !p.Calls.Contains("swap"), "open: " + stop + " after slice " + at);
                p.Ms += 700000; p.Calls.Clear(); Ok(y.Begin(1) == null, "open: asked again after " + stop);
                y.Step(); Ok(Count(p, "scripts") == 1 && Count(p, "children") == 0, "open: a new take starts over after " + stop);
            }
    }
    static string Sh(Port p) { return p.Lines.FindLast(delegate(string s) { return s.StartsWith("pw-shadow lot="); }) ?? ""; }
    static PwShadow ShRun(Port p) { PwShadow s = new PwShadow(p); s.Run(1, false); Ok(!s.Play.Open, "shadow take ends in the one step"); return s; }
    // EA's path: nothing of the loaded lot was released, swapped or taken out
    static bool Untouched(Port p) { return !p.Out && p.Ids == 0 && !p.Calls.Exists(delegate(string c) { return c == "release" || c == "swap" || c == "detach" || c == "drop" || c == "reattach"; }); }
    static void Guarded(PwAct a, Port p, string what)
    {
        try { a(); } catch (Exception x) { Ok(false, what + " reached the caller: " + x.GetType().Name); }
        Ok(Untouched(p), what + ": EA's lot untouched");
    }

    // a fault of the driver itself, outside the take's own catches
    static void ShadowThrows()
    {
        Port p = new Port(); p.ThrowAt = "facts"; PwShadow s = new PwShadow(p);
        Guarded(delegate { s.Run(1, false); }, p, "shadow: throw in the driver");
        Ok(!s.Play.Open && !s.Pending && Sh(p).Contains("result=threw-InvalidOperationException"), "shadow: throw in the driver is said " + Sh(p));
        p = new Port(); p.ThrowLog = "result=partial-lot"; s = new PwShadow(p);
        Guarded(delegate { s.Run(1, true); }, p, "shadow: throwing skip line");
        p = new Port(); p.Queued = 1; p.ThrowLog = "result=ea-writer-used"; s = new PwShadow(p);
        Guarded(delegate { s.Run(1, false); }, p, "shadow: throwing report");
        Ok(!s.Play.Open && !s.Pending, "shadow: ended after a throwing report");
        foreach (string log in new string[] { null, "pw-shadow " })
        {
            p = new Port(); p.PackWait = 1; s = ShRun(p); p.ThrowAt = "packpoll"; p.ThrowLog = log;
            Guarded(delegate { s.Tick(); }, p, "shadow: throw in the late collection");
            Ok(!s.Pending && (log != null || Sh(p).Contains("result=threw-InvalidOperationException")), "shadow: late throw ends the job " + Sh(p));
        }
        p = new Port(); p.ThrowAt = "facts"; p.Reset = true; s = new PwShadow(p);
        bool passed = false;
        try { s.Run(1, false); } catch (ResetException) { passed = true; }
        Ok(passed && !s.Play.Open && !s.Pending && Count(p, "natclose") > 0 && Untouched(p), "shadow: a reset passes through, the take closed");
    }

    static void Shadows()
    {
        Port p = new Port(); p.PackWait = 1; PwShadow s = ShRun(p);
        Ok(s.Pending && Count(p, "packpost") == 1 && Count(p, "release") == 0 && Count(p, "swap") == 0 && Count(p, "packcancel") == 0 && Count(p, "natclose") == 0, "shadow: posted and left to the worker " + Sh(p));
        s.Run(2, false); Ok(Sh(p).Contains("result=busy") && Count(p, "natopen") == 1, "shadow: busy while the worker has one");
        s.Tick(); Ok(s.Pending && Count(p, "packcancel") == 0, "shadow: pending");
        s.Tick(); Ok(!s.Pending && Sh(p).Contains("result=ok records=") && Count(p, "packcancel") == 1 && Count(p, "natclose") == 1, "shadow: collected on a later tick " + Sh(p));
        p = new Port(); p.PackWait = 1000; s = ShRun(p); p.Ms += 20001; s.Tick(); Ok(!s.Pending && Sh(p).Contains("result=timeout") && Count(p, "packcancel") == 1, "shadow: the worker never answers");
        p = new Port(); p.PackWait = 1000; s = ShRun(p); s.WorldLoad(); Ok(!s.Pending && Sh(p).Contains("result=world-load") && Count(p, "packcancel") == 1, "shadow: a world load drops the job");
        foreach (string at in new string[] { "natopen", "recopen", "natstart", "natslice", "read", "recseal", "recstale", "hand", "natseal", "packpost" })
        {
            p = new Port(); p.ThrowAt = at; s = null;
            try { s = ShRun(p); } catch (Exception) { }
            Ok(s != null && !s.Pending && !Sh(p).Contains("result=ok") && Count(p, "release") == 0 && Count(p, "swap") == 0 && Count(p, "packcancel") > 0, "shadow: throw at " + at + " stays inside " + Sh(p));
        }
        p = new Port(); p.ThrowAt = "packcancel"; s = ShRun(p); try { s.Tick(); } catch (Exception) { Ok(false, "shadow: tick threw"); } Ok(!s.Pending, "shadow: a throwing cancel ends the job");
        p = new Port(); p.Still = true; p.NatLeft = 10000; s = ShRun(p); Ok(!s.Pending && Sh(p).Contains("result=timeout") && Count(p, "natclose") > 0 && Count(p, "packcancel") > 0, "shadow: its own time bound " + Sh(p));
        p = new Port(); s = new PwShadow(p); s.BoundUs = 2000; s.Run(1, false); Ok(Sh(p).Contains("result=timeout-over-2ms") && !s.Play.Open && !s.Pending && !p.Out && p.Calls.Contains("natclose"), "shadow: over its bound it ends and says so: " + Sh(p));
        Ok(new PwShadow(p).BoundUs == 150000, "shadow: 150 ms");
        p = new Port(); s = new PwShadow(p); s.Run(1, true); Ok(Sh(p).Contains("result=partial-lot") && p.Calls.Count == 0, "shadow: a partial lot is skipped");
        p = new Port(); p.Queued = 1; s = ShRun(p); Ok(!s.Pending && Sh(p).Contains("result=ea-writer-used"), "shadow: EA's writer queued " + Sh(p));
        p = new Port(); p.List = Lst("steam167", "System.Int32"); s = ShRun(p); s.Tick();
        Ok(Sh(p).Contains("result=ok") && !Sh(p).Contains("refused=0 ") && p.Lines.Exists(delegate(string l) { return l.StartsWith("pw-shadow types lot=") && l.Contains("System.String"); }), "shadow: unproven types said " + Sh(p));
    }
    static void Stays(Port p, string reason, string what)
    {
        PwPlay y = Run(p);
        Ok(y.Result == "stays" && Last(p).Contains(" reason=" + reason), what + ": " + Last(p));
        Ok(!p.Calls.Contains("swap") && p.Ids == 0, what + ": nothing out");
    }

    static string Lst(string ed, params string[] names) { return "pagewriter-keep 1 " + ed + " " + names.Length + "\n" + string.Join("\n", names); }
    class Nest { }

    // the per-type rule: what the list of this edition does not name stays on EA's page
    // a type of the given full name in an assembly of its own, as a mod's DLL has it
    static Type Fake(string assembly, string name)
    {
        System.Reflection.Emit.AssemblyBuilder a = System.Reflection.Emit.AssemblyBuilder.DefineDynamicAssembly(new System.Reflection.AssemblyName(assembly), System.Reflection.Emit.AssemblyBuilderAccess.Run);
        return a.DefineDynamicModule(assembly).DefineType(name, System.Reflection.TypeAttributes.Public).CreateType();
    }

    static void EaTypes()
    {
        Type same = Fake("SomeMod", "System.String"), store = Fake("Sims3StoreObjects", "S"), prefix = Fake("Sims3StoreObjectsX", "S");
        PwEaTypes ea = new PwEaTypes("Sims3StoreObjects", typeof(object).Assembly);
        PwKeep names = new PwKeep(Lst("ea169", "System.String"));
        Ok(names.Proven(same) && !ea.From(same), "a same-named type of another assembly is refused");
        Ok(!ea.From(same.MakeArrayType()) && !ea.From(same.MakeArrayType().MakeArrayType()), "also as an array element");
        Ok(!ea.From(typeof(List<>).MakeGenericType(same)) && !ea.From(typeof(Dictionary<,>).MakeGenericType(typeof(string), same.MakeArrayType())), "also as a generic argument");
        Ok(!ea.From(typeof(PwEaTypes)) && ea.From(typeof(Dictionary<string, List<int[]>>)), "the given assembly, not another");
        Ok(ea.From(store) && !ea.From(prefix), "the name is exact, not a prefix");
        Ok(!ea.From(same), "the kept answer");
        ea.Fresh(); Ok(ea.From(store) && !ea.From(same), "one assembly of the name: as before");
        Type second = Fake("Sims3StoreObjects", "S2");
        ea.Fresh(); Ok(!ea.From(store) && !ea.From(second) && ea.From(typeof(string)), "a second one loaded later: the kept yes is gone");
        ea = new PwEaTypes("Sims3StoreObjects", typeof(object).Assembly);
        Ok(!ea.From(store) && !ea.From(second) && ea.From(typeof(string)), "two assemblies of the name: neither");
    }

    static void KeepLists()
    {
        PwKeep k = new PwKeep(Lst("ea169", "System.String", "System.Collections.Generic.Dictionary`2<System.String,System.Collections.Generic.List`1<T+Nest>>"));
        Ok(k.Proven(typeof(string)) && k.Proven(typeof(Dictionary<string, List<Nest>>)), "listed types, the tables' spelling");
        Ok(!k.Proven(typeof(Nest)) && !k.Proven(typeof(string[])) && !k.Proven(typeof(Dictionary<string, List<string>>)), "unknown type");
        string good = Lst("ea169", "System.String", "System.Int32");
        foreach (string bad in new string[] { null, "", good.Substring(0, good.LastIndexOf('\n')), good.Replace("pagewriter-keep", "keep"), good.Replace(" 1 ea169", " 2 ea169") })
            Ok(!new PwKeep(bad).Proven(typeof(string)), "missing or broken list: " + bad);
        foreach (string real in new string[] { PwKeepList.Ea169, PwKeepList.Steam167 })
            Ok(new PwKeep(real).Proven(typeof(string)) && !new PwKeep(real).Proven(typeof(Nest)), "generated list reads");
        Port q = new Port(); q.List = Lst("steam167", "System.Int32");
        Stays(q, "type-unproven", "no type of the lot listed for this edition");
        Ok(!q.Calls.Contains("recseal"), "refused before the seal");
        Ok(PwKeep.Name(typeof(string[])) == "[]<System.String>" && PwKeep.Name(typeof(int[,])) == "[]<System.Int32>"
            && PwKeep.Name(typeof(List<Nest[]>[])) == "[]<System.Collections.Generic.List`1<[]<T+Nest>>>", "array names, the page's spelling");
        Ok(PwKeep.Name(typeof(PwSnapCount)) == "Ts3Fixes.PwSnapCount", "delegate name");
        // shadow: EA's page is used, so an unlisted type is taken and compared, never released or swapped
        q = new Port(); q.List = Lst("steam167", "System.Int32");
        PwPlay sh = new PwPlay(q);
        Ok(sh.Begin(1, true) == null, "shadow take starts");
        for (int i = 0; i < 100 && sh.Open; i++) sh.Step();
        Ok(q.Calls.Contains("recseal") && !q.Calls.Contains("swap") && q.Ids == 0, "shadow passes the type rule, nothing swapped: " + Last(q));
        Ok(sh.Begin(2) == null, "next take is a real one");
        int seals = q.Calls.FindAll(c => c == "recseal").Count;
        for (int i = 0; i < 100 && sh.Open; i++) sh.Step();
        Ok(q.Calls.FindAll(c => c == "recseal").Count == seals && Last(q).Contains("type-unproven"), "the type rule is back: " + Last(q));
    }

    // who may write the lot after a take that did not
    static void ToEa()
    {
        Port p = new Port(); p.NotReady = "x"; PwPlay y = new PwPlay(p); Ok(y.Begin(1) == null && !y.ToEa(1, null), "not while the take is open");
        while (y.Open) y.Step();
        Ok(y.Result == "stays" && y.ToEa(1, null), "refused at the open: EA's writer");
        Ok(y.WaitMs(1) > 0 && y.HoldMs(1) == 0, "our pause does not hold the lot");
        string no = y.Begin(1); Ok(no == "pause" && y.ToEa(1, no), "in the pause: EA's writer at once");
        Ok(!y.ToEa(1, "household") && !y.ToEa(1, "unclosed") && !y.ToEa(1, "busy") && !y.ToEa(1, "begin-X"), "other answers keep the lot in");
        p = new Port(); p.GateNo = "g"; y = Run(p); Ok(y.Result == "stays" && y.ToEa(1, null), "refused by the gates: EA's writer");
        p = new Port(); p.ReleaseNo = "r"; y = Run(p); no = y.Begin(1);
        Ok(y.Result == "stays" && !y.ToEa(1, null) && no == "pause" && !y.ToEa(1, no) && y.HoldMs(1) > 0, "refused in the release: never, also in the pause");
        p.Ms += 700000; p.ReleaseNo = null; p.NotReady = "x"; Ok(y.Begin(1) == null, "asked again"); while (y.Open) y.Step();
        Ok(y.ToEa(1, null), "a later take refused before its release");
        p = new Port(); p.ReleaseNo = "r"; p.ReattachLoses = 1; y = Run(p); Ok(y.Broken(1) && !y.ToEa(1, null) && !y.ToEa(1, "pause") && y.HoldMs(1) > 0, "ids owed: never");
        foreach (PwEvent e in new PwEvent[] { PwEvent.Save, PwEvent.Travel, PwEvent.Household })
        { p = new Port(); y = new PwPlay(p); y.Begin(1); y.Step(); y.Abort(1, e, "s"); Ok(!y.Open && !y.ToEa(1, null), e + " stop: never"); }
        y = Run(new Port()); Ok(y.Result == "written" && !y.ToEa(1, null), "written: never");
        p = new Port(); y = new PwPlay(p); long w = 0;
        for (int i = 0; i < 3; i++)
        {
            p.Ms += w + 1; Ok(y.Begin(1) == null, "timeout round " + i); y.Step();
            Ok(y.Expire("frozen-timeout") && !y.Open && y.Result == "stays" && y.ToEa(1, null) && y.ToEa(1, "pause") && y.HoldMs(1) == 0, "a frozen timeout: EA's writer may have the lot");
            Ok(y.WaitMs(1) > w, "the pause grows with each timeout"); w = y.WaitMs(1);
        }
        Ok(!y.Expire("frozen-timeout"), "no take: nothing to end");
        p = new Port(); y = new PwPlay(p); y.Begin(1);
        for (int i = 0; i < 99 && y.Run.Phase != PwPhase.Detach; i++) y.Step();
        Ok(y.Run.Phase == PwPhase.Detach && !y.Expire("frozen-timeout") && y.Open && y.HoldMs(1) >= 1, "after the swap: the drop is finished, not counted as a cap");
    }

    static int Main()
    {
        ToEa();
        Sliced();
        Port p = new Port(); PwPlay y = Run(p);
        Ok(p.Lines.Exists(delegate(string s) { return s.StartsWith("pw-own detach lot=0x0000000000000001 objects=1 slices=1 longest="); }), "detach line");
        Ok(y.Result == "written", "whole take: " + Last(p));
        Ok(Last(p).StartsWith("pw-own lot=0x0000000000000001 result=written reason=- longest=3.0 total=") && Last(p).EndsWith(" bytes=1234"), "log line " + Last(p));
        { Port slow = new Port(); slow.NameMs = 50; Run(slow); Ok(Last(slow).Contains(" step=Seal-statics bytes="), "longest step named " + Last(slow)); }
        int at = p.Calls.IndexOf("base");
        Ok(at >= 0 && at < p.Calls.IndexOf("doors") && at < p.Calls.IndexOf("natopen") && at < p.Calls.IndexOf("recopen"), "baseline before the first read");
        int n = 0; for (int i = 0; i < p.Calls.Count; i++) if (p.Calls[i] == "read") { n++; Ok(p.Calls[i + 1] == "stamp", "stamp right after its read"); }
        Ok(n == 3 && p.LastWas.Length == 3 && p.LastWas[2] == 7, "every record in the check");
        Ok(p.Calls.LastIndexOf("gates") < p.Calls.IndexOf("release") && p.Calls.IndexOf("base", p.Calls.IndexOf("gates")) < p.Calls.IndexOf("release"), "check after the gates, before the release");
        Ok(p.Packed != null && p.Packed[0] == 5, "doors packed");
        Ok(p.Lost == 0, "no close between a good seal and the swap");
        int seal = p.Calls.IndexOf("natseal"), swap = p.Calls.IndexOf("swap");
        Ok(seal > 0 && swap > seal && p.Calls.FindIndex(seal, swap - seal, delegate(string s) { return s == "natclose" || s == "free"; }) < 0, "page untouched from seal to swap");
        Ok(p.Calls.IndexOf("recopen") < p.Calls.IndexOf("natstart") && p.Calls.IndexOf("natstart") < p.Calls.IndexOf("natslice"), "started after the seed");
        Ok(p.Calls.FindAll(delegate(string s) { return s == "natslice"; }).Count == 2 && p.Calls.FindAll(delegate(string s) { return s == "natstart"; }).Count == 1, "1 is more, 0 is done, one start");
        Ok(p.Calls.FindAll(delegate(string s) { return s == "detach"; }).Count == 1, "one detach");

        KeepLists(); EaTypes();
        Shadows();
        ShadowThrows();

        int held = p.Calls.IndexOf("children"), named = p.Calls.IndexOf("recstale");
        Ok(held >= 0 && held < p.Calls.IndexOf("natopen"), "children held before the native open");
        Ok(Count(p, "recstale") == 1 && named > p.Calls.IndexOf("recseal") && named < p.Calls.IndexOf("natseal"), "names compared once, between the two seals");
        Ok(p.Calls.FindIndex(p.Calls.IndexOf("recseal"), delegate(string s) { return s == "step"; }) < named && p.Calls.FindIndex(named, delegate(string s) { return s == "step"; }) < p.Calls.IndexOf("natseal"), "the compare has a step of its own");
        foreach (ulong[] kids in new ulong[][] { null, new ulong[] { 12 } })
        {
            p = new Port(); p.Kids = kids; Stays(p, "hold", "hold " + (kids == null ? "unknown" : "outside the page")); Ok(!p.Calls.Contains("natopen"), "hold refuses before the writer");
        }
        p = new Port(); p.Kids = new ulong[] { 12 }; p.Keep = 12; Run(p); Ok(p.Calls.Contains("natopen"), "a kept child does not refuse the lot");
        foreach (string names in new string[] { "changed", "unknown", null })
        {
            p = new Port(); p.Names = names; Stays(p, "statics", "names " + names); Ok(!p.Calls.Contains("natseal") && p.Calls.Contains("natclose"), "no native seal, closed");
        }
        p = new Port(); p.SealParts = 3; p.StaleParts = 2; Run(p);
        Ok(Count(p, "recseal") == 4 && Count(p, "recstale") == 3 && p.Out && Last(p).Contains("result=written"), "a seal in parts is a page: " + Last(p));
        foreach (string what in new string[] { "record", "names", "late-record" })
        {
            Port late = new Port(); late.SealParts = 3; late.StaleParts = 2;
            if (what == "record") late.Between = delegate { late.Of["a"] = 9; }; else if (what == "names") late.BetweenNames = delegate { late.NamedNow = -1; }; else late.BetweenNames = delegate { late.Of["c"] = 9; };
            Run(late);
            Ok(!late.Calls.Contains("release") && !late.Calls.Contains("swap") && !late.Calls.Contains("drop") && !late.Out && late.Ids == 0 && Last(late).Contains(what == "names" ? "reason=check statics" : "reason=check hash"), what + " changed between two parts of the seal: refused, nothing released: " + Last(late));
        }
        p = new Port(); p.StaleParts = 2; p.NameMs = 70; Stays(p, "check over-budget", "all parts of the compare count in the first check");
        p = new Port(); p.NameMs = 201; Stays(p, "check over-budget", "the compare counts in the first check");
        p = new Port(); PwAdapter c = new PwAdapter(p); c.Slice(PwPhase.Open, 1); c.Slice(PwPhase.Seed, 1); while (c.Slice(PwPhase.Managed, 1) == PwEvent.More) { }
        Ok(c.Slice(PwPhase.Seal, 1) == PwEvent.More && !p.Calls.Contains("recstale") && c.Check(1) == PwEvent.Differs && c.Reason == "check statics-not-compared", "no check without the compare: " + c.Reason);
        c.Slice(PwPhase.Open, 1); Ok(c.Slice(PwPhase.Seed, 1) == PwEvent.Done, "opened again"); while (c.Slice(PwPhase.Managed, 1) == PwEvent.More) { }
        c.Slice(PwPhase.Seal, 1); c.Slice(PwPhase.Seal, 1); Ok(c.Check(1) == PwEvent.Done, "compared: " + c.Reason);
        c.Slice(PwPhase.Open, 1); c.Slice(PwPhase.Seed, 1); while (c.Slice(PwPhase.Managed, 1) == PwEvent.More) { }
        c.Slice(PwPhase.Seal, 1); Ok(c.Check(1) == PwEvent.Differs, "the next take compares again");

        p = new Port(); Run(p); Ok(Count(p, "types") == 2, "loaded assemblies asked once per pass, not per object: " + Count(p, "types"));
        p = new Port(); p.DoorsRc = 0; Run(p); Ok(p.Packed == null, "no doors, no resource");
        foreach (bool second in new bool[] { false, true })
        {
            p = new Port(); if (second) p.DoorB = 11; else p.DoorA = 11; Run(p); Ok(p.Packed != null && p.Packed[second ? 16 : 8] == 11, "a door of the page is packed");
            p = new Port(); p.Door = false; if (second) p.DoorB = 11; else p.DoorA = 11; Stays(p, "doors-not-a-door", "an id that is no door"); Ok(p.Packed == null, "nothing packed");
            p = new Port(); if (second) p.DoorB = 12; else p.DoorA = 12; Stays(p, "doors-not-a-door", "a door outside the page"); Ok(!p.Calls.Contains("natopen"), "refused before the writer");
        }
        p = new Port(); p.DoorA = p.DoorB = 11; Run(p); Ok(p.Packed != null && p.Packed[8] == 11 && p.Packed[16] == 11, "both doors");
        // both are doors of the page, in the wrong slots
        p = new Port(); p.Ids2 = new ulong[] { 11, 12 }; p.DoorA = 12; p.DoorB = 11; p.EaA = 11; p.EaB = 12; Stays(p, "doors-other-door", "swapped slots"); Ok(!p.Calls.Contains("natopen") && !p.Calls.Contains("release") && p.Packed == null, "refused before the writer and the release");
        p = new Port(); p.DoorA = 11; p.EaA = 0; Stays(p, "doors-other-door", "EA has no first door");
        p = new Port(); p.DoorB = 11; p.EaB = 0; Stays(p, "doors-other-door", "EA has no second door");
        p = new Port(); p.EaB = 11; Stays(p, "doors-other-door", "a door of EA's that we read as none");
        p = new Port(); p.DoorsRc = 0; p.EaA = 11; Stays(p, "doors-other-door", "no record, but EA has a door");
        p = new Port(); p.DoorsRc = -1; Stays(p, "doors-unknown", "doors"); Ok(!p.Calls.Contains("natopen"), "doors refuse before the writer");
        p = new Port(); p.NotReady = "x"; Stays(p, "x", "not ready"); Ok(!p.Calls.Contains("base"), "ready first");
        p = new Port(); p.NatRc = -1; Stays(p, "native-open -1", "native");
        p = new Port(); p.NatRc = -2; Stays(p, "native-open -2", "not now"); Ok(!p.Calls.Contains("natstart"), "not now: no native work");
        p = new Port(); p.StartRc = -1; Stays(p, "native-start -1", "start");
        p = new Port(); p.SealRc = -20; Stays(p, "native-seal -20", "native seal"); Ok(p.Calls.Contains("natclose"), "closed after a failed seal");
        foreach (int left in new int[] { 1, -1 })
        {
            p = new Port(); p.Queued = left; Stays(p, left > 0 ? "ea-writer-used" : "ea-writer-unknown", "EA writer " + left);
            Ok(!p.Calls.Contains("natseal"), "no seal with EA's writer " + left);
        }
        foreach (int code in new int[] { -101, -102 })
        {
            p = new Port(); p.NatRc = code; Stays(p, "native-open " + code, "trap at open");
            p = new Port(); p.StartRc = code; Stays(p, "native-start " + code, "trap at start");
            p = new Port(); p.SealRc = code; Stays(p, "native-seal " + code, "trap at the seal"); Ok(p.Calls.Contains("natclose") && !p.Calls.Contains("swap"), "closed after a trapped seal");
        }
        // rc 1 = the seal has more steps: called again, the records sealed once
        p = new Port(); p.Seals = new int[] { 1, 1, 0 }; y = Run(p);
        Ok(y.Result == "written", "seal in three steps: " + Last(p));
        Ok(Count(p, "natseal") == 3 && Count(p, "recseal") == 1, "three seal steps, one record seal");
        p = new Port(); p.Seals = new int[] { 1, -20 }; Stays(p, "native-seal -20", "a refused second step"); Ok(p.Calls.Contains("natclose"), "closed after the refusal");
        foreach (bool load in new bool[] { false, true })
        {
            p = new Port(); p.Seals = new int[] { 1, 0 }; y = new PwPlay(p); y.Begin(1);
            for (int i = 0; i < 60 && y.Open && Count(p, "natseal") == 0; i++) { p.Ms += 10; y.Step(); }
            Ok(y.Open, "open between two seal steps");
            if (load) y.Abort(0, PwEvent.Load, "load"); else y.PageIn();
            Ok(!y.Open && p.Calls.Contains("natclose") && p.Calls.Contains("recclose") && !p.Calls.Contains("swap") && Count(p, "natseal") == 1, (load ? "load" : "page-in") + " between seal steps ends the take");
        }
        p = new Port(); p.SliceNo = -100; Stays(p, "native-slice -100", "a refused slice"); Ok(!p.Calls.Contains("natseal"), "no seal after a refused slice");
        p = new Port(); p.RecNo = "seed"; Stays(p, "seed", "records"); Ok(p.Calls.Contains("natclose"), "native closed");
        p = new Port(); p.StampRc = 1; Stays(p, "stamp", "failed stamp");
        p = new Port(); p.SealNo = "changed"; Stays(p, "changed", "changed at the seal");
        p = new Port(); p.PackRc = -5; Stays(p, "pack -5", "pack"); Ok(p.Calls.Contains("packcancel"), "pack cancelled");
        p = new Port(); p.GateNo = "festival"; Stays(p, "festival", "gate"); Ok(!p.Calls.Contains("release"), "gate before release");
        Port q = new Port(); q.InGates = delegate { q.Sim++; }; Stays(q, "check sim-stamp", "a gate that changes the lot"); Ok(!q.Calls.Contains("release"), "no release when changed");
        Port m = new Port(); m.InGates = delegate { m.Extra = 1; }; Stays(m, "check record-count", "record after the seal");
        p = new Port(); p.ReleaseNo = "ids"; Stays(p, "ids", "release refused"); Ok(p.Calls.Contains("reattach"), "undone");
        // F6: a release that changes a hashed record must not undo the take; what the cheap check sees still does
        Port f = new Port(); f.InRelease = delegate { f.HashOf = 9; f.Sim++; }; y = Run(f); Ok(y.Result == "written", "a release may change a record: " + Last(f));
        int h = f.Calls.IndexOf("hash"), rel = f.Calls.IndexOf("release"), sw = f.Calls.IndexOf("swap");
        Ok(h > 0 && h < rel && f.Calls.LastIndexOf("hash") == h, "one hash, before the release");
        Ok(h >= 0 && h < sw && rel < sw && f.Calls.FindIndex(h, sw - h, delegate(string s) { return s == "step"; }) < 0, "no yield from the full check to the swap");
        Ok(f.Calls.LastIndexOf("lotids") > rel, "ids read again after the release");
        Port f1 = new Port(); f1.InRelease = delegate { f1.Page = new ulong[] { 11, 12 }; }; Stays(f1, "check lot-ids", "an object more after the release"); Ok(f1.Calls.Contains("reattach"), "undone after the second check");
        Port f2 = new Port(); f2.InRelease = delegate { f2.Creates = 1; }; Stays(f2, "check create-ring", "a create after the release");
        Port f3 = new Port(); f3.InRelease = delegate { f3.Ctx = 1; }; Stays(f3, "check task-contexts 1", "a task after the release");
        // the connection to the final check: children held, rings read in every slice, unknown, differs and over-budget refuse
        p = new Port(); p.Run1(); Ok(p.Calls.IndexOf("children") >= 0 && p.Calls.IndexOf("children") < p.Calls.IndexOf("natopen"), "children held before the first read");
        p = new Port(); p.Kids = new ulong[] { 99 }; Stays(p, "hold", "a child outside the page");
        Port k = new Port(); k.InGates = delegate { k.Kids = new ulong[] { 11 }; }; Stays(k, "check children id=B", "a move into a slot"); Ok(!k.Calls.Contains("release"), "no release after a move");
        p = new Port(); p.Ring = 1; p.NatLeft = 4; y = Run(p); Ok(y.Result == "written", "ring read in every slice: " + Last(p));
        p = new Port(); p.Ring = 1; p.PackWait = 4; y = Run(p); Ok(y.Result == "written", "ring read while packing: " + Last(p));
        p = new Port(); p.HashRc = 1; Stays(p, "check hash why=1 status=0 records=0", "differs"); Ok(!p.Calls.Contains("release"), "differs: no release");
        p = new Port(); p.HashRc = -1; Stays(p, "check hash why=1", "unknown"); Ok(!p.Calls.Contains("release"), "unknown: no release");
        p = new Port(); p.SlowKids = true; Stays(p, "check over-budget", "over budget"); Ok(!p.Calls.Contains("release"), "over budget: no release");
        p = new Port(); p.IsDirty = true; Stays(p, "", "dirty");

        p = new Port(); p.NoScripts = true; Stays(p, "script-unknown", "unknown scripts");
        PwScript s1 = new PwScript(); s1.Id = 11; s1.Class = "X.BirdCage"; s1.Assembly = "A"; s1.Base = "B"; s1.Script = "Task"; s1.Reason = "context"; s1.Ea = true;
        p = new Port(); p.Script = new PwScript[] { s1 }; y = Run(p);
        string want = "recloud-script-refusal lot=0x0000000000000001 reason=context object=0x000000000000000B class=X.BirdCage assembly=A origin=EA base=B script=Task";
        Ok(y.Result == "stays" && p.Lines.Contains(want), "script refusal line");
        Ok(y.Begin(1) == "pause", "pause after EA's writer was asked for");
        p.Ms += 700000; Ok(y.Begin(1) == null, "tried again"); y.Step();
        Ok(p.Lines.FindAll(delegate(string s) { return s == want; }).Count == 1, "said once");
        Port r = new Port(); r.InRec = delegate { r.Script = new PwScript[] { s1 }; }; Stays(r, "script class=X.BirdCage", "script at the seal");

        p = new Port(); p.SeedTwice = true; y = Run(p); Ok(y.Result == "written" && p.LastWas.Length == 3 && p.LastWas[1] == 8 && p.LastWas[0] == 7, "a second write stamps its record again");
        p = new Port(); p.List = "pagewriter-keep 1 x 1\nSystem.String"; p.Late = new Random(1); y = Run(p); Ok(y.Result == "stays" && !p.Out && Last(p).Contains("type-unproven System.Random"), "a record the seal adds is checked too " + Last(p));
        p = new Port(); p.InRelease = delegate { p.DoorA = 11; }; y = Run(p); Ok(y.Result == "stays" && !p.Out && Last(p).Contains("doors-changed"), "a door changed since the open " + Last(p));
        p = new Port(); p.DoorA = 11; p.InRelease = delegate { p.EaA = 0; }; y = Run(p); Ok(y.Result == "stays" && !p.Out && Last(p).Contains("doors-other-door"), "EA names another door after the release " + Last(p));
        p = new Port(); p.DetachRc = 0; y = Run(p); Ok(y.Result == "half" && p.Halves == 1 && !p.Calls.Contains("drop") && Last(p).Contains("changed-before-detach"), "changed before detach");
        p = new Port(); p.DetachThrows = true; y = Run(p); Ok(y.Result == "half" && p.Halves == 1 && p.Calls.FindAll(delegate(string s) { return s == "detach"; }).Count == 1 && !p.Calls.Contains("drop"), "a detach that threw is not run again");
        p = new Port(); p.DropRc = -1; y = Run(p); Ok(y.Result == "half" && p.Halves == 1, "failed drop");
        PwAdapter a = new PwAdapter(p); p.DetachRc = 0; p.Calls.Clear();
        Ok(a.Detach(1, false) == PwEvent.Differs && a.Detach(1, true) == PwEvent.Differs && a.Drop(1, true) == PwEvent.Differs && p.Calls.Count == 1, "differs every time, asked once");
        a = new PwAdapter(new Port()); Ok(a.Drop(1, true) == PwEvent.Fail, "no drop before the detach");

        p = new Port(); y = new PwPlay(p); y.Begin(1); y.Step(); y.Step(); y.Step(); y.Abort(1, PwEvent.Save, "save");
        Ok(!y.Open && y.Result == "stays" && Last(p).Contains("reason=save") && p.Calls.Contains("natclose") && !p.Calls.Contains("swap"), "save ends a take");
        Ok(y.Begin(1) == null, "no pause after a save");
        p = new Port(); y = new PwPlay(p); y.Begin(1); y.Step(); y.Step(); y.Step(); y.PageIn();
        Ok(!y.Open && y.Result == "stays" && Last(p).Contains("reason=page-in") && p.Calls.Contains("natclose") && p.Calls.Contains("recclose") && !p.Calls.Contains("swap"), "a page-in ends a take");
        Ok(y.Begin(1) == "pause", "a take a page-in stopped waits");
        p = new Port(); p.DropLeft = 5; y = new PwPlay(p); y.Begin(1); for (int i = 0; i < 99 && y.Run.Phase != PwPhase.Drop; i++) y.Step();
        p.Calls.Clear(); y.PageIn(); Ok(y.Open && y.Run.Phase == PwPhase.Drop && p.Calls.Count == 0, "a page-in does not wait for a drop");
        p = new Port(); p.DetachRc = 0; y = new PwPlay(p); y.Begin(1); for (int i = 0; i < 99 && y.Run.Phase != PwPhase.Detach; i++) y.Step();
        p.Calls.Clear(); y.PageIn(); Ok(y.Open && y.Run.Phase == PwPhase.Detach && p.Calls.Count == 0, "a page-in does not wait for a detach");
        p = new Port(); p.DropLeft = 5; y = new PwPlay(p); y.Begin(1); for (int i = 0; i < 99 && y.Run.Phase != PwPhase.Drop; i++) y.Step();
        p.Calls.Clear(); Ok(!y.Flush(2) && y.Open && p.Calls.Count == 0, "another lot's page-in leaves the drop");
        Ok(y.Flush(1) && !y.Open && y.Result == "written" && p.Calls.Contains("drop"), "its own page-in finishes the drop with no step");
        p = new Port(); y = new PwPlay(p); y.Begin(1); for (int i = 0; i < 99 && y.Run.Phase != PwPhase.Detach; i++) y.Step();
        p.Calls.Clear(); Ok(y.Flush(1) && !y.Open && y.Result == "written" && p.Calls.Contains("detach"), "its own page-in finishes the detach with no step");
        p = new Port(); y = new PwPlay(p); y.Begin(1); y.Step(); Ok(!y.Flush(1) && y.Open, "no drop to flush before the swap");
        p = new Port(); y = new PwPlay(p); y.PageIn(); Ok(!y.Open && p.Lines.Count == 0, "a page-in without a take");
        p = new Port(); p.DetachRc = 0; p.HalfNo = true; y = Run(p); int tried = p.Halves; y.PageIn(); Ok(y.Result == "half" && p.Halves == tried, "a page-in without a take does not pay a half-out lot");
        p = new Port(); p.House = true; y = new PwPlay(p); Ok(y.Begin(1) == "household", "household");
        p = new Port(); p.GateNo = "festival"; y = Run(p); Ok(y.WaitMs(1) == 10000, "wait: the take's own pause " + y.WaitMs(1));
        p = new Port(); p.Play = false; p.GateNo = "festival"; y = Run(p); Ok(y.WaitMs(1) == 40000, "wait: the pause held here " + y.WaitMs(1));
        Ok(y.WaitMs(2) == 0, "wait: another lot");
        p = new Port(); p.ReleaseNo = "ids"; p.ReattachLoses = 1; y = Run(p); Ok(y.TakeLost() > 0, "lost: a ref the take could not attach"); Ok(y.TakeLost() == 0, "lost: said once");
        p.ReattachLoses = 0; y.Abort(0, PwEvent.Save, "save"); Ok(y.Run.LostRefs == 1 && y.TakeLost() == 1, "lost: the lot a save gives up on " + y.Run.LostRefs); Ok(y.TakeLost() == 0, "lost: that one said once too");
        p = new Port(); p.Dangle = 3; y = new PwPlay(p); Ok(y.TakeLost() == 0, "lost: from before the first take");
        p.Dangle = 4; Ok(y.TakeLost() == 1, "lost: at a later page-in");
        y.Abort(0, PwEvent.Load, "load"); p.Dangle = 1; Ok(y.TakeLost() == 1, "lost: the game clears the count at a load");
        Console.WriteLine(sBad == 0 ? "pagewriter adapter ok " + sN : "FAILED " + sBad); return sBad == 0 ? 0 : 1;
    }
}
