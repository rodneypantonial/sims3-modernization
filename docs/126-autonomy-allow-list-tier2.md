# 126. Autonomy allow-list tier 2: the rest of meta and the local phase

The next step after allow-list v0 (docs/122 §12.3: 12 meta definitions + 7 implementors). Takes the definitions after the pilot by sampled scoring share (docs/75, `docs/data/autonomy-entry-list.csv`), runs the `managed-callgraph.ts` closure for each, classifies every IC the pilot snapshot does not already answer by the docs/121 scheme (a snapshot or cache, a-stub, b sim thread, c safe, d unclear; plus **w** = the IC writes engine or sim state), and lists which definitions are ready with the existing snapshot, which need new snapshot rows and which are blocked. Static only: call-graph index and assemblies of the Steam 1.67 install, the decompiled class library for the hook sites. No game run, no build. Per-candidate table: `docs/data/autonomy-tier2.csv`; generator `tools/autonomy-tier2.ts`.

Tags: **[verified]** = tool output or read in the decompiled class library for this note; **[inferred]** = from names, the docs/62 scan or sample shares, not read to the end.

## Summary

| | Samples | Share of scoring |
|---|---|---|
| Pilot (allow-list v0 + the meta part of the shared base path) | 640 | 62.0% |
| **Tier 2 (everything else)** | **393** | **38.0%** |
| Tier 2 newly covered, ready with the 4 tier-2 hooks (§3), no new row | 164 attributed + ~111 shared base path | **~27%** [inferred] |
| Tier 2 newly covered, plus the new rows of §4 | 189 attributed + ~128 shared base path | **~31%** [inferred] |
| Left: blocked definitions, unresolved local buckets, unmapped base frames | ~76 | ~7% |

Of 1,033 scoring samples (docs/75 §2). "Attributed" = samples in a row whose types have a verdict (row 5's bucket split by its candidates' verdict counts); "shared base path" = the 142 non-meta samples of `CheckAvailability`, `CommonTests`, C2 self and `get_Parent`, which follow the local pairs and are split here in the same ratio as the attributed local time (0.78 ready, 0.90 with new rows) [inferred: pairs per type are still not measured, docs/75 §6].

**Candidates: 251** (37 meta, 31 sampled local, 169 candidates of the biggest unresolved bucket, 11 local base paths, 3 scoring functions) [verified: tool output]:

| Verdict | Count | Meaning |
|---|---|---|
| **ready** | **172** | no IC outside the pilot snapshot set, no new managed write (after the hooks and pre-warm list of §3) |
| **new rows** | **61** | needs 1-6 more class-a IC answers; 26 distinct ICs in all (§4) |
| **blocked** | **16** | sim-thread or writing IC, own-field write, or a real static write (§5) |
| hooked | 2 | the base-path row is itself a tier-2 hook site (§3) |

- **All 37 remaining meta definitions are ready** (every one of the 49 concrete `MetaInteractionDefinition` subclasses is now in v0 or tier 2), including `VisitCommunityLotWith+VisitWithDefinition` once docs/122's H6 exists. That closes rows 14, 37, 40, 52 and 66 of docs/75 and the meta parts of rows 17, 19, 20 and 31 (29 samples, 2.8%).
- No closure reaches a yield or an `EventTracker` send outside what the pilot already cuts [verified: tool output].
- **The local phase is not blocked by any single site.** Before the tier-2 hooks, 144 of the 169 bucket candidates were blocked, almost all through the generic base `Test` (§3, H7 and H8 reach 153 and 148 closures). After H7-H10 and the pre-warm list, 10 of 169 stay blocked.

## 1. Scope and method

