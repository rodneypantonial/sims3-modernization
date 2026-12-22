using System;
using System.Collections.Generic;
using Ts3Fixes;

static class TokenPruneTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    sealed class Obj { public bool Dead; public string Name; public Obj(string n) { Name = n; } }
    static int sDeadCalls;
    static readonly Predicate<object> Dead = delegate (object o) { sDeadCalls++; Obj x = o as Obj; return x != null && x.Dead; };
    static long sNow = 1;

    // one full pass over four maps (null = absent) and no seen set work (the sets are below their size)
    static int Pass(TokenPruneCore c, Dictionary<ulong, object>[] maps, ICollection<ulong> outLots, int cap)
    {
        sNow += TokenPruneCore.kEveryUs;
        int dropped = 0, steps = 0;
        Check(c.Due(sNow), "a pass is due after a minute");
        while (c.Active && c.Phase < TokenPruneCore.kMaps && steps++ < 1000) dropped += c.StepMap(maps[c.Phase], Dead, c.MinOut(outLots), cap, sNow);
        Dictionary<ulong, bool> empty = new Dictionary<ulong, bool>();
        List<ulong> drop = new List<ulong>();
        while (c.Active && steps++ < 1000) c.StepSeen(empty, delegate (ulong k) { return true; }, drop, cap, sNow);
        Check(!c.Active, "the pass ends");
        return dropped;
    }

    static Dictionary<ulong, object>[] One(Dictionary<ulong, object> m) { return new Dictionary<ulong, object>[] { m, null, null, null }; }

    static void Main()
    {
        // slots: names only
        Check(!TokenPruneCore.SlotReal(TokenPruneCore.kSlotTbd) && !TokenPruneCore.SlotReal(TokenPruneCore.kSlotPruned) && !TokenPruneCore.SlotReal(TokenPruneCore.kSlotSeenFull), "every slot is a placeholder");
        Check(TokenPruneCore.SlotReal(0), "a picked slot is real");
        // the rule
        Check(!TokenPruneCore.Prunable(1, 1), "seen dead at the lot's own seed count: kept");
        Check(TokenPruneCore.Prunable(1, 2) && TokenPruneCore.Prunable(3, int.MaxValue), "every out lot seeded after: dropped");
        Check(!TokenPruneCore.Prunable(0, 0), "a lot without a number blocks");

        // 1. referenced token kept; 2. dropped once no out lot can name it
        {
            TokenPruneCore c = new TokenPruneCore();
            Obj x = new Obj("x"), y = new Obj("y");
            Dictionary<ulong, object> m = new Dictionary<ulong, object>();
            List<ulong> outLots = new List<ulong>();
            c.SeedLot(0xA); m[1] = x; m[2] = y; outLots.Add(0xA);   // lot A's seed names x and y
            Check(c.Seeds == 1 && c.MinOut(outLots) == 1, "seed numbers");
            Check(Pass(c, One(m), outLots, 2048) == 0 && m.Count == 2, "live entries kept");
            x.Dead = true;
            Check(Pass(c, One(m), outLots, 2048) == 0 && m.ContainsKey(1) && c.DeadTracked(0) == 1, "first sight of a dead entry: kept, remembered");
            Check(c.LastDeadKept == 1, "dead kept gauge");
            Check(Pass(c, One(m), outLots, 2048) == 0 && m.ContainsKey(1), "lot A (seeded before the sight) is out: kept");
            c.SeedLot(0xB); outLots.Add(0xB);   // lot B out after the sight; A still out
            Check(Pass(c, One(m), outLots, 2048) == 0 && m.ContainsKey(1), "the oldest out lot still blocks");
            outLots.Remove(0xA);   // A paged in
            Check(Pass(c, One(m), outLots, 2048) == 1 && !m.ContainsKey(1) && m.ContainsKey(2), "every out lot seeded after the sight: dropped, live kept");
            Check(c.Pruned == 1 && c.DeadTracked(0) == 0, "pruned count, sighting gone");
            // a lot re-seeded: its new number counts
            y.Dead = true;
            Pass(c, One(m), outLots, 2048);   // sight at seed count 2 (B = 2)
            Check(m.ContainsKey(2), "y kept: B was seeded at the sight's count");
            c.SeedLot(0xB);   // B paged in and out again: 3
            Check(Pass(c, One(m), outLots, 2048) == 1 && m.Count == 0, "re-seeded lot no longer blocks");
            // no lot out: every dead entry goes once seen
            Obj z = new Obj("z"); z.Dead = true; m[3] = z;
            List<ulong> none = new List<ulong>();
            Check(c.MinOut(none) == int.MaxValue, "no lot out");
            Check(Pass(c, One(m), none, 2048) == 0 && Pass(c, One(m), none, 2048) == 1, "no lot out: seen, then dropped");
        }

        // 3. a lot without a seed number (seeded while off) blocks every drop
        {
            TokenPruneCore c = new TokenPruneCore();
            Obj x = new Obj("x"); x.Dead = true;
            Dictionary<ulong, object> m = new Dictionary<ulong, object>(); m[1] = x;
            List<ulong> outLots = new List<ulong>(); outLots.Add(0xC);
            c.SeedLot(0xD); outLots.Add(0xD);
            Check(c.MinOut(outLots) == 0, "unknown lot: 0");
            Pass(c, One(m), outLots, 2048); c.SeedLot(0xD);
            Check(Pass(c, One(m), outLots, 2048) == 0 && m.Count == 1, "unknown lot out: nothing dropped");
        }

        // 4. the key written again with another object forgets the sighting
        {
            TokenPruneCore c = new TokenPruneCore();
            Obj a = new Obj("a"), b = new Obj("b");
            Dictionary<ulong, object> m = new Dictionary<ulong, object>(); m[7] = a;
            List<ulong> outLots = new List<ulong>();
            a.Dead = true;
            c.SeedLot(1); outLots.Add(1);
            Pass(c, One(m), outLots, 2048);   // a seen dead at count 1
            c.SeedLot(2); outLots.Clear(); outLots.Add(2);
            m[7] = b; b.Dead = true;   // seed 2 wrote b (alive then), b died since
            Check(Pass(c, One(m), outLots, 2048) == 0 && m[7] == (object)b, "another object under the key: a new sighting, kept");
            c.SeedLot(3); outLots.Clear(); outLots.Add(3);
            Check(Pass(c, One(m), outLots, 2048) == 1, "then dropped by the rule");
            // a sighting whose key left the map is cleaned at the end of the map's pass
            Obj d = new Obj("d"); d.Dead = true; m[8] = d;
            Pass(c, One(m), outLots, 2048);
            Check(c.DeadTracked(0) == 1, "d remembered");
            m.Remove(8);
            Pass(c, One(m), outLots, 2048);
            Check(c.DeadTracked(0) == 0, "stale sighting cleaned");
            // a new map instance (dropped and made again) starts clean
            Dictionary<ulong, object> m2 = new Dictionary<ulong, object>(); Obj e = new Obj("e"); e.Dead = true; m2[9] = e;
            Pass(c, One(m2), outLots, 2048);
            Check(m2.Count == 1 && c.DeadTracked(0) == 1, "new map: first sight");
            Pass(c, One(null), outLots, 2048);
            Check(c.DeadTracked(0) == 0, "map gone: sightings dropped");
        }

        // 5. cap honoured: at most cap entries examined per step, the pass resumes where it stopped
        {
            TokenPruneCore c = new TokenPruneCore();
            Dictionary<ulong, object> m = new Dictionary<ulong, object>();
            for (ulong i = 0; i < 5000; i++) { Obj o = new Obj("o"); o.Dead = (i % 2) == 0; m[i] = o; }
            List<ulong> none = new List<ulong>();
            sNow += TokenPruneCore.kEveryUs;
            c.Due(sNow);
            int steps = 0;
            while (c.Active && c.Phase == 0)
            {
                sDeadCalls = 0;
                c.StepMap(m, Dead, c.MinOut(none), 1000, sNow);
                Check(sDeadCalls <= 1000, "step examined " + sDeadCalls + " > cap");
                steps++;
            }
            Check(steps == 5, "5000 entries at cap 1000: 5 steps, was " + steps);
            Check(c.DeadTracked(0) == 2500, "every dead entry seen once: " + c.DeadTracked(0));
            c.Skip(sNow); c.Skip(sNow); c.Skip(sNow); c.Skip(sNow); c.Skip(sNow);
            Check(!c.Active, "skip ends the pass");
            sNow += TokenPruneCore.kEveryUs;
            c.Due(sNow); steps = 0; int dropped = 0;
            while (c.Active && c.Phase == 0) { sDeadCalls = 0; dropped += c.StepMap(m, Dead, c.MinOut(none), 1000, sNow); Check(sDeadCalls <= 1000, "cap on the dropping pass"); steps++; }
            Check(dropped == 2500 && m.Count == 2500, "the resumed pass drops every dead entry once: " + dropped + " left " + m.Count);
            Check(steps == 5, "cursor keeps place after drops: " + steps + " steps");
        }

        // 6. cadence: one pass a minute
        {
            TokenPruneCore c = new TokenPruneCore();
            long t = 5000000000;
            Check(c.Due(t) && c.Passes == 1, "first pass at once");
            for (int i = 0; i < TokenPruneCore.kPhases; i++) c.Skip(t);
            Check(!c.Active && !c.Due(t + 1) && !c.Due(t + TokenPruneCore.kEveryUs - 1), "no pass before the minute");
            Check(c.Due(t + TokenPruneCore.kEveryUs) && c.Passes == 2, "next pass after the minute");
        }

        // 7. seen sets: below the size nothing, past it or asked: dead ids go, capped
        {
            TokenPruneCore c = new TokenPruneCore();
            Dictionary<ulong, bool> s = new Dictionary<ulong, bool>();
            for (ulong i = 0; i < 100; i++) s[i] = true;
            Predicate<ulong> odd = delegate (ulong k) { return (k & 1) == 1; };
            List<ulong> drop = new List<ulong>();
            sNow += TokenPruneCore.kEveryUs; c.Due(sNow);
            for (int i = 0; i < TokenPruneCore.kMaps; i++) c.Skip(sNow);
            Check(c.StepSeen(s, odd, drop, 2048, sNow) == 0 && s.Count == 100, "small set left alone");
            c.Skip(sNow);
            c.AskSeen();
            sNow += TokenPruneCore.kEveryUs; c.Due(sNow);
            for (int i = 0; i < TokenPruneCore.kMaps; i++) c.Skip(sNow);
            int n = 0, steps = 0;
            while (c.Active && c.Phase == TokenPruneCore.kMaps) { n += c.StepSeen(s, odd, drop, 30, sNow); steps++; }
            Check(n == 50 && s.Count == 50 && c.SeenPruned == 50, "asked: dead ids dropped " + n);
            Check(steps == 4, "seen cap 30 over 100: 4 steps, was " + steps);
            for (int i = 0; i < 3; i++) c.Skip(sNow);
            Check(!c.SeenWanted(10), "the ask ends with its pass");
            Check(c.SeenWanted(TokenPruneCore.kSeenFrom) && !c.SeenWanted(TokenPruneCore.kSeenFrom - 1), "size threshold");
        }

        // 8. quit clears our own state
        {
            TokenPruneCore c = new TokenPruneCore();
            Obj x = new Obj("x"); x.Dead = true;
            Dictionary<ulong, object> m = new Dictionary<ulong, object>(); m[1] = x;
            List<ulong> outLots = new List<ulong>(); c.SeedLot(0xA); outLots.Add(0xA);
            Pass(c, One(m), outLots, 2048);
            Check(c.DeadTracked(0) == 1 && c.MinOut(outLots) == 1, "state before quit");
            c.Quit();
            Check(c.DeadTracked(0) == 0, "quit: sightings gone");
            Check(c.MinOut(outLots) == 0 && c.Seeds == 0, "quit: seed numbers gone");
            Check(!c.Active && c.Due(1), "quit: a pass may start at once in the next world");
            string l = c.Line("quit", 12);
            Check(l.StartsWith("tokenprune: quit passes=") && l.Contains(" tokens=12 ") && l.Contains(" seenfull="), "summary line");
        }

        Console.WriteLine(sFails == 0 ? "tokenprune selftest: PASS" : "tokenprune selftest: " + sFails + " FAIL");
        Environment.Exit(sFails == 0 ? 0 : 1);
    }
}
