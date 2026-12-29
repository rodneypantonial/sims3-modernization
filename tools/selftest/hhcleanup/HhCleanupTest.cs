using System;
using System.Collections.Generic;
using Ts3Fixes;

// Offline self-check of HhCleanupCore (docs/588 B10 §13): every damaged state, each data-loss case also run through a
// model of the earlier rules, which must lose Sims there.
class Sim { public Hh Home; }
class Hh
{
    public string Name; public bool Special, Link = true, Played, Throws, Disposed, ThrowMove;
    public List<Sim> M = new List<Sim>();
}

class Town : IHhTown<Hh, Sim>
{
    public List<string> Log = new List<string>();
    public bool Special(Hh h) { return h.Special; }
    public List<Sim> Members(Hh h) { if (h.Throws) throw new Exception("x"); return h.M; }
    public bool HasLink(Hh h) { return h.Link; }
    public void MakeLink(Hh h) { h.Link = true; }
    public bool Played(Hh h) { return h.Played; }
    public Hh HomeOf(Sim s) { return s.Home; }
    public void SetHome(Sim s, Hh h) { s.Home = h; }
    public bool Known = true;
    public bool PlayedKnown() { return Known; }
    public void Move(Sim s, Hh from, Hh to) { if (from.ThrowMove) throw new Exception("m"); from.M.Remove(s); if (!to.M.Contains(s)) to.M.Add(s); s.Home = to; }
    public void Dispose(Hh h, Hh heir) { h.Disposed = true; }
    public void Note(Hh h, string what) { Log.Add(h.Name + ": " + what); }
    public void Error(Hh h, Exception e) { Log.Add(h.Name + ": error"); }
}

