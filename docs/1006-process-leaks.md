# 1006 Process leaks in test tooling (2026-12-12, branch bugfix/process-leaks-1212)

Harness-only. Nothing here changes the game or a shipped switch.

## What was found [verified unless marked]
1. `gate-check.ts` dry-run workers were stopped with `p.kill()`; no exit or signal handler.
2. `selftest-all.ts` exit/signal handlers released locks but did not kill the RUNNING check pids.
3. The selftest-all self-check started child runs untracked; a failing `ok()` exits and left them.
4. Nothing capped gate-check workers machine-wide (`jobs` workers per gate-check, several gate-checks).
5. `rewind-smoke.ts --self-check`: `execFileSync(tExe,..., {timeout})` kills only the selftest exe, its toys stay.
6. A `job-running` marker with a dead pid made `track.ts status` print `job: <id> pid N DEAD (stale marker)`; the backlog scripts' busy test (`job:` line other than `-`) waited forever (`25-desimsave-baseline.sh`, marker `modguard-g-ops` pid 36908).

**Platform fact (measured here, Node 24, Windows 11):** libuv puts every non-detached child in a kill-on-close job object of its parent node process. Killing a node process in any way (also `taskkill /F`, no handler) therefore takes all its descendants (node or native, job membership is inherited). So a hard kill of a node parent does not leak by itself; leaks come from parents that stay alive, from children started outside node (bash pipelines, `detached`), and from anything that escapes the job. Item 6 of the brief (own Job Object) is therefore already provided by Node; no native module needed. The reaper covers what escapes.

## What changed
- `tools/proctree.ts` (new): `killTree` (taskkill /T /F, sync), `track` + `guardExit` (kill every tracked tree on exit and on SIGINT/SIGTERM/SIGHUP/SIGBREAK, release locks), `killUnder(dir)` (processes whose exe/cmdline is under a temp build folder, path-scoped so other agents' processes are never touched).
- `gate-check.ts`: dry-run workers tracked, killed by tree on timeout, exit and signals; each worker holds a machine-wide heavy slot.
- `selftest-lock.ts`: `acquireHeavy` = counting semaphore `<main>/probe-out/selftest/heavy/slot-N`, `TS3_HEAVY_SLOTS` (default 4), dead-pid slots reclaimed, waiting costs one sleeping process polling once a second (notice every 5 min).
- `selftest-all.ts`: exit and signal handlers kill RUNNING trees; the self-check's child runs are tracked (killed on a failing `ok()`); the timeout kill uses the shared `killTree`.
- `rewind-smoke.ts`: `killUnder(tmp)` after a failed/timed-out toy selftest and in the final cleanup.
- `reap-watchers.ts`: `leakedTools` (roots whose parent is gone for > 2 min: node on `tools/**/*.ts ... --dry-run|--self-check`, `rewind-spike/rewind-toy`) killed by tree in `reap()`; `reap()` also removes a dead-pid `job-running` marker with a log line (`hold.ts dropStaleJob`, also used by `wait-job-end`).
- `track.ts status`: `job:` is `-` unless the marker's pid is alive; a dead marker prints on its own line `stale job:   <id> pid N DEAD ...`. A busy check that tests `job:` != `-` now agrees with `hold.ts runningJob`. The backlog script itself lives outside the repo: its busy loop must read that line (or call `hold.ts wait-job-end`).

Not changed, checked: other `.kill()` sites are leaf processes (profilers, toys, pin helpers); `apex-run.ts` already tree-kills; `queue.ts` dry-run spawns not found leaking; native build scripts (`build.cmd`) run under execFileSync timeouts: a node parent kill takes them (job). Open: builds are not counted in the heavy slots; selftest-all SLOW checks use their own slots.

## Tests and mutants
`proctree.ts --self-check` (child plus grandchild, timeout / exit / signal / hard kill + reaper fallback), `gate-check.ts --self-check` (cap n=2 peak, dead slot reclaimed, slots released, timed-out dry-run takes its grandchild), `reap-watchers.ts --self-check`, `hold.ts`, `track.ts`. Mutants run by hand (each self-check fails): slot removed, job marker logic inverted, track `job:` line, reaper parent test, reaper kill, reaper marker drop, proctree `tree`. Equivalent on Windows (libuv job): `p.kill()` instead of killTree, proctree exit/signal handler removed, `guardExit(releaseAll)` removed (dead-pid slots are reclaimed anyway).

## Static review
`killUnder` matches on path prefix of a mkdtemp folder only. `leakedTools` never matches chain.ts, queue.ts without `--dry-run`, game, or our own ancestors, and spares fresh orphans for 2 min. Slots: same stale/maxAge logic as the selftest lock (2 h). No household/Sim code touched.

## Pre-mortem
- A legitimate detached `queue.ts x --dry-run` whose shell exited: killed after 2 min; harmless (dry-run).
- Slot never freed by a hung but live holder: `maxAgeMs` 2 h reclaims; DRY_TIMEOUT 600 s bounds a worker.
- `TS3_HEAVY_SLOTS=1` + nested acquisition by one process deadlocks: workers acquire one slot each, not nested.
- `taskkill` missing (non-Windows): POSIX path uses SIGKILL of the pid only (no tree); the self-check's POSIX branch is untested here.
- `track.ts status` consumers that parsed `DEAD`: only its own self-check (updated).

## Follow-up 12-12 (backlog busy loops, lock priority)
- No generator in the repo writes the backlog `busy()` awk loops (hand/agent-written, outside the repo). They test `track.ts status` `job:` != `-`: with this branch's track.ts a dead marker prints `job: -` (+ `stale job:` line), so those loops already agree once this branch is merged (they run the main checkout's track.ts). `night-plan.ts` chains already use `hold.ts wait-job-end`. Armed scripts untouched.
- `TS3_SELFTEST_PRIORITY=1 node tools/selftest-all.ts`: per-check lock tickets sort ahead of normal ones (selftest-lock.ts `priority`, logged `PRIORITY ticket`), never preempt the holder. Self-check covers it.
- chain.ts lint FAIL fixed: gate-check.ts selftest fixture spawn lacked windowsHide.
