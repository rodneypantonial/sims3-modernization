# Handoff: uncloud (page-in) catch-up, Steam (2026-12-10)

Branch `feature/clouded-uncloud-catchup-1210` (dev), worktree `.claude/worktrees/uncloud-catchup-1210`, base dev
`merge/clouded-cost-1208s` 8c8a90297. Stopped at the context limit after item 1. Queues are NOT chained (exact-pagein-first).

## Gap table (state in 1208s: every listed switch is ON in source and sets)

| item | source | state |
|---|---|---|
| plant growth, fruit, food spoil, trash / shred / pumpkin / melted heap / wildflower ageing, honey, nectar | docs/370 §54.2 | built, in 1208s (`kCloudedCatchUp`) |
| re-cloud replay from the page-out clock | §54.3 | built, in 1208s (`kCloudedCatchUp`, `CxRecloud`) |
| spawner refills (TriggerSpawn, DeleteOldestUntakenObject) | §63 | built, in 1208s (`kCloudedSpawnerCatchUp`) |
| lot-local alarms once (fish tanks, coops, pedestals, fishing spots, GalleryShop sale = D3) | docs/376 §11.7 GC-9 | built, in 1208s (`kCloudedAlarmPark`) |
| re-cloud alarm carry, Global / owner-less carry | objtime §4, §4.2 | built, in 1208s (`kCloudedAlarmCarry`, `kCloudedAlarmCarryAll`) |
| seasons / festivals / venue swaps M1-M18 | seasons doc, §161 | built, in 1208s (`kCloudedSeasonReplay`, M4/M18 always on) |
| world-start replays (TubeElevator, HoloGraphicPlant) | §63 | built, in 1208s (`kCloudedFutureReplays`) |
| cause-effect spawners | docs/380 S5 | built, in 1208s (`kCloudedCeCatchUp`) |
| bills, mail, newspaper | §54.1, objtime F8 | none needed (active household only; household lots never cloud) |
| fishing spots full replay | objtime F5 step 2 | **built here** (`kCloudedCatchUpFishingSpots`, ON), not in 1208s |
| hay pile deplete, sculpture melt (`HayPile.TryDeplete`, `SculptureComponent.AdvanceMeltStage`) | docs/380 S13 | designed, NOT built (next) |
| shopping pedestal sale (`ShoppingPedestal.OnSaleCallback` / `EndSaleCallback`, random-equal) | objtime F5 | designed, NOT built |
| fish tank dirt (`FishTank.OnIncreaseDirtiness` only; deaths excluded: NPC residents feed / clean in vanilla) | objtime F5 | designed, NOT built |
| coop eggs (`ChickenCoopClassic.AddEggs`) | objtime F5, docs/380 S23 | designed, NOT built; no shipped-world coop, repro would be hollow |
| relic / bake-sale / bot-shop stock | §54.1 | not a lot-manager alarm (`AlarmManager.Global` or static): stock rebuilt at page-in startup; nothing to build |
| season event log across sessions, M13 per-season draws | seasons doc known gaps | not designed |
| far-lot lazy catch-up of loaded lots | docs/329 class b | not designed (a throttle, not page-in) |

## How to add the next item (pattern of item 1)

1. Row in `CloudedCore.kCatchUpItems` (item name, then `Type.Method` keys; read each callback in the decompile first: no Sim,
   household or Global reach) and a `case` in `CxItemOn` (`CloudedCatchUp.cs`).
2. `[Tunable] kCloudedCatchUp<Item> = true` in `Instantiator.cs` and `<kCloudedCatchUp<Item> value="True" />` in
   `tools/setup/build-fixes.ts`; add both to the wiring list at the end of `tools/selftest/cloudedcensus/run.ts` (it also fails an
   item row without a switch case). Unit case + mutant in `CloudedCensusTest.cs` / the `mutants` array.
3. A state field in `CxState` if the item has visible state; repro and queue by the scratch generators (copy of
   `clouded-catchup-sv` with `catchuppick:<item>`; queue pinned to the 1208s asi / ini / agent + the new package).
4. docs/370 §54.6 table row, a docs/51 ledger entry (`node tools/registry.ts reserve ledger --for ...`), PLAN.md line.

Worlds: sculptures / hay: Appaloosa Plains (hay), any winter world with ice sculptures; pedestals: Oasis Landing; fish tanks:
look for a non-household lot with `FishTank` in the mark game (`catchuppick:fishtank` reports none otherwise).

## Builds and queues

- `ts3fixes.uncloud-catchup-1210a` (game-copy/ts3fixes.package.uncloud-catchup-1210a, builds.json).
- `tools/harness/queues/clouded-catchup-fishingspot-1210.json`: correctness, dry-run OK, NOT chained.
