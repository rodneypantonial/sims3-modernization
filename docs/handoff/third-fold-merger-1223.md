# Third fold merger handoff (2026-12-23)

Branch `merge/third-fold-1223`, worktree `.claude/worktrees/merge-third-fold-1223`. Do not land on master or push there without the coordinator's go.

## State

- Duet mutation markers and tests merged at `4354871f70`. Its committed `probe-out/mutation` JSON files are not in the tree.
- Full selftest before that merge: 696 PASS, 0 FAIL, 0 TIMEOUT, 102 TIMING deferred (`probe-out/selftest-third-fold-full.log`).
- After the merge: self-checks of the 10 changed tools pass (skip-fixed uses `--self-test`).
- 29th file `tools/claude-clear-probe/driver/drive.ts`: 2 killed, 0 survived (driver packages stubbed through `NODE_PATH`).
- Mutant run `--run-mutants-missing` (background task `bc1sqaoyc`) may still be alive. It edits worktree files: do not run tests there until it ends. If killed mid-mutant, the next run repairs the file.

## Open

1. 17 `mods/ts3fixes/src/*Core.cs` files failed the base check in that run (default check selects nothing). Names: core `.cs` files with `// mutant:` lines that got neither "record exists" nor "record written" in the run output. Find each `--check` (the file's header or `tools/selftest/<name>`), post ONE comment on dev PR #3 asking Duet to run and publish them (title "**From Alienware, for Duet: 17 more mutation files for the third fold (2026-12-23)**", check it is not posted yet; no personal paths). Files without a usable check: list to the coordinator instead. Run them here only if Duet has not acknowledged when the run ends.
2. `tools/default-branch.ts`: 1 survivor, mutant "old default changed" (reported NOT FOUND; inferred CRLF). Fix or list as equivalent.
3. The run prints "record NOT published (store unreachable)" for its own records; they stay local.
4. Run `tools/selftest/desimrefs/run.ts` alone (was TIMING deferred, not passed; far-sim says its pin rejects the FchAtTake line). If it fails, confirm the scrub comes before the destroy, then take only the pin change from `merge-farsim-live-duet-1223` (`cd15aa9ac0`, `docs/handoff/farsim-live-duet-1223.md`).
5. `bugfix/ea-refcheck-fix-1223` stays out. At the final EA build run the reference check by hand with `--game` on the EA 1.69 assemblies; report unresolved per DLL.
6. Then report "only TIMING and the gate left"; the coordinator confirms a quiet PC first.
7. Owed in the gate table: Lenovo EA 1.69 and claims-tied rerun.
8. Follow-up fold: `tools/pr-preflight.ts:378` splits on `/s+/`, should be `/\s+/` (verified).

## log-guard

Refused three commands that read no game log (compound git/node commands, one naming a `.jsonl` pid file). Reported; not worked around.

## Decided

- DECIDED BY RODNEY 2026-12-23: the child/beeper code stays in the third fold. Issues found later are fixed in later folds.
- Rodney 2026-12-23: non-game tests go to Duet or Redemptor where the gate accepts their records. Duet has the 17 `*Core.cs` files (PR #3 7985897378); 17 `.ts` mutation files from the end of the list and 21 slow selftests were asked in 7986611693. Do not repeat a file whose record is in the store.
- No TIMING on this PC until the coordinator says so (claims-tied rerun19 runs here).
