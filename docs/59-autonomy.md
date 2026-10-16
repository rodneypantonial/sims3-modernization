# 59. Autonomy: call graph, yield points, internal calls, caches, read and write sets (T-AUT-a, T-AUT-b)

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

## 2. Read set, write set and interaction `Test()` sample (T-AUT-b)

Static read of the same decompiled scripts as §1, no game run. Scope: the manager search (B, C, D), the side entry points (E) and the per-definition `Test` bodies. It answers docs/62 §4: which state a worker must be handed so that the scoring path does not touch live game state or call an IC. IC verdicts are from `docs/data/ic-safety.csv` (docs/62). Tags as in §1. Sizes are estimates [inferred] unless a measurement is cited.

### 2.1 Method

- **Core path [verified]:** member-access inventory of the §1.2 methods in `Autonomy`, `InteractionDefinitionUtilities`, `InteractionScorer`, `Tradeoff`, `MetaInteractionDefinition` and `InteractionObjectPair` (about 1,540 lines, 483 distinct receiver.member chains), then read by hand where a chain hides an IC.
- **`Test()` population [inferred, mechanical]:** a scan pulled every `Test(actor, target, isAutonomous, ref tooltip)` override from all assemblies: **4,932 bodies, 4,342 without DEBUG/cheat definitions**. Each body was expanded one level into same-file helpers and tagged by name patterns (wrapper names that reach an IC, writes, yields, random draws). Not followed: helpers in other files, virtual calls, tuning scoring functions, `ActionData` procedural social tests. The scan undercounts ICs and overcounts writes (a local list `Add` or a lambda looks like a write).
- **Sample [verified by reading]:** 30 common definitions (§2.4) plus 30 drawn with a seeded RNG (mulberry32, seed 59) from the 4,342; each body and its helpers, including cross-file helpers where the class depended on them, was read by hand.
- Also counted [verified]: **225** definitions override the parameter-level `Test(ref InteractionInstanceParameters, ...)` (the socials among them), **202** bodies call `base.Test`, and **22** classes implement `IOverridesCalculateScore`. These run on the same path and are open-ended like the bodies.

### 2.2 Read set

Grouped by owner. "IC" = reached through a SimIFace wrapper; the verdict column is from `ic-safety.csv`. Everything else is a managed field or property read.

**A. Actor (`Sim`, `SimDescription`, managers): per actor, once per search** [verified unless tagged]

| Group | What the path reads | Where | IC |
|---|---|---|---|
| Identity | age, species, gender, `CASAGSAvailabilityFlags`, occult types and current occult, robot/bot/ghost/vampire/mummy/zombie/plant flags, celebrity level, `IsVisuallyPregnant`, death style | C4, C5, C6, most Tests | none |
| Placement | `LotCurrent`, `LotHome`, `RoomId`, `Level`, `IsOutside`, `IsAtHome`, `Position`, hidden flags, `InWorld`, `Bed` (lot, room) | C4, C5, C8, C9, Tests | `Slots_GetParentIdImpl` (LotCurrent walk), `World_IsPositionOutsideImpl` + `Objects_GetPosition`, `World_ObjectGetHiddenFlags`: PROXY |
| Motives | `Motives.GetValue` per commodity, motive tuning (insatiable), distress and stress tests, `MoodManager.MoodValue`, mood thresholds | C4, C9, C10, Tests (bath, shower, go home) | none |
| Scorer | `InteractionScorer` use values, desire curves (`GetDesireYFromX`, `MaxY`), interaction modifier, commodity-desire map | B11, C9, Tests | none |
| Buffs, traits, skills | `BuffManager.HasElement`/`HasAnyElement`/buff list, `TraitManager.HasElement`, `SkillManager.GetSkillLevel`, `IsAutosolving` | C4, C8 (outdoors, loner, loyal dog traits), Tests | none |
| Career, service | `Occupation` (guid, highest level), `CareerManager`, `CareerLocation`, `Service` type and motives, performance-career show flag | C4, C5, B13 | none |
| Social | `Conversation`, `SocialComponent` (only-allowed social), `SnubManager` targets, greeted lots (`IsGreetedOnLot` → household greeted set), `Relationship.Get` (LTR, bits, liking) to targets on the lot | B6, C8, C12, socials | none |
| Activity | `Posture` (container, chain, `Satisfies`), `InteractionQueue` head and priority, `CurrentInteraction`, `IsSleeping`, situations of the actor (`SituationComponent`, party, grouping, daycare, fire) | C5, C8, C11, most Sim-target Tests | none |
| Household, control | `Household` (roommates, real estate, greeted set), `IsSelectable`, `IsNPC`, `IsActiveSim`, `AutonomyRestrictions.GetLevel` | C4, Tests (go home, visit) | none |
| Inventory | `Inventory.Contains`, `Find`/`FindAll`, inventory commodity map | B9, C4, C5, Tests | none |
| Caches | `IsAllowedInRoom` (per-lot room cache, version), the 9 C0 cached flags, `mLODCheckTick`, times (`WhenArrivedOnLot`, `LastAutonomousVisitDate`, last wake-up, last sip) | C4a, C0, Tests | rebuild: `Query_GetObjectsOnLot` [inferred] |

