# 403. Uncloud catch-up items (2026-12-10, `feature/clouded-uncloud-catchup-1210`, registry doc-403, built, NOT RUN)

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
| coop eggs | `ChickenCoopClassic.AddEggs` | not built: no shipped world has a coop (repro would be hollow) |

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
