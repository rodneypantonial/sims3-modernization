# Handoff: agent-package-pin-1219 (2026-12-19)

Branch `bugfix/agent-package-pin-1219`, base `merge/rc1219d-prep-1219` @bc42f52eb, reviewed head f255df74c.
State: WIP. Not gated: no `selftest-all.ts`, no `gate-check.ts`. No game start.

## Done

1. `pinWhy` (queue.ts) is anchored on `^Error: ` and exported; tested on the real stderr of an uncaught `agentRebuild` and on another uncaught error.
2. The refusal says "(refused before touching the game)". `harnessSetupError` accepts a pin refusal also after a launch (reload), so the row is VOID and the queue stops (`stopWhy`). Only `harnessSetupError` is tested. The `NEVER_RAN` case is tested in verdict.ts.
6. `vanillaRefusals` lists `agentPackage` (tested). `cycle.ts --restart` throws on a vanilla start with `TS3_AGENT_PIN` (no test yet).

8. An unregistered pin refuses a gate or release queue (`isGateQueue` in builds.ts: `gateBranch`, or "release" in the file name), in `preflight.ts` and `installAgent`. Other queues still only warn. The v0.3.5 gate queues that name the agent `ts3agent.package` (release-onswitch-v035-rc1-ea, release-verify-v035-rc1-ea, save-matrix-v035-saves-1214, v035-final3-smoke-1214-ea and others) refuse now and need a registered name before a rerun.
9. queue.ts `--self-check` no longer depends on `TS3_LAUNCH` (`launchRefusals`).

3. `queue.ts --agent-package <path>` pins every job without its own `agentPackage` (`pinJobs` in the new `tools/harness/agent-pin.ts`, skipped in vanilla mode, exit 2 on a missing file or another file name). Passed to the smoke child, agent sha in `smokeKey`. night-plan.ts passes it in `runq`, the chain dry run and the plan check, only when the worktree's queue.ts knows the option (`agentopt`), so older branches still run. Consequence: in a queue with `gateBranch` the chain's agent is now one of the pins `queueGate` checks at the start (a dry run skips that check).
7. `agentSlot` in `tools/harness/agent-pin.ts` (install, release): an unpinned job after a pinned one gets the agent from before the pin back, with or without `--agent-package`; also at the queue end. Tested in its self-check, the queue.ts wiring as text.

## Open (designed, no code yet)

Next: item 7, then item 4, then the four mutants. Add to `tools/harness/agent-pin.ts` and its `--self-check`. Build hints:

- Give `agentSlot` the whole body of `installAgent` (missing file, `agentDbProblem` with strict, copy, read-back), so the refusal of an unregistered pin can be tested without queue.ts.
- `release()` belongs in an else branch at the `installAgent` call in the job start, not in a dry run.
- Leave `TS3_AGENT_PIN` set after `start()`: other children may restart the same job's game.
- With `restartPinned`, the mutant "pin cleared right after install" has to clear it between the set and `start()`.
- A copy of the `.ts` files alone may be enough for the temp root (not tried). `cycle.ts` also needs empty `mods/ts3agent/src` and `mods/ts3fixes/src`.

- `agentSlot(build, bak)` (item 7): `install(src)` backs up build/ at every change from unpinned to pinned (or notes that there was no file), copies, reads back. `release()` copies the backup back or deletes the file. queue.ts calls `release()` for a job without `agentPackage` and at the queue end (replaces `agentSaved` near the end of the file). Backing up per change, not once, keeps the package and its `.built` in step after an unpinned rebuild. The last job of the 13 mixed files (`p2gc-bp10-1207`) is a 10 min natural-play profile with no agent feature, so it does not need the pinned agent.
- `restartPinned(pinFile, start)` (item 4): sets `TS3_AGENT_PIN` to the sha256 of the file ('' = no pin, 'missing' = no file), then calls `start()`. In queue.ts one `restartCycle(j, logFile, deadline)` uses it for the three `cycle.ts --restart` calls (grep `'--restart'`). Then drop the env lines in `installAgent` and at the job start, and the four text matches in the builds.ts self-check.
- Behaviour tests (item 4): copy `tools/` without `harness/queues` (about 34 MB) to a temp root, stub `build-agent.ts`, `build-fixes.ts`, `nointro.ts`; `TS3_USER`, `TS3_BIN` in the temp root, `TS3_EXE` a name that does not exist. Use a small local HTTP server on a free port as `--port`: `cycle.ts` retries a refused connection for 10 s, and the server cannot reach a real probe. Start cycle.ts with async `execFile`, `spawnSync` would block the server. Never run the real `--restart`. Cases: pin kept without `.built`; build/ with other bytes refused; installed file differs (let the `build-fixes.ts` stub overwrite build/ts3agent.package, the copy read-back hides every other way); pin plus `TS3_VANILLA=1` refused.
- Mutants to run in a scratch copy, none run yet: installed-file check `if (false)`, another env name in cycle.ts, pin cleared after install, `pinWhy` returning nothing.

## For the agent after that

Item 5: PLAN.md, `docs/data/fix-ledger.jsonl`, static review, pre-mortem. Then `node tools/selftest-all.ts` and `node tools/harness/gate-check.ts --base merge/rc1219d-prep-1219`.
`bugfix/clouding-gap-rerun-1219` and `test/clouding-gap-forced-1219` contain f255df74c and need this follow-up. Repeat `git merge-tree --write-tree <branch> HEAD` on the final head.
