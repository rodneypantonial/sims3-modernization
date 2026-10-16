# 59. Autonomy: call graph, yield points, internal calls, caches (T-AUT-a)

Static read of the decompiled game scripts (Sims3GameplaySystems, Sims3GameplayObjects, Sims3StoreObjects, SimIFace, ScriptCore). No game run. It extends docs/04a §4 (autonomy) and docs/28 S2 (autonomy scoring: 11.1% of managed samples, 11 / 13 / 10 over three captures; the `AutonomyManager` task itself 5.5%). It is input for the internal-call work (T-IC-c, §1.4) and for any second-thread plan (docs/30 §6, §1.6 here).

Tags: [verified] = read in the decompiled code (file and method named); [inferred] = reasoning or name mapping not checked further. Class names are short: `Autonomy` = `Sims3.Gameplay.Autonomy.Autonomy`, `Sim` = `Sims3.Gameplay.Actors.Sim`.

## 1. Call graph of one autonomy search

### 1.1 Per-tick structure [verified]

- Exactly one task runs autonomy searches: `AutonomyManager`, a `Threaded` script object added once by `AutonomyManager.Startup`. Its `Simulate` loop pops **one** `Autonomy` per iteration (`kNumSimsCanRunAutonomy = 1`, a constant), runs its whole search, then calls `Simulator.Sleep(0)`. So at most one Sim's search starts per tick, for the whole world.
- Two FIFO queues (`LinkedList<Autonomy>`): high LOD and low LOD. `GetNextAutonomyQueue` alternates between them each iteration and falls back to the other when one is empty. Which queue a Sim joins is decided at enqueue time by `Autonomy.IsRunningLocalAutonomy`, a flag left behind as a side effect of the last `ShouldRunLocalAutonomy` read.
- The only producer in normal play is the Sim's own task: `Sim.DoInteraction` with an empty queue calls `LoopIdle`, then `AutonomyManager.Add` if the Sim is not already queued and either `CanRunAutonomyImmediately` (NPC whose last autonomous interaction failed, among others) or the idle delay has passed (`AutonomyDelayNormal`, `...DuringSocializing`, `...WhileMounted`, `...AfterUserCancellation`), or the Sim is a service Sim or has an active role. The Sim task then sleeps 2 ticks (not queued), 10 ticks (already queued) or 20 ticks (autonomy disabled).
- `AutonomyManager.AddWhileInteracting` is called only from three object types (picnic basket and picnic situation in Sims3GameplayObjects, baby dragon in Sims3StoreObjects); it sets `OverrideCurrentInteraction` so the search runs even though the Sim has a head interaction, but with meta autonomy off. It does two linear `LinkedList.Contains` scans.
- `AutonomyManager.AddReaction` has **no caller** in any decompiled assembly, so the reaction branch of `Simulate` never runs in the base game (mods could call it). Reactions instead reach `Autonomy.RespondToEvent` through `ReactionBroadcaster` / `Lot.AddReaction` in the caller's own task.
- Throughput consequence [inferred]: with N Sims waiting, a Sim waits about N ticks (more when a meta search spans ticks) between decisions; the per-tick cost is one Sim's full local search plus at least the first slice of its meta search.

### 1.2 Call graph table

Y = can yield (`Simulator.Sleep`), N = never yields itself. "ICs" names the native internal calls (`ScriptCore.<Class>::<Method>`, the DllImport table, docs/04a §2) reached directly or through one or two SimIFace/ScriptCore wrappers; the full list is in §1.4.

**A. Scheduling (Sim task and manager task)**

