using System;
using Ts3Fixes;

// Offline self-check of CloudedCore (docs/370): the must-load rules of clouded progressive world load.
static class CloudedCensusTest
{
    static int sFails;
    static void Check(bool ok, string what) { if (!ok) { sFails++; Console.WriteLine("FAIL " + what); } }

    // a community lot that passes every rule
    static CloudedCore.LotFacts Clear()
    {
        CloudedCore.LotFacts f = new CloudedCore.LotFacts();
        f.WorldLot = f.ActiveLot = f.HouseholdHome = f.HouseholdProperty = f.Houseboat = f.SimsOn = f.HouseholdNear = f.CameraNear = 0;
        f.SimRefers = f.FutureWorld = f.Residential = f.Occupied = f.PurchasableVenue = f.TombOrShell = 0;
        f.HouseholdKnown = 1; f.ObjectsScanned = 1; f.Objects = 120;
        return f;
    }

    static void Main()
    {
        Check(CloudedCore.Decide(Clear()) == CloudedCore.kCloudable, "a clear community lot is cloudable");
        Check(CloudedCore.Decide(new CloudedCore.LotFacts()) == CloudedCore.kUnknownFact, "all unknown = must load");
        Check(CloudedCore.Decide(null) == CloudedCore.kUnknownFact, "null facts = must load");

        // every single fact: unknown refuses, yes refuses with its own reason
        string[] names = { "ActiveLot", "HouseholdHome", "HouseholdProperty", "Houseboat", "SimsOn", "HouseholdNear", "CameraNear", "SimRefers",
            "FutureWorld", "Residential", "Occupied", "PurchasableVenue", "TombOrShell" };
        int[] reasons = { CloudedCore.kActive, CloudedCore.kHome, CloudedCore.kHouseholdProperty, CloudedCore.kHouseboat, CloudedCore.kSimsOn,
            CloudedCore.kHouseholdNear, CloudedCore.kCameraNear, CloudedCore.kSimRefers, CloudedCore.kFutureWorld, CloudedCore.kResidential,
            CloudedCore.kOccupied, CloudedCore.kPurchasable, CloudedCore.kTombOrShell };
        for (int i = 0; i < names.Length; i++)
        {
            foreach (int v in new int[] { 1, -1, 2 })
            {
                CloudedCore.LotFacts f = Clear();
                typeof(CloudedCore.LotFacts).GetField(names[i]).SetValue(f, v);
                int want = v == 1 ? reasons[i] : CloudedCore.kUnknownFact;
                Check(CloudedCore.Decide(f) == want, names[i] + "=" + v + " gives " + CloudedCore.Name(CloudedCore.Decide(f)));
            }
        }

        CloudedCore.LotFacts g = Clear(); g.WorldLot = 1; Check(CloudedCore.Decide(g) == CloudedCore.kWorldLot, "world lot");
        g = Clear(); g.WorldLot = -1; Check(CloudedCore.Decide(g) == CloudedCore.kUnknownFact, "world lot unknown");
        g = Clear(); g.HouseholdKnown = 0; Check(CloudedCore.Decide(g) == CloudedCore.kNoHousehold, "no active household = must load");
        g = Clear(); g.HouseholdKnown = -1; Check(CloudedCore.Decide(g) == CloudedCore.kUnknownFact, "household unknown");
        g = Clear(); g.ObjectsScanned = 0; Check(CloudedCore.Decide(g) == CloudedCore.kUnknownFact, "objects not scanned");
        g = Clear(); g.Objects = -1; Check(CloudedCore.Decide(g) == CloudedCore.kUnknownFact, "object count unknown");
        g = Clear(); g.Objects = 0; Check(CloudedCore.Decide(g) == CloudedCore.kNoObjects, "empty lot has nothing to skip");
        g = Clear(); g.PinnedObject = "rabbit hole"; Check(CloudedCore.Decide(g) == CloudedCore.kPinned, "pinned object");
        // household rules win over contents: the active lot with a pin reports the active lot
        g = Clear(); g.ActiveLot = 1; g.PinnedObject = "x"; Check(CloudedCore.Decide(g) == CloudedCore.kActive, "household reason first");

        Check(CloudedCore.PinClass("ParkingSpace") && CloudedCore.PinClass("Counter") && !CloudedCore.PinClass("Chair") && !CloudedCore.PinClass(null), "pin classes");
        Check(Math.Abs(CloudedCore.EstimateMs(100) - 85) < 0.001 && CloudedCore.EstimateMs(-1) == 0, "estimate");
        for (int r = 0; r <= CloudedCore.kNoObjects; r++) Check(!CloudedCore.Name(r).StartsWith("reason "), "name of reason " + r);

        Console.WriteLine(sFails == 0 ? "cloudedcensus selftest: PASS" : "cloudedcensus selftest: " + sFails + " FAIL");
        Environment.Exit(sFails == 0 ? 0 : 1);
    }
}
