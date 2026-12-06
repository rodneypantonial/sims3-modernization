using System;
using System.Collections.Generic;
using Ts3Fixes;

// Self-check of the clouded spawn gate's pure half (mods/ts3fixes/src/CloudedSpawnGateCore.cs, docs/370 §106).
static class CloudedSpawnGateTest
{
    static int sFail;
    static void Check(bool ok, string what) { if (!ok) { sFail++; Console.WriteLine("FAIL " + what); } }
    static List<string> L(params string[] s) { return new List<string>(s); }

    static int Main()
    {
        // §105: set membership is the rule; only the exact class C list is left out
        Check(!CloudedSpawnGateCore.Excluded(L("InsectJig", "GameObject")), "InsectJig is cleared");
        Check(!CloudedSpawnGateCore.Excluded(L("Gem", "RockGemMetalBase", "GameObject")) && !CloudedSpawnGateCore.Excluded(L("Soil", "GameObject")), "gems, crystal soil are cleared");
        Check(!CloudedSpawnGateCore.Excluded(L("Wildflower", "GameObject")) && !CloudedSpawnGateCore.Excluded(L("MinorPet", "GameObject")), "spawner side products (class A) are cleared");
        Check(CloudedSpawnGateCore.Excluded(L("Spirit", "GameObject")), "spirits: class C");
        Check(CloudedSpawnGateCore.Excluded(L("ScenarioMoth", "InsectJig", "GameObject")) && CloudedSpawnGateCore.Excluded(L("ScenarioRoach", "InsectJig")), "swarm scenario jigs: class C, even as InsectJig");
        Check(CloudedSpawnGateCore.Excluded(L("TreasureSpawnPoint", "SpawnerBase")), "WA treasure spawn point: class C");
        Check(!CloudedSpawnGateCore.Excluded(L("SpiritMaker")) && !CloudedSpawnGateCore.Excluded(null), "exact names only");
        Check(CloudedSpawnGateCore.Clearable(false, false, false, false), "plain on-ground spawn is clearable");
        Check(!CloudedSpawnGateCore.Clearable(true, false, false, false), "inventory: never");
        Check(!CloudedSpawnGateCore.Clearable(false, true, false, false), "held / carried / slotted: never");
        Check(!CloudedSpawnGateCore.Clearable(false, false, true, false), "InUse: never (EA's test)");
        Check(!CloudedSpawnGateCore.Clearable(false, false, false, true), "household Sim on the reference list: never");
        string c = CloudedSpawnGateCore.ClearedLine(0x5DE5005541097CC0UL, 2, "born", 1, 0, 2);
        Check(c == "cloudedborn: spawngate cleared 2 before mark lot=0x5DE5005541097CC0 via=born kept=1 hh=0 native-drop=2", "cleared line shape");
        string b = CloudedSpawnGateCore.BlockedLine(0x5DE5005541097CC0UL, 3);
        Check(b == "cloudedborn: spawngate blocked 3 while clouded lot=0x5DE5005541097CC0", "blocked line shape");
        Console.WriteLine("LINE " + c);
        Console.WriteLine("LINE " + CloudedSpawnGateCore.ClearedLine(0x29BC005A3FCA96D0UL, 0, "recloud", 0, 0, 0));
        Console.WriteLine("LINE " + b);
        if (sFail > 0) return 1;
        Console.WriteLine("cloudedspawngate ok");
        return 0;
    }
}
