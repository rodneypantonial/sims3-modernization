# Save-loss fix: first game run (2026-12-13 00:10 PHT)

Branch `bugfix/save-paged-empty-1212`, worktree `.claude/worktrees/save-paged-empty-1212` (has a `game-copy` junction, remove only the link). Build `0.36.350-savepaged1212` from 44be84bc9, set `save-paged-empty-1212`. 349 stays free for int1212d.

**No commit on this branch before the last job of the run has started:** the gate stamp is for the tip, and `queue.ts` checks it at the start of every job.

## Run
- Queue `tools/harness/queues/save-empty-lot-1212.json`, 5 jobs, about 96 min: healthy saves (a FAIL stops the rest), save during a page-out, the same with the guard off (control), refused save, travel during a page-out.
- Script `probe-out/queue/backlog/27a-save-empty-lot-1212.sh` (`.hold` until the gate passes, then under `backlog/started/`). One `chain.ts` run per job: chains `save-empty-lot-1212-1` to `-5`. Log `probe-out/queue/chain-save-empty-lot-1212-sh.log`.
- Order: script 27 (`int1212c-night-nosave`) is not edited. Its save check `probe-out/queue/nosave-guard-1212c.cjs` waits between two jobs while `nosave-guard-1212c.pause` exists. 27a runs in that gap, puts the Bin back as 27 left it, then removes the file. When 27a dies, 27 sees a dead owner, stops and restores the Bin from its own snapshot. The guard before this change: `nosave-guard-1212c.before-pause.cjs`.
- Guard: every file in Saves and in game-copy/saves is hashed before the first job and after each job; any change stops the run. In `game-copy/harness-saves` only these may change: `CloudedSL-sv`, `CloudedSL-sv2`, `CloudedSL-sv3`, `Repro-SaveLotRef`, `Repro-SaveLotTest` (`.sims3`, `.sims3.backup`, also under `out-<time>/`). There, Baseline-, Story- and ApexTest- saves are hashed, the others are compared by size and time.

## Checked
- Dry run rc 0 (before the merge of 1212c): 0 fail, 3 warnings "not checkable" (a string the build joins at run time). The earlier try without output was the 100 s limit.
- `test-audit.ts --at start`: the only V lines are the known `launcher-cmdline` false alarm. `queue-wiring-selftest.ts --self-check` ok.
- Guard self-check: a changed file stops, a harness copy does not, a dead pause owner stops. Also tried on the real record with one changed entry: exit 1.
- The pause between the two scripts and the Bin snapshot taken while 27 waits have not run before this night.

## After the run
1. `verdict.ts` per chain; the dead-Sim REPORT lines (`docs/handoff/desim-dead-refs-1212.md`) are separate answers, not a FAIL.
2. The 1212c `sv-core-saveload` failed on `load-now lots 10 failed 10 (hold refused)`. `EndLoadHook` on this branch does no second load-now while a hold exists, so job 1 also tests that fix [read in the source, not run].
3. All green: merge into the 1212d integration. `28-direct-sim-save.sh` and the other 1212c save queues still use the build without this fix.

## State 2026-12-13 00:20 PHT: NOT released, the gate fails (stopped at the context cap)
Nothing is armed: 27 runs on without a pause, no pause file exists. The script is complete but `.hold`.

Gate command: `node tools/harness/gate-check.ts --branch bugfix/save-paged-empty-1212 --base merge/integration-1212d` (about 7 min). First result on 83decc94a and what is left:
1. **build+queues** FAIL on old queues that 1212c had archived. Merged merge/integration-1212c (no mods/native commits, so the registered build still matches the source). `clouded-1208v-rerun1-1210-1208x3` also exists on 1212c and may still fail: read its full dry-run error.
2. **mutation** FAIL, no record for this version: `CloudedCore.cs`, `precheck.ts`, `queue.ts`, `reach-check.ts`, `repro.ts`, `publish-public.ts`, `release-defaults-check.ts`. Run `gate-check.ts --run-mutants <file>`. `precheck.ts`, `reach-check.ts` and `release-defaults-check.ts` have no `// mutant:` lines yet. Run these last, the record is per file content.
3. **docs** FAIL: a `docs/*.md` (not a handoff) must change and hold a pre-mortem and a static review. docs/370 has to change anyway: it still calls saving a lot as its page accepted. The static review has not been done; let a reviewer do it, do not only write the words.
4. **test-audit** FAIL `save-matrix`: no queue with a `saveMatrix` job pins this build. Write one (pattern: `release-check.json`); the rule looks for the queue, not for its result.
5. **selftest** FAIL: no stamp. Two self-checks had no class, so the full run stopped at once; now `burnttilefloor` PURE, `saveguard` TIMING. After the merge `cloudinggates`, `householdexempt`, `saveguard` and `burnttilefloor` are green. Run `selftest-all.ts` in full as the LAST step before the gate, on the final commit, low priority. Not checked: whether a `--no-compile` run counts for the gate (its default compiles into a temp folder).
6. Repeat the dry run of the queue after the merge.

Gate green: push, then rename the script from `.hold` to `backlog/started/<UTC stamp>-27a-save-empty-lot-1212.sh` (under `backlog/` the watchdog would start it a second time) and start it detached with `startChain` from `tools/harness/track.ts`. It sets the pause itself and waits for 27's next job end. 27 gone = it runs at once. Then check in its log: `script 27 paused`, `backup ok`, `job 1`.
