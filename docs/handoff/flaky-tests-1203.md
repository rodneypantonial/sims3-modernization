# Handoff: flaky tests (2026-12-03)

Branch `bugfix/flaky-tests-1203` (pushed to `dev`, not merged to master yet). Rule: fix the root cause, else split (CI limits), else disable with a comment.

## Done on the branch (proven, ready to ff to master)
| Flake | Cause | Rung | Evidence |
|---|---|---|---|
| `tools/harness/vanilla.ts --self-check` (5 fails in selftest-all logs 11-21..11-28) | `install()` read the live `probe-out/queue/job-running`, so the check failed whenever a game job ran | fix: `Spec.queueDir`, self-check uses a temp dir | `TS3_QUEUE_DIR=<dir with job-running>`: master FAIL, branch PASS |
| `deadrefs` TIMEOUT 180 s (1x), `rewind-smoke` build spawn ETIMEDOUT 200 s (1x) | heavy cl/csc checks overlapped in the 4-wide pool, both runs had a game job on the machine | split: the TIMEOUT_S checks run one at a time in their own lane beside 3 light workers; rewind-smoke spawn limit 200 -> 280 s | full selftest-all on the branch: 422 PASS, 0 FAIL, 112 s (was 122-175 s) |

## Not done: P5b (`native/ts3native/p5b-test.h`, line ~434 on master)
- Failure: `k.p5bGateAcq[0] > g12a0 && k.p5bGateAcq[1] > g0a0 && k.p5bGateMiss > miss0` (release gate 1203b and one older log). The earlier `TIMING_ASSERT`s imply the two `p5bGateAcq` parts held, so `p5bGateMiss` stayed 0: gate-0 misses are counted only when the miss acquire runs while the window (`g_p5bWin`) is open. The `kFirst` forcing only makes sure a class starts in a body, not in an open window. On an idle machine only 2-5 misses are given back per run.
- Candidate fix (committed on the branch, NOT proven): in phase 2, with a window open, a gate class whose counter has not moved yet goes first (act 25 / 22 / 16).
- Repro so far: master 0 fails in 12 runs, branch 0 fails in 12 runs (P5b alone, pinned to one core with 2 burners on that core). The line-434 failure has not been reproduced yet, so there is no before/after count.
- Repro build (local only, do not commit): in `selftest.cpp` main, replace the `TestP5b();` call with a block that, when `P5B_LOOP` is set, calls `SetProcessAffinityMask` from `P5B_MASK` (hex) and runs `TestP5b()` once, then returns. One run per process, because counters are cumulative and a second in-process run fails `livelocks == 40`. Compile only selftest.exe (vcvars32 + the `cl` line for selftest.exe from build.cmd). The driver script runs one per process and logs `gate-0 misses given back N`.
- Next step: find a load that drives misses to 0 (sim thread starved: pin sim and worker to one core with more burners, or `SetThreadPriority` lower for the sim), count master vs branch failures, then rung 1 (keep the fix) or rung 3 (`TIMING_ASSERT` with a comment naming the cause, the date and the re-enable condition).

## New flake found under load (not fixed)
- `p5c-test.h:391` `TIMING_ASSERT("P5c HoldKeyed=2 site 10 admitted", k.hgAdmit[10] > hgA10)`: 3 of 24 pinned runs (1 master, 2 branch). Local runs use a plain assert, CI skips it. Same kind of cause as P5b (an admitted acquire must land in an open window). Use the same ladder.
- Running several selftest.exe at once also fails `WgDiffAndDump(...) && GetFileAttributesW(path)` (shared dump path), plus `rwait-test.h:109 k.rwTimeouts > 0` and the `SrRetry` assert under 16+ threads of load. Low priority: selftest-all and build.cmd run one selftest.exe.

## Not flakes (real bugs, owned by the release agent / branch owners)
- CI run 47025720511 (PR #830): `yieldrefuse.cpp(103)` C2220 under `/DTS3A_TABLE`, `chain.ts --self-test` on Linux. Both fixed in master 346809c7a.
- Branch CI fails (post/*, fix/*): `proven-fixes`, `fix-repro-check` (switch missing from the set / PatchHandlers names), `swap-stack-audit` repo gate, `interaction-sweep-report` (repros.json order), `realism`, `ts3addr-check` + `interpdepth.h` C2737. All deterministic, all pass on master.
- `chrome.ts` ECONNREFUSED (11-22): already fixed by 240de422d (OS-chosen free port). 0 of 20 fails under load.
- `rewind-smoke` "differs: esp" in caseCatch no-gap (1x, 11-27, a contributor worktree with a game job running): not reproduced; watch for it.