static class HhCleanupTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    static Hh H(string name, params Sim[] m)
    {
        Hh h = new Hh(); h.Name = name;
        foreach (Sim s in m) { h.M.Add(s); if (s != null) s.Home = h; }
        return h;
    }

    static List<Hh> Run(Hh tourist, params Hh[] hh)
    {
        List<Hh> all = new List<Hh>(hh);
        HhCleanupCore.Run(all, tourist, new Town());
        return all;
    }

    // Sims listed by no household that survives
    static int Lost(List<Hh> all, params Sim[] sims)
    {
        int n = 0;
        foreach (Sim s in sims) if (!all.Exists(delegate (Hh h) { return !h.Disposed && h.M.Contains(s); })) n++;
        return n;
    }

    static bool Once(List<Hh> all, Sim s) { int n = 0; foreach (Hh h in all) foreach (Sim x in h.M) if (x == s) n++; return n == 1; }

    // The earlier rule: a normal household with no link object or a duplicate member is disposed with its members.
    static void Old(List<Hh> all)
    {
        foreach (Hh h in all)
            if (!h.Special && (!h.Link || new HashSet<Sim>(h.M).Count < h.M.Count)) h.Disposed = true;
    }

    static void Main()
    {
        Sim a = new Sim(), b = new Sim(), c = new Sim(), d = new Sim();

        Hh x = H("dup", a, b, a);
        List<Hh> all = new List<Hh> { x }; Old(all);
        Check(Lost(all, a, b) == 2, "old: duplicate entry loses the household");
        x = H("dup", a, b, a); all = Run(null, x);
        Check(!x.Disposed && x.M.Count == 2 && Lost(all, a, b) == 0, "duplicate entry removed, household kept");

        x = H("nolink", a, b); x.Link = false; all = new List<Hh> { x }; Old(all);
        Check(Lost(all, a, b) == 2, "old: missing link loses the household");
        x = H("nolink", a, b); x.Link = false; all = Run(null, x);
        Check(!x.Disposed && x.Link && x.M.Count == 2, "missing link made again, household kept");

        // the same Sim in two households: larger unplayed first and second, the played one wins both ways
        for (int order = 0; order < 2; order++)
        {
            Hh big = H("big", a, b, c), small = H("small", d); small.M.Add(a); small.Played = true;
            all = order == 0 ? Run(null, big, small) : Run(null, small, big);
            Check(Once(all, a) && small.M.Contains(a) && a.Home == small && !big.Disposed && big.M.Count == 2 && Lost(all, a, b, c, d) == 0,
                "shared Sim, played smaller household keeps it, order " + order);
            big = H("big", a, b, c); small = H("small", d); small.M.Add(a);
            all = order == 0 ? Run(null, big, small) : Run(null, small, big);
            Check(Once(all, a) && big.M.Contains(a) && a.Home == big && !small.Disposed && small.M.Count == 1 && Lost(all, a, b, c, d) == 0,
                "shared Sim, unknown played: larger keeps it, unshared member stays, order " + order);
            Hh one = H("one", a, b), two = H("two", c); two.M.Add(a); one.M.Add(d); one.M.Remove(d); two.M.Add(d); a.Home = two;
            all = order == 0 ? Run(null, one, two) : Run(null, two, one);
            Check(Once(all, a) && Lost(all, a, b, c, d) == 0, "shared Sim, no Sim lost, order " + order);
        }
        Hh eq1 = H("eq1", a, b), eq2 = H("eq2", a, c);
        all = Run(null, eq1, eq2);
        Check(eq2.M.Contains(a) && !eq1.M.Contains(a) && eq1.M.Count == 1, "equal size: the household the Sim points to keeps it");

        Hh all4 = H("all", a, b, c), sub = H("sub", d); sub.M.Clear(); sub.M.Add(a); a.Home = sub;
        all = Run(null, all4, sub);
        Check(sub.Disposed && !all4.Disposed && Once(all, a) && a.Home == all4, "subset household emptied and disposed, Sim kept");

        Hh empty = H("empty"), noLinkEmpty = H("emptynolink"), special = H("special"); noLinkEmpty.Link = special.Link = false; special.Special = true;
        Run(null, empty, noLinkEmpty, special);
        Check(empty.Disposed && noLinkEmpty.Disposed, "empty households disposed as before");
        Check(!special.Disposed && !special.Link, "special household left alone");

        x = H("null", a, null, b); all = Run(null, x);
        Check(!x.Disposed && x.M.Count == 2, "null member removed, household kept");
        x = H("onlynull", (Sim)null); Run(null, x);
        Check(x.Disposed, "only null members: empty");

        Hh bad = H("bad", a); bad.Throws = true; bad.Link = false; Hh good = H("good", b, b);
        all = Run(null, bad, good, null);
        Check(!bad.Disposed && good.M.Count == 1, "a throwing household is kept and does not stop the others");

        Hh tour = H("tourist", c); tour.Special = true;
        all = Run(tour, tour);
        Check(tour.Disposed, "tourist household without World Adventures disposed as before");
        Hh norm = H("norm", a); tour = H("tourist", c); tour.Special = true; tour.M.Add(a);
        all = Run(tour, norm, tour);
        Check(norm.M.Contains(a) && a.Home == norm && !tour.M.Contains(a), "shared with the tourist household: the normal one keeps the Sim");

        // EA's re-home pass: a Sim pointing at another household that does not list it
        Hh from = H("from", a, b), to = H("to", c); a.Home = to;
        all = Run(null, from, to);
        Check(Once(all, a) && to.M.Contains(a), "stale home pointer: moved, listed once");
        from = H("from", a); a.Home = H("gone");
        all = Run(null, from);
        Check(!from.Disposed && from.M.Contains(a) && a.Home == from, "home pointer outside the list: repointed, not moved");

        // unknown played status (no set recorded): a shared Sim stays in both, nobody moves
        for (int order = 0; order < 2; order++)
        {
            Hh big = H("big", a, b, c), small = H("small", d); small.M.Add(a);
            Town u = new Town(); u.Known = false;
            HhCleanupCore.Run(order == 0 ? new List<Hh> { big, small } : new List<Hh> { small, big }, null, u);
            Check(big.M.Contains(a) && small.M.Contains(a) && u.Log.Count > 0, "unknown played: shared Sim stays in both and is logged, order " + order);
        }
        Hh mine = H("mine", a), far = H("far", c); a.Home = far; far.M.Add(a);
        Town un = new Town(); un.Known = false;
        a.Home = far;
        HhCleanupCore.Run(new List<Hh> { mine, far }, null, un);
        Check(mine.M.Contains(a), "unknown played: not moved out by the home pointer");
        mine = H("mine", a); far = H("far", c); a.Home = far; un = new Town(); un.Known = false;
        HhCleanupCore.Run(new List<Hh> { mine, far }, null, un);
        Check(mine.M.Contains(a) && a.Home == mine, "unknown played: stale pointer repointed, Sim stays");
        mine = H("played", a); mine.Played = true; far = H("far", c); a.Home = far;
        Run(null, mine, far);
        Check(mine.M.Contains(a) && a.Home == mine && !far.M.Contains(a), "played: stale pointer repointed, Sim not moved out");
        Hh p1 = H("p1", a, b), p2 = H("p2", c); p2.M.Add(a); p1.Played = p2.Played = true;
        Run(null, p1, p2);
        Check(p1.M.Contains(a) && p2.M.Contains(a), "two played households: neither loses the Sim");

        // the missing link is made before a repair that throws
        Hh half = H("half", a, b); half.Link = false; half.ThrowMove = true; far = H("far", c); a.Home = far;
        Run(null, half, far);
        Check(half.Link && !half.Disposed && half.M.Count == 2, "throw after partial repair: link made, household kept");

        // tourist household never keeps a shared Sim
        for (int order = 0; order < 2; order++)
        {
            Hh norm2 = H("norm", a), tour2 = H("tourist", b, c, d); tour2.Special = true; tour2.Played = true; tour2.M.Add(a);
            all = order == 0 ? Run(tour2, norm2, tour2) : Run(tour2, tour2, norm2);
            Check(norm2.M.Contains(a) && !tour2.M.Contains(a) && a.Home == norm2 && tour2.Disposed, "tourist never wins, order " + order);
            Hh threw = H("threw", a); threw.Throws = true; tour2 = H("tourist", c); tour2.Special = true; tour2.M.Add(a);
            all = order == 0 ? Run(tour2, threw, tour2) : Run(tour2, tour2, threw);
            Check(!tour2.Disposed, "tourist kept while the other owner cannot be read, order " + order);
        }

        // repairs are capped, disposals are not
        List<Hh> many = new List<Hh>();
        for (int i = 0; i < 50; i++) many.Add(H("dup", new Sim()));
        foreach (Hh h in many) h.M.Add(h.M[0]);
        for (int i = 0; i < 45; i++) many.Add(H("empty"));
        Town cap = new Town();
        HhCleanupCore.Run(many, null, cap);
        Check(cap.Log.FindAll(delegate (string l) { return l.Contains("disposed"); }).Count == 45, "every disposal logged");
        Check(cap.Log.Count == 85, "repair lines capped at 40: " + cap.Log.Count);

        // a failed move-in puts the old owner back
        string owner = "old"; bool threwOut = false;
        try { HhCleanupCore.HandOver(delegate { owner = null; }, delegate { throw new Exception("in"); }, delegate { owner = "old"; }); }
        catch (Exception) { threwOut = true; }
        Check(owner == "old" && threwOut, "failed move-in: old owner restored, error passed on");

        Town t = new Town();
        HhCleanupCore.Run(new List<Hh> { H("dup", a, a), H("empty") }, null, t);
        Check(t.Log.Count == 2, "one log line per repair and disposal: " + t.Log.Count);

        if (sFails > 0) { Console.WriteLine("hhcleanup: " + sFails + " FAIL"); Environment.Exit(1); }
        Console.WriteLine("hhcleanup: all checks passed");
    }
}
