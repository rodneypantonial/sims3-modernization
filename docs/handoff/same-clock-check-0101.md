# Handoff: bugfix/same-clock-check-0101 (base 033e624f3c) - test-only, repeat proof still open

Cause [verified]: timed test holds. On a saturated machine eight nominal 25 ms HeldWait sleeps took 1125 ms and a 60 ms helper
thread had still not run, so "new1" (TestClHeld) failed. Line 1121 is the same shape [inferred]. No product fault seen.

Done: flakediag.h releases a hold from the product's Nth Sleep; used for new1, line 1121, the locked manifest load, the two
"busy mark at save time" holds and the SwRename held file. "40 waits" and "hold" bound the ms the product asked to sleep, plus
a 30 s wall ceiling (a deadlock never returns either way; no watchdog exists). The 200 ms FlushWait helper stays: the product
joins that thread, no race.

Line 446 (load, .pending newer than the loaded .nhd: the .txt must count): seen once, only on the WIP of 033e624f3c that chose
lists by a .mark hash (removed since); the next run passed, cause not explained [verified from 6288d5f584's handoff]. It guards
against taking an unsaved save's list, so a real failure would be a product fault. It now prints load, lot and pend on failure.

Review of 033e624f3c: no race found [inferred, by reading]. Lists are written by the sim thread only; CoBeforeRewrite / CoDrain
run before ClKeepPrev (late path: ClWriteAll calls CoBeforeRewrite). ClKeepPrev has no HeldWait retry: a momentary hold makes it
return false, which leaves the list and keeps the new one .pending (safe side).

Not done:
- Repeat proof (head >= 40, base 20, count per assert): memory load was 97.8%, over the 90% limit. Runner:
  `node C:\ts3wt\scc-run\loop.mjs <exe> <label> <runs> <parallel>` (<= 2). Base exe: build C:\ts3wt\scc-base\native (sources of 01f997d385).
- build.cmd (asi + tools). selftest-only.cmd (full selftest.exe) was run after the last edit: see the commit message.
- ".prev alone counts" cover.
- C:\ts3wt\scc-run and C:\ts3wt\scc-base are kept for the loop; no reparse points in them on 2027-01-01. Remove afterwards.

## State 01-01, after d00fc956bc (context limit, agent stopped)
- `selftest.exe --clouded` (out-scc, built 20:23): 1 run, exit 0, 0 failed. One run does not rule out a flaky hold.
- Full `selftest-only.cmd` stops at `selftest.cpp:450` (`g_async.state != A_RUNNING && JobFor(kH1)->state != J_DONE && c.g0wJobsHeld >= 1`), before the clouded tests. Cause not checked; not shown to be unrelated.
- Not done: `node tools/selftest-all.ts` 0 FAIL, more `--clouded` runs, push.
- Next: rerun the full selftest on an idle machine; if line 450 repeats, run it on master to compare.

## 01-01 later: deterministic selftest holds (agent stopped at context limit)
- selftest.cpp:450 = test timing [read]: the 250 ms watchdog (G0wHolds) releases the held job when the test thread is preempted. Fix: `g_g0wMaxHoldUs` (60 s in TestLocoWindow, real value in case 5).
- jobyield-test.h:41 = test timing [read]: the 60 ms job ended before the check. Fix: `g_icGate` hold for steps 1-2. Same shape still open in steps 3, 6, 7 (collect / drop waits, 300 ms jobs).
- p5c-test.h:409 = wall-time comparison of two consecutive 120-job blocks [read]: load drift or preemption between s0 and the acquire return moves share / mean waits; no product race seen [inferred]. Unchanged. The guarded behaviour is also asserted without time (inJ[1][C_WR]==0, inJ[2][C_WR]>0). Idea: alternate phases job by job.
- clouded-test.h put(): failure now prints operation, path, GetLastError, holders. No retry (class unknown).
- Full selftest-only.cmd with Sleep(400) before line 450 and Sleep(200) before jobyield-test.h:41: past JobYield and the H2 lines, then `unhandled exception C0000005 at 00000001` after the P-GS route phases line (C:\ts3wt\scc-run\full1.log, exe+map in out-scc). NOT triaged; load 100%.
- C0000005 triaged 01-01 [verified]: test fault of 567d8c817d. `#define Sleep FdSleep` was __cdecl; syncphases-test.h machine code calls `&Sleep` as stdcall. Fixed (WINAPI). Then 2 full runs: 1 ok, 1 stopped later at watchpt-test.h:17 (`g_wpHits[s] == h0 + 1`), cause not checked.
- Mutant (watchdog releases the held job at once): fails at selftest.cpp:450, killed (mut1.log). ts3native.cpp restored.
- Not done: JobYield and clouded put() mutants, clean full run, triage of the C0000005, selftest-all.

## 01-01 third pass (stopped at context cap; WIP, compile only)
- Watchpoint miss (watchpt-test.h:17): not reproduced, 216 basic + own + lot iterations of `selftest.exe --watchpt N` without a miss. Failure now prints hits, eip, threads set / failed. Candidate [inferred, read]: `WpApply` waits 5000 ms for its helper thread, then returns with the caller's DR possibly unset (set = 0 in the print). That would be a product limit under load, not test timing; not shown.
- JobYield: jobs held by `g_icGate` (new `g_icGateH` for step 7); collect / drop / disc waits open it from the product's own `WaitForMultipleObjects` (`FdGateOnWait`, flakediag.h). Compiles; NOT run, mutants NOT run. Mutant for :41: watchdoglockskip answers 0 while a job holds +0x918. Mutant for waits: drop the `SwNote` count in `WaitJobDone`.
- H2 threaded window test: `g_g0wMaxHoldUs` 60 s there, restored after; case 5 keeps 250 ms. Compiles; NOT run, mutant NOT run (drop the `G0wDrop` in `WaitJobDone` must fail).
- Open: p5c-test.h:409, clouded put() (no change), 5 full EA runs, Steam tables (`selftest-only.cmd` takes only an out folder: check how build.cmd selects `ts3addr-retail167.h` and compile selftest.cpp with the same define), selftest-all.

## 01-01 fourth pass
- Editions: `selftest-only.cmd <out>` = Steam 1.67; `selftest-only.cmd <out> /DTS3A_TABLE` = EA 1.69. Earlier "full runs" above were Steam.
- EA full runs: 2 of 2 passed (before the DiscRemove fix). P5c share / mean waits were "not judged, CPU starved" (cpu/wall 0.50 / 0.58).
- Mutants killed (EA): wouldlock (jobyield-test.h:42), SwNote only when no wait (jobyield-test.h:77), G0wDrop in WaitJobDone removed (selftest.cpp:468), WpApply wait 0 ms (watchpt-test.h:14), P5c phase 2 not free (p5c-test.h:384, the untimed assert).
- WpApply: after 5 s it returned 0 without a word; the helper may still set the registers later. Arm line printed 0, trap set / refresh / disarm said nothing. Debug features only (all off in the shipped ini). Now logs. The one watchpoint miss coming from this path: [inferred].
- DiscRemove deferred assert (selftest.cpp, design D case 11): cause [verified] by a forced 100 ms stall (fails); held by g_icGate it passes with the same stall (full EA run).
- Proof (5 EA + 2 Steam in a row): `bash C:/ts3wt/scc-run/proof.sh > C:/ts3wt/scc-run/proof.out`; results in proof.out, logs proof-*.log. Started at this commit; read proof.out before claiming it. Not done: selftest-all.
- Proof so far, head 8de0c82580: ea1 ok; ea2 FAIL selftest.cpp:719 `k.g0wHoldMaxUs < 250000`; ea3 FAIL gcmark-test.h:576 `g_tAvCount == 3`. Neither triaged (:719 may be the same preempted-thread shape, or the 60 s `g_g0wMaxHoldUs` change of f41010e118: check first). ea4, ea5, st1, st2 were still running: read proof.out. The proof restarts from zero after a fix.

## 01-01 triage of the proof failures (latest)
- All three were test faults, no product race (50f44df077). EA full run with a forced 300 ms stall in TpPass: selftest ok, g0wHoldMaxUs 328752 us. gcmark probe, watch set right after G5Init: 54 of 100 missed (all faults counted) before, 0 of 100 after. treedrop: by reading (128-dword scan over an 8-dword array), not reproduced.
- Mutants (C:\ts3wt\scc-run\mut3.mjs): release 150 ms after pass end, avPending raised before the count, TdCallers accepting any value. All three killed (h2late at selftest.cpp:469, not at the H2 release assert; gcorder at g_tAvCount == 3; tdany at treedrop-test.h:166, Steam only: the block does not run in EA builds).
- Proof NOT run: `bash C:/ts3wt/scc-run/proof.sh > C:/ts3wt/scc-run/proof.out` (5 EA + 2 Steam) on a quiet PC. Steam full run on 50f44df077: selftest ok. Not done: selftest-all.
