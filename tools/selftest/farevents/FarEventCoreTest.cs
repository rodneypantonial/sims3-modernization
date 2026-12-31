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
        FevBook fb = new FevBook();
        FevRec r = Ev(5, 100, 200);
        Is(fb.Add(r, 1) && r.Seed == FevCore.Seed(1, r.Kind, 5, 7, 100) && r.Key != 0, "add sets seed and key");
        r.Phase = FevPhase.Ended;
        Is(!fb.Add(Ev(5, 100, 200), 1) && fb.Count == 1 && fb.All()[0].Phase == FevPhase.Ended, "add is idempotent");
        FevRec other = Ev(5, 100, 200); other.Sub = 1;
        Is(fb.Add(other, 1), "sub is part of the key");
        fb.Clear();
        Is(!fb.Add(null, 1) && fb.Count == 0, "clear and null");

        FevRec late = Ev(1, 0, 300), early = Ev(2, 0, 200), live = Ev(3, 0, 100);
        late.Phase = early.Phase = FevPhase.Held; live.Phase = FevPhase.Live;
        fb.Add(late, 1); fb.Add(early, 1); fb.Add(live, 1);
        Is(fb.NextEnd() == 200, "next end is the earliest held");
        Is(fb.Due(199).Count == 0 && fb.Due(200).Count == 1, "due at the end, held only");
        Is(fb.Due(300).Count == 2 && fb.Due(300)[0] == early, "due in end order");
        fb.Drop(early.Key); fb.Drop(late.Key);
        Is(fb.NextEnd() == long.MaxValue, "nothing held");

        Is(!fb.Holds(3, 50), "unviewed live event holds nothing");
        Is(fb.Running(3, 50) && !fb.Running(3, 100) && !fb.Running(4, 50), "a live event runs on its lot to the end");
        live.Far = true;
        Is(!fb.Running(3, 50), "a withdrawn event is not on the lot");
        live.Far = false;
        live.Flags = FevFlags.Viewed;
        Is(fb.Holds(3, 50) && !fb.Holds(3, 100) && !fb.Holds(4, 50), "viewed live event holds its lot to the end");
        live.Flags = FevFlags.None; live.Phase = FevPhase.Staging;
        Is(fb.Holds(3, 500), "staging holds");

        fb.HoldLot(9, 50); fb.Claim(8, 50);
        Is(fb.Holds(9, 49) && fb.Claimed(8, 49), "hold and claim");
        Is(!fb.Holds(9, 50) && !fb.Claimed(8, 50) && fb.LotHolds == 0 && fb.Claims == 0, "expired entries are removed");
        fb.HoldLot(9, 50); fb.Claim(8, 50); fb.HoldLot(9, 0); fb.Claim(8, 0);
        Is(fb.LotHolds == 0 && fb.Claims == 0, "until 0 releases");
        fb.HoldLot(9, 80, 1); fb.Claim(8, 80, 1); fb.HoldLot(9, 50, 1); fb.Claim(8, 50, 1);
        Is(fb.Holds(9, 79) && fb.Claimed(8, 79), "same event keeps the later end");
        fb.HoldLot(9, 90, 1); fb.Claim(8, 90, 1);
        Is(fb.Holds(9, 89) && fb.Claimed(8, 89), "same event extends");
        fb.HoldLot(9, 50, 2); fb.Claim(8, 50, 2);
        Is(fb.Holds(9, 89) && fb.Claimed(8, 89), "another event cuts nothing");
        fb.HoldLot(9, 0, 1); fb.Claim(8, 0, 1); fb.HoldLot(9, 0, 2); fb.Claim(8, 0, 2);
        fb.HoldLot(9, 80); fb.Claim(8, 80); fb.HoldLot(9, 50); fb.Claim(8, 50);
        Is(!fb.Holds(9, 50) && !fb.Claimed(8, 50), "no key overwrites its own");
        fb.HoldLot(9, 80, 1); fb.Claim(8, 80, 1); fb.HoldLot(9, 0, 2); fb.Claim(8, 0); Is(fb.LotHolds == 1 && fb.Claims == 1, "release needs the key"); Is(fb.ClaimedByOther(8, 0, 2) && !fb.ClaimedByOther(8, 0, 1), "claimed by another"); fb.HoldLot(9, 0, 1); fb.Claim(8, 0, 1);
        Is(fb.LotHolds == 0 && fb.Claims == 0, "release frees a longer claim");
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

    // EA's own (not held) events: deadline, stage rule, count and claim release, a record rebuilt after a load
    static void Live()
    {
        Is(!FevCore.Over(FevCore.kLiveCapUs - 1, true) && FevCore.Over(FevCore.kLiveCapUs, true), "live deadline");
        Is(!FevCore.Over(FevCore.kLiveCapUs, false) && FevCore.Over(FevCore.kStageCapUs, false), "held ceiling");
        Is(FevCore.Stages(FevPhase.Held, null) && FevCore.Stages(FevPhase.Planned, true), "stages");
        Is(!FevCore.Stages(FevPhase.Planned, null) && !FevCore.Stages(FevPhase.Planned, false) && !FevCore.Stages(FevPhase.Live, true), "stages not");
        FevBook k = new FevBook();
        FevRec r = new FevRec(); r.Lot = 9; r.Host = 1; r.Guests = new ulong[] { 2 }; r.Start = 100; r.End = 200;
        k.Add(r, 1);
        Is(k.Stageable(9, 150, x => true) == r, "a planned record may take the stage");
        // page-in hold: (phase, StageLive, household or selected there, camera in ring, somebody heading there)
        Is(FevCore.HoldsPageIn(FevPhase.Planned, true, true, false, false, false), "a far owed lot is held back");
        Is(!FevCore.HoldsPageIn(FevPhase.Planned, true, true, false, true, false), "camera inside the ring pages in");
        Is(!FevCore.HoldsPageIn(FevPhase.Planned, true, true, true, false, false) && !FevCore.HoldsPageIn(FevPhase.Planned, true, true, false, false, true), "household there or on the way pages in");
        Is(!FevCore.HoldsPageIn(FevPhase.Planned, false, true, false, false, false) && !FevCore.HoldsPageIn(FevPhase.Planned, null, true, false, false, false) && !FevCore.HoldsPageIn(FevPhase.Held, true, true, false, false, false), "nothing owed, nothing held back");
        Is(!FevCore.HoldsPageIn(FevPhase.Planned, true, false, false, false, false), "a cancelled event holds nothing back");
        Is(k.Stageable(9, r.Start - 1, x => true) == null && k.Stageable(9, r.End, x => true) == null, "an event not due holds nothing back");
        Is(k.HasDue(9, r.Start) && !k.HasDue(8, r.Start) && !k.HasDue(9, r.Start - 1) && !k.HasDue(9, r.End), "only a due record of the lot");
        r.Phase = FevPhase.Ended; Is(!k.HasDue(9, 150), "an ended record holds nothing");
        r.Phase = FevPhase.Staging; r.Built = 2; k.Claim(1, 200, r.Key); k.Claim(2, 200, r.Key);
        Is(k.Room(150) == FevCore.kD6MaxViewGuests - 2 && k.Holds(9, 150), "live build counted and lot held");
        r.Phase = FevPhase.Live; r.Flags = FevFlags.Viewed | FevFlags.Own;
        Is(k.Room(150) == FevCore.kD6MaxViewGuests - 2 && k.Holds(9, 150), "shown live event counted and held");
        k.Unstage(r);
        Is(r.Phase == FevPhase.Planned && r.Built == 0 && !k.Claimed(1, 150) && !k.Claimed(2, 150) && !k.Holds(9, 150)
            && k.Room(150) == FevCore.kD6MaxViewGuests && k.Count == 1, "unstage frees all, record stays");
        FevBook after = new FevBook();   // a load: the book is memory only
        FevRec again = new FevRec(); again.Lot = 9; again.Host = 1; again.Guests = r.Guests; again.Start = 100; again.End = 200;
        after.Add(again, 1);
        Is(again.Key == r.Key && again.Phase == FevPhase.Planned && after.Claims == 0 && after.LotHolds == 0 && !after.Holds(9, 150), "nothing leaks over a load");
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

        {
            FevRec fa = Rec(1); fa.Host = 5; fa.Lot = 9; fa.Guests = new ulong[] { 5, 6, 7 }; fa.Start = 1000; fa.End = 2000;
            FevState st = new FevState(); st.Guests = new FevGuest[3];
            st.Guests[0].Id = 5; st.Guests[0].Here = true; st.Guests[1].Id = 6; st.Guests[1].Here = true; st.Guests[2].Id = 7;
            Is(string.Join(",", FevCore.StageList(fa, st, 20).ConvertAll(x => x.ToString()).ToArray()) == "5,6", "stage list: host first, present only");
            Is(FevCore.StageList(fa, st, 1).Count == 1 && FevCore.StageList(fa, st, 1)[0] == 5, "stage list: room");
            FevBook fb = new FevBook(); fb.Add(fa, 1);
            fa.Phase = FevPhase.Held; Is(fb.Participant(5) && fb.Participant(6) && !fb.Participant(8), "participant");
            fa.Phase = FevPhase.Live; Is(!fb.Participant(6), "a running event takes nobody");
            fa.Built = 3; Is(fb.Room(1500) == 17 && fb.Room(2000) == 20, "room");
            Is(fb.Room(1500, 4) == 13 && fb.Room(2000, 25) == 0, "room: hidden bodies waiting for a take count");
            fa.Flags = FevFlags.Hh; Is(fb.Holds(9, 900, 100) && !fb.Holds(9, 899, 100) && !fb.Holds(9, 2000, 100), "live only holds from the lead window");
        }
        {   // lane F3 (FarEventNpcParty.cs): at most 20 bodies with EA's bring
            FevRec n = Rec(1); n.Host = 5; n.Lot = 9; n.Guests = new ulong[30]; for (int i = 0; i < 30; i++) n.Guests[i] = (ulong)(100 + i);
            n.Start = 1000; n.End = 2000;
            FevBook nb = new FevBook(); nb.Add(n, 1);
            ulong[] none = new ulong[0];
            Is(NpcCap.FevNpcRoom(nb, n, none, 1500) + 1 == 20, "npc cap: unstaged, host + guests = 20");
            n.Phase = FevPhase.Live; n.Built = 20;      // host + 19 built by the core
            Is(NpcCap.FevNpcRoom(nb, n, none, 1500) + 1 == 20, "npc cap: staged, host + guests = 20");
            Is(NpcCap.FevNpcRoom(nb, n, new ulong[] { 900, 901, 902 }, 1500) + 1 + 3 == 20, "npc cap: another event's hidden bodies count");
            n.Built = 5;
            Is(NpcCap.FevNpcRoom(nb, n, new ulong[] { 5, 100, 900 }, 1500) + 1 + 1 == 20, "npc cap: own hidden bodies are taken over");
        }
        {
            Is(FevCore.OnFail(1, false) == FevCore.kRetry && FevCore.OnFail(1, true) == FevCore.kRetry, "a failed place is retried");
            Is(FevCore.OnFail(2, false) == FevCore.kFill && FevCore.OnFail(2, true) == FevCore.kWithdraw, "guest filled, lead never replaced");
            FevRec w = Rec(1); w.End = 2000;
            Is(FevCore.MayResume(w, 1999, false) && !FevCore.MayResume(w, 2000, false) && FevCore.MayResume(w, 2000, true), "resume until the end, household always");
            w.Far = true; Is(!FevCore.MayResume(w, 1999, false) && FevCore.MayResume(w, 1999, true), "a withdrawn event is not resumed");
            w.Host = 5; w.Guests = new ulong[] { 6, 7 }; FevState p = new FevState(); p.Guests = new FevGuest[2]; p.Guests[0].Id = 6; p.Guests[0].Here = true; p.Guests[1].Id = 7;
            Is(string.Join(",", FevCore.StageList(w, p, 20, 7).ConvertAll(x => x.ToString()).ToArray()) == "5,7,6", "both leads first, there or not");
        }
Is(FevCore.OnBack(false, false) == FevCore.kBackDrop && FevCore.OnBack(true, false) == FevCore.kBackTake, "give back: ours only");
        Is(FevCore.OnBack(true, true) == FevCore.kBackDrop, "give back: claimed dropped");
        Is(FevCore.OnBack(true, true, true) == FevCore.kBackWait && FevCore.OnBack(true, false, true) == FevCore.kBackWait && FevCore.OnBack(false, false, true) == FevCore.kBackDrop, "give back: wanted by a running build waits hidden");
        {
            FevBook k = new FevBook();
            k.Claim(1, 100, 7); k.Claim(1, 200, 8);                         // short then long
            Is(!k.ClaimedByOther(1, 50, 7) && k.ClaimedByOther(1, 50, 8) && k.Claimed(1, 150), "two keys: later end wins, first one owns");
            k.Claim(2, 200, 7); k.Claim(2, 100, 8);                         // long then short
            Is(k.Claimed(2, 150) && !k.Claimed(2, 200), "two keys: a short claim cuts nothing, and unreleased claims run out");
            k.HoldLot(9, 200, 7); k.HoldLot(9, 100, 8);
            Is(k.Holds(9, 150) && !k.Holds(9, 200), "two keys hold a lot to the later end");
            k.Claim(3, 200, 7); k.Claim(3, 200, 8); k.Claim(3, 0, 7); k.Claim(3, 0, 9);
            Is(k.Claimed(3, 150) && k.ClaimedByOther(3, 150, 7), "release of one key leaves the other's");
            k.HoldLot(8, 200, 7); k.HoldLot(8, 200, 8); k.HoldLot(8, 0, 8); Is(k.Holds(8, 150), "lot: release of one key leaves the other's");
            k.Claim(3, 0, 8); k.HoldLot(8, 0, 7); Is(!k.Claimed(3, 150) && !k.Holds(8, 150), "all released");
            k.Claim(4, 200); k.Claim(4, 100); Is(!k.Claimed(4, 150), "no key: overwrites its own");
        }
        {
            FevBook k = new FevBook();
            k.Claim(1, 900, 7, 500); k.Claim(1, 300, 8, 100);               // tomorrow's wedding first, then today's party
            Is(!k.ClaimedByOther(1, 150, 8) && k.ClaimedByOther(1, 150, 7), "a started event outranks a future one");
            Is(!k.ClaimedByOther(1, 50, 7) && k.ClaimedByOther(1, 50, 8), "both future: the first claim owns");
            Is(!k.ClaimedByOther(1, 300, 7), "ownership goes back when the running one ends");
            k.Claim(2, 900, 7, 500); k.Claim(2, 800, 8, 600); k.Claim(2, 900, 8, 0);
            Is(!k.ClaimedByOther(2, 150, 8), "a renewal that stages outranks a future one");

            FevRec pa = Ev(4, 100, 200); pa.Guests = new ulong[] { 11 }; pa.Phase = FevPhase.Held;
            FevRec pb = Ev(4, 150, 400); pb.Phase = FevPhase.Held;
            k.Add(pb, 1); k.Add(pa, 1);
            k.Claim(pa.Host, 200, pa.Key); k.Claim(11, 200, pa.Key); k.Claim(pa.Host, 400, pb.Key);
            Is(k.Stageable(4, 160, x => true) == pa && k.Stageable(4, 200, x => true) == pb, "stage: earliest held that is not over");
            Is(k.Stageable(4, 160, x => x != pa) == pb && k.Stageable(5, 160, x => true) == null, "stage: the game side decides");
            Is(k.Stageable(4, 99, x => true) == null && k.Stageable(4, 100, x => true) == pa && k.Stageable(4, 400, x => true) == null, "stage: from start to end only");
            pa.Phase = FevPhase.Live; Is(k.Stageable(4, 160, x => true) == pb, "stage: held only");
            k.Drop(pa.Key); k.Drop(12345);
            Is(!k.Claimed(11, 150) && k.Claimed(pa.Host, 150) && !k.ClaimedByOther(pa.Host, 150, pb.Key), "drop releases its own claims only");
        }
        Book();
        Live();
        if (sFails == 0) Console.WriteLine("farevents core ok");
        return sFails == 0 ? 0 : 1;
    }
}
