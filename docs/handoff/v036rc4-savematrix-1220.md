# v0.3.6 rc4b save matrix: handoff (2026-12-20)

Branch `test/v036rc4-savematrix-1220` from d928468ec0. Only this note exists: no queue, no selftest, no gate, nothing armed.

## What is needed
- Save matrix: yes. docs/RELEASE.md asks for it when save code changed. Since v0.3.5, `SaveStackHooks.cs` (+614 lines), `SaveStackMapCore.cs` (+338) and `SaveStackDump.cs` are new, and `SavedStacks.cs` changed. docs/1016 says the matrix must answer two open points.
- No matrix job was found in the rc3 Steam result pages or the rc4b Steam queue. rc1 and rc2 Steam results: no result page found, queues not opened. The v0.3.5 matrix (save-matrix-csfix-1214-steam, three worlds, PASS, about 11 min each) ran on older save code. It does not count for rc4b.
- Soak: RELEASE.md names a 45 min Bridgeport soak in its v0.1.5 section. Memory rule `stress-over-soaks-memory` (Rodney 2026-10-26) prefers stress tests over memory soaks. No soak job was found for v0.3.5 or v0.3.6, by name search only. Ask Rodney before adding one.

## Build the queue
1. Model: `tools/harness/queues/save-matrix-v035-saves-1214.json` (EA edition, three worlds: BP, SV, IP Spring baselines, `run.matrix=[]`, `saveMatrix.fixes=shipped`). New file: `tools/harness/queues/v036rc4-savematrix-1220.json`.
2. Copy the top-level pins, the job pins and the version read-back with its regexCases from `tools/harness/queues/v036-steam-v036rc4b-1219.json`: edition steam, gateBranch `test/v036rc4-savematrix-1220`, agent, asi, ini and package `*.v036rc4b-steam167`. Remove the EA release line. Re-check `minCounters` against the rc4b smoke job.
3. The rc4b smoke job failed on a forbidden `kBuffGridTick`/`kBuffGridReuse` settings line. The switches are ON in rc4b. `bugfix/v036-rc4-smoke-rule-1220` is at work on that rule: do not copy the old rule.
4. Shortest sound set: all three worlds, about 35 min on Steam by the v0.3.5 times.

## Check, gate, arm (run in this worktree, in this order)
1. `node tools/selftest-all.ts` (incremental)
2. Commit the queue, then `node tools/harness/gate-check.ts` at the tip. If another agent holds the gate lock, wait with a background waiter. No commit afterwards.
3. `node tools/harness/queue.ts tools/harness/queues/v036rc4-savematrix-1220.json --dry-run`
4. Read `node tools/harness/chain.ts status` for mfk-two-groups-1219, v036rc4-smoke-1220 and cl-night-lp-1219. List who waits for whom. The new name must not be an ancestor of the chain it waits for.
5. `TS3_PROPAGATE=0 node tools/harness/chain.ts start v036rc4-savematrix-1220 --after mfk-two-groups-1219 tools/harness/queues/v036rc4-savematrix-1220.json`
   Use `--after v036rc4-smoke-1220` instead if that chain is armed.
6. cl-night-lp-1219 must come after this chain. How to do that without `chain.ts stop` is open.
