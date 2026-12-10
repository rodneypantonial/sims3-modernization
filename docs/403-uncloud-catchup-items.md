# 403. Uncloud catch-up items (2026-12-10, `feature/clouded-uncloud-catchup-1210`, `feature/coop-eggs-catchup-1210`, registry doc-403, built, NOT RUN)

Continues docs/370 §54.6 (fishing spots, full replay, built first). Policy change from Rodney 12-10: catch-up targets a REALISTIC end state
cheaply, not vanilla exactness: closed form from the elapsed time, set once at page-in (inside the sliced page-in budget), no per-fire replay,
negative accumulators (melt, dirt, hay decay) advanced only a little (elapsed x rate x damping, capped well below the vanilla maximum, state that
existed at page-out is kept), tests check plausibility (in range), not equality. An item whose state is invisible or corrects itself is skipped.
Fishing spots (docs/370 §54.6) are left as built; a separate design lane reworks them.

## 1. Items

| item | callbacks (read in the Steam 1.67 decompile, [verified]) | decision |
|---|---|---|
| fish tank dirt | `FishTank.OnIncreaseDirtiness` (repeating `AddAlarmRepeating`, `Tuning.kIntervalToIncreaseDirtiness` min, AlwaysPersisted): `Count <= 0` returns; else `Cleanable.DirtyIncFishtank()` once + one more per fish with `kChanceForAdditionalDirtinessIncrease`; each call lowers `mDirtyLevel` by `DirtyIncPerUse` (5) down to -100 | BUILT, switch `kCloudedCatchUpFishTankDirt` (ON in source and tuning). Calls = floor(elapsed periods x 0.5), at most 4 (`CloudedCore.EndFires`, `kEndStateItems`), run once at the first due moment through EA's own callback. From catch-up alone a tank gains at most 4 x (1 + fish extras) x 5 dirt, far below the -100 floor; existing dirt is kept. No deaths (NPC residents feed and clean in vanilla; `OnFilthy/OnHungryFishShouldDie` untouched) |
| hay pile deplete | `HayPile.TryDeplete` (1-minute repeating, armed only after `mLifeTime >= MaxLifeTime`, i.e. after a horse ate it) | SKIPPED: binary (pile or depleted pile, no partial state); a damped advance would be "do nothing". The alarm keeps EA's page-in value. No shipped world holds an armed alarm either (it appears only after eating) |
| sculpture melt | `SculptureComponent.AdvanceMeltStage` / `AdvanceMeltStageInstant` (one-shot, kIceMeltToBlock h; creates the melted heap, destroys the sculpture, `Simulator.Sleep`) | SKIPPED: binary (sculpture or heap), "no fully melted sculpture from catch-up alone" leaves nothing to set. No shipped world has an ice sculpture (made by Sims) |
| shopping pedestal sale | `ShoppingPedestal.OnSaleCallback` (every 14 min, 50 %), `EndSaleCallback` (2 h) | SKIPPED: corrects itself within about two game hours of play (a new roll every 14 min); the GC-9 once-fire (docs/376 §11.7) already leaves a plausible state |
| coop eggs | `ChickenCoopClassic.AddEggs` (daily 05:00, 17:00 too when fed; sets eggs, then counts uncollected batches, chicks at 5) | BUILT 12-10 (§1b), switch `kCloudedCatchUpCoopEggs` (ON): producer closed form, min(5, missed alarms) calls; the repro places a coop (no shipped world has one) |

## 2. Code and tests

`CloudedCore.kEndStateItems` rows `{item, maxCalls, callbacks}`, `EndSteps`, `EndFires`, `kEndDamp` = 0.5; `CatchUpAlarm.Steps`; the catch-up
snapshot marks an end-state alarm `Once` + `Steps` (CloudedCatchUp.cs) so `CatchUpRun` fires it min(periods x 0.5, 4) times at the first due moment and
moves it to vanilla's phase. `CxRun`'s exits are unchanged: the active household's lot and an unknown scope fire nothing, Sim-owned alarms never fire.
Self-test `tools/selftest/cloudedcensus`: item map, steps, fires clamp, a sweep asserting the cap (never past 4 calls and never past the damped
elapsed) over dt 0..5000 h, scheduler cases (100 h away -> 4 calls, 2.2 h -> 2 calls), wiring of the switch (source, tuning, case), mutants (cap, damping, clamp loop).

## 3. Repro and queue

