using System;
using System.Collections.Generic;
using Ts3Fixes;

// docs/370 sec. 158: offline checks of CloudedRhGateCore (occupation gate of park-all careers). Every gate branch:
// state (none / bound / parked / held) x scope (household / instantiated / unseen) x entry point x (live, worker, re-entry,
// window due, target household). Prints the branch coverage of Gate and Need.
static class RhGateTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    static bool Has(int a, int f) { return (a & f) != 0; }

    static int Main()
    {
        int[] states = { CloudedRhGateCore.kStNone, CloudedRhGateCore.kStBound, CloudedRhGateCore.kStParked, CloudedRhGateCore.kStHeld };
        int[] scopes = { CloudedRhLiveCore.kHousehold, CloudedRhLiveCore.kInstantiated, CloudedRhLiveCore.kUnseen };
        bool[] tf = { false, true };
        bool[] paths = new bool[CloudedRhGateCore.kPaths];
        Dictionary<string, bool> needSeen = new Dictionary<string, bool>();
        int combos = 0;
        foreach (int st in states)
            foreach (int sc in scopes)
                for (int en = 0; en < CloudedRhGateCore.kEntries; en++)
                    foreach (bool live in tf) foreach (bool worker in tf) foreach (bool re in tf) foreach (bool due in tf) foreach (bool target in tf)
                    {
                        combos++;
                        bool need = CloudedRhGateCore.Need(en, sc, target, due);
                        needSeen[en + "/" + need] = true;
                        int a = CloudedRhGateCore.Gate(st, live, worker, re, need);
                        paths[CloudedRhGateCore.LastPath] = true;
                        string w = "st " + st + " scope " + sc + " entry " + en + " live " + live + " worker " + worker + " re " + re + " due " + due + " target " + target;
                        bool waiting = st == CloudedRhGateCore.kStParked || st == CloudedRhGateCore.kStHeld;
                        // nothing waits: vanilla, no gate work at all
                        if (!waiting) { Check(a == CloudedRhGateCore.kNone, "bound / none: vanilla (" + w + ")"); continue; }
                        // never a drop: worker thread, re-entry or not live = yield only (the career stays parked / held)
                        if (worker || re || !live) { Check(a == CloudedRhGateCore.kYield, "yield off thread / re-entry / not live (" + w + ")"); continue; }
                        Check(!Has(a, CloudedRhGateCore.kYield), "live sim thread: no yield (" + w + ")");
                        // a held career always comes back into the manager first (G1: EA's LeaveJob / quit record need it there)
                        Check(Has(a, CloudedRhGateCore.kUnhold) == (st == CloudedRhGateCore.kStHeld), "held -> unhold, parked stays (" + w + ")");
                        // page-in: every change entry; household add only into the player household (G2); creation of an NPC only in
                        // its commute window (G3 storm), household creation always
                        bool wantPage = en == CloudedRhGateCore.kEnHouseholdAdd ? target
                            : en == CloudedRhGateCore.kEnCreation ? (sc == CloudedRhLiveCore.kHousehold || due) : true;
                        Check(Has(a, CloudedRhGateCore.kPageIn) == wantPage, "page-in rule (" + w + ")");
                        Check(!Has(a, CloudedRhGateCore.kBind) && !Has(a, CloudedRhGateCore.kLend), "bind / lend only after the page-in (" + w + ")");
                    }
        // household scope (and unknown = household) at creation: always the page-in (results equal vanilla)
        Check(CloudedRhGateCore.Need(CloudedRhGateCore.kEnCreation, CloudedRhLiveCore.kHousehold, false, false), "household creation needs its career");
        Check(!CloudedRhGateCore.Need(CloudedRhGateCore.kEnCreation, CloudedRhLiveCore.kInstantiated, false, false), "T4 / walk-on outside the window: no page-in");
        Check(!CloudedRhGateCore.Need(CloudedRhGateCore.kEnCreation, CloudedRhLiveCore.kUnseen, true, false), "far wake outside the window: no page-in");
        Check(CloudedRhGateCore.Need(CloudedRhGateCore.kEnCreation, CloudedRhLiveCore.kUnseen, false, true), "far wake in the window: page-in");
        Check(!CloudedRhGateCore.Need(CloudedRhGateCore.kEnHouseholdAdd, CloudedRhLiveCore.kHousehold, false, true), "add into an NPC household: no page-in");
        Check(CloudedRhGateCore.Need(CloudedRhGateCore.kEnHouseholdAdd, CloudedRhLiveCore.kUnseen, true, false), "NPC into the player household: page-in (G2)");
        Check(!CloudedRhGateCore.Need(-1, CloudedRhLiveCore.kHousehold, true, true) && !CloudedRhGateCore.Need(CloudedRhGateCore.kEntries, CloudedRhLiveCore.kHousehold, true, true), "unknown entry: no work");
        for (int en = 0; en < CloudedRhGateCore.kEntries; en++)
            if (en != CloudedRhGateCore.kEnHouseholdAdd && en != CloudedRhGateCore.kEnCreation)
                Check(CloudedRhGateCore.Need(en, CloudedRhLiveCore.kUnseen, false, false), "change entry " + en + " always needs the career");
        // second phase
        Check(CloudedRhGateCore.Finish(true) == CloudedRhGateCore.kBind, "building ready: bind (EA's bind step)");
        Check(CloudedRhGateCore.Finish(false) == CloudedRhGateCore.kLend, "building not made yet: lend for the EA call");

        int hit = 0; foreach (bool p in paths) if (p) hit++;
        // Need: 3 return statements (household add, creation, rest) x both answers where reachable
        int needBranches = 0;
        foreach (string k in new string[] { "6/True", "6/False", "8/True", "8/False", "0/True" }) if (needSeen.ContainsKey(k)) needBranches++;
        Check(hit == CloudedRhGateCore.kPaths, "every Gate return reached (" + hit + "/" + CloudedRhGateCore.kPaths + ")");
        Check(needBranches == 5, "every Need branch reached (" + needBranches + "/5)");
        Console.WriteLine("rhgate core: " + combos + " combos, Gate returns " + hit + "/" + CloudedRhGateCore.kPaths + ", Need branches " + needBranches + "/5, Finish 2/2"
            + (sFails == 0 ? ", ok" : ", " + sFails + " FAIL"));
        return sFails == 0 ? 0 : 1;
    }
}