**B. Other Sims on the lot (as targets of socials and Sim interactions): per Sim** [verified]: identity flags as above, `ShowSocialsOnSim`, `CanBeSocializedWith`, `InWorld`, posture (swimming, kissing booth, box stall, carried), queue head (sleeping, rabbit hole, eating/peeing, user-directed priority), `IsSleeping`, `IsLeavingLot`, `LotCurrent`/`LotHome`/`IsOutside` (both sides), greeted state, celebrity level, object in right hand (`Slots_GetContainedObject`, PROXY), `SimRoutingComponent.IsInCarSequence`, active role, relationship to the actor. Loner and babysitter multipliers read **every Sim on the target's lot or in the household** (room, sleeping, age).

**C. Objects (targets): per object** [verified]

| Group | Reads | IC |
|---|---|---|
| Hierarchy | `Parent` chain (drag-object walk C3, pedestal walks C6, `InUse`, `LotCurrent`) | `Slots_GetParentIdImpl` PROXY (hot rank 1) |
| Place | `Position`, `IsOutside`, `IsOnRoof`, `RoomId`, `Level`, owner lot, `IsInPublicResidentialRoom`, on diving floor, fogged tomb room | `Objects_GetPosition`, `World_IsPositionOutsideImpl`, `World_IsOnRoofImpl` PROXY (ranks 2-4); `RoomId`/`Level` are managed fields |
| Life cycle | `InWorld`, `InInventory`, `Charred`, `IsBlocked`, `HasBeenDestroyed`, `InteractionsAreDisabled` | `Simulator_GetTaskImpl` PROXY (rank 5) for destroyed |
| Use | `InUse`, `ActorsUsingMe`, `IsActorUsingMe`, blocking score, in-use multiplier | parent walk |
| Object state (Tests) | `Repairable.Broken`, turned on, stocked/empty, fridge inventory, food recipe, trash units, mailbox flag, `CanBeUsedAsBed`, viewable, harvestable, cooldowns, owner fields | none (managed) |
| Item | `ItemComp.InventoryParent`, inventory owner lot | none |

**D. Lot: per lot scored (current, home, career, every meta lot)** [verified]: `LotId`, type flags (community, residential, world lot, open venue, diving, resort check-in), `Household`, `Map` (commodity → pair lists), `Checks`, `FireManager` (fire on lot, near source), public room list, per-type object caches (`GetObjectsInRoom` hits a managed cache; a miss and every `GetObjects<T>`/`CountObjects<T>` go to `Query_GetObjects`/`Query_CountObjects`, PROXY), bubble-up commodity map (meta), `MetaAds` per meta object, `GetMetaAutonomyType`.

**E. World and globals** [verified]: `SimClock` ticks (managed statics), `SimClock.IsNightTime` (`World_GetSunsetTime`/`GetSunriseTime`, PROXY), `SeasonsManager` (enabled, weather, snow level, shelter test: `World_GetLotLocationImpl`, `World_HasAnyRoofOrFloorAbovePosImpl`, `World_GetSeaLevelImpl`, PROXY), world type and name (`GameUtils_GetWorldType`/`GetWorldName`, PROXY, constant per load), product flags (`GameUtils.IsInstalled` → `GameUtils_GetProductFlags`, **SAFE**), `PlumbBob.SelectedActor`, active household and its lot, `GameStates.IsBuildBuyLikeState`, `LiveDragHelperModel` dragged object, `Sim.VisibleActors` (B15), `SimDescription.Find` (snub), meta-autonomy public objects + known lots, `LotManager.GetWorldLot`/`GetLot`/`GetLotAtPoint`, situation registries (`Situation.GetSituations<T>`), `TombRoomManager`, `Party`, `Punishment` bans.