Harness: `catchuppick:fishtankdirt` picks the lowest marked non-household lot whose alarm manager holds a `FishTank.OnIncreaseDirtiness` alarm;
`catchupstate` adds `tanks=<n> dirt=<sum of 0..100>`. Repro `clouded-catchup-fishtankdirt`, queue `clouded-catchup-fishtankdirt-1210`: game 1 control (lot loaded
two days) vs game 2 (born lot paged in); pass = dirt after page-in in 0..(control dirt) and below 60 per tank (damped), `tanks` equal, household untouched, scriptErrorsMax 0.
World: no world census lists `FishTank` objects (the scans list only uncovered classes; `DigitalFishTank` is a different class, apartments in Bridgeport); the repro runs on
Sunset Valley and a `pick lot=none` line means no non-household tank there [inferred, unchecked]: rerun on Bridgeport / Moonlight Falls. Dry-run OK, NOT chained.

## 1b. Coop eggs: producer closed form (2026-12-10, `feature/coop-eggs-catchup-1210`, ledger §786)

Rodney 12-10: build it although no world has a coop. Source: the Store chicken coop (`Sims3.Store.Objects.ChickenCoopClassic`, in Sims3StoreObjects and
again as `StoreObjectsChickenCoopClassic.dll` in the player's Store repack "Store Updates 041-051 v1.4"; OBJD 0x319E4F1D:0:0xF5B5A / 0xF5B5E) [verified].

- First instance of the generic per-family catch-up's "producer" (parallel design lane docs/generic-catchup-1210): `CloudedCore.kProducerItems` rows
  `{item, storage cap, callbacks}`, `ProducerCount(elapsedH, intervalH, cap)` = min(cap, floor(elapsed / interval)), plausible not exact, undamped
  (a producer is a positive accumulator; the §1 damping is for negative ones). `CatchUpAlarm.Producer` picks it in `CatchUpRun`'s once-clamp loop;
  elapsed = dt - first virtual fire + one period, so a coop 52 h away with its alarm 5 h ahead gets 2 calls (an end-state row would damp to 1).
- Coop: cap 5 = `kEggsSkippedCollectionsToGenerateChicks`: an empty coop never hatches chicks from catch-up alone; the calls go through EA's own
  `AddEggs` (rooster sound once, material, `RestartAlarms` -> vanilla's next 05:00). A fed coop's 17:00 alarm is dropped by the first call's
  restart (at most one batch a day counted). Switch `kCloudedCatchUpCoopEggs` (ON, tuning + source); off = the GC-9 once-fire (one batch).
- Household / selected Sim / unknown scope: `CxRun` returns before any fire on the active household lot and with no active household (unknown =
  household); household lots never cloud. Coops there are only counted (6200). No Sim is touched; nothing is written to saves beyond EA's own fields.
- The cap holds per coop, not per alarm: the fire delegate counts producer calls per owner (`prodCalls`), so a fed coop's two alarms or a
  carried twin never pass 5 calls together.
- Counters 6198 batches set, 6199 coops caught up, 6200 coops exempt; log: the `clouded-catchup:` line gains `coops=<n> coop-eggs=<calls>` when the lot
  has a coop (mechanism `ChickenCoopClassic.AddEggs:<n>`).
- Harness: `catchupcoop` places the Store coop on the picked non-household lot (out-of-world create, `FindGoodLocationNearby`, `AddToWorld`, EA's
  `RestartAlarms` to move the alarms to the lot manager); `catchupstate` adds `coops= eggs= chicks=` (eggs = uncollected batches). Coops are matched by
  type name (two assemblies carry the class).
- Tests: `tools/selftest/cloudedcensus` cases (item map, cap 5, ProducerCount table and sweep -10..5000 h, scheduler 52 h -> 2, 1000 h -> 5, 4 h -> 0,
  damped twin -> 1), 9 mutants (cap, clamp, ceiling, bad interval, damping, elapsed, IsProducer, item map, steps), switch wiring needles.
- Repro `clouded-catchup-coopeggs-sv` (copy of `clouded-alarmcarry-sv`): mark, pick, page in, place coop, re-cloud, +2 days, page in; pass =
  `coops=1 eggs=1..5 chicks=0`, catch-up line `coop-eggs=1..5 path=recloud`, scriptErrorsMax 0. Queue `clouded-catchup-coopeggs-1210` (1208v asi / ini /
  agent + `ts3fixes.coop-eggs-1210`), dry-run OK, NOT RUN, NOT CHAINED. Needs the Store coop package in Mods/Packages: `created=none` = setup gap.
- Pre-mortem (what would make the run fail): the re-cloud refuses the lot once the coop is on it (its walking chicken or state machine as an outside
  reference) -> REFUSED at `catchuprecloud`; the coop's alarms come back from the carry and from OnStartup twice (two AddEggs alarms): the cap is per
  coop (`prodCalls` in the fire delegate), so still <= 5 calls and no chicks; the page-in's OnStartup runs `RestartAlarms` before the catch-up snapshot (expected: the snapshot sees one alarm 05:00 ahead).
