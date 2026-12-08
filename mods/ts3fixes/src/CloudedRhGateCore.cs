using System;

namespace Ts3Fixes
{
    // docs/370 sec. 157 occupation gate (park-all careers): pure rules, offline self-test tools/selftest/rhhousehold (RhGateTest.cs).
    // Game code: CloudedRhGate.cs. Before EA changes a Sim's occupation (join, school, leave, level, household move, creation), a
    // Sim whose job / school waits for its rabbit hole (parked: in the manager, unbound with its owner id; held: the old fallback,
    // out of the manager) gets it back: held -> parked, the lot pages in, the career binds when its building is ready, else it is
    // lent for the EA call. Never a drop: off the sim thread, outside live mode or inside another gate the career stays parked.
    public static class CloudedRhGateCore
    {
        // career state of one Sim
        public const int kStNone = 0, kStBound = 1, kStParked = 2, kStHeld = 3;
        // gate actions (flags)
        public const int kNone = 0, kYield = 1, kUnhold = 2, kPageIn = 4, kBind = 8, kLend = 16;
        // entry points (EA methods the gate runs before; creation runs after Sim.OnCreation's own CareerManager.OnLoadFixup)
        public const int kEnAcquire = 0, kEnAssignJob = 1, kEnAssignSchool = 2, kEnDescSchool = 3, kEnLeave = 4, kEnLevel = 5,
            kEnHouseholdAdd = 6, kEnActiveChange = 7, kEnCreation = 8, kEntries = 9;
        // scope (CloudedRhLiveCore): kUnseen 0, kInstantiated 1, kHousehold 2 (household, selected and unknown scope)

        // does this entry need the career now? creation of an NPC outside its commute window does not (T4 rebuild, walk-on, far
        // wake: the parked career's readers are guarded, a page-in per creation would storm); a Household.Add into a household the
        // player does not control does not (story progression moves NPCs every day); every other entry does
        public static bool Need(int entry, int scope, bool targetIsPlayer, bool windowDue)
        {
            if (entry == kEnHouseholdAdd) return targetIsPlayer;
            if (entry == kEnCreation) return scope == CloudedRhLiveCore.kHousehold || windowDue;
            return entry >= 0 && entry < kEntries;   // unknown entry: no gate work (nothing to page)
        }

        public static int LastPath;   // which return ran (offline branch coverage); kPaths returns in Gate
        public const int kPaths = 6;

        // first phase: what to do before the building is known to be ready
        public static int Gate(int state, bool live, bool onWorker, bool reentry, bool need)
        {
            if (state != kStParked && state != kStHeld) { LastPath = 0; return kNone; }   // bound or no career: vanilla
            if (onWorker || reentry || !live) { LastPath = 1; return kYield; }           // stays parked / held: never a drop
            int a = state == kStHeld ? kUnhold : kNone;                                    // held -> parked first (in the manager again)
            if (!need) { LastPath = state == kStHeld ? 2 : 3; return a; }
            LastPath = state == kStHeld ? 4 : 5;
            return a | kPageIn;
        }

        // second phase, after the page-in: bind when the building's CareerLocation exists, else lend for the EA call
        public static int Finish(bool buildingReady) { return buildingReady ? kBind : kLend; }
    }
}
