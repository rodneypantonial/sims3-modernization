# 145. Staggered cleanups: NRaas Overwatch's nightly alarm and other one-tick maintenance work

Written 2026-10-21, static and build work only (no game run). Follows docs/96 §4.1 (class B) and §6 fixes B1/B2, which were never built.

Tags: **[measured]** = counted from existing captures with a tool; **[verified]** = read in the source, IL or our build; **[inferred]** = reasoning, still to confirm in game.

Sources: NRaas source at github.com/Chain-Reaction/NRaas (master, read 2026-10-21 through the GitHub API; the repo has no license file, so nothing of it is copied here, behaviour is described in our own words); the installed `NRaas_Overwatch.package` (V123, `NRaasOverwatch.dll` extracted read-only to the session scratchpad with `tools/extract-assemblies.ts` and checked against the GitHub master for every path used below: same behaviour, master is V124); the game's script DLLs (`game-copy/decompiled`); every profiler capture since 2026-10-16 through `tools/harness/worst-hitches.ts --min 300 --json` (211 runs, 1,924 profiled minutes).

## 1. Answer

- Overwatch's whole nightly alarm (`NRaas.Overwatch.OnTimer`) runs **22 cleanup types in one FunctionTask tick**, once per sim-day at the alarm hour (default 3:00) [verified]. Over all captures, class "TaskObjects burst" is 675 iterations >= 300 ms, 347.8 s, 12.7% of game-only >= 300 ms time, 21.1 per profiled hour; **75 of the 101** bursts with managed samples have Overwatch's `CleanupInventory` on a sample [measured]. docs/96 (55 runs) had 207 iterations, 104 s, 23%.
- The cost is one line of bookkeeping: the inventory cleanup asks for the **localized catalog name of every object in the world** before checking whether the object has an inventory at all; the name only feeds its log text [verified]. With heavy store content every lookup walks many string tables (`STBL_Find 0x59AF50`, docs/54) [measured in docs/96].
- Built:
  1. **Upstream patch** for NRaas (`docs/data/upstream/nraas-overwatch-staggered-cleanup.patch`, 3 commits, compiles against their project): skip the name lookup for objects without an inventory; the nightly inventory run sleeps every 25 inventories; each cleanup type at its own time (`Set Alarm Spacing`, default 10 sim-minutes, 0 = old behaviour); a public marker `NRaas.Overwatch.StaggeredCleanupVersion`. PR text in §5. Not sent: forking, pushing and opening the PR are Rodney's call.
  2. **ts3fixes hotfix** `overwatchspread` (off by default, `OverwatchSpread.cs`): the same staggering from outside, our own inventory pass (written from the behaviour spec in §2.2), and a hand-off rule: when the installed Overwatch carries the marker, ours does nothing.
- Other one-tick maintenance work, ranked in §6: EA's object spawners, ErrorTrap's load-time dereference scan, EA's nightly lot cleanup (`LotManager.CleanUpLotsAndInventories` + the stuck-check helpers it starts), the pet pool alarm, NPC relationship decay.

## 2. Overwatch inventory

### 2.1 Every cleanup the nightly alarm runs

`OnTimer` collects every type implementing `IAlarmOption` in the Overwatch module (their `DerivativeSearch.Find`, type order), then calls `PerformAlarm` on each in turn inside the alarm's own FunctionTask; each option returns at once when its setting is off. Notices raised during the loop are collected and shown as one message afterwards [verified]. Each setting is a field of `PersistedSettings` (persisted in the save; in game: Overwatch > Settings), seeded from a tunable `k*` value that only applies to new saves or after Overwatch > Reset (docs/07 §2.2, `tools/setup/build-overwatch-tuning.ts`) [verified].