1. **Candidates** [verified: tool output]:
   - *meta-rest*: `managed-callgraph.ts subtypes 'Sims3.Gameplay.Interactions.MetaInteractionDefinition`3'` (new subcommand) gives 49 concrete types; minus the 12 of v0 = 37.
   - *local-sampled*: every resolved or ambiguous non-meta definition row of the entry list (31 types).
   - *row5-candidate*: docs/75 row 5 (61 samples, 5.9%: a `Definition.Test` that calls the generic base `Test`, commodity search). Rebuilt from IL, not source text: concrete non-meta subclasses of `InteractionDefinition`3` named `Definition` whose own `Test` calls a generic base `Test` (`InteractionDefinition`3`, `SoloSimInteractionDefinition`1`, `ImmediateInteractionDefinition`3`, `ActorlessInteractionDefinition`3`, `InteractionDefinition`4`). **169** types; docs/75's text rule found 316 because it also counts names that only mention `base.`. The bucket's 61 samples cannot be split per type (docs/75 §6), so its verdict is a count.
   - *base-local*: the non-pilot base paths of the entry list (`CalculateScoreForObjectInteraction`, `InteractionDefinitionUtilities.SpecialCaseTests`, `UpdateCacheIfNeeded`, `LiveDragHelperModel.get_CachedTopDraggedObject`, `CheckAvailabilityTooltip`, `Motives.FunInteractionTest`, small getters).
   - *scoring-function*: the three sampled ones (`EatHereScoringFunction`, `SitInteractionModifier`, `GetBrushTeethScore`).
2. **Closure**: roots = `defRoots` (own or nearest `Test` + `CalculateScore`), depth 12, delegates not followed, virtual calls to the declared target only (as docs/118 and docs/121). Cuts: docs/121's two guards, the pilot's worker hooks (`IsAllowedInRoom`, `get_NumSimsDoingGardening`, `LocalizeString`, `DidSimsMeetOnline`, `GetSimCountForVenueWithCustomDesireFunction`, `GetPunishmentManagerFromSim`: docs/122 §3.5 and §12.5) and the tier-2 hooks H7-H10 (§3).
3. **Baseline**: the snapshot set is the 43 ICs of `docs/data/autonomy-proxy-ics.csv` (matched by method name, so `UTFConnector*` and `Sims3.UI` twins count). The pilot union (v0 + implementors + meta base path, same cuts) reaches 30 EA ICs, all in that set, and 6 managed write sites [verified: tool output]; a candidate's static write that the pilot union also reaches is not new.
4. **IC class** for an IC outside the set, from its docs/62 row: SAFE -> c; UNSAFE or MAIN -> b; a write verb in the name (`_Set`, `_Add`, `_Destroy`, `_Register`, ...) or a "queued" void IC whose name is not `Get`/`Is`/`Has`/`Find`/`Test` -> w; else a. Hand overrides [inferred, §4]: placement tests (`World_TestObjectPlacement*`, `UserToolUtils_CheckObjectPlacementImpl`), `World_FindPlacesOnRoad` and `Slots_GetMatrixOfSlotImpl` -> b; `World_GetObjectsImpl` -> d; `MonoScriptHost_GetEnumSimpleName` -> c (registered by the host itself, docs/119).
5. **Verdict**: blocked if the closure reaches a new b/w/d IC, a yield or event send, a new static write or static collection mutation not on the pre-warm list, or a write to a field of the definition's own type (the shared definition object); else new rows if it reaches a new a IC; else ready. Class-b ICs that the pilot already treats as abort branches (`Random_NextDoubleImpl` in 44 closures, `Slots_GetPositionOfSlotImpl` in 151, `Slots_CanAttachToSlotImpl` in 1) do not block: they abort the worker search as in docs/122 §3.2. Column `abort_branch_ics` lists them.

**Limit:** unresolved virtual calls (object-specific overrides) are not followed, so a closure can miss ICs. On the worker this costs an abort, not a wrong answer: the docs/122 guard thunk aborts `ic:<name>` on every IC not on the list. Mode R (docs/122 §4.3) counts them.

