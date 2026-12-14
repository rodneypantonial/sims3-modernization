using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using ScriptCore;
using Ts3Fixes;

public delegate void Cb(Ea e);

// The game's class. After a swap reflection names the hook's class and parameter types for the game's method: the methods of
// the hook classes below stand for that. They derive from Ea so that a delegate on one object can be made for either.
public class Ea
{
    public static readonly Dictionary<int, Ea> All = new Dictionary<int, Ea>();
    public int Id;
    public Ea(int id) { Id = id; All[id] = this; }
    public void Run(Ea e) { }
    public void Twice(Ea e) { }
    public void Wide(Ea e) { }
    public void Bad(Ea e) { }
    public void Plain(Ea e) { }
    public void Go(Ea e) { }
    public static void Stat(Ea e) { }
}
public class RunHook : Ea { public RunHook(int i) : base(i) { } public new void Run(Ea e) { } public static new void Stat(Ea e) { } }
public class SecondHook : RunHook { public SecondHook(int i) : base(i) { } public new void Twice(Ea e) { } public new void Bad(Ea e) { } }
public class WideHook : SecondHook { public WideHook(int i) : base(i) { } public void Wide(object e) { } public new void Go(Ea e) { } }
public class Own : WideHook { public Own(int i) : base(i) { } public void Mine(Ea e) { } public void Anon(Ea e) { } public void Odd(string a, string b) { } }
public class Pair { public void Both(object e) { } public void Both(string s) { } } // two hooks of one class and name
public class Ea2 { public void Theirs(Ea e) { } } // a second owner of the same hook

// A method as reflection described it before its swap, or as a released build named it.
class Before : MethodInfo
{
    readonly MethodInfo mLive;
    readonly Type mOwner;
    readonly string mName;
    readonly ParameterInfo[] mParams;
    class P : ParameterInfo { public P(Type t) { ClassImpl = t; } }
    public Before(MethodInfo live, Type owner, string name, params Type[] types)
    {
        mLive = live; mOwner = owner; mName = name;
        mParams = Array.ConvertAll(types, delegate(Type t) { return (ParameterInfo)new P(t); });
    }
    public override Type DeclaringType { get { return mOwner; } }
    public override Type ReflectedType { get { return mOwner; } }
    public override string Name { get { return mName; } }
    public override ParameterInfo[] GetParameters() { return mParams; }
    public override ICustomAttributeProvider ReturnTypeCustomAttributes { get { return null; } }
    public override MethodInfo GetBaseDefinition() { return this; }
    public override MethodAttributes Attributes { get { return mLive.Attributes; } }
    public override RuntimeMethodHandle MethodHandle { get { return mLive.MethodHandle; } }
    public override MethodImplAttributes GetMethodImplementationFlags() { return 0; }
    public override object Invoke(object o, BindingFlags f, Binder b, object[] a, CultureInfo c) { throw new NotSupportedException(); }
    public override object[] GetCustomAttributes(bool i) { return new object[0]; }
    public override object[] GetCustomAttributes(Type t, bool i) { return new object[0]; }
    public override bool IsDefined(Type t, bool i) { return false; }
}

// A class that only a released build had.
class Gone : TypeDelegator
{
    readonly string mName;
    public Gone(string n) : base(typeof(Ea)) { mName = n; }
    public override string FullName { get { return mName; } }
}

static class Test
{
    static int sChecks, sFails;
    public static void Is(object want, object got, string what)
    {
        sChecks++;
        if (Equals(want, got)) return;
        sFails++;
        Console.WriteLine("FAIL " + what + ": want " + (want ?? "null") + ", got " + (got ?? "null"));
    }

    static readonly Type E = typeof(Ea), O = typeof(object);
    static Game sMod, sBare;
    static Own sA, sB;
    static int sHits, sMapped, sLost, sErr;

    static MethodInfo M(Type t, string n) { return t.GetMethod(n, BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.DeclaredOnly); }

