# Clouding branches combined (2026-12-19)

Branch `test/clouding-combined-1219`, from `dev/merge/rc1219d-prep-1219` @1990709c5. State: merged, one rerun queue written. **Not built, selftest-all not run, not gated, not run in game.**

## Taken

| branch | sha |
|---|---|
| `bugfix/agent-package-pin-1219` | 2b31186b3, then 18c1d73f6 |
| `bugfix/clouding-recloud-slot-1219` | 0aad4a43f |
| `bugfix/clouding-gap-rerun-1219` | fa0acbd6a |
| `test/clouding-gap-repros-1219` | 53f26b56a |
| `test/clouding-gap-forced-1219` | 6cab01acf, then 3c3702253 |
| `test/clouding-gap-faraway-1219` | cea44a486 |

Conflicts were text only: PLAN.md (both entries kept) and `clouding-gap-forced-1219.md` twice (sections of both sides kept).

Source against what the branches built: `mods/ts3fixes` equals 3a1763cf7 (source of the lane package `clouding-recloud-slot-1219-ea169`), `mods/ts3agent` equals dab76c7bc (source of `situationclear-1219-ea169`). No native source change against the base.

New here, beyond the merges: the queue, and repro `clouded-epvenue-recloud-slot-sv` (the design from `clouding-recloud-slot-1219.md`: steps of the `-run-sv` repro plus read-backs of counters 6272, 9580, 6273). It has never run.

## Still to come, merge before the build

- `bugfix/clouding-recloud-slot-1219`: an epvenue ledger row and a save-matrix queue.
- `test/clouding-gap-repros-1219`: a festival repro change.
- Later fixes on `test/clouding-gap-forced-1219` after 3c3702253.

Check with `git log --oneline HEAD..dev/<branch>`. After a merge, check that the queue still names the right repros.

## Queue

`tools/harness/queues/clouding-gap-combined-1219.json`, sum of time limits 368 min (limits, not expected time). It replaces `clouding-gap-lenovo-1219`, `-lenovo-rerun1`, `-lenovo-rerun2` and `clouding-gap-faraway-1219`; do not run those too.

| job | repro | taken from |
|---|---|---|
| gap2-destroy-gate | clouded-destroy-gate-run-sv | rerun1 |
| gap2-owned-hold | cloudedownedhold-check | rerun1 |
| gap2-epvenue | clouded-epvenue-recloud-slot-sv | lenovo, repro replaced, only `unknown` world-builder data forbidden |
| gap2-festival | clouded-festival-sv | rerun2 |
| gap2-festival-vanilla | clouded-festival-vanilla-sv (control, `Clouded.Born=0`) | rerun2 |
| gap2-claims-tied | far-claims-tied-sv | rerun2 |
| gap2-far-away | far-away-sv | faraway (`faraway-forced`) |

All other logRequire and logForbid lines are unchanged. gap2-epvenue still allows at most one `ep-venue recloud lot=0x7D6F001A00D62480 ` line; whether a kept `(retry)` answer prints a second one was not checked. Check it before the run.

## Next steps for the build agent

1. Merge the open commits above. Worktree `C:/ts3wt/clouding-combined-1219` exists and has a `game-copy` junction: remove it only with `tools/worktree-clean.ts`.
2. Build ts3fixes for EA 1.69, absolute path, `TS3_BUILD_DIR` unset:
   `TS3_REF_DIR=<main checkout>/game-copy/assemblies-ea169 node tools/setup/build-fixes.ts --tag <set>-ea169`
3. Build the agent with the same `TS3_REF_DIR`: `node tools/harness/build-agent.ts` (writes `build/ts3agent.package`). Copy it to `game-copy/ts3agent.package.<set>-ea169`.
4. Register both: `node tools/builds.ts add <file> --name <name> --commit <sha> --no-repin --note ...` with a lineage, then `node tools/builds.ts check` on each. An unregistered agent is refused, because the queue has a `gateBranch`.
5. Repin the queue:
   - `agentPackage` (top level): now `situationclear-1219-ea169`, which is not in the main `game-copy`.
   - `fixesPackage` in all 7 jobs: now `rc1219d-fold-1219-ea169`, **without** the re-cloud slot fix. The epvenue job means nothing on it.
   - `asi`, `iniBase` in all 7 jobs: `rc1219d-fold-1219-ea169`. They can stay, unless a new native build is made.
   - Version regex `^ts3native 0\.36\.370-rc1219n ` in `logRequire` and its `regexCases`: change only with a new asi.
   - `pinReason` in all 7 jobs: says NOT REPINNED, replace it.
   - `gateBranch`: `test/clouding-combined-1219`; change only if the gated branch has another name.
6. Preflight: `node tools/harness/queue.ts tools/harness/queues/clouding-gap-combined-1219.json --dry-run`. Today the only failure per job is the missing agent package; the warnings are patterns the checker cannot match to a whole format.
7. Commit, then one `node tools/selftest-all.ts` (nothing else heavy beside it, no second run in the same worktree).
8. Gate: `node tools/harness/gate-check.ts --branch test/clouding-combined-1219 --base dev/merge/rc1219d-prep-1219`. There is no `gateWaived`; the earlier waiver covered one run. Mutation records may be missing (the five CloudedReentryCore mutants); report that, do not waive it.

## Checks done

Self-checks passed: recloud-free, agent-pin, builds, reach-check, agent-merge, farawayhomes, realism (after the 3c3702253 merge). Changed JSON parses, no conflict markers, all entries of the branches present in repros.json. The personal path scan found only the `someone` placeholders in regexCases. No added file is a binary or package. The C# diff was not read line by line for copied code here. `registry.ts check` lists 5 problems, the same as in the re-cloud slot handoff; none names 9580.

Not run: situationclear and cloudinggates selftests on the combined tree.
