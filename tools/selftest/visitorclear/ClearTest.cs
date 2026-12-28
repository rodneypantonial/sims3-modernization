using System;
using C = Ts3Fixes.CloudedVisitorClearCore;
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
        Is("townie fade known", C.Ask(false, false, false, false, false, false, false, true, true, false, true, false) == C.kKnown);
        Is("townie fade again", C.Ask(false, false, false, false, false, false, false, false, true, false, true, true) == C.kAgain);
        Is("townie fade no home", C.Ask(false, false, false, false, false, false, false, false, false, false, true, false) == C.kNoHome);
        Is("townie far first", C.Ask(false, false, false, false, false, false, false, false, true, true, true, false) == C.kMay);
        Is("services", C.Allowed("Maid") && C.Allowed("Firefighter") && !C.Allowed("Butler") && !C.Allowed("GrimReaper"));
        Is("block ends", C.Again(true, 3599) && !C.Again(true, 3600) && !C.Again(false, 0));
        int[] two = { C.kMay, C.kMay }, mixed = { C.kMay, C.kTied, C.kMay };
        Is("all", C.All(two, 2) && !C.All(mixed, 3) && !C.All(two, 0));
        Is("cap", C.All(new int[20], 20) && !C.All(new int[21], 21));
        Is("bed-keep", C.BedKeep(false) && !C.BedKeep(true));
        Is("lot-out", C.LotOut(true, true) && !C.LotOut(true, false) && !C.LotOut(false, true));
        Console.WriteLine(fails == 0 ? "visitorclear: OK" : "visitorclear: " + fails + " FAIL");
        return fails == 0 ? 0 : 1;
    }
}
