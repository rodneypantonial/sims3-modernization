using System;
using C = Ts3Fixes.CloudedVisitorClearCore;
using S = Ts3Fixes.CloudScopeCore;
using K = Ts3Fixes.CloudedVisitorCheckCore;
class ClearTest
{
    static int fails;
    static void Is(string what, bool ok) { if (!ok) { fails++; Console.WriteLine("FAIL " + what); } }
    static int Main()
    {
        // odd, tied, seen, kind, pool, poolOk, holds, known, hasHome, farRuleOk, fadeOk, again
        Is("may", C.Ask(false, false, false, false, false, false, false, false, true, true, false, false) == C.kMay);
        Is("odd", C.Ask(true, false, false, false, false, false, false, false, true, true, false, false) == C.kOdd);
        Is("tied", C.Ask(false, true, false, false, false, false, false, false, true, true, false, false) == C.kTied);
        Is("seen", C.Ask(false, false, true, false, true, true, false, false, false, false, false, false) == C.kSeen);
        Is("kind", C.Ask(false, false, false, true, true, true, false, false, false, false, false, false) == C.kKind);
        Is("fade", C.Ask(false, false, false, false, true, true, false, false, false, false, false, false) == C.kFade);
        Is("pool rule", C.Ask(false, false, false, false, true, false, false, false, true, true, false, false) == C.kPool);
        Is("items", C.Ask(false, false, false, false, true, true, true, false, false, false, false, false) == C.kItems);
        Is("known", C.Ask(false, false, false, false, true, true, false, true, false, false, false, false) == C.kKnown);
        Is("fade again", C.Ask(false, false, false, false, true, true, false, false, false, false, false, true) == C.kAgain);
        Is("no home", C.Ask(false, false, false, false, false, false, false, false, false, true, false, false) == C.kNoHome);
        Is("far rule", C.Ask(false, false, false, false, false, false, false, false, true, false, false, false) == C.kFarRule);
        Is("again", C.Ask(false, false, false, false, false, false, false, false, true, true, false, true) == C.kAgain);
        // a townie the far rule refuses
        Is("townie fade", C.Ask(false, false, false, false, false, false, false, false, true, false, true, false) == C.kFade);
        Is("townie fade items", C.Ask(false, false, false, false, false, false, true, false, true, false, true, false) == C.kItems);
        Is("townie fade known", C.Ask(false, false, false, false, false, false, false, true, true, false, true, false) == C.kFade);
        Is("townie fade again", C.Ask(false, false, false, false, false, false, false, false, true, false, true, true) == C.kAgain);
        Is("townie fade no home", C.Ask(false, false, false, false, false, false, false, false, false, false, true, false) == C.kNoHome);
        Is("townie far first", C.Ask(false, false, false, false, false, false, false, false, true, true, true, false) == C.kMay);
        // a Sim without a household: odd (a running situation), tied, seen, holds (carried or inventory), needed (a pool holds the description), again
        Is("nohh leaves", C.AskNoHh(false, false, false, false, false, false) == C.kFade);
        Is("nohh situation", C.AskNoHh(true, false, false, false, false, false) == C.kOdd);
        Is("nohh tied", C.AskNoHh(false, true, false, false, false, false) == C.kTied);
        Is("nohh seen", C.AskNoHh(false, false, true, false, false, false) == C.kSeen);
        Is("nohh carrying", C.AskNoHh(false, false, false, true, false, false) == C.kItems);
        Is("nohh pool holds it", C.AskNoHh(false, false, false, false, true, false) == C.kNeeded);
        Is("nohh just now", C.NoHhFresh(10, 10) && C.NoHhFresh(10, 69.9f) && !C.NoHhFresh(10, 70) && C.NoHhFresh(float.NaN, 0));
        Is("nohh asked lately", C.NoHhSince(true, 10, 0, 100, 60000000) == 10);
        Is("nohh not asked lately starts again", C.NoHhFresh(C.NoHhSince(true, 10, 0, 100, 60000001), 100));
        Is("nohh first ask", C.NoHhSince(false, 0, 0, 100, 1) == 100);
        Is("nohh again", C.AskNoHh(false, false, false, false, false, true) == C.kAgain);
        // who is not ours (gone, live, activeNull, selected, descNull, hhNull, sameHh, wasHh, kin, linked, record): selected and record-linked stay
        Is("nohh not ours", !S.Household(S.Decide(false, true, false, false, false, true, false, false, false, false, false)));
        Is("nohh selected stays", S.Household(S.Decide(false, true, false, true, false, true, false, false, false, false, false)));
        Is("nohh linked stays", S.Household(S.Decide(false, true, false, false, false, true, false, false, false, true, false)));
        Is("nohh ownership record stays", S.Household(S.Decide(false, true, false, false, false, true, false, false, false, false, true)));
        Is("services", C.Allowed("Maid") && C.Allowed("Firefighter") && !C.Allowed("Butler") && !C.Allowed("GrimReaper"));
        Is("block ends", C.Again(true, 3599) && !C.Again(true, 3600) && !C.Again(false, 0));
        var t = new System.Collections.Generic.Dictionary<ulong, long>();
        C.Stamp(t, 7, 1000000);   // a clear that did not take the lot out
        Is("lot blocked", C.Blocked(t, 7, 1000000) && C.Blocked(t, 7, 3600999999) && !C.Blocked(t, 8, 1000000));
        Is("lot expiry", !C.Blocked(t, 7, 3601000000));
        t.Remove(7);   // lot out
        Is("lot out frees", !C.Blocked(t, 7, 1000000));
        C.Stamp(t, 7, 1); t.Clear();   // load
        Is("load frees", !C.Blocked(t, 7, 2));
        for (int i = 1; i <= C.kKeep; i++) C.Stamp(t, (ulong)i, i == 100 ? 0 : 1000 - i);   // the oldest is neither first nor last
        Is("known key drops nothing", C.Stamp(t, 1, 2000) == 0 && t.Count == C.kKeep);
        Is("full drops the oldest only", C.Stamp(t, 9999, 3000) == 100 && t.Count == C.kKeep && t.ContainsKey(2) && t.ContainsKey(9999));
        int[] two = { C.kMay, C.kMay }, mixed = { C.kMay, C.kTied, C.kMay };
        Is("all", C.All(two, 2) && !C.All(mixed, 3) && !C.All(two, 0));
        Is("cap", C.All(new int[20], 20) && !C.All(new int[21], 21));
        Is("bed-keep", C.BedKeep(false) && !C.BedKeep(true));
        Is("lot-out", C.LotOut(true, true) && !C.LotOut(true, false) && !C.LotOut(false, true));
        // test ops: put (home is the target, home out, beds, relationships)
        Is("holder", K.Holder(false, false, false, false, false) == "none" && K.Holder(true, false, false, false, false) == "desim-claim" && K.Holder(false, true, true, true, true) == "t4+farscene+fading+return-queued");
        Is("put ok", K.PutSkip(false, false, 1, 1, false) == null);
        Is("put skips", K.PutSkip(true, true, 0, 0, false) == "home-is-target" && K.PutSkip(false, true, 0, 0, false) == "home-lot-out" && K.PutSkip(false, false, 0, 1, false) == "no-bed" && K.PutSkip(false, false, 1, 0, false) == "no-relationship");
        Is("put pet", K.PutSkip(false, false, 0, 1, true) == null && K.PutSkip(false, true, 0, 1, true) == null && K.PutSkip(false, false, 0, 0, true) == K.kIdentityOnly && K.PutSkip(true, false, 0, 1, true) == "home-is-target");
        // check: one item, then a moodlet (there, left at the mark, now, minutes away), then the final word
        Is("same", K.Same(true, true) == K.kMatch && K.Same(true, false) == K.kDiffers && K.Same(false, true) == K.kMissing);
        Is("near", K.Near(10, 15, 5) && K.Near(15, 10, 5) && !K.Near(10, 16, 5) && !K.Near(16, 10, 5));
        Is("untimed", K.Moodlet(true, -1, -1, 500) == K.kMatch && K.Moodlet(false, -1, 0, 500) == K.kMissing && K.Moodlet(true, -1, 100, 0) == K.kDiffers);
        Is("timed", K.Moodlet(true, 2880, 2380, 500) == K.kMatch && K.Moodlet(true, 2880, 2880, 500) == K.kDiffers && K.Moodlet(false, 2880, 0, 500) == K.kMissing);
        Is("ran out", K.Moodlet(false, 100, 0, 500) == K.kExpired);
        Is("check ok", K.Ok(1, 1, 0, 0) && !K.Ok(1, 1, 0, 1) && !K.Ok(1, 1, 1, 0));
        Is("check empty", !K.Ok(0, 1, 0, 0) && !K.Ok(1, 0, 0, 0));
        Is("human hollow", !K.Hollow(false, 1, 1, 1) && K.Hollow(false, 0, 1, 1) && K.Hollow(false, 1, 0, 1) && K.Hollow(false, 1, 1, 0) && !K.Hollow(true, 0, 0, 0));
        Is("compared pet", K.Compared(true, 0, 0, 0) == "identity=1 beds=n/a (pet) relationships=n/a (pet has none) moodlets=0" && K.Compared(true, 0, 3, 2) == "identity=1 beds=n/a (pet) relationships=3 moodlets=2" && K.Compared(true, 1, 3, 2).Contains("beds=1 "));
        Is("compared human", K.Compared(false, 0, 0, 0) == "identity=1 beds=0 relationships=0 moodlets=0");
        // census
        Is("reason", K.Reason(null, null, "x") == "none" && K.Reason("occupied", "tied", "x") == "occupied:tied" && K.Reason("near", null, "x") == "near" && K.Reason("wait", null, null) == "wait");
        Is("reason answer", K.Reason("wait", null, "x") == "refused:x" && K.Reason("", null, "x") == "refused:x" && K.Reason("", null, null) == "ready");
        Is("lot cap", K.MayAdd(false, K.kMaxLots - 1) && !K.MayAdd(false, K.kMaxLots) && K.MayAdd(true, K.kMaxLots));
        Is("census", K.CensusOk(5, 4, 0) && !K.CensusOk(0, -1, 0) && !K.CensusOk(5, 5, 0) && !K.CensusOk(5, 4, 1));
        Console.WriteLine(fails == 0 ? "visitorclear: OK" : "visitorclear: " + fails + " FAIL");
        return fails == 0 ? 0 : 1;
    }
}
