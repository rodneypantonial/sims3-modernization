using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // Game-independent must-load rules of clouded progressive world load (docs/370). One implementation: Boundless Atlas
    // calls these rules (born-paged, P1 paging) instead of keeping its own copy (docs/370 §4). Self-check:
    // tools/selftest/cloudedcensus.
    //
    // A lot is "cloudable" (may be born paged at world load and loaded progressively later) only when every fact is
    // known and none makes it must-load. Unknown counts as must-load (household rule: unknown scope = household).
    public static class CloudedCore
    {
        // contract version Atlas checks before calling (docs/370 §4.3); bump on any change of rules or signatures
        public const int kApiVersion = 1;

        public const int kNo = 0, kYes = 1, kUnknown = -1;

        // Facts of one lot at world load. Every field starts unknown, so a fact the caller forgot refuses.
        public sealed class LotFacts
        {
            public int WorldLot = kUnknown, HouseholdKnown = kUnknown, ActiveLot = kUnknown, HouseholdHome = kUnknown;
            public int Residential = kUnknown, Occupied = kUnknown, HouseholdProperty = kUnknown, Houseboat = kUnknown;
            public int SimsOn = kUnknown, HouseholdNear = kUnknown, CameraNear = kUnknown, SimRefers = kUnknown;
            public int PurchasableVenue = kUnknown, FutureWorld = kUnknown, TombOrShell = kUnknown;
            public int Objects = -1;              // -1 = unknown
            public string PinnedObject;           // null = none found; else "rabbit hole", "urnstone", "class X", "unknown scope X"
            public int ObjectsScanned = kUnknown; // kYes once every object was looked at
        }

        // Must-load reasons, in rule order (the first that holds is reported). 0 = cloudable.
        public const int kCloudable = 0, kUnknownFact = 1, kWorldLot = 2, kNoHousehold = 3, kActive = 4, kHome = 5,
            kHouseholdProperty = 6, kHouseboat = 7, kSimsOn = 8, kHouseholdNear = 9, kCameraNear = 10, kSimRefers = 11,
            kFutureWorld = 12, kResidential = 13, kOccupied = 14, kPurchasable = 15, kTombOrShell = 16, kPinned = 17, kNoObjects = 18;

        static readonly string[] sNames = { "cloudable", "unknown fact", "world lot", "active household unknown", "active lot",
            "household home", "household property", "houseboat", "a Sim is on the lot", "near a household Sim", "near the camera",
            "a Sim refers to the lot", "future world", "residential (story progression needs it)", "a household lives here",
            "purchasable venue type", "tomb room or apartment shell", "pinned object", "no objects" };

        public static string Name(int reason) { return reason >= 0 && reason < sNames.Length ? sNames[reason] : "reason " + reason; }

        // Classes whose world-start fixup walks every lot or object once and never runs for an object created later
        // (Atlas docs/038 §5; moved here from Atlas Born.cs). A lot holding one is must-load until that fixup is replayed
        // at page-in (docs/370 package P6).
        static readonly Dictionary<string, bool> sPinClasses = new Dictionary<string, bool>();
        static CloudedCore()
        {
            foreach (string c in new string[] { "Bed", "Crib", "Counter", "BarProfessional", "PoolBar", "DigitalFishTank", "FishTank",
                "HoloGraphicPlantObject", "StereoCommunity", "TV", "HorseJump", "MinorPetBirdLarge", "BuffetTable", "TimePortal",
                "VelvetRopes", "ClothingPedestal", "KeystonePanel", "TombRoomMarker", "ObjectSpawner", "Mailbox", "BuyModeSuite",
                "SeasonalLotMarker", "TreasureSpawnPoint", "TubeElevator", "ElevatorInterior", "Scrap", "BikeRack", "MooringPost",
                "ParkingSpace", "Vehicle", "PublicRoomMarker", "BuildableShell" }) sPinClasses[c] = true;
        }

        // Class pin by type name; the caller walks the base types and asks for each.
        public static bool PinClass(string typeName) { return typeName != null && sPinClasses.ContainsKey(typeName); }

        public static int Decide(LotFacts f)
        {
            if (f == null) return kUnknownFact;
            // order: identity, household and Sims first (the household exemption), then world state, then the lot's contents
            if (f.WorldLot != kNo) return f.WorldLot == kYes ? kWorldLot : kUnknownFact;
            if (f.HouseholdKnown != kYes) return f.HouseholdKnown == kNo ? kNoHousehold : kUnknownFact;
            int[] rule = { kActive, kHome, kHouseholdProperty, kHouseboat, kSimsOn, kHouseholdNear, kCameraNear, kSimRefers, kFutureWorld, kResidential, kOccupied, kPurchasable, kTombOrShell };
            int[] val = { f.ActiveLot, f.HouseholdHome, f.HouseholdProperty, f.Houseboat, f.SimsOn, f.HouseholdNear, f.CameraNear, f.SimRefers, f.FutureWorld, f.Residential, f.Occupied, f.PurchasableVenue, f.TombOrShell };
            for (int i = 0; i < rule.Length; i++)
            {
                if (val[i] == kYes) return rule[i];
                if (val[i] != kNo) return kUnknownFact;
            }
            if (f.ObjectsScanned != kYes || f.Objects < 0) return kUnknownFact;
            if (f.PinnedObject != null) return kPinned;
            if (f.Objects == 0) return kNoObjects;
            return kCloudable;
        }

        // [inferred, docs/51 §659] main-thread object instantiation cost at world load, Sunset Valley: LoadLots 9.85-10.08 s
        // for 11,948 objects (Atlas docs/033 §3, s3 docs/39 §10.1) = 0.85 ms per object. Script PostLoad is extra, unmeasured.
        public const double kMsPerObject = 0.85;
        public static double EstimateMs(int objects) { return objects <= 0 ? 0 : objects * kMsPerObject; }
    }
}
