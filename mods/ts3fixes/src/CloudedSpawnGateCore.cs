using System;
using System.Collections.Generic;

namespace Ts3Fixes
{
    // docs/370 §106 kCloudedSpawnGate, the pure half (self-test tools/selftest/cloudedspawngate): which spawned objects the gate
    // clears and blocks, and its log lines. No game types, so the self-test compiles it alone.
    public static class CloudedSpawnGateCore
    {
        // §105.4 class A = every ObjectSpawner set member (and every object a spawner placed, §104 R2b), so the rule is set
        // membership, no kind list. Class C objects that can sit near spawners are left out by exact class (the object's class or a
        // base): Spirit (SpiritMaker, wanders lots, ghost-hunter job link, I-370-105-2), ScenarioMoth / ScenarioRoach (the
        // InsectSwarms scenario's jigs), TreasureSpawnPoint (WA treasure, opportunities swap adventure items in,
        // OpportunityManager.cs:5026). Interaction, situation and rabbit-hole jigs and festival props are never spawner-placed,
        // so they are no candidates at all. Class B (§105 table) is out until Rodney decides.
        public static readonly string[] kExclude = { "Spirit", "ScenarioMoth", "ScenarioRoach", "TreasureSpawnPoint" };

        // classChain = the object's class and its bases, most derived first
        public static bool Excluded(IList<string> classChain)
        {
            if (classChain != null)
                foreach (string c in classChain) if (Array.IndexOf(kExclude, c) >= 0) return true;
            return false;
        }

        // EA's own test before it deletes a spawn (ObjectSpawner.DeleteOldestUntakenObject :533, CauseEffectSpawner
        // .ClearSpawnedObjects): not InUse, no selectable (here: household-exempt) Sim on its reference list; and ours: never in an
        // inventory, never with a parent (held, carried, slotted)
        public static bool Clearable(bool inInventory, bool hasParent, bool inUse, bool householdRef)
        {
            return !inInventory && !hasParent && !inUse && !householdRef;
        }

        public static string ClearedLine(ulong lot, int n, string via, int kept, int keptHousehold, int nativeDrop)
        {
            return "cloudedborn: spawngate cleared " + n + " before mark lot=0x" + lot.ToString("X16") + " via=" + via + " kept=" + kept + " hh=" + keptHousehold
                + " native-drop=" + nativeDrop;
        }

        public static string BlockedLine(ulong lot, int n)
        {
            return "cloudedborn: spawngate blocked " + n + " while clouded lot=0x" + lot.ToString("X16");
        }
    }
}
