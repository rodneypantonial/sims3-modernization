using System;
using System.Collections.Generic;
using System.Reflection;
using Ts3Fixes;

// Behaviour tests of the household / selected-Sim / unknown-scope exemptions of the clouding and far-Sim shells (docs/392 gaps
// 1 and 2). Every case names the exemption it guards; run.ts mutates each decision (drop / invert) and needs a FAIL here.
static class HhTest
{
    static int sFail;
    static void Eq(object want, object got, string what) { if (!Equals(want, got)) { sFail++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }

    static string Join(List<int> l) { string s = ""; foreach (int i in l) s += (s.Length > 0 ? "," : "") + i; return s; }

    static int Main()
    {
        // ---- PlayerSims.IsPlayerSim / IsPlayerDesc (PlayerScopeCore): the shared predicates every site below calls ----
        Eq(false, PlayerScopeCore.PlayerSim(false, false, false, false, false), "sim: a known NPC is not exempt");
        Eq(true, PlayerScopeCore.PlayerSim(true, false, false, false, false), "sim: null / destroyed = unknown scope");
        Eq(true, PlayerScopeCore.PlayerSim(false, true, false, false, false), "sim: no description = unknown scope");
        Eq(true, PlayerScopeCore.PlayerSim(false, false, true, false, false), "sim: the selected Sim");
        Eq(true, PlayerScopeCore.PlayerSim(false, false, false, true, false), "sim: household / unknown description");
        Eq(true, PlayerScopeCore.PlayerSim(false, false, false, false, true), "sim: selectable");
        Eq(false, PlayerScopeCore.PlayerDesc(false, false, false, false, false), "desc: a known NPC is not exempt");
        Eq(true, PlayerScopeCore.PlayerDesc(true, false, false, false, false), "desc: null = unknown scope");
        Eq(true, PlayerScopeCore.PlayerDesc(false, true, false, false, false), "desc: no household = unknown scope");
        Eq(true, PlayerScopeCore.PlayerDesc(false, false, true, false, false), "desc: no active household (no selected Sim) = unknown scope");
        Eq(true, PlayerScopeCore.PlayerDesc(false, false, false, true, false), "desc: the active household");
        Eq(true, PlayerScopeCore.PlayerDesc(false, false, false, false, true), "desc: its Sim is selected / selectable");

        // ---- CloudedRabbitHoleLive.RhScope (CloudedRhLiveCore.Scope): player = IsPlayerDesc ----
        Eq(CloudedRhLiveCore.kHousehold, CloudedRhLiveCore.Scope(true, true), "rh scope: player with a Sim = household");
        Eq(CloudedRhLiveCore.kHousehold, CloudedRhLiveCore.Scope(true, false), "rh scope: player without a Sim (unknown scope) = household");
        Eq(CloudedRhLiveCore.kInstantiated, CloudedRhLiveCore.Scope(false, true), "rh scope: NPC with a Sim");
        Eq(CloudedRhLiveCore.kUnseen, CloudedRhLiveCore.Scope(false, false), "rh scope: NPC without a Sim");

        // ---- CloudedHousehold.HpNpcCars (CloudedHouseholdCore.NpcCarDrop) ----
        Eq(true, CloudedHouseholdCore.NpcCarDrop(false, true, false, true, false, false), "npc car: unseen NPC of a clouded home");
        Eq(false, CloudedHouseholdCore.NpcCarDrop(true, true, false, true, false, false), "npc car: household / selected / unknown never");
        Eq(false, CloudedHouseholdCore.NpcCarDrop(false, false, false, true, false, false), "npc car: home not clouded");
        Eq(false, CloudedHouseholdCore.NpcCarDrop(false, true, true, true, false, false), "npc car: carried / carrying / role Sim");
        Eq(false, CloudedHouseholdCore.NpcCarDrop(false, true, false, false, false, false), "npc car: seen never");
        Eq(false, CloudedHouseholdCore.NpcCarDrop(false, true, false, true, true, false), "npc car: on the active lot");
        Eq(false, CloudedHouseholdCore.NpcCarDrop(false, true, false, true, false, true), "npc car: near the selected Sim");
        // route-around and car pins (existing cores the shell feeds with IsPlayerSim / IsPlayerDesc)
        Eq(false, CloudedHouseholdCore.RouteAroundApplies(true, true), "route-around: household scope with the plan on is exempt");
        Eq(true, CloudedHouseholdCore.RouteAroundApplies(false, true), "route-around: an NPC with the plan on still routes around");
        Eq(true, CloudedHouseholdCore.CarPins(true, true, false), "car pins: player owner pins");
        Eq(false, CloudedHouseholdCore.CarPins(true, false, false), "car pins: NPC owner does not");

        // ---- CloudedRabbitHoleHousehold.RhHhTick (CloudedRhHouseholdCore.WaitStarts) ----
        Eq(true, CloudedRhHouseholdCore.WaitStarts(true, true, 8.0, 7.5, false), "rhhh wait: parked, window open, leave hour passed");
        Eq(false, CloudedRhHouseholdCore.WaitStarts(false, true, 8.0, 7.5, false), "rhhh wait: not parked");
        Eq(false, CloudedRhHouseholdCore.WaitStarts(true, false, 8.0, 7.5, false), "rhhh wait: window closed");
        Eq(false, CloudedRhHouseholdCore.WaitStarts(true, true, 7.0, 7.5, false), "rhhh wait: before the leave hour");
        Eq(true, CloudedRhHouseholdCore.WaitStarts(true, true, 7.5, 7.5, false), "rhhh wait: at the leave hour");
        Eq(false, CloudedRhHouseholdCore.WaitStarts(true, true, 8.0, 7.5, true), "rhhh wait: already waiting");

        // ---- houseboats (CloudedHouseboatsCore.HullHousehold, Candidate) ----
        Eq(true, CloudedHouseboatsCore.HullHousehold(true, true, false), "hull: no active household = unknown = household");
        Eq(true, CloudedHouseboatsCore.HullHousehold(false, false, true), "hull: the player's houseboat");
        Eq(false, CloudedHouseboatsCore.HullHousehold(false, false, false), "hull: an NPC's houseboat");
        Eq(false, CloudedHouseboatsCore.HullHousehold(false, true, true), "hull: no owner");
        Eq(CloudedHouseboatsCore.kHouseholdSails, CloudedHouseboatsCore.Candidate(true, true, true, false, true, true, true, false, 0), "houseboat: household sails refuses");
        Eq(CloudedHouseboatsCore.kHouseholdBoat, CloudedHouseboatsCore.Candidate(false, true, true, true, true, true, true, false, 0), "houseboat: household hull refuses");

        // ---- UnloadDesim.ClearArea (UnloadDesimCore.KeepScope, Classify, WalkStep) ----
        Eq(true, UnloadDesimCore.KeepScope(true, false, false, false), "desim keep: player anywhere");
        Eq(true, UnloadDesimCore.KeepScope(false, true, false, true), "desim keep: odd Sim on the lot");
        Eq(true, UnloadDesimCore.KeepScope(false, false, true, true), "desim keep: odd Sim heading to the lot");
        Eq(false, UnloadDesimCore.KeepScope(false, false, false, true), "desim keep: odd Sim elsewhere is not kept");
        Eq(false, UnloadDesimCore.KeepScope(false, true, false, false), "desim keep: plain NPC on the lot");
        Eq(UnloadDesimCore.kKeep, UnloadDesimCore.Classify(true, true, true, false, false, false, false), "desim: player on the lot kept");
        Eq(UnloadDesimCore.kKeep, UnloadDesimCore.Classify(false, false, true, false, false, false, false), "desim: unknown scope kept");
        Eq(UnloadDesimCore.kDoneHousehold, UnloadDesimCore.WalkStep(100, true, true, false, false), "desim walk: turned household stops");

        // ---- CloudedCore.Decide / AllReasons (CloudedCore.cs:422): household unknown or none is a must-load reason ----
        CloudedCore.LotFacts f = Clean();
        Eq(CloudedCore.kCloudable, CloudedCore.Decide(f), "lot: clean NPC lot cloudable");
        Eq("", Join(CloudedCore.AllReasons(f, false)), "lot: clean NPC lot no reasons");
        f = Clean(); f.HouseholdKnown = CloudedCore.kUnknown;
        Eq(CloudedCore.kUnknownFact, CloudedCore.Decide(f), "lot: household unknown refuses");
        Eq("" + CloudedCore.kUnknownFact, Join(CloudedCore.AllReasons(f, false)), "lot: household unknown is the only reason");
        f = Clean(); f.HouseholdKnown = CloudedCore.kNo;
        Eq(CloudedCore.kNoHousehold, CloudedCore.Decide(f), "lot: no active household refuses");
        Eq("" + CloudedCore.kNoHousehold, Join(CloudedCore.AllReasons(f, false)), "lot: no active household is the only reason");
        f = Clean(); f.ActiveLot = CloudedCore.kYes;
        Eq("" + CloudedCore.kActive, Join(CloudedCore.AllReasons(f, false)), "lot: active lot");
        f = Clean(); f.HouseholdHome = CloudedCore.kUnknown;
        Eq(CloudedCore.kUnknownFact, CloudedCore.Decide(f), "lot: household home unknown refuses");

        f = Clean(); f.HouseholdKnown = CloudedCore.kUnknown;
        Eq(CloudedCore.kUnknownFact, CloudedCore.RecloudDecide(f), "re-cloud: household unknown refuses");
        f = Clean(); f.HouseholdKnown = CloudedCore.kNo;
        Eq(CloudedCore.kNoHousehold, CloudedCore.RecloudDecide(f), "re-cloud: no active household refuses");
        Eq(CloudedCore.kCloudable, CloudedCore.RecloudDecide(Clean()), "re-cloud: clean NPC lot cloudable");
        // VacantRow: an occupied residential row pages in with the vacant ones only when every household fact is known and no
        f = Clean(); f.Residential = CloudedCore.kYes; f.Occupied = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes;
        Eq(true, CloudedCore.VacantRow(f, false), "vacant row: cleared NPC home");
        f.HouseholdKnown = CloudedCore.kUnknown; Eq(false, CloudedCore.VacantRow(f, false), "vacant row: household unknown never");
        f.HouseholdKnown = CloudedCore.kYes; f.HouseholdHome = CloudedCore.kYes; Eq(false, CloudedCore.VacantRow(f, false), "vacant row: household home never");
        f.HouseholdHome = CloudedCore.kNo; f.HouseholdProperty = CloudedCore.kYes; Eq(false, CloudedCore.VacantRow(f, false), "vacant row: household property never");
        f.HouseholdProperty = CloudedCore.kNo; f.ActiveLot = CloudedCore.kYes; Eq(false, CloudedCore.VacantRow(f, false), "vacant row: active lot never");

        Console.WriteLine(sFail == 0 ? "householdexempt ok" : "householdexempt FAILED " + sFail);
        return sFail == 0 ? 0 : 1;
    }

    // a lot every fact says no to (a clean NPC lot with objects): only the fact a case sets makes it refuse
    static CloudedCore.LotFacts Clean()
    {
        CloudedCore.LotFacts f = new CloudedCore.LotFacts();
        foreach (FieldInfo fi in typeof(CloudedCore.LotFacts).GetFields())
            if (fi.FieldType == typeof(int)) fi.SetValue(f, CloudedCore.kNo);
        f.HouseholdKnown = CloudedCore.kYes;
        f.ObjectsScanned = CloudedCore.kYes;
        f.Objects = 5;
        return f;
    }
}
