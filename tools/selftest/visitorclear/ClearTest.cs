using System;
using C = Ts3Fixes.CloudedVisitorClearCore;
class ClearTest
{
    static int fails;
    static void Is(string what, bool ok) { if (!ok) { fails++; Console.WriteLine("FAIL " + what); } }
    static int Main()
    {
        Is("may", C.Ask(false, false, false, false, false, true, true, false) == C.kMay);
        Is("odd", C.Ask(true, false, false, false, false, true, true, false) == C.kOdd);
        Is("tied", C.Ask(false, true, false, false, false, true, true, false) == C.kTied);
        Is("seen", C.Ask(false, false, true, false, false, true, true, false) == C.kSeen);
        Is("kind", C.Ask(false, false, false, true, false, true, true, false) == C.kKind);
        Is("pool", C.Ask(false, false, false, false, true, true, true, false) == C.kFadeNotBuilt);
        Is("no home", C.Ask(false, false, false, false, false, false, true, false) == C.kNoHome);
        Is("far rule", C.Ask(false, false, false, false, false, true, false, false) == C.kFarRule);
        Is("again", C.Ask(false, false, false, false, false, true, true, true) == C.kAgain);
        Is("block ends", C.Again(true, 3599) && !C.Again(true, 3600) && !C.Again(false, 0));
        int[] two = { C.kMay, C.kMay }, mixed = { C.kMay, C.kTied, C.kMay };
        Is("all", C.All(two, 2) && !C.All(mixed, 3) && !C.All(two, 0));
        Is("cap", C.All(new int[20], 20) && !C.All(new int[21], 21));
        Is("lot-out", C.LotOut(true, true) && !C.LotOut(true, false) && !C.LotOut(false, true));
        Console.WriteLine(fails == 0 ? "visitorclear: OK" : "visitorclear: " + fails + " FAIL");
        return fails == 0 ? 0 : 1;
    }
}
