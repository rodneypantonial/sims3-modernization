using System;
using System.Collections.Generic;
using Ts3Fixes;

// toy world: every shared answer must hold the same live objects as a new query
class A { public ulong Id; public bool Gone; }
class B : A { }
static class ShareTest
{
    const int Cap = 8;
    static readonly Dictionary<ulong, A> W = new Dictionary<ulong, A>();   // null = no script object yet
    static readonly List<ulong> Ring = new List<ulong>();
    static int sLost = -1, sBad;
    static ReplayShareCore S;
    static ulong Make(A a) { ulong id = (ulong)Ring.Count + 1; Ring.Add(id); W[id] = a; if (a != null) a.Id = id; return id; }
    static void Script(ulong id, A a) { a.Id = id; W[id] = a; }
    static T[] Query<T>() where T : A { List<T> l = new List<T>(); foreach (A a in W.Values) if (a is T && !a.Gone) l.Add((T)a); return l.ToArray(); }
    static T[] Throwing<T>() { throw new InvalidOperationException(); }
    static void Check<T>(string what, int shared) where T : A
    {
        int s0 = S.Shared;
        T[] got = S.Get<T>(Ring.Count, Query<T>), want = Query<T>();
        bool ok = got.Length == want.Length && S.Shared - s0 == shared;
        foreach (T t in want) if (Array.IndexOf(got, t) < 0) ok = false;
        if (!ok) { Console.WriteLine("FAIL " + what + " got=" + got.Length + " want=" + want.Length + " shared=" + (S.Shared - s0)); sBad++; }
    }
    static void New()
    {
        W.Clear(); Ring.Clear(); sLost = -1;
        S = new ReplayShareCore(i => i == sLost || i < Ring.Count - Cap ? 0 : Ring[i], id => { A a; return W.TryGetValue(id, out a) ? a : null; }, o => ((A)o).Id, o => ((A)o).Gone);
        Make(new A()); Make(new B()); S.Begin();
    }
    static int Main()
    {
        New(); Check<A>("first", 0); Check<A>("second shared", 1); Check<B>("other type", 0);
        Make(new B()); Check<A>("created by an earlier replay, base type", 0); Check<B>("created by an earlier replay", 0);
        Make(new A()); Check<B>("other type stays shared", 1);
        New(); Check<B>("q", 0); ulong bare = Make(null); Check<B>("no script yet", 1); Script(bare, new B()); Check<B>("script came later", 0);
        New(); Check<A>("q", 0); W[1].Gone = true; Check<A>("destroyed flag", 1); W.Remove(2); Check<A>("destroyed, no script object", 1);
        New(); Check<A>("q", 0); Script(1, new A()); Check<A>("id has another object", 0);
        // made before the read, script object in a yield: seen in the ring, and on the lot when the ring has moved on
        New(); S.Begin(); bare = Make(null); Check<B>("q", 0); Script(bare, new B()); S.Enter(Ring.Count, Cap, new object[0]); Check<B>("late script, ring", 0);
        New(); bare = Make(null); for (int i = 0; i < Cap; i++) Make(new A()); Check<B>("q", 0); Script(bare, new B()); S.Enter(Ring.Count, Cap, new object[] { W[bare] }); Check<B>("late script, lot", 0);
        S.Enter(Ring.Count, Cap, new object[] { W[bare] }); Check<B>("known lot object stays shared", 1);
        New(); Check<A>("q", 0); for (int i = 0; i <= Cap; i++) Make(new A()); Check<A>("ring overflow", 0);
        New(); Check<A>("q", 0); Make(new A()); sLost = Ring.Count - 1; Check<A>("record overwritten", 0);
        // a replay throws while it walks a result, after it made an object; a query that throws leaves nothing behind
        New(); try { foreach (A a in S.Get<A>(Ring.Count, Query<A>)) { Make(new A()); throw new InvalidOperationException(); } } catch (InvalidOperationException) { }
        Check<A>("after a replay threw", 0); Check<A>("shared again", 1);
        New(); try { S.Get<A>(Ring.Count, Throwing<A>); } catch (InvalidOperationException) { } Check<A>("after a query threw", 0);
        S.End(); Check<A>("pass closed", 0); Check<A>("pass closed 2", 0);
        New(); S.Get<A>(-1, Query<A>); Check<A>("ring was off", 0); S.Get<A>(-1, Query<A>); Check<A>("ring went off", 0);
        Console.WriteLine(sBad == 0 ? "cloudedreplayshare ok" : "cloudedreplayshare FAIL " + sBad);
        return sBad == 0 ? 0 : 1;
    }
}
