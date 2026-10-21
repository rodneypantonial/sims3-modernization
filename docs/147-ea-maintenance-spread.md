# 147. EA maintenance alarms spread over ticks: venue cleanup, pet pool, relationship decay (spawners: design)

Written 2026-10-21, static and build work only (no game run). Follows docs/145 §6 (ranks 2, 4, 5, 6).

Tags: **[measured]** = counted from existing captures with a tool; **[verified]** = read in the game's script DLLs (`game-copy/decompiled`), the call graph or our build; **[inferred]** = reasoning, to confirm in game.

Sources: `tools/harness/worst-hitches.ts --min 300 --json` over every capture since 2026-10-16 (213 runs, ~32 profiled hours; managed stacks at ~5 Hz), aggregated per job by callee frame and by sample share (a job's share of an iteration = its managed samples / all managed samples in that iteration, times the iteration's wall time); `tools/managed-callgraph.ts callers` for every hooked method; the decompiled bodies named below (behaviour described in our words, nothing copied).

## 1. Answer

| Job (owner) | When | Measured (iterations >= 300 ms with a sample under it; wall; sample-weighted share) | What is slow inside | Verdict | Est. saving |
|---|---|---|---|---|---|
| 3 AM venue cleanup `LotManager.CleanUpLotsAndInventories` (EA) | daily at `kVenueCleanupTime` 3:00 | 11 (10 TaskObjects bursts), 4.6 s, 306-587 ms each; share 1.4 s; **in 10 of 11 the same frame also has NRaas Overwatch's `CleanupInventory`** (both alarms fire at 3:00) [measured] | `Lot.MagicallyCleanUp` in 11 of 11 samples: the per-lot "objects to clean" search (`FindAllObjectsToClean` -> `DoesObjectNeedCleaning` over a lot object query) [measured] | **built** `easpreadlots` | ~130-200 ms off the 3 AM frame per sim-night [measured order]; with `overwatchspread` the whole 3 AM burst goes [inferred] |
| Stuck-check helpers `RunStuckCheckHelper.Execute` (EA, armed by the cleanup) | 20-60 sim-minutes after 3:00, one alarm per Sim | 23, 27.8 s; share 6.3 s; 59 of 60 samples in `Route.PlanToPoint` (through our `RouteBackoffHook.PlanAsync`) [measured] | up to 10 route plans per Sim in one alarm tick [verified] | **nothing new**: `stuckcheckasync` (one Sim per tick, plans go to the worker with `FallbackAsync=1`) and `stuckcheckbusy` (Sims held by an object skip) already cover it; run `stuckcheck-async.json` first | (theirs) |
| Pet pool alarm `PetPoolManager.AlarmCallBack` (EA) | every 5-30 sim-minutes while a pool is open | 16, 27.4 s (two of them shared 7-14 s frames); share 1.1 s [measured] | 19 of 19 samples in `GeneticsPet.MakeRandomPet`; 15 of 19 in `CASLogic.RandomizePet` (a `PartSearch` over every CAS part + preset blends), the rest in the outfit steps after it [measured] | **built** `easpreadpets` (same code in a task, EA's own sleep points take effect) | ~20% of a pet frame (the steps after `RandomizePet`) [inferred]; the `RandomizePet` part stays one tick |
| Relationship decay `SocialComponent.RelationshipDecay` -> `Relationship.DecayAll` (EA) | daily at 0:00 | 4, 21.9 s (two shared 7-14 s frames; the own ones 366 and 399 ms); share 0.4 s [measured] | per pair: short-term context decay (4 of 5 samples), learning info about relatives (1) [measured] | **built** `easpreaddecay` (sliced, one step per pair per day, selftest) | ~0.1-0.4 s per sim-day on these saves, grows with the number of relationships [inferred] |
| Object spawners `ObjectSpawner.TriggerSpawn` (EA) | each spawner's own random alarm | 39, 53.6 s (four shared 4-14 s frames); share 1.8 s; only 1 iteration where spawners own half the samples [measured] | **not placement**: 33 of 43 samples in a world-wide typed object query, from the cap checks `MinorPet.CanSpawnMoreMinorPetsInWorld` (20) and `Wildflower.CanSpawnWildflowers` (13); placement 2 of 43 [measured] | **design only** (§5) | ~0.06 s/h [measured order]; not worth a build before a capture |

docs/145 §6's per-job seconds (21.9 s, 26.4 s, 53.3 s) are mostly a few shared multi-second frames in which these jobs had 1-2 of 150-500 samples; the sample-weighted shares above are the better size [measured]. None of the three built fixes is large on the measured saves; the venue cleanup matters because it lands in Overwatch's 3 AM frame.

## 2. Venue cleanup (`easpreadlots`, built)

**What runs** [verified]: at 3:00 one global alarm (`InitVenueMaintenance`, the only caller) walks every lot: lots the active household cannot treat as home and does not control, and base-camp lots, get a magic clean-up with repairs (off the world lot) and their household fridge emptied; lots with virtual residential slots get the clean-up only; the rest only change season. Every lot that is not a bar resets its velvet ropes. Then every actor: NPCs get their inventory seeded and vampire fruit, and every Sim gets a stuck-check alarm (`RunStuckCheckHelper.Init`, 20-60 sim-minutes later). Last, the day's autonomy hot spots and dead zones are chosen. The active Sim is read once, when the alarm fires. All of it runs in one alarm tick.

**Fix** (`mods/ts3fixes/src/EaSpread.cs`, switch `easpreadlots`, tuning `kEaSpreadLots`, default off): the alarm callback is swapped (same header-swap as every hook); on, it captures the active Sim and starts our one-shot task, which does the same per-lot step for a snapshot of the lots (at most 4 lots or 2 ms per tick), then the same per-Sim step for a snapshot of the actors taken after the lots (16 Sims or 2 ms), then the hot-spot choice. Destroyed lots and Sims are skipped; one step that throws is counted and the pass goes on (EA's loop would end there). World unloading ends the pass (`stopped`). A second alarm while a pass still runs (cannot happen within a sim-day, guard only) takes the game's own path.

**Same results:** same predicates in the same order, same game calls per lot and per Sim, the active Sim from the alarm tick [verified by reading]. Differences: the last lot is cleaned some ticks after 3:00, and the stuck-check alarms are armed with the Sim positions of that moment instead of the alarm tick's [inferred harmless: the check compares the position 20-60 minutes later with the one stored].

**Verify:** `easpreadlotsverify` logs, on either path, the lots per kind and a census of objects the clean-up would still clean (not in use) on the lots it cleans, before and after. Both paths should end at the same "after" (left: lots with active jobs, objects in use) [inferred]. Repro `bp-easpread-lots` runs the game's path, then ours, through `Fixes.EaSpreadNow("lots")` (a one-minute alarm, the same context as the real alarm).

**Risks:** a save during the pass sees some lots cleaned and some not (as with any alarm that has not fired); NRaas StoryProgression disables this alarm and runs its own per-lot scenario instead (then our hook never fires) [verified in docs/145 §6].

## 3. Pet pool alarm (`easpreadpets`, built)

**What runs** [verified]: the alarm clears its handle, returns when every pool is full, else picks a pool type, builds one pet with that type's creator and adds it, then re-arms (5 or 30 sim-minutes). The builder for cats, dogs and horses (`GeneticsPet.MakeRandomPet`) randomizes the pet (`CASLogic.RandomizePet`: a part search over every CAS part, ears, eye colour, missing parts, preset blends, coat), then builds the outfit; between the outfit steps it calls its own `SleepIfPossible`, which sleeps only when the caller may yield. An alarm may not, so today the whole build is one tick.

**Fix** (switch `easpreadpets`, tuning `kEaSpreadPets`, default off): the alarm runs the game's own `AlarmCallBack` unchanged inside our one-shot task. Nothing else changes: EA's sleep points now split the outfit steps over ticks (3 + one per extra outfit category for cats/dogs/horses). A second alarm while a build is still running takes the game's path (counter `busy`).

**Same results:** the same method body runs [verified]; only its sleep points become active. The pool alarm handle stays the fired one until our task clears it (a tick later); `StartAlarm` from elsewhere in that tick sees a handle and does not arm, and our task re-arms at its end, as the game does [verified by reading].

**Est. saving / limit:** `RandomizePet` has no sleep point and holds 15 of 19 samples [measured], so the pet frame shrinks by the outfit part only (~20%) [inferred]. A bigger cut needs `RandomizePet` sliced (its part-search loop over every CAS part) or a pre-built pet per pool type; both rewrite EA's randomizer and are not built.

**Verify:** each path logs the pets in all pools before and after; ours logs the ticks used. Repro `bp-easpread-pets`: `petbuild` (one stray cat through the pool's own creator, then disposed; works with full pools) on the game's path (1 tick) and ours (> 1 tick), then the real alarm.

### 3.1 Duplicate alarm chain (found live 2026-10-21, fixed)

**Seen:** in `rc-first-2026-10-21-bp-easpread-pets-repro`, `pet pool alarm (ours)` fired once per ~30 sim-minutes until simmin 21983, then twice per period, 2-3 sim-minutes apart (21983/21986, 22014/22016, ...) [measured]. The doubling starts at the repro's third step, `EaSpreadNow("pets")` (04:00:57 UTC; ~9.5 sim-minutes per second at that point puts its fire at ~21980) [measured from the step log and the simmin stamps].

**Cause** [verified by reading `PetPoolManager` and our trigger]: the pool keeps one alarm handle (`sPoolAlarm`). The callback clears the handle (without removing an alarm still pending under it), builds, and re-arms only when the handle is clear. Our trigger called the callback out of schedule while the real alarm was pending: the handle was cleared, the callback armed a new alarm, and the old one still fired 2-3 minutes later and re-armed in turn, so two chains ran from then on. Not the hook, the task, or a switch change: the game's own path does the same when its callback is called out of schedule.

**Fix:** (1) the `pets` trigger removes the pending pool alarm before it runs the callback, so it takes that alarm's place; (2) a guard in the hook on both paths: a fire while the stored alarm is still due later (`AlarmManager.GetTimeLeft` > 0; at a genuine fire it is 0, and 0 while a build runs because the handle is clear) comes from a second chain and is dropped, which ends that chain (counter [207] `easpread_pets_extra_dropped`, log line `extra fire ... dropped`). Selftest: a model of the pool alarm (stored handle, clear, build in a task a tick later with sleeps, other code arming during a build, switch flips, mid-period triggers) keeps exactly one chain over 3,000 sim-minutes for 300 seeds with the fix, and reproduces the double chain without it.

**Lots and decay:** both are daily repeating alarms (`AddAlarmDay`) whose callbacks arm nothing of their own, so an out-of-schedule trigger runs one extra pass and adds no chain [verified]; the lot pass arms one extra one-shot stuck check per Sim (EA's helper, not repeating).

## 4. Relationship decay (`easpreaddecay`, built)

**What runs** [verified]: at 0:00 `DecayAll` walks every Sim in the relationship table (skipping long-distance friends) and, for each pair it owns (the Sim with the lower id), teaches household members and blood relatives about each other, skips genie-wish pairs, long-distance friends and boarding-school students, decays the romance visibility, skips pairs whose relationship state is younger than `MinHoursToHoldRelationshipState`, skips friendly pairs when either Sim is a super-friendly charisma master, moves liking toward 0 by the short- plus long-term decay (times `NPCRelationshipDecayMultiplier` when both are NPCs, distant-friend bit when it falls below Friend), decays the short-term context, and notes when a stranger/acquaintance pair reached 0 liking; pairs at 0 for `NumDaysAfterWhichZeroRelationshipIsDropped` are removed from both sides after the loop.

**Fix** (switch `easpreaddecay`, tuning `kEaSpreadDecay`, default off): the same per-pair step (the game's own methods for every change: `UpdateLiking`, `SetLiking`, `AddInteractionBit`, `DecayCurrentCommodityValue`, `LearnInfoAboutEachOther`, and by reflection the private `CanRelationshipDecayAway`, `DecayVisibility`, the genie flag and the zero-since date) for a snapshot of the table's Sims, 64 Sims or 2 ms per tick, drops applied at the end as `DecayAll` does. Every time check uses the alarm time, so a Sim handled ticks later decides as in the alarm tick. `DailyPass` (`EaSpreadCore.cs`): a pass still running when the next alarm fires is finished first, so no pair misses a day or gets two steps in one; switching off mid-pass finishes it at the next alarm before the game's own runs. Missing reflection members = log `Relationship members differ from the Steam build, off`, nothing patched.

**Same results:** each pair is stepped once per day, under the same owner, with the same inputs except relationships changed between the alarm and that Sim's turn (a pair that socialised in between is decayed after that, not before) [inferred, ticks apart]. A pair added after the alarm is stepped if its owner comes later (usually skipped anyway: its state is younger than the hold time). One Sim whose step throws is counted and the pass goes on (`DecayAll` would stop there).

**Selftest** (`node tools/selftest/easpread/run.ts`, PASS): (1) `SlicedPass` hands every item out once, in order, at every slice size 1-9 and list size 0-59, at least one item per slice, time budget honoured; (2) a model world of 40 Sims and ~300 pairs, decay = one unit toward 0, zero noted then dropped a day later at the end of the pass, decayed 12 days by `DailyPass` in random slices (often none before the next alarm) equals the one-tick reference after every finished pass and at the end, for 200 seeds, including the per-pair step count; (3) a Sim removed mid-pass is skipped and every other pair is stepped once. A mutant that drops the unfinished pass instead of finishing it fails all 200 seeds.

**Verify:** `easpreaddecayverify` logs a census on either path: relationships stored before/after, pairs with non-zero liking, sum of |liking|. Equality of two days cannot be shown in one load (each path decays a different day); the per-pair equality is the selftest's. Repro `bp-easpread-decay`.

**Risk:** a save while a pass runs, then loading that save, loses that day's step for the Sims not reached yet (the pass is not persisted) [inferred; seconds-long window]. Reflection calls cost more per pair than the game's direct calls; sliced, so no frame grows.

## 5. Object spawners (design only, not built)

**What runs** [verified]: each spawner has its own alarm (spawn frequency from its tuning, random in a range; gatherer-trait Sims nearby shorten it); `TriggerSpawn` tries one spawn and re-arms. Insect, rock/gem/metal and seed spawners call both `MinorPet.CanSpawnMoreMinorPetsInWorld` and `Wildflower.CanSpawnWildflowers` per try [verified: call graph]; each builds an array of every object of that type in the world (`Queries.GetObjects<T>`) and counts the uncaptured / uncollected ones up to a cap (wildflowers 20; minor pets from a per-device tunable).

**Measured:** the cost is these two world-wide queries (33 of 43 samples), not placement (2 of 43); docs/145's guess (placement search) is refuted [measured]. There is no batch: each spawner fires alone, so spreading does not apply.

**Design D1 (count first, exact):** before the array walk, ask the native count of all objects of the type (`Queries.CountObjects<T>`, exists); when the total is below the cap, the uncaptured count is too, so the answer is "yes" without the array. Same answer in every case; saves only when the world is under the cap. **D2 (tick memo):** keep each answer for the rest of the sim tick and drop it when any spawner creates an object; near-exact (a capture mid-tick is seen a tick later). Before either: one capture with a probe counter of cap checks per tick and the share of "under cap" answers (~15 min run), because the measured total (~1.8 s over ~32 h) is too small to justify a hook blind. Effort if the capture says yes: D1 ~30-60 min + 1 repro.

## 6. Build, counters, triggers, queue

- **Files:** `mods/ts3fixes/src/EaSpread.cs` (hooks, passes, trigger), `EaSpreadCore.cs` (game-independent `SlicedPass`, `DailyPass`, slice budget, pair owner), wiring in `Fixes.cs` (`ApplyEaSpread`, switches, `int[197]`) and `Instantiator.cs` (`kEaSpreadLots`, `kEaSpreadPets`, `kEaSpreadDecay`, all off), tuning XML in `tools/setup/build-fixes.ts`, agent `patches` keys in `PatchHandlers.cs`, README rows.
- **Counters** (registry, slots 177-196; 167-176 belong to a parallel branch): lots 177 passes, 178 lots, 179 Sims, 180 ticks, 181 longest tick µs, 182 left to clean after the last verified pass, 183 stopped; pets 184 alarms in our task, 185 pets added, 186 ticks, 187 most ticks for one alarm, 188 busy (game's path); decay 189 passes, 190 Sims queued, 191 pairs stepped, 192 dropped, 193 ticks, 194 longest tick µs, 195 finished early, 196 Sims that threw; 207 pet pool alarm fires from a second chain, dropped (§3.1). Log: AppDomain `ts3fixes.easpread` (agent `easpread_log`), one line per pass and path.
- **Trigger:** `Ts3Fixes.Fixes.EaSpreadNow(job)` through the agent's `reflect_call`, job `lots`, `pets`, `petbuild`, `decay`: a one-minute alarm (the real context) runs the hook, which picks the path by the switches.
- **Repros** (`tools/harness/repros.json`): `bp-easpread-lots`, `bp-easpread-pets`, `bp-easpread-decay` (game's path, then ours, in one load).
- **Queue** `tools/harness/queues/ea-spread-ab.json` (not run): the three repros under `/taskstall 250` (5 min each), then seeded BP 10-minute in-load A/B `--ab easpreadlots,easpreadpets,easpreaddecay`, 2-minute slices. Pass rules in each job's note.
- **Checked offline:** `node tools/setup/build-fixes.ts`, `node tools/harness/build-agent.ts` built; `node tools/selftest/easpread/run.ts` PASS; `node tools/harness/queue.ts --self-check` ok.

## 7. Open risks

- Not run in game. First the repros under `/taskstall` (correctness), then the A/B.
- Reflection `Invoke` of `RunStuckCheckHelper.Init`, `CanRelationshipDecayAway`, `DecayVisibility` and `CreatePetByType` in Mono 1.2.3: built, not exercised (same mechanism as `overwatchspread`'s, also unexercised) [inferred].
- The swapped alarm callbacks are referenced by alarm delegates made at world load; the header swap happens at tuning time, before that, as for `overwatchspread` and `stuckcheckbusy` (the latter's hook frame shows in the managed samples of §1, so the swap reaches alarm delegates) [measured].
- A mod that replaces these callbacks (none found in the docs/132 list) would make `Patch` refuse with `already compiled` or be overridden; the applied log says which.

## 8. Ledger

docs/51 §209: I-147-1 .. I-147-7.