| # | Method (class) | Role | Yield | ICs | Tag |
|---|---|---|---|---|---|
| A1 | `Sim.DoInteraction` | Sim task loop body. Runs the head interaction, or idles and enqueues autonomy | Y: `Sleep(0)` after an interaction; `Sleep(2/10/20)` in the idle branch | `Objects_IsValid` (after an interaction), `Simulator_SleepImpl` | verified |
| A2 | `Sim.CanRunAutonomyImmediately` | Skips the idle delay (e.g. NPC after a failed autonomous interaction) | N | none seen | verified |
| A3 | `AutonomyManager.Add` / `Enqueue` | Sets `InAutonomyManagerQueue`, appends to the high or low LOD list | N | none | verified |
| A4 | `AutonomyManager.AddWhileInteracting` | Enqueue with `OverrideCurrentInteraction` (3 object callers) | N | none | verified |
| A5 | `AutonomyManager.OnAutonomyLODChanged` | Moves a queued Autonomy between lists (`LinkedList.Remove`, linear) when `SetIsHighAutonomyLOD` flips | N | none | verified |
| A6 | `AutonomyManager.Simulate` | Manager task: alternate queue, pop first, skip destroyed actor, `TryFindBestAction`, clear queued flag in `finally`, dead reaction branch, `Sleep(0)` | Y: one `Sleep(0)` per search, plus any yield inside the search | `Simulator_GetTaskImpl` (`HasBeenDestroyed`), `Simulator_GetCurrentTaskImpl`, `Simulator_SleepImpl` | verified |
| A7 | `AutonomyManager.GetNextAutonomyQueue` / `GetFirstNonEmpty` | High/low alternation with fallback | N | none | verified |
| A8 | `AutonomyManager.DequeueActor` | Removal on Sim destroy: linear scans of both lists, rebuilds the reaction `Queue` | N | none | verified |

**B. Search driver (`Autonomy`)**

| # | Method | Role | Yield | ICs | Tag |
|---|---|---|---|---|---|
| B1 | `TryFindBestAction` | `RunAutonomy(addToQueue: true)` | via B11 | - | verified |
| B2 | `RunAutonomy(bool)` | Sets search type `Autonomy`; for **low LOD** Sims runs `Update()` first (high LOD Sims get it from `SimUpdate.Simulate`) | via B11 | - | verified |
| B3 | `Update` | Per-Sim time step: motives, buffs, mood, skills, careers, relationships, opportunities, thought balloons, map tags, two `EventTracker.SendEvent` (heartbeat, DnP sync), DnP refresh flag. Listener code is arbitrary script | N [inferred for listeners] | not mapped (separate subsystem, docs/28 S4) | verified (calls) |
| B4 | `RunAutonomy(CommodityKind, bool)` | Bails if the Sim has a head interaction (unless override, which also turns meta off); `ClearScoring`; allocates the check table; insane-trait shortcut; conversation socials; exit-conversation balloon; `ScoreInteractionsOnObjects`; aborts if that returns non-Continue; chooses; pushes; NPC with no pick and not selectable, on a lot, no service → `Sim.MakeSimGoHome` | via B11 | - | verified |
| B5 | `TestInsaneAutonomy` | Collects all lot and inventory interaction pairs into a new list, tests random ones (`InteractionDefinition.Test` directly), pushes the first that passes | N | per-Test ICs (§1.4 group B) | verified |
| B6 | `SocialComponent.ScoreSocialsOnSims()` / `ChooseSimToSocializeWith` / `ScoreSocialsOnSims(Sim)` | In a conversation and on our turn: weighted pick of a member, then scores every social pair from `GetAllInteractionsForSim` through C1 | N | `Random_NextDoubleImpl` (weighted pick) [inferred via `RandomUtil`] | verified |
| B7 | `ScoreInteractionsOnObjects` | Turns on the per-search cache (C0), runs local scoring if `ShouldRunLocalAutonomy`, meta scoring if allowed | via B13 | - | verified |
| B8 | `ShouldRunLocalAutonomy` → `IsSufficientlyOnScreenForHighLODSimulation` | Local autonomy only for "high LOD" Sims: active household, active lot, same lot as the active Sim, hosted guest, daycare, resort worker, or outdoors and on screen. Re-evaluated at most every 60 ticks | N | `World_IsObjectOnScreenImpl`, `World_IsPositionOutsideImpl` + `Objects_GetPosition` (`IsOutside`), `Slots_GetParentIdImpl` (`LotCurrent`) | verified |
| B9 | `ScoreInteractionsForLocalAutonomy` | Picks the lot (override lot, current lot, or `FindClosestLotForLocalAutonomy` on the world lot); scores `lot.Map`, the Sim's own map, **every other Sim's map on the lot** (not on the world lot), the inventory map (not for NPCs on the world lot), situation interactions (generic search only), solo interactions | **N** (no yield call anywhere in it) | `Query_GetObjectsOnLot` (`lot.GetObjects<Sim>()`, fresh array each search) | verified |
| B10 | `FindClosestLotForLocalAutonomy` | Copies public meta objects + known lots into a new list; nearest lot under a distance threshold | N | `Objects_GetPosition` x2 per lot | verified |
| B11 | `ScoreInteractions(map, c)` / `ScoreInteractions(map)` | Generic search: for every commodity with use value > 0 and every desire below its max (plus energy at bedtime) → B12. Commodity search: B12 for that commodity only | N | - | verified |
| B12 | `ScoreInteractionsForCommodity` | Walks the map's list for one commodity, C1 per pair. A non-reset exception removes the pair from the map (self-healing) | N | - | verified |
| B13 | `ScoreInteractionsForMetaAutonomy` | Gate `CanRunAnyMetaAutonomy`; `Sim.CalculateNumSimsAtHomeOrGoingHome`; restarts the static timer; full meta: copies public meta objects + known lots into a new list and scores each (B14); toddlers/pets inside; current lot, home lot, career location as meta objects; go home / stay home / go out to yard pairs | **Y**: `YieldIfPossible` at 4 sites (§1.3) | `StopWatch_RestartStopwatch`, `StopWatch_GetElapsedTimeFloatStopwatch`, `Simulator_GetTaskImpl` (`HasBeenDestroyed` per meta object) | verified |
| B14 | `ScoreInteractionsForMetaObject` | Walks the object's `MetaAds`; commodity filter via `Tradeoff.SatisfiesCommodity` or `MetaAdSatisfiesCommodity`; C1 per ad | N | - | verified |
| B15 | `Sim.CalculateNumSimsAtHomeOrGoingHome` | Loop over `Sim.VisibleActors`, counts at home or running `GoHome`, into a static | N | `Slots_GetParentIdImpl` (`LotCurrent` inside `IsAtHome`) [inferred] | verified (loop) |
| B16 | `ConsiderBringingToddlersInside` / `ConsiderBringingPetsInside` | Only when meta runs and local does not: synthesises pick-up pairs for outdoor toddlers/pets, C1 each | N | `World_IsPositionOutsideImpl` + `Objects_GetPosition` (`IsOutside`) | verified |
| B17 | `YieldIfPossible` | See §1.3 | Y | `Simulator_GetCurrentTaskImpl` (x2), `Simulator_SleepImpl`, `Simulator_GetTaskImpl` | verified |

