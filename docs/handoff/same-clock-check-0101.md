# Handoff: two Steam native selftest asserts on a loaded PC (2027-01-02)

## 1. clouded-test.h CreateFileW error 32 in TestClSource `put` (fixed)
- Cause (verified): the test rewrites a page while a page-copy job it queued (ClPageInPrep, ClPageOrCopy, ClCopyPost)
  still reads it. Probe: `Sleep(300)` in ClReadAll before CloseHandle, copy-pool threads only: same assert, error 32,
  holder list empty, self pid. With `WAIT_WHILE(g_clCopyPending, 1)` in `put` the same probe build passes this test.
- Not a handle leak: ClReadAll closes on every path. Not two runs colliding: each process has its own TMP (e54b7c72cd).

## 2. tailunlock-test.h `tuRetakeMaxUs < 1000000` (not fixed)
- TuClose waits for whoever holds +0x918; the max is wall time, so a preempted holder or worker counts (inferred).
- A bound beyond 2 s is covered by the p5bWatchdog assert and the 5 s HANG check; only this line sees a 1-2 s stall.
- Tried and dropped: `tuRetakeUs - retake0 - tuRetakeMaxUs < 1000000` (one outlier left out). It failed once in a probe
  build on the loaded PC, so the sum over ~260 windows is not a safe bound without measured numbers.
- Next: printf sum, max and tuWins before line 261, run idle and loaded, then choose. Mutant to keep it honest:
  `Sleep(10)` in TuClose before `const LONG us`.

## Not done
- No full Steam or EA native selftest run on the committed state.
- Seen under load, not looked at: p5c-test.h:419 `k.hgAdmit[10] > hgA10` (once).
- Logs: C:\ts3wt\scc-run (probe32*.log, ret*.log).
