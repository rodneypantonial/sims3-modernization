# Handoff: merge/harness-batch-1212 (2026-12-12, harness tooling only, no game run)

Base master 0b536f7ba. Merged 3-way: compile-timeout-repin-only-1212, pipeline-gaps2-1212, public-strip-repro-gif-1212, repin-fixes-variant-1212
(17ac416ee). One conflict: PLAN.md, both lines kept. New in the batch: mutant markers for proctree, publish-public, experimental; killPosix test on a
fake process table; missing-pin and `--only` cases in queue-wiring-selftest.ts. Stopped at the context cap: NO mutant run was started here.

## Left before landing
1. Read the self-check results not seen yet: `repin.ts --self-test`, `propagate.ts --self-test`, `chain.ts --self-test`, `selftest-all.ts --self-check`;
   then `selftest-all.ts --changed --base master`.
2. Mutants, one at a time, commit after each file (`node tools/harness/run-mutants.ts <file>`): proctree.ts (tools/), publish-public.ts (tools/),
   release/experimental.ts (tools/), cleanup.ts, reap-watchers.ts, gate-check.ts, queue-wiring-selftest.ts, repin.ts, queue.ts, selftest-all.ts (tools/).
   queue.ts: `--check "node tools/harness/queue.ts --self-check && node tools/harness/queue-wiring-selftest.ts --self-check"`.
   Valid records exist for history, input-exists, chain, propagate, run-mutants, test-audit (file content unchanged by the merge).
3. repin.ts `variantGap` has no mutant marker: add some (gap never found; refusal ignored in repinText). Known hole from the review: it compares only with
   the nearest plain package, so a nested variant (`<set>-s2-mrp`) loses the `-s2` premise without a word. Compare with every prefix that has tuning.
   Review data: 74 of 1864 integration queues are refused for integration-1212b; the 12 reasons read are all real variants.
4. docs/1015 N12 and docs/1010 do not describe the refusal yet; PLAN.md and fix-ledger.jsonl have no line for repin-fixes-variant-1212.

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
The last full run on master 0b536f7ba (16:49 PHT, game running) had 1 FAIL: `tools/harness/machine-load.ts`; not looked into. If master moved, merge it here first.
