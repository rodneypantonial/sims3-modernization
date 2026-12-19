# Handoff: agent-package-pin-1219 (2026-12-19)

Branch `bugfix/agent-package-pin-1219`, base `merge/rc1219d-prep-1219` @bc42f52eb, reviewed head f255df74c.
State: WIP. Not gated: no `selftest-all.ts`, no `gate-check.ts` on this head. No game start.

## Done

1. `pinWhy` (queue.ts) is anchored on `^Error: ` and exported; tested on the real stderr of an uncaught `agentRebuild` and on another uncaught error.
2. The refusal says "(refused before touching the game)". `harnessSetupError` accepts a pin refusal also after a launch (reload), so the row is VOID and the queue stops (`stopWhy`). Only `harnessSetupError` is tested. Open: a test case for `NEVER_RAN` in verdict.ts.
6. `vanillaRefusals` lists `agentPackage` (tested). `cycle.ts --restart` throws on a vanilla start with `TS3_AGENT_PIN` (no test yet).

## Open

3. night-plan.ts: confirmed by reading. `agentin` copies the agent into build/, queue.ts clears `TS3_AGENT_PIN` for a job without `agentPackage`, so cycle.ts rebuilds when `.built` is missing.
   Plan: queue.ts option `--agent-package <path>`, set on every non-vanilla job without its own `agentPackage` right after `const all = parseQueue(queueJson)`; night-plan.ts passes `$a` in `runq` and in the dry run. The smoke child must get it too.
4. Behaviour tests. The text matches in the builds.ts self-check stay until these replace them.
   - cycle.ts: run a copy of `tools/` in a temp root with stubs for `build-agent.ts`, `build-fixes.ts` and `nointro.ts`, `TS3_USER` and `TS3_BIN` in the temp folder, `TS3_EXE` a name that does not exist and an unused `--port`. Never run the real `--restart` in a self-check: it kills the game. Cases: pin kept without `.built`, build/ with other bytes refused, installed file differing from the pin refused.
   - queue.ts: the pin must reach the `cycle.ts --restart` child. Suggested: one helper for the three call sites that sets the pin from the job at the spawn.
   - Mutants that must die: installed-file check `if (false)`, another env name in cycle.ts, pin cleared after install, `pinWhy` returning nothing (the new test covers the last one).
5. PLAN.md, `docs/data/fix-ledger.jsonl`, static review and pre-mortem (AGENTS.md "Build lane quality gate").
7. An unpinned job after a pinned one keeps the pinned agent in build/. Queues that mix a pin with no pin: the 13 `clouded-sliced-pagein-p2gc-1207*` files, each with one unpinned job last. Other queues mix two different pins, which is fine.
   Plan: for a job without a pin, copy `AGENT_BAK` back when `agentSaved`; remove the file when build/ had none at the start. Check first whether the unpinned job relied on the pinned agent.
8. An unregistered pin only warns. Plan: refuse in `installAgent` and `preflight.ts` when the queue has `gateBranch` or is a release queue.

## Notes

- queue.ts `--self-check` fails on a machine with `TS3_LAUNCH=ea` (assert at "launch direct refuses"), not caused by this branch's change; run it with the edition variables unset.
- `bugfix/clouding-gap-rerun-1219` and `test/clouding-gap-forced-1219` contain f255df74c and need this follow-up. Repeat `git merge-tree --write-tree <branch> HEAD` on the final head.

Next: items 3, 4, 7, 8, then 5, then `node tools/selftest-all.ts` and `node tools/harness/gate-check.ts --base merge/rc1219d-prep-1219`.
