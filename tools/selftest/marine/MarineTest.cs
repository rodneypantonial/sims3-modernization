using System;
using System.Collections.Generic;
using Ts3Fixes;

class W : CloudedMarineCore.IWorld
{
    public sealed class A { public string Name = "shark"; public bool Ea = true, Attack, Gone; public List<object> Users = new List<object>(); }
    public sealed class S { public bool Player, Dying, Stuck; public string Name = "npc"; }
    public List<A> Animals_ = new List<A>();
    public bool Household, Stays;
    public long Now, DestroyUs, CancelUs;
    public bool HouseholdArrives;
    public List<string> Calls = new List<string>(), Logs = new List<string>();
    public long NowUs() { return Now; }
    public List<object> Animals() { List<object> r = new List<object>(); foreach (A a in Animals_) if (!a.Gone) r.Add(a); return r; }
    public bool PlayerOnLot() { return Household; }
    public bool EaClass(object a) { return ((A)a).Ea; }
    public List<object> Users(object a) { return new List<object>(((A)a).Users); }
    public bool Player(object s) { return ((S)s).Player; }
    public bool Dying(object s) { return ((S)s).Dying; }
    public bool AttackState(object a) { return ((A)a).Attack; }
    public string Line(object a) { return ((A)a).Name; }
    public void DisableAttack(object a) { Calls.Add("disable"); }
    public void Mark(object a) { Calls.Add("mark"); }
    public void ClearRoute(object a) { Calls.Add("clear"); }
    public void Cancel(object s) { Calls.Add("cancel"); Now += CancelUs; }
    public bool Free(object s, object a) { return !((S)s).Stuck; }
    public void Destroy(object a) { Calls.Add("destroy"); Now += DestroyUs; if (!Stays) ((A)a).Gone = true; }
    public void DropJigs() { Calls.Add("jigs"); }
    public void Log(string line) { Logs.Add(line); }
}

static class MarineTest
{
    static int sBad;
    static void Check(bool ok, string what) { if (!ok) { Console.WriteLine("FAIL " + what); sBad++; } }
    static string Go(W w, out int steps)
    {
        string[] why = new string[1]; steps = 0;
        IEnumerator<bool> it = CloudedMarineCore.Run(w, why);
        while (it.MoveNext()) { w.Now += 20000; if (w.HouseholdArrives) w.Household = true; if (++steps > 100) { Check(false, "endless"); break; } }
        return why[0];
    }
    static W One(bool attack, params W.S[] users)
    {
        W w = new W(); W.A a = new W.A(); a.Attack = attack;
        foreach (W.S s in users) a.Users.Add(s);
        w.Animals_.Add(a); return w;
    }
    static string Calls(W w) { return string.Join(",", w.Calls.ToArray()); }
    static void Kept(W w, string what)
    {
        int n; string why = Go(w, out n);
        Check(why != null && w.Calls.Count == 0, what + ": kept, nothing touched (" + why + " / " + Calls(w) + ")");
    }

    static int Main()
    {
        int n;
        W w = new W();
        Check(Go(w, out n) == null && w.Calls.Count == 0 && w.Logs.Count == 0 && n == 0, "no animals, no work");

        w = One(false);
        Check(Go(w, out n) == null && Calls(w) == "disable,destroy" && n == 0, "rest: destroyed, no mark, no step " + Calls(w));
        Check(w.Logs.Count == 2 && w.Logs[0].StartsWith("removed shark") && w.Logs[1].StartsWith("time us=0 "), "one line per removal and the time");

        w = One(true, new W.S());
        Check(Go(w, out n) == null && Calls(w) == "disable,mark,clear,cancel,destroy,jigs" && n == 1, "attack: order " + Calls(w) + " steps=" + n);

        w = One(true);   // AttackInit before any interaction: IsAttacking alone would say false
        Check(Go(w, out n) == null && Calls(w) == "disable,mark,clear,destroy,jigs" && n == 1, "attack state without user is busy " + Calls(w));

        w = One(false, new W.S());   // watched
        Check(Go(w, out n) == null && Calls(w) == "disable,mark,clear,cancel,destroy,jigs", "watched is busy " + Calls(w));

        W.S stuck = new W.S(); stuck.Stuck = true;
        w = One(true, stuck);
        string why = Go(w, out n);   // a marked shark is motionless: it goes anyway, the lot stays for this scan
        Check(why != null && Calls(w) == "disable,mark,clear,cancel,destroy,jigs" && n > 1 && n < 20, "NPC not free: removed, lot kept " + Calls(w) + " steps=" + n);
        w.Calls.Clear();
        Check(Go(w, out n) == null && w.Calls.Count == 0, "next scan finds no animal");

        W.S hh = new W.S(); hh.Player = true;
        Kept(One(true, new W.S(), hh), "household Sim in the queue");
        w = One(false); w.Household = true; Kept(w, "household Sim on the lot");
        w = One(false); w.Animals_[0].Ea = false; Kept(w, "mod subclass");
        Check(w.Logs.Count == 1 && w.Logs[0].StartsWith("kept "), "mod subclass logged");
        W.S dying = new W.S(); dying.Dying = true;
        Kept(One(true, dying), "dying NPC");

        w = One(true, new W.S()); W.A second = new W.A(); second.Users.Add(hh); w.Animals_.Add(second);
        Kept(w, "household Sim uses the second animal");

        w = One(true, new W.S()); w.Animals_.Add(new W.A()); w.HouseholdArrives = true;   // arrives while the cancel runs
        why = Go(w, out n);
        Check(why != null && w.Animals_[0].Gone && !w.Animals_[1].Gone && w.Calls.Contains("jigs"),
            "household arrives: the marked shark still goes, the resting one stays, lot kept " + Calls(w));

        w = One(false); w.DestroyUs = 60000; w.Animals_.Add(new W.A()); w.Animals_.Add(new W.A());
        Check(Go(w, out n) == null && n == 2 && w.Animals().Count == 0, "budget: the rest goes on in the next steps, steps=" + n);
        Check(w.Logs[w.Logs.Count - 1] == "time us=60000 total-us=180000 steps=3", "budget: time logged " + w.Logs[w.Logs.Count - 1]);

        w = One(false); w.DestroyUs = 60000; w.Animals_.Add(new W.A()); w.HouseholdArrives = true;
        Check(Go(w, out n) != null && w.Animals().Count == 1, "budget: household between steps, the rest stays");

        w = One(true, new W.S()); w.CancelUs = 60000;
        W.A two = new W.A(); two.Attack = true; two.Users.Add(new W.S()); w.Animals_.Add(two);
        Check(Go(w, out n) == null && n == 2, "budget: cancels split over steps, steps=" + n);

        w = One(true, new W.S()); w.CancelUs = 60000; two = new W.A(); two.Attack = true; w.Animals_.Add(two); w.HouseholdArrives = true;
        Check(Go(w, out n) != null && w.Animals_[0].Gone && !w.Animals_[1].Gone, "budget: household between cancels, the marked shark goes");

        w = One(false); w.Stays = true;
        Check(Go(w, out n) != null, "animal still there after Destroy: kept");

        Console.WriteLine(sBad == 0 ? "OK marine core" : "marine core: " + sBad + " failed");
        return sBad == 0 ? 0 : 1;
    }
}
