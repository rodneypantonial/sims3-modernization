# Save file locks: retry + unread clouded list (WIP, NOT built, NOT run)

Branch bugfix/save-lock-retry-1229 from 6b0dbd0eb. No build, selftest, registry, PLAN or gate yet.

## Step 1, by reading (not measured)
- Born manifest read fails at load (before this commit): ClOpenImpl returns -2, set empty. SgStaleTell warns "may be
  missing" per page (only if the .nhd time is known). No full copy. Page files and the old list are kept. The next save
  writes a 0-lot list (ClManifestPrepare, ledger line); its load is exact, so the lots stay empty with no message.
  Permanent unless an older save is loaded. The 8 x 25 ms retry does not change this for a lock over 200 ms.
- Manifest write fails twice (trip): no list for that save; the load falls back to an older list (inexact) and the stale
  scan restores newer proven pages; player warned (CloudedSaveManifest.cs). Hole, NOT fixed: no list at all yet for the
  world. Then lo=0 in ClStaleScan, pages are never "proven", nothing is restored (no ledger line: load returns 0).
- .pending unreadable AND not renamable at load: a later save's load ignores that .pending (other clock). NOT fixed.
- ClOpen (page package) fails: ClOpenFail gives -8, then -6; row and page stay. No loss.
- Save guard repair: rc -2 / -8 are retried (RepairRetry). Page-in -8: the row stays, asked again. No loss found.

## Fix in this commit
- g_clOwed: list not readable at load (any error but ERROR_READ_FAULT) gives -3, a notice, no list write until the next
  world load, .pending not dropped, re-cloud begin answers -2. A later save's load falls back to the kept list.
  Damaged (parse failure) lists behave as before.
- Held retry capped: 40 waits of 25 ms per 10 s window, all calls together (about 1 s, up to 1.25 s with timer
  granularity; a save or load over 10 s can get a second window). Before: unbounded (per older/keep write).
- Tests: TestClPend (-3, same and later clock), TestClHeld (total cap). Mutant comments added, not run.

## Next
1. build.cmd (Steam, EA) + build-retail if used; ts3fixes build; fix compile errors. SgNotice is in CloudedBorn.cs
   CbWorldLoaded right after SgStaleTell.
2. Selftest with own TMP/TEMP. Show failure without the fix: remove `if (g_clOwed) return g_clPend = 0;`, set
   kHeldWindowTries to 100000, and for TestClHeld's retry asserts make HeldWait return false.
   Check other tests that rely on held files succeeding after the 40-wait window is used up.
3. Forced holds from a second process (C:\ts3wt\save-selftest-flake-1229-hold.py).
4. 20 runs, 10 under load (loop .cjs, waitfor.ts); selftest-all; docs/1074 or 370 note; PLAN; builds.json.
5. Old loop at hand-over: 2 runs done, both code 0 (C:\ts3wt\save-selftest-flake-1229-runs\plain\results.txt).
6. v0.3.7 and preview dev 1f53c0881c: check by git show whether ClOpenImpl has the same -2 path and ClManifestPrepare
   the 0-lot write.
