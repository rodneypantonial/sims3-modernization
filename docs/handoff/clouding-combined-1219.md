# Clouding branches combined (2026-12-19)

Branch `test/clouding-combined-1219`, from `dev/merge/rc1219d-prep-1219` @1990709c5. State: merged, built for EA 1.69, queue repinned. **selftest-all not run, not gated, not run in game.**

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

## Build (from 095013f7d, set `clouding-combined-1219-ea169`)

| file in `game-copy` | sha256 |
|---|---|
| `ts3fixes.package.clouding-combined-1219-ea169` | `960e2c40413367d3c1d47851b976944d392c93a8107b28156fdb4819b8ab74e0` |
| `ts3agent.package.clouding-combined-1219-ea169` | `c5d049a14f8698b3dcdb5077686cc4ac50354437b2250dcd6278729f1d3c2ac9` (same bytes as `situationclear-1219-ea169`) |

asi and ini stay `rc1219d-fold-1219-ea169`: `native/` is equal to 849ea55a7, the commit of that asi, and both file hashes match builds.json. Read back from the packages: `situation_clear` in the agent, `JobAnswers`, `kRcAnsKept` and `GiveBack` in ts3fixes; the rc1219d packages have none of these. References resolve against the EA 1.69 assemblies (0 unresolved).

## Still to come, merge before the gate

The two open commits below touch no mod or native source, so they need no rebuild.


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

Other logRequire and logForbid lines are unchanged. The version regex stays, because the asi stays.

gap2-epvenue result lines, read in `EvrStep` (CloudedBorn.cs) and `SaveAllCore.After`: a `(retry)` answer within the 60 s limit queues the lot again and returns before the log line. So a correct run prints exactly one `ep-venue recloud lot=... out` line, however many retries it took, and the "at most one line" rule stays. Giving up prints one `stays in: ...` line instead. That already failed for Central Park (required `out` line missing); the new forbid `ep-venue recloud lot=0x[0-9A-F]{16} stays in: ` (0 allowed) names the reason and covers any other venue lot.

## Next steps

1. Merge the open commits above. Worktree `C:/ts3wt/clouding-combined-1219` has a `game-copy` junction: remove it only with `tools/worktree-clean.ts`. If a merge changes `mods/` or `native/`, rebuild under a new set name and repin.
2. Preflight again: `node tools/harness/queue.ts tools/harness/queues/clouding-gap-combined-1219.json --dry-run`.
3. Commit, then one `node tools/selftest-all.ts` (nothing else heavy beside it, no second run in the same worktree).
4. Gate: `node tools/harness/gate-check.ts --branch test/clouding-combined-1219 --base dev/merge/rc1219d-prep-1219`. There is no `gateWaived`; the earlier waiver covered one run. Mutation records may be missing (the five CloudedReentryCore mutants); report that, do not waive it.

## Checks done

Self-checks passed: recloud-free, agent-pin, builds, reach-check, agent-merge, farawayhomes, realism (after the 3c3702253 merge). Changed JSON parses, no conflict markers, all entries of the branches present in repros.json. The personal path scan found only the `someone` placeholders in regexCases. No added file is a binary or package. The C# diff was not read line by line for copied code here. `registry.ts check` lists 5 problems, the same as in the re-cloud slot handoff; none names 9580.

After the build: selftests situationclear (69 checks) and cloudinggates (173/173 core and 24/24 shape mutants killed) pass on this tree. Preflight and dry run: 0 fail in all 7 jobs. Warnings: festival 6, claims-tied 3, far-away 1 (patterns the checker cannot match to a whole format), and 4 reach warnings (check right after `picker_play` with no until-wait: destroy-gate, owned-hold twice, festival).

The 5 `registry.ts check` problems do not come from this branch: its diff against the base adds no line with those slots or reservations. Not changed here.

Not run: selftest-all, native selftest, gate, game.
