using System;
using Ts3Fixes;

// Behaviour tests of the clouding gate decisions (docs/370 §106 / §136, docs/384, docs/389 S4), one area per define so a mutant
// compiles only its own cores (tools/selftest/cloudinggates/run.ts). Every exemption branch has a case here that a mutation in
// run.ts must turn red: household, selected and unknown scope (unknown counts as household), HouseholdToo never lifting a
// teleport, fake, skip or cut, hold ceilings, refusal to vanilla, never stranded.
static class GatesTest
{
    static int sFail;
    static void Eq(object want, object got, string what) { if (!Equals(want, got)) { sFail++; Console.WriteLine("FAIL " + what + ": want " + want + " got " + got); } }

    static int Main()
    {
#if TP
        // ---- teleport gate (CloudedTeleportGateCore.cs) ----
        // lot states: Unloading wins, then Loading, then Clouded; Loaded only with nothing listed
        Eq(TpGateCore.kUnloading, TpGateCore.State(true, true, true), "state: unloading wins over loading");
        Eq(TpGateCore.kLoading, TpGateCore.State(false, true, false), "state: loading not listed clouded");
        Eq(TpGateCore.kClouded, TpGateCore.State(false, false, true), "state: clouded");
        Eq(TpGateCore.kLoaded, TpGateCore.State(false, false, false), "state: loaded");
        // far-Sim scope: household / selected / unknown scope (player) never; the lot it stands on never
        Eq(true, TpGateCore.FarScope(true, false, false), "far scope: unseen NPC");
        Eq(false, TpGateCore.FarScope(true, true, false), "far scope: player Sim (household, selected or unknown) never");
        Eq(false, TpGateCore.FarScope(true, false, true), "far scope: same lot never");
        Eq(false, TpGateCore.FarScope(false, false, false), "far scope: switch off");
        Eq(false, TpGateCore.TripTake(true, false, true, false, TpGateCore.kClouded), "trip take: player never");
        Eq(true, TpGateCore.TripTake(true, true, true, false, TpGateCore.kClouded), "trip take: unseen NPC to clouded");
        Eq(false, TpGateCore.TripTake(true, true, false, false, TpGateCore.kClouded), "trip take: seen never faded");
        Eq(false, TpGateCore.TripTake(true, true, true, true, TpGateCore.kClouded), "trip take: same lot");
        Eq(false, TpGateCore.TripTake(true, true, true, false, TpGateCore.kGiveUp), "trip take: give-up walks vanilla");
        Eq(true, TpGateCore.FarState(TpGateCore.kClouded), "far state: clouded");
        Eq(true, TpGateCore.FarState(TpGateCore.kUnloading), "far state: unloading (held first)");
        Eq(false, TpGateCore.FarState(TpGateCore.kLoading), "far state: loading keeps the sliced rules");
        Eq(false, TpGateCore.FarState(TpGateCore.kLoaded), "far state: loaded is vanilla");
        // holds: Loading / Unloading only, long hard ceiling, then refused = the caller's vanilla path (never stranded)
        Eq(true, TpGateCore.Holds(TpGateCore.kLoading), "holds loading");
        Eq(true, TpGateCore.Holds(TpGateCore.kUnloading), "holds unloading");
        Eq(false, TpGateCore.Holds(TpGateCore.kClouded), "clouded never holds");
        Eq(false, TpGateCore.Holds(TpGateCore.kGiveUp), "give-up never holds");
        Eq(false, TpGateCore.Ceiling(TpGateCore.kHoldCeilingMs - 1), "ceiling: just under");
        Eq(true, TpGateCore.Ceiling(TpGateCore.kHoldCeilingMs), "ceiling: at 60 s");
        Eq(60000.0, TpGateCore.kHoldCeilingMs, "ceiling is the long 60 s crash-guard style one");
        Eq(TpGateCore.kRefuse, TpGateCore.Placement(TpGateCore.kGiveUp, true), "give-up refuses (vanilla), never far");
        Eq(TpGateCore.kRefuse, TpGateCore.Placement(TpGateCore.kGiveUp, false), "give-up refuses (vanilla)");
        Eq(TpGateCore.kRefuse, TpGateCore.Placement(TpGateCore.kLoading, true), "still loading: refuse");
        Eq(TpGateCore.kRefuse, TpGateCore.Placement(TpGateCore.kClouded, false), "clouded, far off: refuse");
        Eq(TpGateCore.kFarFirst, TpGateCore.Placement(TpGateCore.kClouded, true), "clouded, far on: far first");
        Eq(TpGateCore.kPlace, TpGateCore.Placement(TpGateCore.kLoaded, true), "loaded: place");
        // after a hold: a Sim or spot that turned seen gives up; still unseen places; a hold that did not end Loaded is unchanged
        Eq(TpGateCore.kGiveUp, TpGateCore.AfterHold(TpGateCore.kLoading, TpGateCore.kLoaded, false), "turned seen while held: give up");
        Eq(TpGateCore.kLoaded, TpGateCore.AfterHold(TpGateCore.kLoading, TpGateCore.kLoaded, true), "still unseen: placed");
        Eq(TpGateCore.kClouded, TpGateCore.AfterHold(TpGateCore.kUnloading, TpGateCore.kClouded, false), "unloading to clouded: clouded rule");
        Eq(TpGateCore.kLoaded, TpGateCore.AfterHold(TpGateCore.kLoaded, TpGateCore.kLoaded, false), "no hold: unchanged");
#endif
#if SPAWN
        // ---- spawn gate (CloudedSpawnGateCore.cs): a spawn a household-scope Sim references, holds or uses is never cleared ----
        Eq(true, CloudedSpawnGateCore.Clearable(false, false, false, false), "plain spawn clearable");
        Eq(false, CloudedSpawnGateCore.Clearable(false, false, false, true), "household / selected / unknown-scope reference keeps it");
        Eq(false, CloudedSpawnGateCore.Clearable(true, false, false, false), "inventory keeps it");
        Eq(false, CloudedSpawnGateCore.Clearable(false, true, false, false), "held / carried / slotted keeps it");
        Eq(false, CloudedSpawnGateCore.Clearable(false, false, true, false), "in use keeps it");
        Eq(true, CloudedSpawnGateCore.Excluded(new[] { "Spirit", "GameObject" }), "class C spirit left alone");
        Eq(false, CloudedSpawnGateCore.OneShot(new[] { "TrashPileOpportunity", "TrashPile" }), "opportunity target never cleared");
        Eq(true, CloudedSpawnGateCore.OneShot(new[] { "TrashPile" }), "trash pile is class B");
        Eq(false, CloudedSpawnGateCore.OneShot(new[] { "Spirit", "Snowman" }), "class C wins over class B");
        Eq(false, CloudedSpawnGateCore.SpaceRock("SpaceRockSmall", true), "a collected meteor rock is someone's");
#endif
#if SLICED
        // ---- venue hooks H1 / H2 on the sliced page-in (CloudedSlicedCore.cs) ----
        // a player Sim (household, selected, unknown scope) is never refused: it waits (ETA on) or runs; an NPC is refused only on Loading
        Eq(CloudedSlicedCore.kActWait, CloudedSlicedCore.RunAct(true, true, true), "H1 player on a loading lot waits");
        Eq(CloudedSlicedCore.kActRun, CloudedSlicedCore.RunAct(true, true, false), "H1 player, ETA off: runs (vanilla)");
        Eq(CloudedSlicedCore.kActRefuse, CloudedSlicedCore.RunAct(false, true, true), "H1 NPC onto loading: refused");
        Eq(CloudedSlicedCore.kActRun, CloudedSlicedCore.RunAct(false, false, true), "H1 NPC, lot not loading: runs");
        Eq(CloudedSlicedCore.kActWait, CloudedSlicedCore.QueueAct(true, true, true, true), "H2 player to a clouded lot: queued with its ETA");
        Eq(CloudedSlicedCore.kActRun, CloudedSlicedCore.QueueAct(true, true, true, false), "H2 player, lot no longer clouded: nothing");
        Eq(CloudedSlicedCore.kActRun, CloudedSlicedCore.QueueAct(true, false, false, true), "H2 player, ETA off: nothing");
        Eq(CloudedSlicedCore.kActRefuse, CloudedSlicedCore.QueueAct(false, true, true, true), "H2 NPC onto loading: refused");
        Eq(CloudedSlicedCore.kActRun, CloudedSlicedCore.QueueAct(false, false, true, true), "H2 NPC, not loading: nothing");
        // the household edge wait never strands: 5 s cap, then the 30 s hard cap flushes
        Eq(1, CloudedSlicedCore.WaitState(0), "wait: waiting");
        Eq(1, CloudedSlicedCore.WaitState(CloudedSlicedCore.kEdgeCapMs - 1), "wait: under the cap");
        Eq(2, CloudedSlicedCore.WaitState(CloudedSlicedCore.kEdgeCapMs), "wait: past the 5 s cap");
        Eq(3, CloudedSlicedCore.WaitState(CloudedSlicedCore.kHardCapMs), "wait: hard cap flushes");
        Eq(5000.0, CloudedSlicedCore.kEdgeCapMs, "edge cap 5 s (Rodney 12-07)");
        Eq(true, CloudedSlicedCore.RouteWaitMore(2000, 1000, 0), "route wait: work longer than the trip");
        Eq(false, CloudedSlicedCore.RouteWaitMore(2000, 1000, CloudedSlicedCore.kEdgeCapMs), "route wait: capped at 5 s");
        Eq(false, CloudedSlicedCore.RouteWaitMore(500, 1000, 0), "route wait: trip longer than the work");
#endif
#if LOT
        // ---- lot states (CloudedCore.cs): Loaded -> Clouded (Decide), Loaded -> Unloading (RecloudDecide), Clouded -> Loading
        // (BornHouseholdPageIn), Loading -> Loaded (CheckReady), save drain; household rules first, unknown counts as household ----
        CloudedCore.LotFacts f = Open();
        Eq(CloudedCore.kCloudable, CloudedCore.Decide(f), "open lot cloudable");
        f = Open(); f.HouseholdKnown = CloudedCore.kUnknown; Eq(CloudedCore.kUnknownFact, CloudedCore.Decide(f), "decide: active household unknown refuses");
        f = Open(); f.HouseholdKnown = CloudedCore.kNo; Eq(CloudedCore.kNoHousehold, CloudedCore.Decide(f), "decide: no active household refuses");
        f = Open(); f.HouseholdNear = CloudedCore.kUnknown; Eq(CloudedCore.kUnknownFact, CloudedCore.Decide(f), "decide: unknown near-household refuses");
        f = Open(); f.HouseholdNear = CloudedCore.kYes; Eq(CloudedCore.kHouseholdNear, CloudedCore.Decide(f), "decide: near a household Sim");
        f = Open(); f.ActiveLot = CloudedCore.kYes; Eq(CloudedCore.kActive, CloudedCore.Decide(f), "decide: active lot");
        f = Open(); f.HouseholdHome = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; Eq(CloudedCore.kHome, CloudedCore.Decide(f), "decide: de-sim never lifts the household home");
        f = Open(); f.HouseholdProperty = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; Eq(CloudedCore.kHouseholdProperty, CloudedCore.Decide(f), "decide: de-sim never lifts household property");
        f = Open(); f.HouseholdNear = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; Eq(CloudedCore.kHouseholdNear, CloudedCore.Decide(f), "decide: de-sim never lifts near-household");
        f = Open(); f.SimsOn = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; Eq(CloudedCore.kCloudable, CloudedCore.Decide(f), "decide: de-sim lifts NPCs on the lot");
        f = Open(); f.Residential = CloudedCore.kYes; f.Occupied = CloudedCore.kNo; Eq(CloudedCore.kCloudable, CloudedCore.Decide(f, true), "decide: vacant home later");
        f = Open(); f.PurchasableVenue = CloudedCore.kYes; f.Resort = CloudedCore.kUnknown; Eq(CloudedCore.kPurchasable, CloudedCore.Decide(f, false, true), "decide: unknown resort refuses");
        f = Open(); f.Objects = -1; Eq(CloudedCore.kUnknownFact, CloudedCore.Decide(f), "decide: unscanned objects refuse");
        f = Open(); Eq(CloudedCore.kCloudable, CloudedCore.RecloudDecide(f), "re-cloud: open lot");
        f = Open(); f.SelectedNear = CloudedCore.kYes; Eq(CloudedCore.kSelectedNear, CloudedCore.RecloudDecide(f), "re-cloud: near the selected Sim");
        f = Open(); f.SelectedNear = CloudedCore.kUnknown; Eq(CloudedCore.kUnknownFact, CloudedCore.RecloudDecide(f), "re-cloud: unknown selected-near refuses");
        f = Open(); f.HouseholdNear = CloudedCore.kYes; Eq(CloudedCore.kHouseholdNear, CloudedCore.RecloudDecide(f), "re-cloud: near a household Sim");
        f = Open(); f.HouseholdKnown = CloudedCore.kUnknown; Eq(CloudedCore.kUnknownFact, CloudedCore.RecloudDecide(f), "re-cloud: active household unknown");
        f = Open(); f.Houseboat = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; Eq(CloudedCore.kHouseboat, CloudedCore.RecloudDecide(f), "re-cloud: household houseboat never");
        f = Open(); f.Occupied = CloudedCore.kYes; Eq(CloudedCore.kOccupied, CloudedCore.RecloudDecide(f), "re-cloud: NPC home stays without de-sim");
        f = Open(); f.ObjectsInUse = CloudedCore.kYes; Eq(CloudedCore.kObjectsInUse, CloudedCore.RecloudDecide(f), "re-cloud: objects in use");
        // NPC home row (flag 2): only with a known household state and no household / active claim
        f = Open(); f.Residential = CloudedCore.kYes; f.Occupied = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; Eq(true, CloudedCore.VacantRow(f, false), "vacant row: NPC home under de-sim");
        f = Open(); f.Residential = CloudedCore.kYes; f.Occupied = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; f.HouseholdKnown = CloudedCore.kUnknown; Eq(false, CloudedCore.VacantRow(f, false), "vacant row: household state unknown");
        f = Open(); f.Residential = CloudedCore.kYes; f.Occupied = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; f.HouseholdHome = CloudedCore.kYes; Eq(false, CloudedCore.VacantRow(f, false), "vacant row: household home");
        f = Open(); f.Residential = CloudedCore.kYes; f.Occupied = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; f.HouseholdProperty = CloudedCore.kUnknown; Eq(false, CloudedCore.VacantRow(f, false), "vacant row: property unknown");
        f = Open(); f.Residential = CloudedCore.kYes; f.Occupied = CloudedCore.kYes; f.DesimClear = CloudedCore.kYes; f.ActiveLot = CloudedCore.kYes; Eq(false, CloudedCore.VacantRow(f, false), "vacant row: active lot");
        // Clouded -> Loading of a born lot with a household: an NPC home only; active household / lot / unknown state never
        Eq(true, CloudedCore.BornHouseholdPageIn(false, false, false, false), "born page-in: no household");
        Eq(true, CloudedCore.BornHouseholdPageIn(true, true, false, false), "born page-in: NPC home");
        Eq(false, CloudedCore.BornHouseholdPageIn(true, false, false, false), "born page-in: household state unknown");
        Eq(false, CloudedCore.BornHouseholdPageIn(true, true, true, false), "born page-in: active household");
        Eq(false, CloudedCore.BornHouseholdPageIn(true, true, false, true), "born page-in: active lot");
        // Loading -> Loaded never strands: the check runs at the pass ceiling whatever the counts say; save drain and settle end
        Eq(false, CloudedCore.CheckReady(1, 5, 5), "check: one pass is too early");
        Eq(true, CloudedCore.CheckReady(2, 5, 5), "check: two passes and all visible");
        Eq(false, CloudedCore.CheckReady(CloudedCore.kCheckMaxPasses - 1, 0, 5), "check: still waiting under the ceiling");
        Eq(true, CloudedCore.CheckReady(CloudedCore.kCheckMaxPasses, 0, 5), "check: ceiling");
        Eq(true, CloudedCore.CheckAfterReplay(CloudedCore.kWbdMaxPasses, 3), "replay check: ceiling");
        Eq(true, CloudedCore.SaveDrainMore(false, 2, CloudedCore.kSaveDrainFrames - 1), "save drain: waits");
        Eq(false, CloudedCore.SaveDrainMore(false, 2, CloudedCore.kSaveDrainFrames), "save drain: ceiling");
        Eq(false, CloudedCore.SaveDrainMore(true, 2, 0), "save drain: travel never waits");
        Eq(true, CloudedCore.SettleWait(CloudedCore.kSettleMaxTries - 1, CloudedCore.kLagView), "settle: lag waits");
        Eq(false, CloudedCore.SettleWait(CloudedCore.kSettleMaxTries, CloudedCore.kLagView), "settle: ceiling");
        Eq(false, CloudedCore.SettleWait(0, CloudedCore.kLagNone), "settle: no lag no wait");
#endif
#if CSL
        // ---- save-load hold (CloudedCore.HoldObject / DeferListable, docs/370 10.1, docs/389 S4): unknown = EA's order (vanilla) ----
        Eq(true, CloudedCore.HoldObject(true, CloudedCore.kNo), "hold: script logic, proxy unbound");
        Eq(false, CloudedCore.HoldObject(true, CloudedCore.kUnknown), "hold: proxy unknown post-loads now (vanilla)");
        Eq(false, CloudedCore.HoldObject(true, CloudedCore.kYes), "hold: bound proxy post-loads now");
        Eq(false, CloudedCore.HoldObject(false, CloudedCore.kNo), "hold: not script logic");
        Eq(true, CloudedCore.DeferListable(CloudedCore.kCloudable, CloudedCore.kYes, CloudedCore.kNo, false), "defer: cloudable community lot");
        Eq(false, CloudedCore.DeferListable(CloudedCore.kHouseholdNear, CloudedCore.kYes, CloudedCore.kNo, false), "defer: household near refuses");
        Eq(false, CloudedCore.DeferListable(CloudedCore.kUnknownFact, CloudedCore.kYes, CloudedCore.kNo, false), "defer: unknown fact refuses");
        Eq(false, CloudedCore.DeferListable(CloudedCore.kCloudable, CloudedCore.kYes, CloudedCore.kUnknown, false), "defer: owner unknown refuses");
        Eq(false, CloudedCore.DeferListable(CloudedCore.kCloudable, CloudedCore.kYes, CloudedCore.kYes, false), "defer: owned refuses");
        Eq(false, CloudedCore.DeferListable(CloudedCore.kCloudable, CloudedCore.kUnknown, CloudedCore.kNo, true), "defer: community unknown refuses");
        Eq(true, CloudedCore.DeferListable(CloudedCore.kCloudable, CloudedCore.kNo, CloudedCore.kNo, true), "defer: vacant home");
        Eq(false, CloudedCore.DeferListable(CloudedCore.kCloudable, CloudedCore.kNo, CloudedCore.kNo, false), "defer: occupied home never");
#endif
        if (sFail > 0) return 1;
        Console.WriteLine("cloudinggates ok");
        return 0;
    }

#if LOT
    // a known, empty, non-household lot with objects: cloudable; each case flips one fact
    static CloudedCore.LotFacts Open()
    {
        CloudedCore.LotFacts f = new CloudedCore.LotFacts();
        int n = CloudedCore.kNo;
        f.WorldLot = n; f.HouseholdKnown = CloudedCore.kYes; f.ActiveLot = n; f.HouseholdHome = n; f.Residential = n; f.Occupied = n;
        f.HouseholdProperty = n; f.Houseboat = n; f.SimsOn = n; f.HouseholdNear = n; f.CameraNear = n; f.SimRefers = n;
        f.PurchasableVenue = n; f.FutureWorld = n; f.TombOrShell = n; f.UntaggedVenue = n; f.Resort = n; f.ScriptRefers = n;
        f.DesimClear = n; f.ApartmentUnit = n; f.SelectedNear = n; f.ObjectsInUse = n; f.OpenInteractions = n; f.PendingRoutes = n;
        f.Objects = 3; f.ObjectsScanned = CloudedCore.kYes;
        return f;
    }
#endif
}