**F. Tuning (process-wide, read-only after load)** [verified reads; read-only inferred]: per-pair `InteractionTuning` (`Availability` flags and thresholds, world restrictions, scoring-function name, posture preconditions, `Checks`, commodity outputs), `TraitTuning`, `SocialComponent`/`Babysitter`/`Butler`/`Party` multipliers, `k*` constants in Tests (550 bodies), `ActionData` social tuning, motive and desire curves. Written only at load and tuning reload [inferred], so a worker can read it in place.

**Size of the read set.** About 100 distinct members on the core path: ~40 actor, ~25 object, ~15 lot, ~20 world/global [verified count of distinct chains, grouped by hand]. Test bodies add mostly managed reads of the same groups (actor flags 607 bodies, lot or parent 1,183, object state 901, queue/posture 575, motives/buffs 405, traits 257, situations 145) [inferred, mechanical].

### 2.3 Write set

Everything the scoring path writes outside its own locals [verified unless tagged]:

| Owner | Write | When | Worker consequence [inferred] |
|---|---|---|---|
| `Autonomy` (per Sim) | `mBestScores` heap and side list, `mHasBeenScored` check table, `mUseCachedValues` + 9 cached flags (C0), `mCurrentSearchType`, `mAutonomySearchWasInterrupted`, `IsRunningLocalAutonomy`, `mLODCheckTick` | every search | worker-private copies; only the result goes back |
| `InteractionScorer` (per Sim) | use value of one commodity overwritten and restored | commodity searches (E) | worker gets its own use-value table |
| `Sim` | `IsAllowedInRoom` per-lot cache rebuild (C4a); exit reasons + `OnExitReasonsAdded` event (one sampled Test, §2.4) | room cache: after a lot change; exit reason: Test-specific | precompute room access in the snapshot; definitions that write the actor stay on the sim thread |
| Statics | `Autonomy.sUpdateTimer`, `InteractionCheckTable` table and node pools, `Sim.sNumSimsAtHomeOrGoingHome`, `LiveDragHelperModel` cached drag object, `InteractionObjectPair` tuning caches (add-only), meta home pairs `mMetaInteractionGoHome`/`StayHome`/`GoOutToYard` | per search / per yield / on home-lot change | per-worker pool and counter; tuning cache warmed on the sim thread |
| Random state | script RNG (`RandomGen`, `Random_NextDoubleImpl` PROXY): D2, D4, B6, plus any Test that draws (PokerTable chair pick, 12 bodies by scan) | per search, per such Test | worker-owned RNG seeded by the sim thread (docs/27, docs/62 rank 10); definitions that draw in `Test` are not deterministic against the live game anyway |
| Shared maps | `CommodityInteractionMap.RemoveInteractionForObject` on a throwing pair (B12, B5) | rare | report the pair; the sim thread removes it |
| Definition singletons | instance fields written inside `Test` (BotChargingStation `Recharge` caches its `Owner`; scan: 72 bodies assign a non-local name, part of them lambdas and discards) | per Test | shared across Sims; such definitions stay on the sim thread |
| Game objects | `PlantObjectHere` creates, adds, ghosts and destroys a soil object inside `Test`; `Jetpack.FlyAround` creates a jig and runs a placement search (both via `CreateObjectOutOfWorld`, `Simulator_CreateObjectImpl` **UNSAFE**) | per Test | never on a worker |
| UI | thought balloon on conversation exit (B4), not inside scoring | per search | stays on the sim thread |
| Heap | query result arrays, `new List` in 265 Test bodies, closures and tooltip callbacks, eager localized tooltip strings (494 bodies build `CreateTooltipCallback(LocalizeString(...))` on a failing branch: `LocalizedStringService_*` PROXY), one `InteractionInstance` per outdoor pair in rain or hail (C8) | per pair | allocation is legal on a worker with docs/30 P3; the localized string IC and the rain instance are not, see §2.5 |

Events: no `EventTracker.SendEvent` in any sampled or scanned `Test` body (0 of 4,342 by name) [inferred, one-level scan]; the only event raise found is `OnExitReasonsAdded` above. Yields: **none** in any `Test` body (0 of 4,342 call `Simulator.Sleep`, `Yield`, `YieldIfPossible` or a wait) [inferred, one-level scan], which supports the §1.3 assumption.

### 2.4 `Test()` sample

