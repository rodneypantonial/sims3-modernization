# proof-stone-1231: game proof for kCloudedStoneCleanup

Test-only: agent command `weather_stone_dup` (make / check), repro `cloud-stone-cleanup-sv`, queue `proof-stone-1231-ea.json`. Nothing run in game.

## Cleanup (CloudedWeatherStone.cs StoneSettle, read in code)
Runs at every live-mode entry (hook on TrySpawnWeatherStone), needs cloudedborn. Keeps the stone EA's sInstance names (restored from the save), else the first idle one. Destroys other stones that are idle and on a lot with scope kNo. Never destroys the last or kept stone. EA's Dispose clears sInstance only for itself (IL).

## Faults (fixed 2026-12-31, docs/370 §215.4, not run in game)
All four held in code: property not checked; world lot counted as non-household; unbound pass bound the first idle stone and dropped the rest; no origin marker. The repro now expects the made stone KEPT. The destroy path is not reached by any test: its only proof of origin is the game's own spawn, and that stone is normally the kept one.

## Checks (2026-12-31)
ts3fixes and agent built; cloudinggates, keepkinds, savewiring, saveaudit, hhaudit selftests; repro-wiring --self-check, fixes-require, repro-order-check, test-audit --at write. No selftest-all, no builds.json change.

## Unverified / next step
- Repin `agentPackage` and `fixesPackage` (queue top and job) to registered builds of this branch, then rerun dry-run and `test-audit.ts --at write`.
- Not shown in game: the baseline holds one stone on a non-household lot and the second one is placed.
- Rodney: accept that old duplicate stones stay, or persist the spawn-made id in the sidecar (would let the cleanup act after a reload).
