# lot-copy-minors-1228 handoff

Base a7ec2c625, branch bugfix/lot-copy-minors-1228. Two review findings, both confirmed in code.

1. A newest page locked past the 250 ms load budget (or ACCESS_DENIED, read as damaged) let the older page load, and the next save lost the retry mark. Fix: `ClStaleHold` (that lot only, 30 s ceiling), `ClStaleCarry` (mark follows saves), `ClLocked` includes ERROR_ACCESS_DENIED.
2. Lost older page: t0 = 0 put ids of older lots on the skip list. Fix: `ClPageOrCopyTime`.

State: code, selftests and `// mutant:` lines written. Open: build, `selftest.exe --clouded`, full native selftest, mutant run, two commits.
Not covered: no player notification beyond the log line; a lot saved while loaded from the older page keeps the newer one only for hand repair.

## Stopped 2026-12-29 (context cap), WIP commit
- `build.cmd` exit 1 and `selftest.exe --clouded` exit 127, same assert: `native/ts3native/clouded-test.h:602`, `ClOpenImpl() == 1 && ClStaleOf(L1) == 1` (finding 1: load of the save written while the page was locked, after `ClStaleCarry` and unlock).
- The asserts before it passed. Not yet decided whether the code (`ClStaleCarry` or open in `clouded-stale.inl`) or the test setup (`age`/`lots` times) is wrong.
- Not run: full native selftest, `selftest-all.ts`, mutants, gate-check, build registration. The asserts after line 602 have never run.
- One commit so far, not two; split or keep at fix time.
