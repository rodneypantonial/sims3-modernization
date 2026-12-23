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

## Leg 3 (second worktree `.claude/worktrees/third-fold-fixes-1223`, branch `bugfix/third-fold-mutants-1223`)

Done (commit 7203be9169 and the builds.json commit after it):

- `tools/default-branch.ts`: 4 killed, 0 survived. `tools/harness/audit/pins.ts`: 10 killed, 0 survived with `--check "node tools/harness/test-audit.ts --self-check"`; the store and the local record are replaced. `tools/selftest/desimrefs/run.ts`: 35/35.
- Set `thirdfold1223-steam167` (asi, ini, ts3fixes, ts3agent): TEST build for the claims-tied run. Built from 7203be9169; `mods/`, `native/` and `tools/setup` are identical to 4354871f70. `builds.ts check` 4/4, refs-resolve 0 unresolved (Steam 1.67), native selftest ok. The asi keeps the version string `0.36.375-secfold1223c` of the second fold (log text, comments and one `inline` differ), so tell them apart by sha256. `builds.ts register` (auto repin) was NOT run.

Next:

1. Pid 41068 (mutation run in the merge worktree, below-normal priority) may still edit files there. Wait for it, or stop it between two files once the store has the rest.
2. Then: merge worktree clean and no mutant left, merge this branch into `merge/third-fold-1223`, publish the local-only records, push. For the store, fetch `records/mutation` with the personal login first.
3. Store count shortly before 17:20: 14 changed core files have a valid record, 75 do not. Some of those should have local records only (inferred from the run output, not counted), 17 `.cs` and 17 `.ts` files are with Duet (the `.ts` half not acknowledged at last check). 23 `*Core.cs` files and `tools/release/evidence.ts` have no `// mutant:` line, so `--run-mutants-missing` skips them; the gate row will report them unless a record exists. Ask the coordinator before adding markers or a waiver.
4. log-guard refused a script that read the local records directly, so the local-only list was not made and nothing was published from it. `run-mutants.ts <file> --publish` writes both copies but reruns the mutants. No repo tool publishes an existing local record.
5. All gate rows, final builds from the fold head, Lenovo reference check on the ts3fixes package. Then report "only TIMING and gate left".