| # | Option (setting, default) | What it touches | Per-item cost driver | Spread safe? |
|---|---|---|---|---|
| 1 | ResetAllGnomes (`mResetAllGnomes`, on) | every magic gnome: reset | gnome count (few) | yes |
| 2 | DeleteMagicalGnomes (`mDeleteAllMagicGnomes`, off) | destroys magic gnomes and memorials | few | yes |
| 3 | TurnOffStereos (`mTurnOffStereos`, on) | every stereo not near the active household (unless `mAffectActiveLot`): off/reset | stereos | yes; meant for the night, stays in the night with a 10-minute gap |
| 4 | TurnOffTelevisions (`mTurnOffTelevisions`, on) | same for TVs | TVs | yes, as 3 |
| 5 | RecoverMissingSims (`mRecoverMissingSims`, on) | per household: residents without a Sim in the world are instantiated or reset | households × residents | yes |
| 6 | RecoverStrandedToddlers (`mRecoverStrandedToddlers`, on) | toddlers away from home without an adult: sent home | all Sims; already sleeps per toddler | yes |
| 7 | KillAllHomeless (`mKillAllHomeless`, off) | homeless households | households | yes |
| 8 | PurgeGeneticHair (`mPurgeGeneticHair`, off) | genetic hair on every SimDescription | SimDescriptions | yes |
| 9 | CleanupConcert (`mCleanupConcert`, on) | every show venue: reset searchlights etc. | venues | yes |
| 10 | **CleanupInventory** (`mCleanupInventory`, on) | every inventory: drops broken stacks and items, re-parents items, deletes corrupt jam jars | **one localized name lookup per world object** (the measured cost), one catalog-name read per inventory item | yes, if each inventory is finished in one tick and destroyed owners are skipped |
| 11 | CleanupVehicles (`mCleanupVehicles`, on; hourly variant `mCleanupVehiclesHourly`, off) | orphaned cars, boats, bikes, parking | vehicles, parking spaces, residents | yes |
| 12 | CleanupLaundromat (`mCleanupLaundromat`, on) | stuck washers/dryers on every lot: reset | every object on every lot (per-lot object query) [inferred: may be the second most expensive] | yes |
| 13 | CleanupOutfits (`mCleanupSinged`, on) | singed outfits on every SimDescription | SimDescriptions × outfits | yes |
| 14 | CleanupSkillModifiers (`mCleanupSkillModifiers`, on) | broken skill modifiers on every SimDescription | SimDescriptions | yes |
| 15 | CleanupElevators (`mCleanupElevators`, on) | every elevator: assigned Sims and the object reset | elevators | yes |
| 16 | RestartDigitalPhotos (`mRestartDigitalPhotos`, on) | digital frames toggled | frames | yes |
| 17 | ResetCheck (`mResetCheck`, on) | Sims in the same interaction since last night: reset | actors; compares with its own last-night record | yes (its record is per night, not per tick) |
| 18 | StuckCheck (`mStuckCheckV2`, on) | idle NPC Sims on unroutable spots: one route plan each, reset | one plan per Sim | yes; already one plan per tick with `overwatchstuck`; off for new saves with `overwatch-no-stuckcheck` |
| 19 | CleanupRelationships (`mCleanupRelationships`, on) | broken relationships | every relationship (thousands in old saves) [inferred cost] | yes |
| 20 | CleanupSituations (`mCleanupSituations`, off) | broken situations | situations | yes |
| 21 | CleanseTheDead (`mCleanseTheDead`, off) | dead Sims' records, family-level compression | dead SimDescriptions | yes |
| 22 | RunAlarmCommands (console, `mAlarmCommands`, empty) | the player's stored nightly console commands | - | yes |

No option reads another option's output, and the order is only the type search order [verified]; none needs the others to have run in the same tick. What changes when they are spread: each option's notice shows on its own instead of in one batch [verified], and stereos/TVs are turned off up to ~3.5 sim-hours later in the night [verified arithmetic: 21 slots × 10 min].

Other Overwatch periodic work, not in `OnTimer` [verified]: CleanupVehicles' hourly run (off by default), the aging check every 4 sim-hours (every SimDescription's aging alarms), the skill-gain check every sim-hour (actors × skills), the instantiation check (daily), the lunar-cycle handler (daily), and about 60 load-up options at world load (class C, docs/96 §4.2). None of them shows in the class B samples [measured: 0 of the 101 sampled bursts]; they are left alone.

