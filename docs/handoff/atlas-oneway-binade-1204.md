# Handoff: Atlas one-way binade queue (2026-12-04)

Native side is done and merged: boundless-atlas PR #54 (merge 4040584, branch `bugfix/oneway-binade-1204`,
docs/022 §8.8.43, RB_VERSION 17). Rebase self-check 912/912 in all three asi-selfcheck runs; a mutation fails 6.

## What is staged (s3 game-copy, not committed)
- asi: `game-copy/atlas-oneway-1204/atlas.asi` sha256 `ee749817ab229fb81a2d774cb0f383be9d082ec4d01cb8d84d8597bde3979bf2`
- package: `game-copy/mod-sets/atlas-oneway-1204/atlas.package` sha256 `6f76dfea3ac86f084a92f542670878b0641c898b6b725325d52f869496c856ee` (pkg=28df90b4, set.json written)
- This worktree: branch `bugfix/atlas-oneway-binade-1204` from master dfe7113d1, `game-copy` junction and `build\` made.

## Left to do: queue `tools/harness/queues/atlas-oneway-binade-1204.json` (do not start it)
1. Repros (master's `tools/harness/repros.json` lacks the kc repros; they are on the unmerged
   `atlas-knowncases-rerun-1204` worktree):
   - `atlas-oneway-pond`: copy `atlas-kc-pond-reentry` from `.claude/worktrees/atlas-knowncases-rerun-1204/tools/harness/repros.json`
     (AtlasPondSet, `rebase slide 0 -256`, then `rebase slide 0 256`). Covers pond +-256 and the pond re-entry case
     (live 03:47: `UH-7 gate: routes 1, points in the window 2, values 2 (refused)`, `RESULT REFUSED uh-binade`).
   - `atlas-oneway-sv-edge`: save `Baseline-SV`, `rebase slide 256 0` (edge values near x = 0 round), then `rebase slide -256 0`.
     Take the slide/wait step shape from the pond repro and the load/Groups prelude from `atlas-rebase-p3-t6-sv`.
     A refusal other than binade (dropped-column-occupied, one-way-unmapped, household in the column) is data, not a FAIL of this fix:
     forbid only the binade family.
2. Jobs: clone `atlas-kc-pond-reentry` and `atlas-kc-forcefallback-sv` from `atlas-knowncases-rerun2-1204.json` (same worktree),
   modSet `game-copy/mod-sets/atlas-oneway-1204`, extraAsi `game-copy/atlas-oneway-1204/atlas.asi` + sha above, drop ForceFallback.
   Version read-backs: `rebase=17`, `native version 17`, `^atlas:script pkg=28df90b4 `.
3. logRequire (per slide): `RESULT PASS slide step`, hub `RESULT PASS rebase slide`, `verify: slots \d+, mismatches 0, physics drops 0`.
   Holder agreement: `verify ... mismatches 0` is the per-slot proof (each slot = the one rounded float of old + d); also require
   pond `UH-7 gate: ... rounded one-way values so far` and, where rounding happens, `^atlas:rebase one-way edge: \d+ slots rounded`.
   logForbid: `RESULT REFUSED binade`, `RESULT REFUSED uh-binade`, `uh-rounding`, `one-way-rounding`, `uh5-fog-binade`,
   `ERROR physics tree drop count`. Each new regex needs regexCases (pos + neg). scriptErrorsMax 0, household-untouched (hhwatch) step.
4. `node tools/harness/queue.ts <queue> --dry-run` must report 0 WARN; selftest-all 0 FAIL; commit with docs + PLAN.md line.

## Unproven
- Nothing ran in game. Holder agreement is proven per slot (verify) and by self-check, not by a separate live cross-holder compare.
- Parked shapes leaving the tree: I-022-152 (no physics step needs a hidden object's shape until restore).
- Owners straddling the window edge (rule 3): I-022-153, not counted.
- EA 1.69: remove site `0x6813F0` is in the Steam shape check only; `sites-ea169.h` has no row (not wired there yet).
