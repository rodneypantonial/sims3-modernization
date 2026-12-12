# Handoff: merge/harness-batch-1212 (2026-12-12, harness tooling only, no game run)

Base master 0b536f7ba. Merged 3-way: compile-timeout-repin-only-1212, pipeline-gaps2-1212, public-strip-repro-gif-1212, repin-fixes-variant-1212
(17ac416ee). One conflict: PLAN.md, both lines kept. New in the batch: mutant markers for proctree, publish-public, experimental; killPosix test on a
fake process table; missing-pin and `--only` cases in queue-wiring-selftest.ts.

## State: ready for the landing step (the list that stood here is done)
- Self-checks: all 12 changed ones pass; `selftest-all.ts --changed --base master` on eb47cf257: 119 PASS, 0 FAIL (timing checks included).
- Mutation records: valid for every changed tools file, no survivor (a later edit of a file needs a new run of `run-mutants.ts` on it).
- repin.ts: nested variants (`<set>-s2-mrp`) are compared with every plain package. machine-load.ts: the self-check waits for its first sampler row.
  proctree.ts: the timeout scenario now fails when killTree does nothing.
- gate-check on eb47cf257: every row passes except `selftest` (needs the full run below) and `mutant-left`: a live `run-mutants.ts` of another
  worktree (wait-progress-trial-1212, repro-loop.ts). The row does not tell a live run from a killed one, so run the gate when no `run-mutants.ts`
  process is alive. Give gate-check no timeout under 5 min (it took 209 s).

## Landing (main checkout C = repo root, W = this worktree; hold about 25-45 min: full run 8-29 min today, then gate and merge)
```
node tools/harness/hold.ts on "land harness batch"        # in C
node tools/harness/hold.ts wait-job-end                   # in C
node tools/harness/track.ts status                        # no job, no TS3W.exe
TS3_SELFTEST_PRIORITY=1 node tools/selftest-all.ts --timing                                  # in W, clean tree, no external timeout
node tools/harness/gate-check.ts --branch merge/harness-batch-1212 --base master --full-timing   # in W, branch pushed first
git -C <C> merge --no-ff merge/harness-batch-1212         # only on gate exit 0; message ends with "Assisted with AI"
git push dev master refs/notes/gates                      # with the token helper
node tools/agent-merge.cjs finish <branch>                # in C, once per branch: the four inputs, mutant-repair-live-owner-1212, this one
node tools/harness/hold.ts off                            # in C, also when a step fails
```
The last full run on master 0b536f7ba (16:49 PHT, game running) had 1 FAIL, `tools/harness/machine-load.ts` (no samples written in a fixed 33 s); fixed on this branch. If master moved, merge it here first.
