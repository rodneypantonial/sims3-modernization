# 121. Autonomy meta scoring: native closure of the 36 PROXY ICs, the RNG, static collections and open dispatch

The "next static step" of docs/118 §7: for each PROXY internal call (IC) that meta scoring reaches (docs/118 §5), follow the native body and what it calls down to the data it reads, and decide how an off-thread scorer would answer it. The model is docs/94 §17 (routing's non-routing live reads, classified by what a snapshot would need). Static only: Ghidra headless on a copy project of the Steam 1.67 exe, `tools/managed-callgraph.ts --ics`, the decompiled class library for managed reads. Nothing was run in game. Per-IC table: `docs/data/autonomy-proxy-ics.csv`. Open claims: docs/51 §144 (I-121-1 to I-121-10).

Tags: **[verified]** = read in the disassembly, the PE file or the decompiled class library for this note; **[verified, docs/N]** = verified there, not re-read; **[inferred]** = reasoned from names, call shapes or the docs/62 scan, not read to the end.

## Summary

| Class | Meaning | ICs |
|---|---|---|
| **a** snapshot or cache | reads a bounded set of native state that can be copied on the sim thread (per tick, per load or per session) | **26** |
| **a-stub** | result only feeds a greyed-out tooltip string, which autonomy never shows (docs/59 §1.2 C7): a rooted empty string is enough | **6** |
| **b** needs the sim thread | shared mutable state that a copy cannot stand in for, or no bounded copy | **2** (`Random_NextDoubleImpl`, `Slots_GetPositionOfSlotImpl`) |
| **c** safe as is | no native state touched | **1** (`UTFConnectorSimulator::Simulator_GetTaskImpl`: never bound) |
| **d** unclear | needs a live answer first | **1** (`Query_GetObjects`: world-wide, type set unknown) |

The one docs/62 SAFE IC in the closure, `DeviceConfig_GetProcessorLevel` `0x741130`, is safe as is [verified]: it reads a string field of the config object and converts it, with no write.

**Verdict:** **33 of the 36** PROXY ICs can be answered without the sim thread (26 snapshot or cache, 6 stub, 1 never bound), **34** if the live part shows `Query_GetObjects` only asks for a few types. The two that cannot (the RNG and slot positions) both sit on side branches (pets, a scuba/baby branch of `CommonTests`) and can abort the worker search to the sim thread. Snapshot: **~2-5 KB per session or load** plus **~25-90 KB per meta search** (§3) [inferred]. Effort to an off-thread meta-scoring pilot: **~19-34 h** agent build on the shortest path (M5 in game, shim layer and snapshot, shadow), **~35-65 h** following the full docs/118 M1-M6 order, plus 4-9 game jobs and 2-4 clean nights (§5). Mono stays parked behind routing (memory "Mono parked"); this is the ready plan, not a start.

## 1. Method

1. Roots as docs/118 §5: the five top meta definitions (`VisitCommunityLot`, `VisitLot`, `GoToGarden`, `GoToCommunityLot`, `AutonomouslyGoForMealInRestaurant`; the last one's namespace is `Sims3.Gameplay.Objects.RabbitHoles`, which the docs/118 table shortened), the base path (`Autonomy.CheckAvailability`, `InteractionDefinitionUtilities.CommonTests`) and `Lot.HowMuchItWantsSimToCome`, depth 12, guards `SeasonsManager.LazyAllocateManager` and `Relationship.Get` cut. Union: **36 PROXY + 1 SAFE** [verified: tool output, same count as docs/118]. Root abbreviations in the CSV: VCL, VL, GTG, GTCL, MEAL, CA (`CheckAvailability`), CT (`CommonTests`), LOT (`Lot.HowMuchItWantsSimToCome`).
2. Native side: `DecompileTo.java` at depth 2 over all 35 native bodies (252 functions), depth 0-1 over the script-host virtual targets the IC bodies reach through `0x7692B0` (the host interface, docs/27). Host vtable slots read from the PE file: interface `0x108B690` `+0x17C` = `0xD7CFD0` (returns the host), `+0xC0` = `0xD798F0`, `+0xBC` = `0xD70B50`, `+0x58` = `0xD71000`; host vtable `0x108B818` `+0x18` = `0xD74240`, `+0x28` = `0xD70EE0` [verified].
3. Each IC's verdict uses the docs/59 §3.5 premise: the worker runs in the quiescent window between script ticks, so managed state is still, but **native** state that the engine changes outside script (animation, locomotion, steering, lot streaming) is not.
4. Scoring functions: the 120 `[ScoringFunction]` methods (the `ScoringFunctionDelegate` targets) were run through the same closure (§4.4).

## 2. Per-IC verdicts, grouped by the state they read

Full rows (address, roots, depth, reads, writes on call, writers, size, reason, claim): `docs/data/autonomy-proxy-ics.csv`.

### 2.1 Object rows (class a): 6 ICs

`Objects_GetPosition`, `Slots_GetParentIdImpl`, `World_ObjectGetHiddenFlags`, `ScriptProxy_GetResourceKeyImpl`, `Simulator_GetTaskImpl`, `World_GetObjectTombRoomIdImpl`. The position-keyed ICs of §2.2 are answered from the same rows when the position is an object's.

- **Shared path** [verified]: object manager `[0x11DC350]`, hash lookup `0x939560` (the docs/62 §5 "8-15 entries per lookup" hash), component slot by bit mask `0x935770` (popcount index into the object's component array), transform component bit `[0x11E9158]`.
- Position: world matrix `0x958EE0` reads the local transform and, if the object has a parent (`+0x30`), composes it with the parent chain (`0x958560`); no store into the object was found [verified for `0x958EE0`, inferred for `0x958560`]. Writers: native animation and locomotion every frame, also inside the quiescent window. So: copy, do not read live.
- Parent id: the same lookup plus LOCK-prefixed atomics, a handle reference count taken and dropped [inferred from the instruction shape]. The worker must not touch that count: one more reason to copy.
- Hidden flags: bit 0 of the component byte at `+0x40` (`0x945EC0`) [verified].
- Resource key: `0xD70B50` -> `0x7697A0`: hash lookup, then the 16-byte key at object `+0x18`; constant for the object's life [verified]. `World_ObjectGetProductKey` is bound to the same native function [verified: `internal-calls-map.csv` lists both names at `0x7872E0`].
- Task lookup: `0xD74240` looks the id up in the host's script-object hash (`+0x1664`/`+0x1668`), then a second map (`+0xBE8`/`+0xBEC`, returns the entry's `+0x24`); both change on script object create and destroy [verified]. Answer: the managed object reference from the row; ids outside the snapshot abort.
- Row (docs/59 §2.5 plus this doc): id, position, parent and root parent, lot id, room id, tomb room id, level, resource key, managed object reference, flag word (outside, covered, hidden, destroyed, in world, ...). ~64-80 B per row.

### 2.2 World geometry (class a): 5 ICs

`World_GetLotLocationImpl`, `World_GetRoomIdAtPosImpl`, `World_IsPositionOutsideImpl`, `World_HasAnyRoofOrFloorAbovePosImpl`, `World_GetDoorRoomsImpl` (and the lot part of `World_GetObjectTombRoomIdImpl`).

- `World_GetDoorRoomsImpl`: object lookup, the door's portal component, the lot table `[0x11ECF08]` and room lookups; returns a managed `int[]` [verified to depth 0; rest inferred]. Room ids on both sides of a door change only in build/buy or on lot load: a per-door pair (4 B) for the scored lot's doors.

- All go through the **lot-at-position grid** `0xC688A0` on the WorldManager `[0x11ECBC4]` and then walk the hit cell's lots by bounds (`+0x174`/`+0x178`) [verified].
- **Write on read:** when the grid's dirty byte `+0x1CC` is set, `0xC688A0` first rebuilds it in `0xC68680` under lock `0x10786C8` (the lock docs/62 lists as `Lock_Acquire(... via c68680)`) [verified]. A worker call can therefore run a locked rebuild of a shared table; sim-thread readers of the grid that do not take the lock would race it [inferred: readers not audited]. **Pre-warm:** call one lot-at-position query on the sim thread before the window opens; with the dirty flag clear, the IC is a pure read until a lot is added, removed or edited (I-121-2).
- Room id: lot `+0x298` (room grid), level clamped to 0-3, then `0xB499D0` [verified]. Outside: `0xB046C0` reads the room flags (`0xB96380`, or `0xABB7D0` on the floor/roof path) [verified]. Roof/floor above: `0xABB7D0` -> `0xACFF90` [verified to depth 1].
- Writers of the answers: build/buy, lot load and unload, edit town. None of these run during live-mode scoring, but lot streaming loads lots during play [inferred]. So the answer is "copy per row" (the snapshot flags), and positions that are not a row's position abort (docs/59 §3.4 already does this for `IsPositionOutside`).
- `World_GetLotLocationImpl`: per lot a fixed location; a per-lot table of ~100-200 lots covers every meta lot.

### 2.3 Lot object queries (classes a and d): 3 ICs

- `Query_CountObjectsOnLot`, `Query_GetObjectsOnLot` (a): lot by id (`0xC62D40`, lot vtable `+0x40` type check), then the lot's object vector (lot `+0x14`) walked by `0x7499B0` with no lock; per object a component lookup in `[0x11ECF08]`; `GetObjectsOnLot` allocates the managed result array [verified]. The vector grows and shrinks when objects are added or removed. Snapshot: per scored lot the frozen list of (object id, script class) pairs, 8 B per object; any `T` the managed side asks for is answered by filtering that list, so the type set need not be known in advance.
- `Query_GetObjects` (d): goes to the script host (`0xD798F0`), resolves the Mono class (`0xE70D50`), and walks the host's per-class object maps `+0x1658` and `+0x1678` [verified]. It is world-wide: a frozen copy of every script object's (id, class) would be thousands of rows. Which types meta scoring passes (`Lot.CountObjects<T>` and friends, 118 virtual targets) is a live question (I-121-7). If they are a handful of rare types (rabbit holes, meta objects), a per-type list refreshed on create/destroy is small and this becomes class a.

### 2.4 Constants per load or per search (class a): 7 ICs

| IC | Read | Lifetime |
|---|---|---|
| `GameUtils_GetWorldName` | `0x5A2110`: cached world id at `+0x60`; first call scans the world file list and stores it [verified] | per load (pre-warm) |
| `GameUtils_GetWorldType` | `0x5A22A0`: cached type at `+0x64`, falls back to the name [verified] | per load (pre-warm) |
| `World_GetWorldNameKey` | WorldManager + string service; allocates the string [inferred] | per load, rooted string |
| `World_GetSeaLevelImpl` | terrain object (WorldManager `+0x60`) float `+0x14`, default `[0x1078624]` [verified] | per load |
| `World_GetSunriseTime`, `World_GetSunsetTime` | WorldManager float `+0x12C` and its neighbour; direct field reads [verified] | per sim day |
| `World_GetMoonPhaseImpl` | object at WorldManager `+0x64`: phase table `+0x88C`/`+0x890`, override flag `+0x255`, after a product check `0x594710(0xF)` [verified] | per sim day |

The two world-identity ICs are a lazy fill on first call; after one sim-thread call per load they are pure reads, so a worker could even call them live. The snapshot copy is still simpler (4 B each).

### 2.5 Session caches (class a): 6 ICs

`DeviceConfig_GetOption` (config registry lookup through the host, shared temp string `0x11CB920` written per call), `GameUtils_IsWorldInstalled` (world registry `[0x11EB490]`, lazy fills under lock `0x11D3C98`, 88 unresolved virtual calls), `UserToolUtils_GetProductImpl` (creates a script handle under `g_ScriptHandleLock`), `UserToolUtils_ProductGenericImpl` (a switch over ~60 product getters behind a script handle; 146 unresolved virtual calls), `World_GetLotName`, `World_GetLotNameKey` (lot by id, string build). None is a pure read on the native side, but every answer is fixed for the session (install state, config) or changes only on a player rename (lot names) [inferred]. A cache keyed by the call's arguments, filled on the sim thread on first use (miss -> abort the worker search, sim thread fills the key), answers them; size well under 5 KB including all lot names.

### 2.6 Tooltip text (class a-stub): 6 ICs

`EAText_GetMoneyString`, `EAText_GetNumberString`, `EAText_GetTimeString`, `LocalizedStringService_GetLocalizedStringByString` (ScriptCore and the `Sims3.UI` binding of the same native name), `OnlineFeaturesHost_GetPersonaName`.

All are reached from `VisitCommunityLot.SharedVisitVenueTests` and `Localization.LocalizeString` / `FillInTokens` on **failing** branches that build a greyed-out tooltip (store hours, resort closed) [verified in the decompiled class library]. The tooltip is built whether or not the call is autonomous, and autonomy never shows it (docs/59 §1.2 C7). Natively they write shared EAText globals (`0x11D7508`..., docs/54) and allocate, so they are not safe to call. A worker shim that returns one preallocated, rooted empty string keeps behaviour [inferred: no autonomous caller reads the tooltip text; I-121-4]. Better still, shim `Localization.LocalizeString` itself on the worker: that also removes the RNG draw in `FillInTokens` (§4.1).

### 2.7 Needs the sim thread (class b): 2 ICs

- `Random_NextDoubleImpl`: advances the host Mersenne Twister at host `+0xC30` (624 words + index; docs/27 §1.1) [verified, docs/27]. See §4.1.
- `Slots_GetPositionOfSlotImpl`: object lookup, then the slot position helper `0x76F0A0`, the same helper docs/90 found waiting on the steering `+0x918` state (gate-12 family F-B), with 48 unresolved virtual calls and the lot-table lock `0x10786C8` [verified for the call; inferred for the rest]. Slot positions follow animation; the domain is object x slot, unbounded. Reached only from `CommonTests` (one branch). Answer: abort the worker search, sim thread scores the pair (or a per-row "slot positions" extension for the few object classes the live part names).

### 2.8 Never bound (class c): 1 IC

`ScriptCore.UTFConnectorSimulator::Simulator_GetTaskImpl` has no entry in the EA IC table (`internal-calls-map.csv` lists only `ScriptCore.Simulator::Simulator_GetTaskImpl`) [verified]. The static closure reaches it through `ISimulator` dispatch; in the game the live implementor is `ScriptCore.Simulator` [inferred: UTF connector is EA's test front end]. If it were ever called it would fail in the runtime's IC lookup before any native state is touched. I-121-8.

## 3. Snapshot size [inferred]

| Part | Content | Built | Size |
|---|---|---|---|
| Session caches | config options, installed worlds, products, lot names and keys, persona name, rooted empty string | first use, then on rename | ~2-5 KB |
| Per load | world name, type, name key, sea level | load | < 0.1 KB |
| Per search, world | sunrise, sunset, moon phase, generation counters | each search | < 0.1 KB |
| Per search, lots | location and bounds for every meta-scored lot; per scored community lot the frozen (id, class) object list | each search, or on lot change (incremental) | lot table 3-8 KB; object lists ~30 community lots x 50-300 objects x 8 B = **12-72 KB** |
| Per search, rows | Sims and meta objects the closure touches (actor, other Sims, gardens, rabbit holes, the scored lots' doors): ~100-250 rows x 64-80 B | each search, dirty rows only once change hooks exist (docs/76, docs/79) | **~6-20 KB** |
| **Total** | | | **~2-5 KB fixed + ~25-90 KB per meta search** |

This is the meta-search share; docs/59 §2.5 gives 30-100 KB for a local search on a busy home lot. Build cost: the docs/59 §3.3 native incremental builder (rows) plus a vector copy per scored lot; the object lists only change on add/remove, so a per-lot generation counter keeps most searches at the dirty-row cost [inferred].

## 4. RNG, static collections, open dispatch

### 4.1 RNG

- `RandomGen.gRandomGen` (the docs/118 STATIC_WRITE) is a lazy fill of an `IRandom` reference from `AppDomain.GetData("RandomGen")`; after the first call it is a read of a fixed reference [verified]. Harmless on its own; warm it on the sim thread.
- The real shared state is the native MT behind `Random_NextDoubleImpl` (§2.7). Paths in the closure: (1) the pet branch of the base meta score (`Relationship.GetBFFOrSimWithHighestLikingForPet` -> `RandomUtil.GetRandomObjectFromList`), only for pet actors; (2) `Localization.FillInTokens` in tooltip text (§2.6) [verified: tool paths].
- Options: (a) **abort on draw** (pilot): pets and any draw send the search back to the sim thread; tooltip draws disappear with the `LocalizeString` stub; (b) per-worker MT seeded from the sim MT at snapshot time: keeps the worker going but changes which numbers both threads draw, so outcomes differ from vanilla (acceptable for the offload goal only after a determinism discussion, docs/27); (c) draw-ahead buffer: the sim thread pre-draws N values for the worker; still reorders the sim's own stream. Recommendation: (a) for the pilot, measure how often it fires.
- Determinism note: even with (a), skipping tooltip draws on the worker removes draws the vanilla sim thread made, so the sim RNG stream shifts. Seeded A/B runs (docs/27) must use the same worker setting on both sides.

### 4.2 Static collections

- `GameUtils.WorldNameToType`: filled at `GameUtils` start-up; `GetWorldType(world)` adds one entry only for `WorldName.UserCreated` on its first miss, every other miss returns a value without writing [verified]. Pre-warm: call `GetCurrentWorldType()` once per load on the sim thread; after that the worker only reads a dictionary nobody writes.
- `Situation.sAllSituations`: enumerated by `Situation.GetSituations<T>` (reached via `Lot.GetHoursOfOperation` -> `Bartending.TryGetHoursOfOperationExtended`) [verified]. Writers are situation start and exit, both managed and on the sim thread. In the quiescent window (docs/59 §3.5) no script runs, so an in-place read is safe; if the window premise fails, copy the list (tens of entries, < 1 KB) or bump a generation counter on add/remove and drop stale results.

### 4.3 Delegates and interface dispatch

| Site | Targets | What they touch | Off-thread handling |
|---|---|---|---|
| `ScoringFunctionDelegate` | the 120 `[ScoringFunction]` static methods, bound by reflection over every loaded assembly at start-up (`Autonomy.FindAllScoringFunctions`), so mods add more [verified] | §4.4 | allow-list by method (name + assembly MVID); unknown targets abort |
| `IMetaObject.HowMuchItWantsSimToCome` | 7 implementors: `Lot`, `RabbitHole`, `HomeMetaObject`, `WorkMetaObject`, `GardeningMetaObject`, `WorldPondHelper`, `BakeSaleTable` [verified: `overrides`] | `Lot` is the root above; the other six need their own closure (live part) | allow-list per implementor; mod subclasses abort |
| `Lot+OnAllowedInRoomCheck` | registered per room by `PrivacySituation` only (`RegisterRoomRestrictionCheckCallback`) [verified] | situation state of the privacy situation (managed) | in-place read in the quiescent window; or abort when the lot has any registered callback (rare: privacy situations) |
| `Predicate<T>` | `List.Find` lambdas, e.g. `RealEstateManager.FindProperty` / `FindVenueProperty` (`CheckAvailability`, `Lot.IsCheckedInResort`) [verified: tool paths] | managed property records | in-place read; the lambda bodies are in the same assemblies and on the allow-list |
| `Lot.CountObjects<T>` (virtual, 118 targets) | generic over T | `Query_*` (§2.3) | per-lot object list filter; `Query_GetObjects` stays d |

### 4.4 Scoring functions closure

75 of the 120 `[ScoringFunction]` methods resolve in the call-graph index by the decompiled path (the other 45 are nested types the name rule missed; not chased). Their union adds only **3 ICs** beyond the 37: `Slots_CanAttachToSlotImpl` (docs/62 UNSAFE), `Slots_GetContainedObjectImpl` (PROXY) and `World_StaysAfterEvictImpl` (PROXY), plus two static writes (`ScoringFunctionsForBabiesAndToddlers.sMaxHunger`, a lazy cache; `DesignModeSwap.DesignModeSwapComplete`) [verified: tool output]. Which scoring function each of the five meta definitions names is in its tuning, not in code; the meta definitions score by venue (`MetaInteractionScoredByVenue`), so they may name none (I-121-10). A scoring function that reaches the UNSAFE slot IC must stay on the sim thread.

## 5. Effort to an off-thread meta-scoring pilot

Units per CLAUDE.md (wall-clock for Claude with agents). "Pilot" = the worker scores the five meta definitions in shadow (M6: results compared, not used).

| Step | Work | Estimate |
|---|---|---|
| C live | probe: IC hit list per meta definition for one load; answers I-121-3/7/9/10 and the docs/118 GC gate | 1-2 h + 1 job |
| Shim layer | 34 IC shims in ts3native at the binding table (thread check, snapshot answer, abort flag), counters, Verify | 2-4 h |
| Snapshot builder | native rows, per-lot object lists with generation counters, lot table, constants, session caches with miss-abort, pre-warm calls (world type, lot grid, `RandomGen`) | 3-6 h |
| M5 | second Mono thread, docs/120 §6 a-d | 9-14 h + 1 load + 3 clean nights |
| M6 | shadow in game, docs/118 | 4-8 h + 3-5 jobs + 1 clean night |
| **Shortest path** | the five rows above | **~19-34 h**, 5-7 game jobs, 2-4 clean nights |
| Full docs/118 order | adds M1 (6-12 h), M2 (4-8 h), M3 (3-6 h + 2 jobs), M4 (3-5 h) before M5 | **~35-65 h**, 7-9 game jobs, 4 clean nights |

The full order buys an offline GC stress gate (G4) before any second thread in game; the shortest path relies on docs/120's static go and the crash rule. Either way the managed-world problem docs/119 §4.3 names for the offline host does not apply to the in-game shadow.

## 6. Biggest blockers

1. **M5 itself** (docs/120): no IC answer helps until a second managed thread runs safely; this is half of the shortest-path hours.
2. **Native state changes inside the quiescent window**: positions, parents, hidden flags and slot positions are written by native animation and locomotion outside script ticks, so object ICs need copies, not live reads. The window premise (docs/59 §3.5) still has to be measured for managed state.
3. **Write-on-read paths**: the lot-at-position grid rebuild (`0xC68680`, lock `0x10786C8`), the world id lazy fill, the handle refcount atomics in the slot ICs and the EAText globals. Pre-warm or copy, never call.
4. **Open dispatch**: six meta implementors and the tuning-named scoring functions need the live closure; mod types abort by MVID.
5. **RNG**: aborts or a determinism trade-off (§4.1).

## 7. Ledger

Open claims: docs/51 §144 (I-121-1 to I-121-10).

## Reproduce

```sh
# managed closure (same as docs/118 §5), one root
node tools/managed-callgraph.ts def Sims3.Gameplay.Objects.RabbitHoles.AutonomouslyGoForMealInRestaurant+Definition --cut "Sims3.Gameplay.Seasons.SeasonsManager::LazyAllocateManager(,Sims3.Gameplay.Socializing.Relationship::Get(" --ics --index <repo>/game-copy/analysis/callgraph/index.json --asm <repo>/game-copy/assemblies
node tools/managed-callgraph.ts query Sims3.Gameplay.Interactions.InteractionDefinitionUtilities::CommonTests --cut "<as above>" --ics --index ... --asm ...
node tools/managed-callgraph.ts overrides Sims3.Gameplay.Interfaces.IMetaObject::HowMuchItWantsSimToCome --index ... --asm ...
# native bodies (copy project, read-only)
analyzeHeadless <repo>/game-copy/ghidra-ac121 TS3 -process TS3W.exe -noanalysis -readOnly -scriptPath tools/ghidra -postScript DecompileTo.java <out>/ics-d2.c 2 0x741230 0x7419B0 ... 0x741130
analyzeHeadless ... -postScript DecompileTo.java <out>/host-d1.c 1 0xD74240 0xD70B50 0xD71000 0xD798F0 0x7499B0 0x76F0A0 0xB499D0 0xC688A0
```
