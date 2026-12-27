using System;
using Ts3Fixes;

static class FarEventCoreTest
{
    static int sFails;
    static void Is(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    static FevRec Ev(ulong lot, long start, long end)
    {
        FevRec r = new FevRec();
        r.Kind = FevKind.Wedding; r.Lot = lot; r.Host = 7; r.Start = start; r.End = end;
        return r;
    }

    static void Book()
    {
        Is(FevCore.World("a") != FevCore.World("b") && FevCore.World(null) == FevCore.World(""), "world hash");
        FevBook b = new FevBook();
        FevRec r = Ev(5, 100, 200);
        Is(b.Add(r, 1) && r.Seed == FevCore.Seed(1, r.Kind, 5, 7, 100) && r.Key != 0, "add sets seed and key");
        r.Phase = FevPhase.Ended;
        Is(!b.Add(Ev(5, 100, 200), 1) && b.Count == 1 && b.All()[0].Phase == FevPhase.Ended, "add is idempotent");
        FevRec other = Ev(5, 100, 200); other.Sub = 1;
        Is(b.Add(other, 1), "sub is part of the key");
        b.Clear();
        Is(!b.Add(null, 1) && b.Count == 0, "clear and null");

        FevRec late = Ev(1, 0, 300), early = Ev(2, 0, 200), live = Ev(3, 0, 100);
        late.Phase = early.Phase = FevPhase.Held; live.Phase = FevPhase.Live;
        b.Add(late, 1); b.Add(early, 1); b.Add(live, 1);
        Is(b.NextEnd() == 200, "next end is the earliest held");
        Is(b.Due(199).Count == 0 && b.Due(200).Count == 1, "due at the end, held only");
        Is(b.Due(300).Count == 2 && b.Due(300)[0] == early, "due in end order");
        b.Drop(early.Key); b.Drop(late.Key);
        Is(b.NextEnd() == long.MaxValue, "nothing held");

        Is(!b.Holds(3, 50), "unviewed live event holds nothing");
        live.Flags = FevFlags.Viewed;
        Is(b.Holds(3, 50) && !b.Holds(3, 100) && !b.Holds(4, 50), "viewed live event holds its lot to the end");
        live.Flags = FevFlags.None; live.Phase = FevPhase.Staging;
        Is(b.Holds(3, 500), "staging holds");

        b.HoldLot(9, 50); b.Claim(8, 50);
        Is(b.Holds(9, 49) && b.Claimed(8, 49), "hold and claim");
        Is(!b.Holds(9, 50) && !b.Claimed(8, 50) && b.LotHolds == 0 && b.Claims == 0, "expired entries are removed");
        b.HoldLot(9, 50); b.Claim(8, 50); b.HoldLot(9, 0); b.Claim(8, 0);
        Is(b.LotHolds == 0 && b.Claims == 0, "until 0 releases");
    }

    static FevRec Rec(ulong seed)
    {
        ulong[] g = new ulong[20];
        for (int i = 0; i < g.Length; i++) g[i] = 1000UL + (ulong)i;
        return new FevRec { Seed = seed, Guests = g, Start = 100000, End = 100000 + 240 * 100, Phase = FevPhase.Held };
    }

    static string Text(FevState s)
    {
        string t = s.Phase + " " + s.Present;
        foreach (FevGuest g in s.Guests) t += " " + g.Id + ":" + g.Here + ":" + g.Activity + ":" + g.Spot;
        return t;
    }

    static int Main()
    {
        FevTable t = new FevTable { Minute = 100, ArriveMin = 60, LeaveMin = 30, Activity = new[] { 7, 8, 9 }, Weight = new[] { 1, 0, 3 } };
        FevRec r = Rec(FevCore.Seed(1, FevKind.Wedding, 2, 3, 100000));
        ulong s0 = FevCore.Seed(1, FevKind.Wedding, 2, 3, 100000);
        Is(r.Seed == s0, "seed: same inputs, same seed");
        Is(s0 != FevCore.Seed(9, FevKind.Wedding, 2, 3, 100000) && s0 != FevCore.Seed(1, FevKind.Prom, 2, 3, 100000)
            && s0 != FevCore.Seed(1, FevKind.Wedding, 9, 3, 100000) && s0 != FevCore.Seed(1, FevKind.Wedding, 2, 9, 100000)
            && s0 != FevCore.Seed(1, FevKind.Wedding, 2, 3, 100001), "seed: every input counts");

        long mid = r.Start + 120 * 100;
        Is(Text(FevCore.StateAt(r, t, mid)) == Text(FevCore.StateAt(Rec(r.Seed), t, mid)), "state: same inputs, same answer");
        Is(Text(FevCore.StateAt(r, t, mid)) != Text(FevCore.StateAt(Rec(r.Seed + 1), t, mid)), "state: the seed counts");
        Is(FevCore.StateAt(r, t, r.Start - 1).Present == 0, "nobody before the start");
        Is(FevCore.StateAt(r, t, mid).Present == 20, "all there between the windows");
        int early = FevCore.StateAt(r, t, r.Start + 30 * 100).Present, late = FevCore.StateAt(r, t, r.End - 15 * 100).Present;
        Is(early > 0 && early < 20, "arrivals are spread: " + early);
        Is(late > 0 && late < 20, "leaving is spread: " + late);
        FevState end = FevCore.StateAt(r, t, r.End);
        Is(end.Phase == FevPhase.Ended && end.Present == 0, "ended at End");
        Is(FevCore.StateAt(r, t, mid).Phase == FevPhase.Held, "phase is the record's");

        // activities: stable inside a 30 minute slot, changing across slots, zero weight never drawn
        FevState a = FevCore.StateAt(r, t, r.Start + 120 * 100), b = FevCore.StateAt(r, t, r.Start + 149 * 100), c = FevCore.StateAt(r, t, r.Start + 150 * 100);
        Is(Text(a) == Text(b), "one answer per slot");
        Is(Text(a) != Text(c), "slots differ");
        int n9 = 0;
        foreach (FevGuest g in a.Guests) { Is(g.Activity == 7 || g.Activity == 9, "weighted draw " + g.Activity); Is(g.Spot >= 0, "spot"); if (g.Activity == 9) n9++; }
        Is(n9 > 10, "weights count: " + n9);
        Is(FevCore.StateAt(r, t, r.Start - 1).Guests[0].Activity == -1, "no activity when not here");
        r.Guests = null;
        Is(FevCore.StateAt(r, t, mid).Guests.Length == 0, "no guest list");

        Is(FevCore.MayHold(r, mid, 500), "an NPC event may be held");
        r.Flags = FevFlags.Hh;
        Is(FevCore.MayHold(r, r.Start - 501, 500), "live only: clouded before the lead window");
        Is(!FevCore.MayHold(r, r.Start - 500, 500) && !FevCore.MayHold(r, mid, 500), "live only: not from the lead window on");
        r.Flags = FevFlags.None; r.Phase = FevPhase.Ended;
        Is(!FevCore.MayHold(r, mid, 500), "ended holds nothing");

        double roll = FevCore.Roll(r, 1);
        Is(roll >= 0 && roll < 1 && roll == FevCore.Roll(Rec(r.Seed), 1), "roll: in range and repeatable");
        Is(roll != FevCore.Roll(r, 2) && roll != FevCore.Roll(Rec(r.Seed + 1), 1), "roll: salt and seed count");
        Is(FevCore.Clash(2, 2) && !FevCore.Clash(1, 2) && FevCore.Clash(-1, 2) && FevCore.Clash(2, -1), "adapter clash");

        Is(FevCore.StateAt(Rec(1), null, mid).Present == 20, "null table");
        FevTable bad = new FevTable { Minute = 100, ArriveMin = -1, LeaveMin = -1, Activity = new int[] { 7 }, Weight = new int[] { -5, 3 } };
        Is(FevCore.StateAt(Rec(1), bad, mid).Present == 20, "negative windows");
        bad.Weight = new int[] { 1, 1000 };
        foreach (FevGuest g in FevCore.StateAt(Rec(1), bad, mid).Guests) Is(g.Activity == 7, "short activity list");

        Book();
        if (sFails == 0) Console.WriteLine("farevents core ok");
        return sFails == 0 ? 0 : 1;
    }
}
