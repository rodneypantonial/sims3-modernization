# proof-stone-1231: game proof for kCloudedStoneCleanup

Test-only: agent command `weather_stone_dup` (make / check), repro `cloud-stone-cleanup-sv`, queue `proof-stone-1231-ea.json`. No product code changed, nothing run in game.

## Cleanup (CloudedWeatherStone.cs StoneSettle, read in code)
Runs at every live-mode entry (hook on TrySpawnWeatherStone), needs cloudedborn. Keeps the stone EA's sInstance names (restored from the save), else the first idle one. Destroys other stones that are idle and on a lot with scope kNo. Never destroys the last or kept stone. EA's Dispose clears sInstance only for itself (IL).

## Faults found (not changed here; need a fix or a decision)
1. `StoneLotScope` does not check property ownership (`RealEstateManager.FindProperty`): an extra stone on a household-owned venue (Household null) is destroyed. Breaks the household rule for save changes.
2. A stone off any home lot (world lot, Household null) counts as non-household [inferred].
3. A stone the player placed (debug buy) on a non-household lot is destroyed like an old-save double: no marker tells them apart.
4. Unbound sInstance (the saved stone's lot failed to page in): an arbitrary first idle stone is bound and others dropped; the saved one can lose at a later entry [inferred].

## Checks
repro-wiring --self-check ok (38), fixes-require PASS, build-agent build + --self-check ok, repro-order-check 2 known hits / 0 new, queue dry-run ran, test-audit --at write (rewind V fixed).

## Unverified / next step
- Repin `agentPackage` (queue top and job) to a registered build of this branch: the clfinal1231d pin has no `weather_stone_dup`, so the job would FAIL.
- Rerun dry-run and `test-audit.ts --at write` after the repin.
- Not shown: Baseline-SV holds exactly one stone on a non-household lot; CreateObjectOutOfWorld + FindGoodLocationNearby places the second; build mode off re-runs LiveModeState.Startup.