    // Patch's record, then the swap: from now on reflection gives `live`.
    static SaveNames.Target Swap(MethodInfo live, string hook, Type owner, string name, params Type[] types)
    {
        SaveNames.Target t = SaveNames.Record(new Before(live, owner, name, types), owner, hook);
        t.Live = live;
        return t;
    }

    static void Mark() { sHits = SaveNames.Hits; sMapped = SaveNames.Mapped; sLost = SaveNames.Unresolved; sErr = SaveNames.Errors; }
    static void Counts(string what, int hits, int mapped, int lost, int err)
    {
        Is(hits + " " + mapped + " " + lost + " " + err, (SaveNames.Hits - sHits) + " " + (SaveNames.Mapped - sMapped) + " " + (SaveNames.Unresolved - sLost)
            + " " + (SaveNames.Errors - sErr), what + ": written, mapped, unresolved, errors");
    }

    static PersistWriter Save(bool one, bool on, params object[] roots)
    {
        Fixes.On = on;
        PersistWriter w = new PersistWriter { Mod = true, One = one };
        w.Save(roots);
        Fixes.On = true;
        return w;
    }

    // As the game writes it without our writer hook.
    static PersistWriter Today(bool one, params object[] roots) { PersistWriter w = new PersistWriter { One = one }; w.Save(roots); return w; }

    // One delegate on sA to hook::name(types), as a released build saved it.
    static PersistWriter Old(bool one, string hook, string name, params Type[] types)
    {
        return Today(one, new Raw { Target = sA, Method = new Before(M(E, "Plain"), new Gone(hook), name, types) });
    }

    static string Text(object d)
    {
        if (d == null) return "nothing";
        return string.Join(" + ", Array.ConvertAll(((Delegate)d).GetInvocationList(), delegate(Delegate x)
            { return x.Method.DeclaringType.Name + "." + x.Method.Name + (x.Target == null ? "" : "@" + ((Ea)x.Target).Id); }));
    }
    static string Load(PersistWriter w, Game g) { return Text(new PersistReader(w, g).Load()[0]); }
    static bool SameSave(PersistWriter a, PersistWriter b)
    {
        return Convert.ToBase64String(a.S.Mem.ToArray()) == Convert.ToBase64String(b.S.Mem.ToArray()) && string.Join(",", a.Classes.ToArray()) == string.Join(",", b.Classes.ToArray());
    }
    static Cb Make(object target, MethodInfo m) { return (Cb)Delegate.CreateDelegate(typeof(Cb), target, m); }

    static int Main()
    {
        try { Run(); } catch (Exception e) { sFails++; Console.WriteLine("FAIL threw " + e); }
        Console.WriteLine("savenames: " + sChecks + " checks, " + sFails + " failed");
        return sFails == 0 ? 0 : 1;
    }

    static void RoundTrip(string what, bool one, Cb d, int hooked, string mod, string bare)
    {
        Mark();
        PersistWriter w = Save(one, true, d);
        Counts(what + ", write", hooked, 0, 0, 0);
        foreach (string c in w.Classes) Is(false, c.EndsWith("Hook"), what + ": no hook class in the save (" + c + ")");
        Is(mod, Load(w, sMod), what + ": read with the mod");
        Is(bare, Load(w, sBare), what + ": read without the mod");
        Is(sLost + " " + sErr, SaveNames.Unresolved + " " + SaveNames.Errors, what + ": nothing unresolved");
    }