**Superseded by docs/127 (overrides followed, 2026-10-20):** with overrides up to 5 hops the verdicts of this note change for 177 of the 251 candidates (all candidates: ready 172 -> 18, new rows 61 -> 129, blocked 16 -> 102). The abort argument above does not hold for managed writes: a static write in an override body runs silently on the worker. All 37 meta-rest definitions are blocked by the rain/hail instance create (`InteractionInstance.sNextId`); with worker hook H11 (docs/127 §4) 28 are ready, 8 need new rows, 1 is blocked. In the local phase `World_IsOnRoofImpl` and `Query_GetGlobalObjects` become the most common new rows, and 31 `Test`s that build an actor route are blocked (route `Set*` ICs, I-127-2). Per candidate: `docs/data/autonomy-virtual-closure.csv`.

## 2. Results by group

| Group | Ready | New rows | Blocked | Hooked |
|---|---|---|---|---|
| meta-rest (37) | 37 | 0 | 0 | |
| local-sampled (31) | 21 | 4 | 6 | |
| row5-candidate (169) | 102 | 57 | 10 | |
| base-local (11) | 9 | 0 | 0 | 2 |
| scoring-function (3) | 3 | 0 | 0 | |
| **Total (251)** | **172** | **61** | **16** | **2** |

Before the tier-2 hooks (`--no-tier2-hooks`): 79 ready, 6 new rows, 166 blocked (meta-rest 30/0/7, row 5 22/3/144, local-sampled 15/3/13, base-local 9/0/2) [verified: tool output]. H7-H10 are what opens the local phase.

Sampled rows by verdict (docs/75 rank, samples): ready includes `CalculateScoreForObjectInteraction` (8, 30), `InteractionDefinitionUtilities.SpecialCaseTests` (11, 22), `EatHereScoringFunction` (16, 9; its `CanAttachToSlot` is an abort branch), `CheckAvailabilityTooltip` (20, 6), the phone `CallDefinition` (23, 4, needs the `RoommateManager` pre-warm), `SocialInteractionA` and `InviteToJoinConversation` (24, 3), the TV and video-game definitions (51, 53). New rows: `JamWithInstrument` (28, `IsOnPlatform`), `SwimHere` (38, pool ICs), `FrugalTurnOff` (49, light dimmer), `LookOutWindow` (55, bounding box). Blocked: `CallPet` (13, 14 samples: writes `mSimPickerList` on the shared definition, as docs/75 §3 found), the scratch/freak-out group (47, placement test), `ChangeDoorbellSound` (55, `SetLotFrontDoor` through a lazy front-door lookup), `ViewObjects` (58, creates the drag UI model).

## 3. Tier-2 worker hooks and pre-warm list

Four managed hooks (ts3fixes, same owner and pattern as docs/122 §3.5; worker path only, the sim thread runs the original):

