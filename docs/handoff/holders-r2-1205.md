# Handoff: clouded holders round 2 (2026-12-05)

Branch `gaps/holders-r2-1205` (worktree `.claude/worktrees/holders-r2-1205`, game-copy junction made), base
`gaps/clouded-integ-1205` (c35d309b9). Design and table: docs/370 §63. Not merged, not armed.

## Done
- Piano (BP 14) and HorseJump (AP 4) held only in the offline scan; `clouded-world-scan.ts` fixed (community role-giver rule,
  pinLifted synced with `CloudedCore.PinLifted`). No game change for Piano.
- `kCloudedFutureReplays`: TubeElevator / HoloGraphicPlantObject RP + `CbFutureReplay` (CloudedReplay.cs).
- `kCloudedSpawners`: vacation spawners are a kept kind (`CbKeepKind`); needs native `[Clouded] KeepObjects=1` (else a keep row
  is an ordinary born lot = not exact: only arm a vacation job with that ini key).
- `kCloudedSpawnerCatchUp` (random-equal): `ObjectSpawner.TriggerSpawn` / `DeleteOldestUntakenObject` in the §54 catch-up.
- `kCloudedHorseJump`: link on every born-row page-in, not only a new game (`CloudedCore.WorldStartLinkDue`; real gap: a save's
  born lot never had EA's new-game link, vanilla's link is saved).
- Matrix regenerated: 785 of 937 born with all levers (+50).
- Build `ts3fixes.clouded-holdersr2-1205` (sha 15cabe395a41, 15 switches on, read back from the tuning) in game-copy + builds.json;
  native stays `native.clouded-integ-1205` (no native change). Queue `clouded-holdersr2-1205.json` (BP, OL, AP; dry-run rc 0).
- build-fixes.ts: long `--on` lists get `ts3fixes-on-<n>-<sha8>.package` (MAX_PATH broke the 15-switch build). Harness-adjacent
  tool change on this branch.

## Next (in order)
1. Repro interactions per holder (none in the queue yet): BP play piano on a born residential lot after page-in; OL ride a tube
   elevator on a born lot (route through the portal = replay worked); AP horse jump on a born ranch lot after a save/reload
   (link check: `HorseJump.NextConnectingJump` non-null on both ends); SV or IP spawner lot after 2 sim days with
   `kCloudedSpawnerCatchUp` (spawned count <= `MaxSpawnCapacity`, no household lot touched).
2. Egypt vacation job (travel from SV, `Clouded.KeepObjects=1` in ini) for `kCloudedSpawners`: keep line `kept=` = spawner count.
3. WeatherStone (`kCloudedWeatherStone`, design in §63): hook `WeatherStone.TrySpawnWeatherStone`, draw the lot as EA, page in
   only that lot, resume placement after its replay; save gate finishes a pending placement first.
4. Shell record (`{count, [0] penthouse, min level}` + reader pre-hooks) after `gaps/lots-special-1205` and
   `gaps/holders-epB-1205` merge (they own tombs and apartment units).
5. Native selftest not run here (no native change). Ledger rows for §63 inferences ([I] tube-portal idempotence, spawn Time
   stamps) not reserved: the merger assigns docs/51 ids.