Classes: **M** pure-read, managed state only; **H** pure-read plus hot-set ICs only (parent walk, position, outside, roof, destroyed: docs/62 ranks 1-5); **P** pure-read plus another PROXY IC (query, slots, pool/terrain); **U** reads an UNSAFE IC; **W** writes outside its locals (includes random draws); **Y** yields. A definition in M, H or P is pure-read. All rows [verified] by reading the body and the helpers named.

**Common set (30).** Picked as the definitions every Sim or the usual household objects offer (every Sim to every other Sim, chairs, fridge, bathroom, bed, TV, computer, bookshelf, stereo, decor, mailbox, trash can, visits), since there is no static per-household count.

| # | Definition | Reads (main) | ICs (verdict) | Class |
|---|---|---|---|---|
| 1 | socials (`SocialInteractionA`, all action keys; parameter-level Test + `CanSocializeWith`) | ages, posture, queue head, sleeping, relationship, greeted state, celebrity, drink in hand, both Sims' lot and outside flags | parent walk, `Objects_GetPosition` + `World_IsPositionOutsideImpl` ×2, `Slots_GetContainedObject` (PROXY); `ActionData` procedural tests not audited | P |
| 2 | `Chat` (toddler) | target age, learn-to-talk skill | none | M |
| 3 | `Tickle` | target age | none | M |
| 4 | `PickUpChild` | ages, postures, carry posture | none | M |
| 5 | `Sim.WakeUpSim` | species, sleeping, posture container, cooldown time | none | M |
| 6 | `Sim.GiveGift` | postures, greeted state (household, situation, relationship, lots) | parent walk | H |
| 7 | `Sim.SocializeWith` | conversation, postures, then `CanSocializeWith` as #1 | as #1 | P |
| 8 | `Sit` | sittable cast; autonomous returns before the posture checks | none | M |
| 9 | `ViewObjects` (paintings, sculptures, decor) | viewable, parent, drag model, beach lot | `World_IsInPoolImpl`, position; beach: terrain height, sea level (PROXY) | P |
| 10 | `Fridge_Prepare` (party food) | party host situation, `base.Test` | `Query_CountObjects` (PROXY) | P |
| 11 | `Fridge_EatLeftovers` | robot, hunger buffs, home lot, butler, fridge inventory (`FindAll` with in-use check, allocates) | parent walk | H |
| 12 | `Fridge_GetRandomSnack` (have snack) | none | none | M |
| 13 | `Eat` (served food) | in use, empty, recipe, vampire food, parent (bake sale), ghost grave lookup | parent walk | H |
| 14 | `CleanUp` (dishes) | slob trait, serviceable (active household, real estate, room, service job), in use, parent | parent walk | H |
| 15 | `Toilet.UseToilet` | none | none | M |
| 16 | `Shower.TakeShower` | hygiene motive, robot, broken; lazy tooltip | none | M |
| 17 | `Sink.WashHands` | trait, broken | none | M |
| 18 | `Sink.BrushTeeth` | broken | none | M |
| 19 | `Bathtub.TakeBath` | hygiene motive and desire curve, broken, cat in tub (`ActorsUsingMe`) | parent walk | H |
| 20 | `BedSleep` | mummy, bed usable, electronics in the room (`GetObjects<IDisturbingElectronicObject>`, allocates a list and a dictionary per Test) | `Query_GetObjects` (PROXY) | P |
| 21 | `BedRelax` | bed usable | none | M |
| 22 | `TV.WatchTVAutonomously` | trait, broken, workout, `ActorsUsingMe`, Sims asleep in the room (lot room cache) | parent walk; `Query_GetObjects` only on a cache miss | H |
| 23 | `Computer.PlayComputerGames` | laptop/greeted/venue, broken, chair at the desk (surface slots, in-front test) | slots and position (PROXY) | P |
| 24 | `Computer.ChatRandom` | same helper as #23 | as #23 | P |
| 25 | `Bookshelf_ReadSomething` | shelf inventory | none | M |
| 26 | `Stereo.DanceSolo` | bonehilda, community stereo on, broken, dancer situations, installed packs | parent walk; `GameUtils_GetProductFlags` (SAFE) | H |
| 27 | `Mailbox.GetMail` | home lot vs mailbox lot field, flag, virtual unit | none | M |
| 28 | `TrashcanIndoor.EmptyTrash` | serviceable, broken, neat trait, fill level | parent walk | H |
| 29 | `GoHome` (meta) | home lot, resort, autonomy restriction level, buffs, lot hunger commodity, situations, curfew | parent walk | H |
| 30 | `VisitLot` (meta) | greeted, restriction level, last visit time, houseboat, lot type, owner, callbox (`GetObjects<Callbox>`) | `Query_GetObjects` (PROXY) | P |