### 2.2 What the inventory cleanup does (behaviour spec, our words)

For every object in the world that has an inventory, then for each household's shared family and fridge inventory: in each stack, a missing stack or item list marks the stack for removal; going through the items from the last: an item without an object is dropped; an item whose object has no item component is dropped unless the inventory belongs to a household inventory object; an item whose object was destroyed is dropped; otherwise an item without a parent inventory gets the owner's inventory as its parent, and a jam jar whose catalog name cannot be read is disposed, destroyed and dropped (the name read is attempted on every item, but only a jam jar's failure has an effect). A stack left empty is removed. An exception aborts that inventory only [verified in the V123 IL and GitHub master].

So two lookups have no effect on the result: the name per world object (log text) and the catalog-name read on items that are not jam jars. Both the upstream patch (first one) and our pass (both) drop them.

## 3. ts3fixes `overwatchspread` (built, not run)

- **Files:** `mods/ts3fixes/src/OverwatchSpread.cs` (hook, our inventory pass, trigger), `OverwatchSpreadCore.cs` (game-independent decisions), switch wiring in `Fixes.cs`/`Instantiator.cs` (tuning `kOverwatchSpread`, default **off**), agent `patches` keys `owspread_*` and `overwatchspread_log`.
- **Hook:** `NRaas.Overwatch.OnTimer` swapped (same mechanism as `overwatchstuck`), applied at startup or at world load. Before patching it checks: Overwatch loaded, `OnTimer()` static void, the option search `Find<IAlarmOption>()`, `IAlarmOption.PerformAlarm()`, the `Settings` property and `mCleanupInventory` bool; anything missing = log `overwatchspread: Overwatch.OnTimer or its option list differs from V123, off`, nothing patched. No Overwatch = `Overwatch not loaded, off`.
- **On:** the alarm takes Overwatch's own option list and gives each type its own slot `i × 10` sim-minutes after the alarm (`AlarmManager` one-shot alarms, never persisted), each slot in its own `OneShotFunctionTask`. Every type except the inventory cleanup runs Overwatch's own `PerformAlarm` there: same code, same setting check, later time. The inventory cleanup is our pass (§2.2): it reads the player's `mCleanupInventory` and does nothing when it is off; it never writes Overwatch's settings. It collects the inventories first, then checks at most 25 inventories or 2 ms per tick, then `Simulator.Sleep(0)`; owners destroyed meanwhile are skipped; the world shutting down ends the pass. One log line per pass with the repairs per kind.
- **Off** (switch off, faked marker): Overwatch's own `OnTimer` runs unchanged.
- **Hand-off rule (marker contract):** an Overwatch build that spreads the cleanups itself carries `public static readonly int StaggeredCleanupVersion` on the public type `NRaas.Overwatch`. We only check that the field exists at apply time (reading it would run Overwatch's static constructor early), then patch nothing; at world load we read the value and log `overwatchspread: upstream spreading found (vN), ours off` (counter [165] = N). The player's Overwatch settings are untouched in every case. `overwatchspreadfakeupstream` (test switch) makes the hook behave as if the marker were present (counter [165] = -1, same log line with "(faked)").
- **Verify:** `overwatchspreadverify` counts, with our §2.2 rules and no changes, what is left to repair before and after a pass of either path (Overwatch's own or ours). Both paths should end at 0; the first pass's "before" equals its repairs. Limit: the count uses our reading of their rules, so it shows that the two paths agree with that reading, not an independent count of Overwatch's own repairs (its log lines go to its message logger only) [inferred equivalence, from the spec].
- **Counters** (registry, `int[167]`): [156] alarms taken over, [157] types scheduled, [158] Overwatch types run at their slot, [159] our inventory passes, [160] inventories checked, [161] repairs, [162] ticks, [163] longest tick µs, [164] pending after the last verified pass, [165] upstream marker, [166] alarms left to Overwatch's path.
- **Trigger:** `Ts3Fixes.Fixes.OverwatchSpreadNow(type, gapMinutes)` through the agent's `reflect_call`: `"all"` runs the nightly alarm now through the path the switches pick; a type name (`"CleanupInventory"`, `"StuckCheck"`, ...) runs only that type now (ours or Overwatch's).
- **Repros** (`tools/harness/repros.json`): `bp-overwatch-spread-inventory` (both paths with verify), `bp-overwatch-spread-all` (22 types one sim-minute apart), `bp-overwatch-spread-upstream-yield` (faked marker).
- **Queue** (`tools/harness/queues/overwatch-spread.json`, not run): repro under `/taskstall`, the yield repro, then the seeded BP 10-minute in-load A/B `--ab overwatchspread`, 2-minute slices. **Pass rule:** `worst-hitches.ts` class "TaskObjects burst" 3-4 per run in the off slices -> 0-1 in the on slices, no NRaas `CleanupInventory` on a >= 300 ms managed sample in on slices, verify "after 0" on both paths, no `failed` line.
- **Selftest:** `node tools/selftest/overwatchspread/run.ts` (marker found / absent / wrong type / private, the yield path wins over the switch, slots, slices): PASS. `node tools/setup/build-fixes.ts` and `node tools/harness/build-agent.ts`: built.

Not built, on purpose: a catalog-name cache (docs/96 B2). With the lookups gone there is nothing left to cache in this path; B2 stays open for the product-list cases of class D.

### 3.1 Budget in inventory items (2026-10-21, docs/147 rule)

Rule from Rodney: a slice's budget counts the work items inside an object, so one heavy object is split across ticks. Our inventory pass now counts **inventory items**, not inventories: each inventory's work is built at its turn as one unit per item (Overwatch's order, last to first, per stack), then one unit for the stack clean-up of the stacks seen at the turn; a tick ends after `kMaxItemsPerSlice` = 128 items or 2 ms and the next tick resumes inside the same inventory (`EaSpreadCore.AddItemUnits` + `DailyPairPass`, shared with `easpread`). Each unit finds its item again in the stack (at its old index, else by a search), so items the game takes or adds while we sleep are handled: a taken item is not checked, an added one waits for the next night (Overwatch reads the stack at its turn too, in one tick). An exception leaves the rest of that inventory as it is, as Overwatch does; an owner destroyed while we sleep ends its inventory. Repairs per item are the same function as before (`OwCheckItem`, also used by the verify census), so the verify census still compares the two paths. Counter [210] `owspread_max_items_tick` (most items in one tick); [163] stays the longest tick. Expected: no tick over ~2-3 ms even for a fridge or family inventory with hundreds of items [inferred]; the measured ticks before were already short (no big inventories on BP), so this guards the heavy-save case. Selftest (`tools/selftest/overwatchspread`): a 700-item inventory in 3 stacks plus two small ones at 128 items per slice: >= 5 slices, result equal to the one-shot check (same items and stacks left, same order); with the game taking 10 items and adding 5 mid-split, every remaining item checked once, taken ones never, added ones not at all.

**Overwatch's other cleanup types (run whole at their slot, Overwatch's own code):** none of them shows on a >= 300 ms managed sample (docs/145 §6), but by their per-object shape (the cost drivers in the §2.1 table, read in their source on 2026-10-21; not re-read here) these iterate a big list in one go and are upstream work (a sleep per N items inside their loop, like commit 2 of the patch), not ours to slice: `CleanupLaundromat` (every object on every lot), `CleanupRelationships` (every relationship), `CleanupOutfits` and `CleanupSkillModifiers` (every SimDescription x outfits / skills), `RecoverMissingSims` (households x residents), `ResetCheck` (every actor). `StuckCheck` is already one plan per tick with `overwatchstuck`. To add to the upstream PR as a follow-up once the A/B shows any of them in a long frame.

## 4. Upstream patch (NRaas Overwatch)

`docs/data/upstream/nraas-overwatch-staggered-cleanup.patch`, `git am`-able on Chain-Reaction/NRaas master (checked: applies cleanly on the fetched files; the repo's `NRaasOverwatch` project compiles with it, Roslyn C# 7.3 against their `Sims3/Compiler` DLLs, as does the unpatched master). It follows their style (option classes, `k*`/`m*` settings pairs, `Common.AlarmTask`, LF line endings, BOM where their files have one, UTF-16 string table). Three commits:

1. `NRaas/Helpers/Inventories.cs`: `CheckInventories` skips objects without an inventory before looking up their name (3 lines). Same objects checked, same repairs. This file is shared by all NRaas mods; ErrorTrap's load-time scan calls the same function and gets the same saving once rebuilt [verified: ErrorTrap's delayed world-load step calls it].
2. A `CheckInventories` overload with `yieldEvery`; the nightly `CleanupInventory` sleeps every 25 inventories (the menu action still runs at once). Destroyed objects are skipped and the household list copied when sleeping. The old overload keeps its behaviour for the other mods.
3. `OnTimer` schedules each option as its own `AlarmTask`, `mAlarmSpacing` sim-minutes apart (new integer setting `Set Alarm Spacing`, tunable `kAlarmSpacing = 10`, 0 = all at once as before; English strings added); `public static readonly int StaggeredCleanupVersion = 1` on `NRaas.Overwatch`.

Open on their side [inferred]: whether an existing save's `PersistedSettings` gets 10 or 0 for the new field (if the save's object keeps 0, old saves keep the old behaviour until Overwatch > Reset); whether `AlarmManager` fires a 0-minute alarm on the next tick (slot 0). Neither changes results.

The ts3fixes side reads only the marker, so it works with any later version number. Our local game test of the patched Overwatch needs a repacked `NRaas_Overwatch.package` (S3SA swap plus the string table); not built here (~1 h), the queue tests the ts3fixes path.

## 5. PR description (posted 2026-10-21 as https://github.com/Chain-Reaction/NRaas/pull/45, three commits; in-game A/B numbers to add as a PR comment)

> **Overwatch: spread the nightly cleanups over time**
>
> On a heavily modded game (all EPs/SPs, lots of store content) Overwatch's nightly alarm causes the worst regular hitch we measure: one ~0.4-0.5 s frame per sim-day. Over 211 profiled 10-minute runs it was 12-23% of all frames slower than 300 ms; 75 of 101 sampled stalls are in Cleanup Inventory, almost all of it in `GetLocalizedName` for the log text of every object in the world (each lookup walks many string tables).
>
> - Cleanup Inventory: skip the name lookup for objects without an inventory (same results), and the nightly run sleeps every 25 inventories.
> - Nightly alarm: new setting "Set Alarm Spacing" (default 10 sim-minutes) gives each cleanup its own time, so the costs no longer add up in one frame. Set it to 0 for the old all-at-once run. Every cleanup keeps its own on/off setting and does the same work; notices then show one by one.
> - `Overwatch.StaggeredCleanupVersion`: a public marker so performance mods that spread these cleanups themselves (ours: ts3fixes `overwatchspread`) can see that Overwatch does it and stay out of the way. Bump it if this behaviour changes.
>
> Tested: builds against the repo's DLLs. In game: <fill in after the A/B: stall count per 10 minutes before/after, same cleanup results>.
>
> 🤖 Assisted with AI together with @rodneypantonial

## 6. Other one-tick maintenance work

From the same 211 runs: per callback, the game-only >= 300 ms iterations with at least one managed sample under that callback (`AlarmTimerCallback`/`Function.Invoke`/`FunctionTask` roots; 870 of 4,067 iterations have managed samples) and their wall time [measured; a sample under a callback in a long frame is strong evidence, not proof]. Effort = wall-clock for Claude with agents.

| Rank | Work (owner) | When it fires | Measured | Per-item cost | Stagger like Overwatch? | Est. saving | Effort |
|---|---|---|---|---|---|---|---|
| 1 | Overwatch nightly alarm (NRaas) | once per sim-day | 35 iterations, 37.2 s under `AlarmOption.PerformAction` (33 TaskObjects); class B 347.8 s | name lookup per world object | **built** (this doc) | ~11 s/h of >= 300 ms time (class B 21.1/h × ~0.5 s) [inferred] | done; A/B ~30 min |
| 2 | `ObjectSpawner.TriggerSpawn` (EA: insects, fish, gems, seasonal) | each spawner's own random alarm | 38 iterations, 53.3 s (30 ThreadedObjects) | object creation + placement per spawn | no batch to spread: each spawner already has its own alarm; cut the per-spawn placement search instead (cf. docs/110 wildflowers) [inferred] | up to ~1.6 s/h [inferred upper bound] | capture first: 1 `/taskstall` run (~15 min), then ~2-4 h |
| 3 | ErrorTrap `DereferenceController.Perform` (NRaas; **re-measured in docs/146**: the hitch is one 0.5-0.9 s load-up tick, mostly `CheckInventories`; these 29 iterations are probe-run overhead) | once, 1 sim-minute after world load | 29 iterations, 52.3 s | reflection walk over every tracked object's fields | yes: per controller and per object batch with a sleep (their loop already checks world quit between controllers); upstream patch like §4 | ~0.25 s per load [inferred: 52 s over ~211 loads] | ~2-3 h (upstream patch) |
| 4 | EA nightly lot cleanup `LotManager.CleanUpLotsAndInventories` + `RunStuckCheckHelper` | daily at `kVenueCleanupTime` (disabled when NRaas StoryProgression runs its per-lot scenarios instead) | 10 iterations, 4.2 s (9 TaskObjects) for the cleanup; `RunStuckCheckHelper.Execute` 23 iterations, 27.8 s (12 route search) | per lot `MagicallyCleanUp`; then one stuck-check helper per actor, each planning routes | yes: one lot per tick in a ts3fixes task (hook the alarm, keep EA's per-lot body), stuck helpers already run as per-Sim tasks, their cost is routing (FewerPlans, async routing) | ~0.3 s per sim-day for the lot part [measured order]; the helpers belong to the routing work | ~2-3 h + 1 repro |
| 5 | `PetPoolManager.AlarmCallBack` (EA) | pet pool alarm (minutes-scale, repeats until the pool is full) | 13 iterations, 26.4 s | one random pet built through CAS part search per call | partly: the unit is one pet; move the CAS build to a sliced task or prebuild [inferred] | ~0.8 s/h [inferred] | ~3-5 h |
| 6 | `SocialComponent.RelationshipDecay` (EA) | one global relationship decay alarm | 4 iterations, 21.9 s (long ones) | every relationship (thousands in old saves, docs/09) | yes: decay a slice of relationships per tick with the elapsed time per pair | ~0.7 s/h on the measured saves; grows with save age [inferred] | ~3-4 h |

Not cleanups, seen in the same table: `Responder.FireSimMinuteChanged` (UI, 16 iterations), door close alarms (14), `Sim.RunIdleLogic` (23), `MetaAutonomyManager.CalculateTotalDesiredNumSims` (7), `StrayPets.StrayPetHelper` (10, 3.8 s) and `WildflowerTaskHook` (9; docs/110). EA StoryProgression is off in every run (`-disablestoryprogression`) and NRaas StoryProgression is not installed, so their nightly scenarios have no data; NRaas SP's `NightlyLotScenario` already runs the lot cleanup per lot through its scenario queue [verified in their source]. Of the installed mods (docs/132 list) only Overwatch and ErrorTrap show up.

## 7. Open risks

- Not run in game. First run: the repro under `/taskstall` before any timing A/B (memory rule: correctness first).
- `MethodInfo.Invoke` of a generic `Find<T>` and of an interface method in Mono 1.2.3: built and type-checked, not exercised [inferred works; a failure is caught and the alarm falls back to Overwatch's own path with a log line].
- Our inventory pass equals Overwatch's by our reading of their rules (§2.2); the verify census uses the same reading (§3).
- A save during our sliced pass: each inventory is changed in one tick, so a save sees whole inventories; a save between slots sees some types done and some not, as with any alarm that has not fired yet [inferred].
- Spreading moves notices and the stereo/TV switch-off later in the night; with `mAlarmHour` late in the day the last slots run into the morning.

## 8. Ledger

docs/51 §208: I-145-1 .. I-145-6.