**C. Per interaction pair: dedupe, test, score**

| # | Method | Role | Yield | ICs | Tag |
|---|---|---|---|---|---|
| C0 | `CacheValuesToOptimizeTestFunctions` | Once per search: on fire, baby coming, neat, party guest, grouping situation, scuba, fire near on lot, tomb room, selected household members | N | `Slots_GetParentIdImpl` (`LotCurrent`), tomb room checks [inferred] | verified |
| C1 | `CalculateScoreAndAddToCandidates` | `InteractionCheckTable.TryAdd` (skip pairs already scored in this search), then C2, then `BestScores.Add` | N | - | verified |
| C1a | `InteractionCheckTable` (`Allocate`, `TryAdd`, `Clear`, `Free`) | 109-bucket hash set keyed by pair hash (definition ^ target); tables and nodes come from **static** pools | N | - | verified |
| C2 | `CalculateScore` → `InteractionObjectPair.TestAndCalculateScore` | Builds the parameters struct, runs C3; on pass, `IOverridesCalculateScore.CalculateScore` (a few definitions override it) or C8 | N | - | verified |
| C3 | `InteractionDefinition<TActor,TTarget,TInteraction>.Test` (base) | Null checks; walks the target's parent chain looking for the hand-tool drag object; tuning flags (disallow autonomous, fun exit, player Sim); C4; `UpdateCacheIfNeeded`; C5; special-case tests (C6 or the meta variant); **the definition's own `Test(actor, target, autonomous, ref tooltip)`**, which is arbitrary script, mods included; C7; tooltip special cases | N for the base; definition bodies not audited [inferred N] | `Slots_GetParentIdImpl` (one per parent level, at least one per Test), `Simulator_GetTaskImpl` (per real parent) | verified |
| C4 | `Autonomy.CheckAvailability` → `CheckAvailabilityOnLot` | Age/species, world restriction, motive threshold, traits, skill, career, buffs, owner-lot rules (greeted, community, public room), inventory, tomb room, mood, occult. Uses `Sim.IsAllowedInRoom` | N | `GameUtils_GetWorldType` / `GameUtils_GetWorldName` (only with a world restriction), `World_IsPositionOutsideImpl` + `Objects_GetPosition` (community lot and "outside" flags), `Slots_GetParentIdImpl` (`LotCurrent`) | verified |
| C4a | `Sim.IsAllowedInRoom(lotId, roomId)` | Lookup in a per-lot, versioned allowed-rooms cache; rebuilds it when the version moves (room flood over portals) | N | rebuild: `Query_GetObjectsOnLot` [inferred from the portal scan in `Lot`] | verified (cache) |
| C5 | `InteractionDefinitionUtilities.CommonTests` / `ScubaLotTests` | Autonomous: blocked, charred, not in world; allowed-in-room for the target's room; dead active Sim hidden check; baby/toddler level and standing tests; birth, fire, fire on lot, fogged tomb room, performance show, zombie; scuba lots (EP10) | N | `World_GetLotLocationImpl` (target with no lot, terrain), `World_ObjectGetHiddenFlags` (rare), `Slots_GetParentIdImpl` (`LotCurrent`) | verified |
| C6 | `InteractionDefinitionUtilities.SpecialCaseTests` | Target Sim age tests, horse in box stall, `InteractionsAreDisabled`, harvestable, imaginary friend, punishment ban (EP4), art pedestal parent walk, treasure pedestal, shut-down bot (EP11), **target on roof** | N | `World_IsOnRoofImpl`, `Slots_GetParentIdImpl` (pedestal walks) | verified |
| C7 | `Autonomy.CheckAvailabilityTooltip`, `SpecialCaseTooltipTests`, `ResortTests` | Snow level and heavy snow (Seasons), stress exit, pregnant, resort check-in (EP10), neat Sim and dirty object. On failure it builds a localized tooltip string **eagerly**, even for autonomous tests whose tooltip nobody shows | N | `World_HasAnyRoofOrFloorAbovePosImpl`, `World_GetLotLocationImpl`, `World_GetSeaLevelImpl` (shelter checks, Seasons only); `LocalizedStringService_*` on failing tooltips [inferred mapping] | verified |
| C8 | `Autonomy.CalculateScoreForObjectInteraction` | Tuning scoring function (`ScoringFunctionDelegate`, by name); meta ad score; C9; multipliers: outdoors traits, loyal dog, loner (iterates all actors on the target's lot), party host room, group, teen BFF, babysitter/butler, blocking score, public room, posture chain, vampire in daylight, box stall, snub targets (`SimDescription.Find` + two positions per target), allowed-in-room flag, **rain/hail on outdoor targets (creates a full `InteractionInstance` per pair just to test shelter)**, inventory in rain; then C11, interaction modifier delegate, in-use multiplier | N | `World_IsPositionOutsideImpl` + `Objects_GetPosition` (target `IsOutside`, every pair with a tradeoff), `Objects_GetPosition` (snub), `World_GetSunsetTime` / `World_GetSunriseTime` (vampire), Seasons shelter ICs (C7 list), `Slots_GetParentIdImpl` (`InUse`, `LotCurrent`) | verified |
| C9 | `Tradeoff.GetScore` → `InteractionScorer.ScoreList` + `TimeMultiplier` → `InteractionScorer.TimeToRoute` | Motive value of the outputs times a walk-time factor. Walk time is straight-line distance plus a per-level penalty, **no route plan** | N | `Objects_GetPosition` x2 (distance), `Slots_GetParentIdImpl` (`LotCurrent` x2) | verified (`TimeToRoute`); `ScoreList` internals [inferred managed math] |
| C10 | `MetaInteractionDefinition.MetaAdScore` | For lot meta ads: walks the lot's bubble-up commodity map and values each satisfied commodity against the Sim's motive | N | none seen | verified (first part) |
| C11 | `Autonomy.ComputeCheckScore` | Situation checks (per situation and child, hashtable per actor) and lot checks; `Check.Test` per matching check | N | not mapped (`Check.Test` bodies) | verified |
| C12 | `Autonomy.CalculateScoreForSocial` | Social scoring (reached through the social definitions' score override) | N [inferred] | not mapped | inferred (route) |

**D. Choose and push**

| # | Method | Role | Yield | ICs | Tag |
|---|---|---|---|---|---|
| D1 | `BestScores.Add` → `PriorityQueue.Add` / `AddInteractionOnlyIfBest` | Keeps the **top 10** scores in a preallocated min-heap; `AlwaysChooseBest` tunings kept one per definition in a side list | N | - | verified |
| D2 | `AssignProbabilitiesAndChooseInteraction` → `BestScores.ChooseInteraction` | Merges the side list; randomness 0 (distance-prioritised searches): random pick among scores within a fraction of the top; otherwise exponential weights and one random draw | N | `Random_NextDoubleImpl` | verified |
| D3 | `GetCreationParameters` + `InteractionCandidate.CreateInstance` | Builds the chosen `InteractionInstance` (allocates; `ConfigureInteraction`) | N | not mapped | verified |
| D4 | `ConsiderPerformingAutonomousAction` | Empty queue: push. Else replaces an autonomous head interaction of lower priority only if the score is considerably higher, with a time-based random interrupt chance | N | `Random_NextDoubleImpl` | verified |
| D5 | `PerformInteraction` → `UseThisInteraction` | `IImmediateInteraction`: new `ImmediateInteractionTask` via `Simulator.AddObject`; reaction: `Sim.InterruptWithNewInteraction`; normal: `InteractionQueue.Add`. The Sim's own task then runs it on its next `DoInteraction` pass (A1) | N | `Simulator_AddObjectImpl` (immediate only) | verified |
| D6 | `ClearScoring` | Clears the heap, returns the check table to the pool | N | - | verified |
| D7 | `Sim.MakeSimGoHome` | Fallback when an NPC search found nothing (docs/04a §3 covers its retry behaviour) | not mapped here | not mapped | verified (call) |

**E. Other entry points into the same scoring (run inside the caller's task)**

| Entry | Callers in decompiled code | Meta | Yields |
|---|---|---|---|
| `FindBestActionForCommodityOnLot` | 23 call sites | no | N |
| `FindBestActionForCommodity` | 6 | no | N |
| `FindBestSocial` | 5 | no (socials on one target) | N |
| `FindBestAction` (generic) | 4 | no | N |
| `FindActionsForCommodity` | 2 | no | N |
| `AutoSolveCommodity` (buff auto-solve) | 1 | yes when in motive distress | N: search type is `BuffAutoSolve`, so `YieldIfPossible` returns without sleeping |
| `RespondToEvent` (reactions) | `ReactionBroadcaster` | no (single pair, C2 only) | N |
| `ScoreAllInteractionsForInspectionWindow` | debug UI | yes | N (inspection flag skips the yield checks) |

All [verified]. The commodity searches temporarily overwrite the Sim's use value for that commodity in `InteractionScorer` and restore it after. Any of them started while a manager search for the same Sim is parked in a yield sets `mAutonomySearchWasInterrupted`, and the parked search aborts on resume with nothing pushed [verified in `SetSearchType` / `YieldIfPossible`].

Path size: 8 scheduling methods, 17 search-driver methods, 13 per-pair method groups (about 20 methods), 7 choose/push methods, 8 side entry points: about 55 methods on the main path, plus the per-definition `Test` and scoring-function bodies, which are open-ended (every interaction in the game and in mods).

### 1.3 Yield points [verified]

| # | Where | Condition | Effect |
|---|---|---|---|
| Y1 | `AutonomyManager.Simulate`, end of each iteration | always | `Sleep(0)`: next search no earlier than the next time the scheduler runs this task [inferred: next tick, docs/04a §1] |
| Y2 | `ScoreInteractionsForMetaAutonomy`, after each scored meta object (full meta loop, current lot, home lot, career location: 4 sites) | not the inspection window, count of meta objects a multiple of 5, static `sUpdateTimer` (millisecond stopwatch) above 1 ms, search type is `Autonomy`, and `CheckYieldingContext` passes | `Sleep(0)`; on resume, abort if another search type interrupted (`SearchInterrupted`) or the actor was destroyed (`ActorDestroyed`), else restart the timer and go on |
| Y3 | `Sim.DoInteraction` | idle branch | `Sleep(2/10/20)` on the Sim's task, not the search |

What never yields:
- The whole local search (B9 to B12 and all of C), every side entry point in table E, the low-LOD `Update` (B3), the choice and push (D).
- The timer restarts at the **start of the meta phase**, after the local phase, so local time is not charged to the 1 ms budget. A manager search therefore always runs its full local search plus at least 5 meta objects and at least 1 ms of meta scoring in one slice.
- The interaction definitions' own `Test` bodies and tuning scoring functions are expected not to yield [inferred; not audited across all definitions]. A yield there inside a side entry point would run on the caller's interaction task.

### 1.4 Internal calls on the path (input for T-IC-c)

Names checked against the extracted IC name table (docs/04a §2). The wrapper chain is SimIFace static → interface instance → ScriptCore DllImport [verified for each row's wrapper unless tagged].

| IC | Reached from | Frequency |
|---|---|---|
| **Group A: per search** | | |
| `ScriptCore.Simulator::Simulator_GetTaskImpl` | `HasBeenDestroyed` (A6, B13 per meta object, situations), `GameObject.GetObject` for every real parent | per search + per meta object |
| `ScriptCore.Queries::Query_GetObjectsOnLot` | B9 `lot.GetObjects<Sim>()` (allocates an array) | 1 per local search on a non-world lot |
| `ScriptCore.StopWatch::StopWatch_RestartStopwatch` | B13 | 1 per meta search + 1 per yield |
| `ScriptCore.StopWatch::StopWatch_GetElapsedTimeFloatStopwatch` | B13 | every 5th meta object |
| `ScriptCore.Simulator::Simulator_GetCurrentTaskImpl` | `CheckYieldingContext` (twice per yield: once directly, once inside `Simulator.Sleep`) | per yield |
| `ScriptCore.Simulator::Simulator_SleepImpl` | Y1, Y2, Y3 | per search + per yield |
| `ScriptCore.World::World_IsObjectOnScreenImpl` | B8 LOD check | at most 1 per Sim per 60 ticks, only outdoors / room 0 off the active lot |
| `ScriptCore.Random::Random_NextDoubleImpl` | D2, D4, B6 | 1-2 per search |
| `ScriptCore.Simulator::Simulator_AddObjectImpl` | D5 immediate interactions | rare |
| **Group B: per tested or scored pair (the hot set)** | | |
| `ScriptCore.Slots::Slots_GetParentIdImpl` | C3 drag-object parent walk (every Test), every `LotCurrent` and `InUse` read (C4, C5, C8, C9), pedestal walks (C6) | several per pair |
| `ScriptCore.Objects::Objects_GetPosition` | `IsOutside` (C8 for every pair with a tradeoff, C4 for some), C9 distance (x2), snub check (x2 per snub target), B10 | 3+ per scored pair |
| `ScriptCore.World::World_IsPositionOutsideImpl` | `IsOutside` (C8, C4, B8, B16) | 1+ per scored pair |
| `ScriptCore.World::World_IsOnRoofImpl` | C6 | 1 per Test that reaches the special-case tests |
| **Group C: conditional** | | |
| `ScriptCore.GameUtils::GameUtils_GetWorldType`, `GameUtils_GetWorldName` | C4 world restriction | per pair whose tuning restricts worlds |
| `ScriptCore.World::World_GetLotLocationImpl` | C5 target without a lot, `LotManager.GetLotAtPoint` in shelter and fog checks | Seasons rain/hail: per outdoor pair |
| `ScriptCore.World::World_HasAnyRoofOrFloorAbovePosImpl` | Seasons shelter check (C7, C8) | rain/hail/deep snow: per outdoor pair |
| `ScriptCore.World::World_GetSeaLevelImpl` | shelter check on diving lots | rare |
| `ScriptCore.World::World_GetSunsetTime`, `World_GetSunriseTime` | `SimClock.IsNightTime` in C8 | vampire actor: per outdoor pair |
| `ScriptCore.World::World_ObjectGetHiddenFlags` | C5 dead active non-selectable actor | rare |
| `ScriptCore.LocalizedStringService::LocalizedStringService_GetLocalizedStringBy*` | failing tooltip tests (C7) | per failing pair [inferred wrapper mapping] |
| `ScriptCore.Objects::Objects_IsValid` | A1 (Sim task, after an interaction) | not on the search itself |

Size: **21 ICs** (9 per search, 4 per pair, 8 conditional), plus `Objects_IsValid` on the Sim side. Not mapped (left for T-IC-c): the low-LOD `Update` subtree (B3), `InteractionQueue.Add`, `CreateInstance` / `ConfigureInteraction`, `Check.Test`, posture multipliers, and every definition-specific `Test` and scoring function.

Observations for T-IC-c [inferred, from the frequencies above]:
- The per-pair set is small and repetitive: parent id, position and is-outside are read again and again for the same actor and target inside one search. A per-search memo of actor position, actor `LotCurrent` and target outside/position would remove most of group B without touching game logic.
- Rain and hail multiply the per-pair cost: one `InteractionInstance` allocation plus `GetLotLocation` and a roof query per outdoor pair (C8).

### 1.5 Existing caches [verified]

| Cache | Where | Scope | What it saves |
|---|---|---|---|
| Commodity → pair lists | `CommodityInteractionMap` (`lot.Map`, each Sim's map, inventory map; `Dictionary<ulong, List<InteractionObjectPair>>`) | maintained on object add/remove and tuning reload | no per-search object enumeration; local search walks prebuilt lists per commodity |
| Tuning lookup | `InteractionObjectPair.AddTuning`: `sRequiresTuningCache` (per definition type), `sTuningCache` (definition type, target type) | process | reflection and tuning lookup once per type pair |
| Actor facts | `CacheValuesToOptimizeTestFunctions` + `mUseCachedValues` (C0) | one search | 9 actor-level checks done once, not per Test (`UpdateCacheIfNeeded` recomputes per Test when no search is active) |
| Scored-pair set | `InteractionCheckTable` (C1a), pooled | one search | each pair is tested and scored once per search even if it serves several commodities |
| Top candidates | `BestScores` / `PriorityQueue(10)`, preallocated | per Autonomy object, cleared per search | no sort of all candidates |
| LOD | `IsSufficientlyOnScreenForHighLODSimulation` (`mLODCheckTick`, 60 ticks) | per Sim | LOD walk and on-screen IC at most every 60 ticks |
| Allowed rooms | `Sim.IsAllowedInRoom` versioned per-lot dictionary | per Sim, per lot version | room flood only after the lot changes |
| Fogged tomb rooms | `TombRoomManager.IsObjectInAFoggedRoom(target, useCachedValues: true)` in C5 | not traced | inferred: per-object fog result |
| Object fields | `GameObject.RoomId`, `Level`, owner lot, `InWorld`/`InInventory`/`Charred` flags, blocking time | managed fields | no IC for these reads |
| Meta home pairs | `mMetaInteractionGoHome`, `...StayHome`, `...GoOutToYard` | rebuilt only when the home lot changes | no allocation per search |

Not cached (each search redoes it) [verified]: Test results and scores across searches (even when nothing on the lot changed); the Sim array on the lot (`Query_GetObjectsOnLot`); the copy of public meta objects + known lots (B10, B13); `CalculateNumSimsAtHomeOrGoingHome`; motive/desire use values feeding B11.

### 1.6 Notes for a second managed thread (docs/30 §6) [verified unless tagged]

Static or shared state the search writes, beyond the live world reads docs/28 S2 already lists:
- `Autonomy.sUpdateTimer` (one static stopwatch for all Sims), `InteractionCheckTable` static table and node pools, `Sim.sNumSimsAtHomeOrGoingHome`, `LiveDragHelperModel` cached drag object (cleared after `FindBestAction`), `InteractionObjectPair` static tuning caches (add-only).
- Per-Sim state: `InteractionScorer` use values (temporarily overwritten by commodity searches), `mBestScores`, `mCurrentSearchType` / `mAutonomySearchWasInterrupted`, `IsRunningLocalAutonomy` (read by the manager's enqueue).
- Side effects inside scoring: removal of throwing pairs from shared maps (B12, B5), `InteractionInstance` allocation in the rain path (C8), event sends in the low-LOD `Update` (B3).
- So a worker could at most run C2-C11 on a snapshot; the pick and push (D) and `Update` (B3) must stay on the sim thread [inferred].
