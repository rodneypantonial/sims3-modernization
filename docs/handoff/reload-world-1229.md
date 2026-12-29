# reload-world-1229 handoff

Branch bugfix/reload-world-1229 (from merge/clouding-final-1229 fedbcae0c). Finding: docs/204 §12.

Done
- Q1: Compaction is off by default (ts3native.ini `[Compaction] Enabled=0`, compaction.cpp default 0). Opt-in players
  could reach the holiday world after trip, return, save (v0.3.7 Compaction.cs:221).
- Compaction fix (de514cc7e). `node tools/selftest/compaction/run.ts` passes; its new checks fail on the old source.
- Q3: ReloadLastWorld has no IL caller.

Not done
- Managed (Steam, EA) and native builds not compiled; native selftest and selftest-all not run.
- Harness (task 4): `HarnessHandlers.cs` LoadSave `reload: true` still uses `TransitionToGameStateReloadWorld` (about
  line 838). 68 `reload: true` steps in repros.json, plus save-reload.ts:327 (which measures EA's reload on purpose).
  Proposed: in the harness step dispatchers (repro.ts ~247-298, profile-world.ts ~600) turn `load_save` with `reload`
  into `main_menu`, wait until `game_state.in_world` is false, then `load_save` without reload. After the load compare
  `GameUtils.GetCurrentWorld()` with the expected world and FAIL with a clear text; log the flag and both markers
  (the flag needs a native read; none exists).
- Task 5: harness test; EA queue (trip, return, save, menu load; in-world reload; menu load without ts3native and
  ts3fixes).
- PLAN.md line.