    static void Run()
    {
        sA = new Own(1); sB = new Own(2);
        MethodInfo run = M(typeof(RunHook), "Run"), stat = M(typeof(RunHook), "Stat"), twice = M(typeof(SecondHook), "Twice"), wide = M(typeof(WideHook), "Wide"),
            bad = M(typeof(SecondHook), "Bad"), mine = M(typeof(Own), "Mine"), plain = M(E, "Plain");

        Fixes.Apply();
        Is("DelegateFormatter.Write=SnOneHook.WriteHook/WriteOrig, MulticastDelegateFormatter.Write=SnManyHook.WriteHook/WriteOrig, DelegateFormatter.Precreate=SnOneHook.PrecreateHook/PrecreateOrig, MulticastDelegateFormatter.Precreate=SnManyHook.PrecreateHook/PrecreateOrig",
            string.Join(", ", Fixes.Patched.ToArray()), "the four formatter methods are hooked");
        Is(M(typeof(Sims3.Gameplay.Actors.Sim), "LoopIdle"), SaveNames.Resolve("Ts3Fixes.Fixes+RwIdleHook", "LoopIdle", Type.EmptyTypes), "a retired hook class leads to the game's method");
        Is(M(typeof(Sims3.Gameplay.Interactions.InteractionInstance), "RunInteractionWithoutCleanup"), SaveNames.Resolve("Ts3Fixes.Fixes+VnInst", "RunInteractionWithoutCleanup", Type.EmptyTypes), "the venue hook of v0.3.4 leads to the game's method");

        Swap(run, "RunHook", E, "Run", E);
        Swap(stat, "RunHook", E, "Stat", E);
        Swap(wide, "WideHook", E, "Wide", E);
        Swap(twice, "FirstHook", E, "Twice", E);
        SaveNames.Target two = Swap(twice, "SecondHook", typeof(RunHook), "Twice", O);   // stacked: reflection already names the first hook
        Is("Ea Ea", two.Owner.Name + " " + two.Types[0].Name, "two hooks on one method: the first record stays");
        Swap(bad, "SecondHook", E, "Bad", E).Owner = null;   // the write lookup throws for this one

        sMod = new Game { Mod = true }.Know(O, typeof(WideHook), typeof(SecondHook), typeof(RunHook)).Has(E, "Run", run, E).Has(E, "Stat", stat, E).Has(E, "Wide", wide, O)
            .Has(E, "Twice", twice, E).Has(E, "Bad", bad, E).Has(E, "Plain", plain, E).Has(typeof(Own), "Mine", mine, E);
        sBare = new Game().Know(O).Has(E, "Run", M(E, "Run"), E).Has(E, "Stat", M(E, "Stat"), E).Has(E, "Wide", M(E, "Wide"), E)
            .Has(E, "Twice", M(E, "Twice"), E).Has(E, "Bad", M(E, "Bad"), E).Has(E, "Plain", plain, E);

        foreach (bool one in new bool[] { true, false })
        {
            string k = one ? "single: " : "multicast: ";
            RoundTrip(k + "one hook", one, Make(sA, run), 1, "RunHook.Run@1", "Ea.Run@1");
            RoundTrip(k + "two hooks on one method", one, Make(sA, twice), 1, "SecondHook.Twice@1", "Ea.Twice@1");
            RoundTrip(k + "hook with other parameter types", one, Make(sA, wide), 1, "WideHook.Wide@1", "Ea.Wide@1");
            RoundTrip(k + "static method", one, Make(null, stat), 1, "RunHook.Stat", one ? "nothing" : "Ea.Stat"); // the game's single reader wants a target
            RoundTrip(k + "method without a hook", one, Make(sA, plain), 0, "Ea.Plain@1", "Ea.Plain@1");
            RoundTrip(k + "our own method", one, Make(sA, mine), 0, "Own.Mine@1", "nothing");

            foreach (Cb d in new Cb[] { Make(sA, mine), Make(sA, plain) })   // nothing of the game's to name: as today, byte for byte
                Is(true, SameSave(Save(one, true, d), Today(one, d)), k + d.Method.Name + " written as today");

            Mark();   // an error in the write lookup: today's output, counted
            Is(true, SameSave(Save(one, true, Make(sA, bad)), Today(one, Make(sA, bad))), k + "a write error gives today's output");
            Counts(k + "write error", 0, 0, 0, 1);

            Mark();   // switch off: today's output and today's read
            PersistWriter old = Save(one, false, Make(sA, run), Make(sB, run));
            Is(true, SameSave(old, Today(one, Make(sA, run), Make(sB, run))), k + "switch off writes as today");
            Fixes.On = false;
            Is("nothing", Load(old, sMod), k + "switch off reads as today");
            Is("Ea.Plain@1", Load(Today(one, Make(sA, plain)), sMod), k + "switch off keeps what the game read");
            Fixes.On = true;
            Counts(k + "switch off", 0, 0, 0, 0);

            // saves of released builds name the hook class; two delegates here share one method entry
            Is("nothing", Load(old, sBare), k + "old name without the mod");
            Mark();
            object[] both = new PersistReader(old, sMod).Load();
            Is("RunHook.Run@1 RunHook.Run@2", Text(both[0]) + " " + Text(both[1]), k + "old name mapped, two delegates");
            Counts(k + "old names", 0, 2, 0, 0);
            Is("WideHook.Wide@1", Load(Today(one, Make(sA, wide)), sMod), k + "old name with the hook's parameter types");
            Is("RunHook.Stat", Load(Today(one, Make(null, stat)), sMod), k + "old name of a static method");
            Is("SecondHook.Twice@1", Load(Old(one, "FirstHook", "Twice", E), sMod), k + "old name of the first of two hooks, class gone");

            Mark();
            Is("nothing", Load(Old(one, "Nobody", "Run", E), sMod), k + "unknown name left alone");
            Counts(k + "unknown name", 0, 0, 1, 0);
            Is(1, Fixes.Log.FindAll(delegate(string l) { return l == "savenames: not resolved Nobody::Run"; }).Count, k + "unknown name logged once");

            Mark();   // an error in the read lookup: the game's result, counted (the reader checks where the stream ends)
            string got = "threw";
            try { got = Text(new PersistReader(Old(one, "FirstHook", "Twice", E), sMod) { ThrowLive = true }.LoadFirst()); } catch (Exception) { }
            Is("nothing", got, k + "a read error gives the game's result");
            Counts(k + "read error", 0, 0, 0, 1);
        }

        Cb all = Make(sA, run) + Make(sB, plain) + Make(sB, mine) + Make(null, stat);
        RoundTrip("mixed list", false, all, 2, "RunHook.Run@1 + Ea.Plain@2 + Own.Mine@2 + RunHook.Stat", "Ea.Run@1 + Ea.Plain@2 + Ea.Stat");
        Mark();
        Is(Text(all), Load(Today(false, all), sMod), "mixed list of an old save, order kept");
        Counts("mixed list of an old save", 0, 2, 0, 0);
        Is("Ea.Plain@2", Load(Today(false, all), sBare), "mixed list of an old save without the mod");

        // one hook on two owners: the owner decides, the hook's name alone fits both
        MethodInfo go = M(typeof(WideHook), "Go"), go2 = M(E, "Go");
        Swap(go, "GoHook", E, "Go", E);
        Swap(go2, "GoHook", typeof(Ea2), "Go", E);
        Is(go, SaveNames.Resolve("Ea", "Go", new Type[] { E }), "two owners: first");
        Is(go2, SaveNames.Resolve("Ea2", "Go", new Type[] { E }), "two owners: second");
        Is(null, SaveNames.Resolve("GoHook", "Go", new Type[] { E }), "two owners: the hook's name alone is left alone");

        Is("<Init> Run", SaveNames.Written("<Init>b__5") + " " + SaveNames.Written("Run"), "compiler-made names are cut in a save");
        MethodInfo anon = M(typeof(Own), "Anon");
        Swap(anon, "AnonHook", E, "<Init>b__5", E);
        Is(anon, SaveNames.Resolve("AnonHook", "<Init>", new Type[] { E }), "cut name resolved");
        Is(null, SaveNames.Resolve("Ea", "<Init>", new Type[] { E }), "a cut name with the game's class fits any method made by Init");
        Is(true, Fixes.NamesFind(anon), "cut name: the hook class leads back");

        // one hook class on two overloads, saved with the hooks' own parameter types: only those types tell them apart
        MethodInfo both1 = typeof(Pair).GetMethod("Both", new Type[] { O }), both2 = typeof(Pair).GetMethod("Both", new Type[] { typeof(string) });
        Swap(both1, "BothHook", E, "Both", E);
        Swap(both2, "BothHook", E, "Both", typeof(Ea2));
        Is(both1, SaveNames.Resolve("BothHook", "Both", new Type[] { O }), "two overloads, the hook's types: first");
        Is(both2, SaveNames.Resolve("BothHook", "Both", new Type[] { typeof(string) }), "two overloads, the hook's types: second");

        // another mod swapped the method before us: reflection already answers with its class
        MethodInfo theirs = M(typeof(Ea2), "Theirs");
        SaveNames.Target other = SaveNames.Record(new Before(theirs, typeof(Own), "Theirs", new Type[] { E }), typeof(Ea2), "OursHook");
        other.Live = theirs;
        Is(typeof(Ea2), other.Owner, "the owner is the class the hook was put on");
        Is(theirs, SaveNames.Resolve("Ea2", "Theirs", new Type[] { E }), "found by the game's class");
        Is(typeof(Ea2), SaveNames.ForSave(theirs).DeclaringType, "written as the game's class");

        // the check's line: read from a save, found by our table only, lost
        Is("all swapped targets: 1 read back, 1 found by our name table only (not read from a save), 1 lost (Ea::Plain)",
            Fixes.ReadBack(new MethodInfo[] { stat, run, plain }, delegate(MethodInfo m) { return m == stat ? null : "Ea::" + m.Name; }), "the check tells the table from a save");
        Is("all swapped targets: 0 read back, 0 found by our name table only (not read from a save), 0 lost", Fixes.ReadBack(new MethodInfo[0], null), "no swapped targets");

        Is(0, SaveNames.Refused, "no formatter hook refused");
        Fixes.Log.Clear();
        Fixes.Refuse = "Precreate";
        Fixes.Apply();
        Fixes.Refuse = null;
        Is("savenames: formatter hook refused: DelegateFormatter.Precreate|savenames: formatter hook refused: MulticastDelegateFormatter.Precreate", string.Join("|", Fixes.Log.ToArray()), "refused formatter hooks are logged");
        Is(true, SaveNames.Line().EndsWith(", refused=2"), "and counted in the line");

        Is(run, SaveNames.Resolve("RunHook", "Run", new Type[] { null }), "a hook whose types changed since: its only target");
        Is(null, SaveNames.Resolve("RunHook", "Run", Type.EmptyTypes), "another parameter count is another method");
        Is(null, SaveNames.Resolve("Ea", "Run", new Type[] { O }), "the game's class with other types is another method");
        Is(true, Fixes.NamesFind(run), "both names lead back");
        Is(false, Fixes.NamesFind(plain), "not a hooked method");

        Mark();   // a method the delegate type does not take: counted, not thrown
        Swap(M(typeof(Own), "Odd"), "OddHook", E, "Odd", O);
        Is("nothing", Load(Old(false, "OddHook", "Odd", O), sMod), "wrong signature");
        Counts("wrong signature", 0, 1, 1, 0);

        SaveNames.Since("x");
        int hits = SaveNames.Hits;
        Fixes.Recent.Clear();
        Save(false, true, Make(sA, run), Make(sB, run));
        Fixes.SaveNamesLog("save");
        Save(false, true, Make(sA, run));
        Fixes.SaveNamesLog("save");
        Fixes.SaveNamesLog("save");   // nothing happened: no line
        Is("savenames save: written=2, mapped=0, unresolved=0, errors=0|savenames save: written=1, mapped=0, unresolved=0, errors=0", string.Join("|", Fixes.Recent.ToArray()), "one line per save");
        Load(Old(false, "FirstHook", "Twice", E), sMod);
        Load(Old(false, "Nobody", "Run", E), sMod);
        Save(false, true, Make(sA, bad));
        Is("savenames load: written=0, mapped=1, unresolved=1, errors=1", SaveNames.Since("load"), "the line of a load");
        Is(hits + 3, SaveNames.Hits, "the totals stay");
    }
}
