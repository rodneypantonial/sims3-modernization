# lot-copy-minors-1228 handoff

Base a7ec2c625, branch bugfix/lot-copy-minors-1228. Two review findings, both confirmed in code.

1. A newest page locked past the 250 ms load budget (or ACCESS_DENIED, read as damaged) let the older page load, and the next save lost the retry mark. Fix: `ClStaleHold` (that lot only, 30 s ceiling), `ClStaleCarry` (mark follows saves), `ClLocked` includes ERROR_ACCESS_DENIED.
2. Lost older page: t0 = 0 put ids of older lots on the skip list. Fix: `ClPageOrCopyTime`.

State 2026-12-29: `build.cmd` and native selftest (with `--clouded`) pass. The line-602 assert was a test error: that load lists L2 and restores L1, so 2 rows, not 1.
Open: mutant run for the `// mutant:` lines, selftest-all, gate-check, build registration.
Not covered: no player notification beyond the log line; a lot saved while loaded from the older page keeps the newer one only for hand repair.