**Random set (30)** (seed 59; by class):

| Class | Definitions |
|---|---|
| M (17) | `CityHall.TriggerCelebration`, `Sim.CatDogInvestigate` (true), `BrainEnhancingMachineCollege.UpgradeToLevelThree`, `Phone.CallSellVacationHomeLot` (world name: constant), `OccultFairy.PickNewWings`, `DrillHole.EscapeFromDrillHole` (true), `TreasureChestEP10.SetRequiredSkillLevel` (true), `Treehouse.WooHoo` (true), `Stand`, `FindJobNewspaper`, `Sim.SaluteFlag`, `Daycare.HelpDaycareChildWithHomework`, `MagicGnomeBase.GrabAngryGnome`, `Sim.BecomePlantSim` (true), `Sim.TurnToFaceAndAskToLeave` (true), `MoveHouseholdIn`, `Sim.CallOverToDance` |
| H (5) | `ResortFrontDesk.BaseFrontDeskSocialA`, `TimePortal.RemoveRainbowDew`, `ShoppingRegister.Browse`, `DiveWell.SetAsWarpWell`, `RabbitHole.RenameRabbitHole` |
| P (5) | `TV.PlayVideoGameSystemOnTVOnline` (closest object, radius), `LightGameObject.FrugalTurnOff` (`World.LightGetDimmer`), `FrontDeskProxyInteractions` (`GetObjects`), `DanceOnCounterOrTable` (`World.GetObjects` at a location, space above), `ClothingPileWet.DryClothesOnClothesline` (`Queries.CountObjects`, closest clothesline) |
| W (3) | `PokerTable.PlayPoker` (random chair pick via `RandomUtil.GetInt`, eager localized tooltip), `BotChargingStation.Recharge` (writes the definition's `Owner` field), `FVShoppingRegister.Buy` (adds an exit reason to the actor, which raises `OnExitReasonsAdded`) |
| U, Y | none |

**Class counts**

| Class | Common 30 | Random 30 | Sample 60 | Population scan, 4,342 [inferred] |
|---|---|---|---|---|
| M pure-read, managed | 13 | 17 | 30 (50%) | 2,972 (68%), of which 1,036 are `return true` |
| H pure-read + hot ICs | 9 | 5 | 14 (23%) | 849 (20%) |
| P pure-read + other PROXY | 8 | 5 | 13 (22%) | 277 (6%) |
| W writes | 0 | 3 | 3 (5%) | 241 (6%; overcounts, includes 5 random-only) |
| U reads UNSAFE IC | 0 | 0 | 0 | 2 (`PlantObjectHere`, `Jetpack.FlyAround`: create objects; found by IC name search, already counted in the rows above) |
| Y yields | 0 | 0 | 0 | 0 |
| **pure-read (M+H+P)** | **30** | **27** | **57 (95%)** | ~4,100 (94%) |

Reading the split [inferred]:
- The scan's P share is lower than the sample's because most query and slot calls sit in cross-file helpers (`IsComputerUsable`, `IsRoomBeingDisturbedByElectronics`, `CommonVisitTest`) that the one-level scan does not follow. The sample is the better estimate for P: about one definition in five.
- The common set is heavier in P and H than the random set: the household definitions Sims actually score are the ones that look at the room, the lot and other Sims. A per-search estimate should weight by pairs scored, which favours socials (P) and object definitions (H) over the many `return true` definitions.
- No sampled or scanned `Test` yields or sends an event. The unsafe share is small but real and cannot be found by sampling alone: a worker needs an allow-list (docs/62 §4), not a deny-list.

### 2.5 What a snapshot must contain to cover the pure-read share

Two kinds of state, with different rules [inferred from §2.2-2.4 and docs/62 §3-4]:

1. **IC-backed values: copy them.** Every PROXY IC the pure-read definitions reach becomes a field, filled on the sim thread before the worker starts (a per-call sync proxy costs up to a sim pass, docs/62 §3).
2. **Managed state: copy what is enumerated, revalidate what is scalar.** `Test` bodies read live managed objects directly (`target.Repairable.Broken`, `a.BuffManager`), so a full copy is not possible without rewriting each definition. Scalar reads that race with the sim thread can only give a stale answer. Collections the bodies enumerate (buff lists, `ActorsUsingMe`, inventories, situation lists, relationship tables, lot object caches, commodity map lists) can throw or misread while the sim thread changes them (Mono 1.2 `List`/`Dictionary` have no concurrent-reader guarantee). So: copy the enumerated collections or hold them still, and have the sim thread re-run `Test` (C3) on the picked candidate, and the next ones if it fails, before D2-D5. Staleness then changes only the ranking, never what runs.

Snapshot content (per search; one actor, the lot it scores, the meta lots):

| Scope | Fields | Covers | Size [inferred] |
|---|---|---|---|
| Per object on the scored lot (every target in `lot.Map`, the actor's inventory map and every Sim map on the lot) | id; position (12 B); parent id and root parent; lot id; room id; level; flag word: in world, in inventory, charred, blocked, interactions disabled, destroyed, **outside**, **on roof**, **in pool**, hidden, public room, fogged room, broken, in use; `ActorsUsingMe` ids; blocking score; owner lot | ranks 1-5, `World_IsInPoolImpl`, hidden flags; H class and most of C3-C8 | ~64 B + 8 B per user; 300-800 objects on a furnished home lot → 20-60 KB |
| Per lot scored | id, type flags, household id, fire state, public room list, room table (per room: allowed for this actor, Sims in room, sleeping Sims), **per-type query results** used by allow-listed Tests (counts and id lists: callbox, prepared food, disturbing electronics, surfaces/chairs, clotheslines, front desks), a frozen copy of the pair lists the search walks | `Query_*`, `IsAllowedInRoom`, `GetObjectsInRoom`, B9/B11 walk; P class queries | ~1-4 KB + 4 B per pair (pair counts not measured; 1-5k pairs → 4-20 KB) |
| Per actor | motives and desire values, use values (own table), mood, buff and trait id lists, skill levels, career, occult, identity flags, household, lot home, posture container and kind, queue head (definition type, target, priority), conversation, greeted lots, snub list, inventory item types, situations, times; the 9 C0 flags | C4, C8-C11, actor-side Test reads | ~2-4 KB |
| Per other Sim on the lot (social targets) | identity flags, sleeping, posture kind, queue head kind and priority, social flags, greeted state, lot and outside flags, celebrity level, right-hand object kind, in-car flag, relationship row to the actor | socials (P), C8 loner/babysitter/butler multipliers, Sim-target Tests | ~0.3 KB per Sim |
| Per meta search | public meta objects and known lots (ids, positions), meta ads per object, bubble-up commodity maps (frozen), home/career meta pairs, `sNumSimsAtHomeOrGoingHome` computed on the sim thread | B10, B13-B16 | ~10-50 B per meta object, a few hundred meta objects → under 20 KB |
| World, once per search | sim clock ticks, sunrise/sunset, weather and snow level, **per outdoor target shelter flag only while it rains, hails or snows**, world type and name, active household and selected Sim, autonomy restriction levels, build-buy state, dragged object, RNG seed | §2.2 E; docs/62 ranks 10-15 | under 1 KB + 1 bit per outdoor target |
| Tuning | none: shared read-only | §2.2 F | 0 |

Total: about **30-100 KB per local search** on a busy home lot, plus up to 20 KB with meta [inferred]. The sim-thread cost is about 4-5 native calls per object (docs/62 §3) plus the per-type queries, once per search instead of several calls per pair.

Not covered, so these definitions stay on the sim thread (the allow-list rule):
- W and U: definitions that write the actor, a definition field, the RNG, or create objects (3 of 60 sampled; `PlantObjectHere` and `Jetpack.FlyAround` by scan).
- Bodies whose cross-file helpers were not read: the allow-list must be built from a full managed call graph per definition (docs/62 §6), not from this sample. The sample says the payoff is large: about 95% of definitions are pure-read, and with the snapshot above the H share (~23%) and the M share (~50%) need nothing else.
- Failing tooltips: 494 bodies build a localized tooltip string on a failing branch, some on autonomous calls (`LocalizedStringService_*`, PROXY, low confidence). Options: a per-definition check that the branch is non-autonomous, or a worker-side stub that returns an empty tooltip. Autonomous tooltips are never shown (§1.2 C7), so the stub would not change behaviour.
- Rain and hail: C8 builds an `InteractionInstance` per outdoor pair; the snapshot shelter flag replaces it, which means a worker variant of C8 rather than the game's method.
- Tuning scoring functions, `Check.Test` (C11), `ActionData` procedural social tests and `IOverridesCalculateScore` (22 classes) are not sampled here; they need the same audit before socials can leave the sim thread.