| Hook | Site | Why [verified in the decompiled class library] | Worker answer | Opens |
|---|---|---|---|---|
| **H7** | `LiveDragHelperModel.get_CachedTopDraggedObject` and `get_TopDraggedObject` | the generic base `Test` (`InteractionDefinition`3::Test`) walks the target's parent chain and compares each with the cached top dragged object. The getter fills a static cache on first use per search (the search clears it at its end); the fill builds the UI model singleton and asks the scene window, which reaches 7 `UIManager` ICs (`DestroyWindow`, `RegisterEvent` among them) and 6 static UI collections | the object captured at the cut (null when nothing is dragged) | 153 closures |
| **H8** | `Autonomy.UpdateCacheIfNeeded` | during a search the actor's cached test values are already filled (`mUseCachedValues`); otherwise it recomputes them (fire on lot, tomb room, party, household members), which reaches `World_GetWorldPositionImpl`, `CheckObjectPlacement` and fire-manager reads | cache active -> no-op; else abort `cache` | 148 closures |
| **H9** | `InteractionObjectPair.AddTuning` | a `Test` that builds a new pair (cloned parameters, playground and baby-pickup checks) fills two static `Dictionary` caches keyed by definition type and target type on a miss: a concurrent add with the sim thread can corrupt them | read both caches; miss -> abort `tuning` | 17 closures |
| **H10** | `Autonomy.get_IsSufficientlyOnScreenForHighLODSimulation` | every 60 ticks it recomputes the LOD flag and, on a change, sets a posture state-machine parameter (`SACS_SetParamImpl`, `SACS_UpdateEventFilterImpl`); reached from `Sim.IsSimInSituationWhichRulesOutMetaAutonomy` | the stored flag `mbHighLOD`, no recompute (at most 60 ticks stale; Mode R shows whether it matters) | 6 closures, all meta (`GoToLot`, `TakeFoodToLot`, `StayHome`, the three protest definitions) |

**Pre-warm** (one sim-thread call per load, then reads; added to docs/122 §3.5's list): `Household.RoommateManager` (lazy singleton, 8 closures, via `Sim.FamilyFunds` and the phone checks), `ScoringFunctionsForBabiesAndToddlers.sMaxHunger` (docs/121 §4.4), `AlchemyRecipe.mCachedCuriousDewRecipe`, and mscorlib lazies (`Encoding` UTF-8 instance, `MonoEnumInfo` cache, the CJK collation tables) that docs/122 §12.2 already accepts as idempotent first fills [verified for the game-side fields; inferred for the mscorlib ones]. CSV column `prewarm`.

## 4. New snapshot rows

26 distinct class-a ICs, all reached only by definitions with no blocker (column `new_ics`). Answer rule as docs/121 §2.2: a position-keyed IC is answered only for a position bit-equal to a row's position, else abort `pos`.

| Group | ICs (closures reaching) | Row content | Size | Effort |
|---|---|---|---|---|
| Terrain and floor at a row position | `GetTerrainHeight` (15), `GetTerrainSurfaceType` (6), `GetTerrainType` (3), `GetFloorSurfaceType` (2), `HasFloorFeatures` (5), `HasFloorFeaturesWorldPos` (1), `GetTilesWithFloorFeatures` (1), `IsCameraRoutable` (10), `IsOnPlatform` (2) | per row: height, terrain type, surface types, floor-feature and camera-routable bits | +12 B per row | 1.5-2.5 h |
| Pools and ponds | `IsInPool` (16), `HasPool` (12), `GetPoolObjectIdForPoolBelowPosition` (2), `GetPondAtPoint` (3), `GetPondInfo` (3), `FindPondRepresentativePositions` (1) | per row: in-pool bit, pool id; per lot: has-pool; per world: pond table (docs/100 already maps ponds) | +8 B per row, ~0.5 KB per world | 1-2 h |
| Lot and room | `GetLotLocationAtFloor` (14), `GetRoomId` (1), `GetInformationAboutRoom` (1), `LotIsEntranceFromTargetPoint` (1), `LotGetDisplayLevelInfo` (1), `GetWorldToHouseboatDisplayPosition` (1) | lot location per (row, floor); room id and room info for the actor's lot; houseboat display transform per lot | ~1-3 KB per local search | 1-2 h |
| Object fields | `Objects_GetForward` (1), `Objects_GetBoundingBox` (1), `Objects_IsValid` (1), `World_LightGetDimmerImpl` (1) | per row: forward vector, bounding box, dimmer; valid = row present | +40 B per row | 0.5-1 h |
| Session | `World_GetWorldFileName` (1) | memo | < 0.1 KB | 0.25 h |

None of the 26 was read in the disassembly for this note; their class is from the docs/62 scan (reads, no write on call) [inferred, I-126-1]. The four groups touch the same state families as docs/121 §2.2 (WorldManager, lot table, terrain) [inferred], so the docs/121 §8.4 rule holds: copy, never call live.

**Snapshot for local searches.** v0 builds rows for meta searches (docs/121 §3: ~100-250 rows). Local scoring targets every object on the actor's lot plus the Sims there: docs/59 §2.5 gives 30-100 KB on a busy home lot. With the rows above, ~110-130 B per row instead of 64-80 [inferred].

## 5. Blocked

| Reason | Definitions | Fix, if any |
|---|---|---|
| Own-field write on the shared definition | `CallPet` (`mSimPickerList`), `Terrain+DEBUG_LightningStrike` (`mHitType`), `SpawnJob` (`Lot`) | stays on the sim thread; for `CallPet` the docs/75 per-tick cache idea (stage A) |
| Placement or road search (class b, §1.4) | scratch/freak-out group (3), `MartialArts+TeleportDuringMeditation`, `MagicCauldronRegency+TeleportPotion`, `ChangeDoorbellSound` | sim thread |
| `World_FindGoodLocation` (UNSAFE in docs/62) | `PondManager+IceSkateHere`, `OccultUnicorn+UnicornTeleport` | sim thread |
| Footprint toggle, object create | `PushableStatue+Move` (`ObjectEnableFootprint`), one create-out-of-world test | sim thread |
| `World_GetObjectsImpl` (class d) | `Terrain+SplashInPuddle` | as `Query_GetObjects` (docs/121 I-121-7) |
| Real static writes | `InteriorDesigner+TakeMeasurements` (`DesignModeSwap` event add), `SnowWaterFight+PlayWith` (`CauseEffectService` data allocation), `ViewObjects` (UI model singleton) | sim thread |
| Lazy front-door lookup that writes the lot (`SetLotFrontDoor`) | `ChangeDoorbellSound` | pre-warm per lot would open it (1 sample) |

Together these are 17 sampled samples (1.6%), 14 of them `CallPet` [verified: tool output + entry list].

## 6. What a tier-2 pilot needs, and effort

Units per CLAUDE.md (wall-clock for Claude with agents). On top of the docs/122 pilot (M5 + shadow), which tier 2 reuses.

| Step | Work | Estimate |
|---|---|---|
| Allow-list v1 | the 37 meta definitions into `docs/data/autonomy-allow.csv` (MVID, closure, verdict); no new driver, `ScoreMeta` already walks every meta ad | 0.5 h |
| H7-H10 + pre-warm list | four ts3fixes worker hooks, abort reasons `cache`, `tuning` (2 counter slots, docs/registry.md), pre-warm calls | 2-3 h |
| Local driver | `AutShadow.ScoreLocal`: replay of the local phase (B9-B12, docs/59 §1.2) per object on the actor's lot into own arrays, same rules as docs/122 §3.6 | 3-5 h |
| Local snapshot | rows for every object on the actor's lot and its Sims (docs/59 §2.5 builder), dirty-row updates via docs/76/79 | 2-4 h |
| §4 rows | 26 IC shims and their row fields | 4-7 h |
| Mode R / W in game | local phase in shadow, abort reasons, compare | 2-3 h + 2-3 jobs + 1 clean night |
| **Total** | | **~14-22 h**, 2-3 game jobs, 1 clean night |

Order: allow-list v1 first (meta only, no new code paths: +2.8% of scoring), then H7-H10 with the local driver on the ready set (no §4 rows: ~27%), then §4 rows (~31%).

## 7. Open items

- **I-126-1:** the 26 new class-a ICs are classified from the docs/62 scan only; read each body to depth 2 before its shim (as docs/121 §8.4 did for the meta set).
- **I-126-2:** pairs per type in the local phase (docs/75 §6 counter) would replace the proportional split of the 142 shared base-path samples and the bucket ratio of row 5.
- **I-126-3:** H10 serves a flag up to 60 ticks old; Mode R must show whether any local or meta test answer changes with it.
- **I-126-4:** H7's copy taken at the cut answers `Root_TargetOnHandTool` the same as the per-search cache.
- Not split: the other unresolved local buckets (31 samples, 3.0%) and the `.ctor` base frame (9 samples); each row is under 0.6%.
- Ledger: docs/51 §167.

## Reproduce

```sh
node tools/managed-callgraph.ts subtypes 'Sims3.Gameplay.Interactions.MetaInteractionDefinition`3' --asm <repo>/game-copy/assemblies
node tools/autonomy-tier2.ts --asm <repo>/game-copy/assemblies --index <repo>/game-copy/analysis/callgraph/index.json > docs/data/autonomy-tier2.csv
node tools/autonomy-tier2.ts --no-tier2-hooks --asm ... --index ... > /dev/null      # counts before H7-H10 (stderr)
node tools/managed-callgraph.ts def <type> --cut "<cuts of §1.2>" --ics --index ... --asm ...   # one closure by hand
```
