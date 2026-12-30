# Handoff: spawnclear-proof-1230 (2026-12-30)

**BUILT (supersedes "Next" below):** harness 9914ce57eb, queue d23a3ee8cf, docs docs/370 §106.2. Left: gate, then the live run. Nothing running.

Branch bugfix/spawnclear-proof-1230, worktree C:/ts3wt/spawnclear-proof-1230. Base 5b7ce3833a + cherry-picks of 3d5024aac0, ad9149db5a. No code of the repro written yet. Nothing running.

## Finding: the refusal can be forced with no product hook and no new command (read in source; not run)
- Fix under test: owed clear only after page-in (CloudedRecloud.cs ~2604). Before aab21eb480 `SgClear` ran in the job right after the F step 4 yield (~1864).
- Existing `recloud-askhold` / `recloud-askstate` (CloudedBornCheck) holds the job at ~1869, after the old clear point and before the write.
- While held, a `save_game` cancels the freeze: FpoFCancelWhy returns "save" (CloudedFrozenPageOut.cs 558-570), answer "REFUSED frozen lot cancelled (save)". So the old build would have lost the objects and this repro would FAIL.
- Existing `CloudedSpawnGateCheck("seed")` (CloudedSpawnGateCheck.cs) puts a spawner spawn plus one AshPile (not a rock) on a community lot RecloudDecide accepts and answers `ok lot=0x.. spawns=N oneshot=1`. Call it with reflect_call, like recloud-free.ts does for CloudedBornCheck.
- No ts3fixes or ts3agent build change. Keep the pins of spawnclear-late-rerun1-1230-ea.json.

## Next: tools/harness/save-matrix.ts
1. New option `--refuse-first` (needs `--recloud-first`, excludes `--lot`): seed, lot L = answer (no `oneshot=1` = HOLLOW); A = list_objects(L, include_sims false) with id, type, position; askhold; `recloud:0x<L>`; poll askstate until `holding` (else HOLLOW); save_game to a new Matrix-* name; poll `recloud-poll` for a refusal (none = HOLLOW "no refusal"); B = list_objects(L).
2. Pure function refusedUnchanged(A, B): FAIL on a missing, extra or moved object (MOVING_OBJECT excepted, rocks never), HOLLOW when A has no AshPile; also FAIL/HOLLOW if clearedOn(log, L).sum > 0 before page-in. Add --self-check asserts and `// mutant:` lines, incl. "B lacks the AshPile" (the old behaviour).
3. Then normal putOut() with L in place of LOT and the reload case: HOLLOW when cloud.cleared.sum == 0; after the ON load the AshPile id must be gone and lotObjectCheck passes (it accepts missing <= sum, fails missing rocks).
4. Read switches back with logRequire settings-on lines (copy from rerun1) plus kCloudedFrozenPageOut and kCloudedOwnedHold (askhold needs ohSeen.Gen >= 0).
5. Queue tools/harness/queues/spawnclear-proof-1230-ea.json: job 1 smoke = `--recloud-first --refuse-first --cases reload`; job 2 = the rerun1 matrix job on lot 0xF5900033F11ED680 (keeps the three Rocks in the comparison). Dry-run it.
6. Gate items: PLAN.md, fix-ledger row, docs/370 §106 section with pre-mortem and static review, then "READY FOR GATE: spawnclear proof" in C:/ts3wt/_selftest-logs/gate-line-state.md (gate base 5b7ce3833a).

## Not verified
Seed finds a lot on Baseline-BP-Spring (it has only run from a new game in clouded-spawngate-sv; if not, use that save or HOLLOW stays). Explicit recloud:<lot> on a seeded, never-born lot reaches the askhold point.

## Rerun1 (2026-12-30, after chain186 hollow)
- Cause: harness. `seed` got the 8 s default reply timeout; it walks every spawner (about 0.5 s per rejected lot on Bridgeport). Inferred: the seed itself logs nothing; later sim-thread lines show no hang.
- Fixed in save-matrix.ts: seed 120 s (asked once), recloud-askhold only when recloud-poll is not "running" (the WeatherStone lot's background re-cloud would take the hold). Queue spawnclear-proof-rerun1-1230-ea.json: refusal logRequire is now the native "frozen cancel ... why=save" line (the poll answer is not logged, read in source).
- Not verified: live run; steps page-in/save/reload read only partly (recloudFirst retries "REFUSED busy"; save cancels the held job directly via SbPass, so it works paused).
