# native-stale-review-1229 handoff (from 8cb94ce3cb)

All eight findings are fixed: 1 `b3c878a067`, 2 `aafaad7b08`, 3 `e05c62a6d6`, 7 `22ee7b5e35` + `55680ff9d2`, 8 `22ee7b5e35` + `55680ff9d2`, 4, 5, 6 `45587c2864`. Finding 6 was not fixed on the sliced branch.

Offline tests in `clouded-test.h`: 1 to 8. Behaviour mutants of 1 (line 596) and 2 (line 1870) fail the selftest; the new 3-8 tests were not run against reverted code. `native/ts3native/build.cmd out`, then `out\selftest.exe --clouded` PASS.

Behaviour to know:
- A busy `.older` mark answers the page-in with -8 (asked again). A lasting denial counts as no mark after 30 s (`ClBusy`).
- A save check that found records missing no longer stands for the next save, so the accepted save also gets the backstop copy (second safety copy).

Left: join with the other four save branches, then selftest-all, gate, builds.json. Game run needed: clouding correctness queue (save, load of an older list, recskip short save).

Overlap with `bugfix/native-save-review-1229`: both edit `clouded-test.h`. `bugfix/native-sliced-review-1229` edits `clouded.cpp` and `clouded-test.h` in other hunks.

## Second review round (2026-12-29)

Done, built with `build.cmd out`, full native selftest PASS on the first run (no rerun), `clouded: PASS`:

- Denial clock restarts on every `.retry` / `.older` read (`ClMarkErr`).
- Mark unreadable for good = taken as there. `.older`: page loads filtered, damaged mark stays. `.retry`: page kept and told (existing "may be missing" notice), never restored, older row loads filtered. ERROR logged. The lot is not held.
- Stale log no longer says "page kept, not restored" when the row took an older page (log text only, no test).
- Safety copy once per save and missing set (`RkCopyHolds`); existing copies never deleted.

Left:

- Finding 5: not done. The new tests, and the earlier tests for findings 3 to 8, were not run against reverted code (incl. hold moved before refill / paged, -8 on a busy `.older`, `g_rkSkipped` reset; those three have no dedicated assert that was checked).
- Join with the other branches, selftest-all, gate, builds.json. Game run: clouding correctness queue (save, load of an older list, recskip short save).
- Expected conflicts: `clouded-test.h` (both other review branches), `clouded.cpp` (one stub line `RkCopied`), `savewrite.cpp` (two lines, forward decl and `RkCopied()` call).
