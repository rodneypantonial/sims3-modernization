# Save file locks: retry + unread clouded list (WIP, compiles for Steam, selftest RED, EA not built)

Branch bugfix/save-lock-retry-1229. No registry, PLAN or gate yet.

## State
- ad863f78d plus the g_clOwed move compiled; selftest rc 0 on rerun (first run: timing assert p5b-test.h:466, flake).
- The WIP commit after it compiles (build.cmd, Steam) but selftest fails at clouded-offload-test.h (prunes == 1,
  pruneDeleted == 2). Likely cause [inferred]: the new sticky g_clKeepAll (set by any failed list read or prune scan) is
  left set by an earlier test. Reset g_clKeepAll in the tests that provoke it, or in that test's setup.
- NO new tests written yet for anything below. Nothing is proven.

## Done in code (untested)
- Unreadable list: -3, no list written, g_clKeepAll (nothing pruned until quit). Damaged list: -4, copy
  <list>.damaged, saves go on, notice (CloudedBorn.cs). Existing asserts expecting -2 for damaged may need -4.
- ClKeepOlder: a list that drops a row of the same clock's list keeps it as born.<clock>.<mtime>.kept (counted by the
  prune); a load whose .nhd is older than born.<clock>.txt reads the newest .kept not after the save.
- 3a: list write fails: .retry mark per paged row (load proves the page with no list at all) + thread repeats the write.
  !any path returns g_clSetN instead of 0 when there is no ledger.
- 3b: a load also takes an earlier born.<t>.pending (not newer than the .nhd).
- kHeldWindowTries 40 -> 10 (250 ms per 10 s). TestClHeld's "< 2500" and the 60 ms holds must be rechecked.

## Next
1. Fix the red selftest, commit. Build EA: build-retail.cmd with C:\ts3wt\save-lock-retry-1229-build.ps1.
2. Tests in clouded-test.h TestClPend (lambdas manifest/save/age/lots/rows are there; block dir = write fails; stale tests
   near line 470 and 884 show how to make real pages): held at load (short, whole session, several saves, older list
   present or not), same clock save then quit + prune keeps list and pages, fewer lots keeps .kept and the old save loads
   it, prune deletes nothing after an unreadable list, -3/-4 notice reaches the player (managed: check StyledNotification
   at world load as SgStaleTell uses it), 3a, 3b. Each must fail without its fix (mutant comments in place; also run
   against 09f280733 behaviour). Measure the longest hold with GetTickCount around save and load with all files held;
   ClStaleScan's own 250 ms wait adds to it.
3. 20 selftest runs, 10 under CPU load; selftest-all; docs note; PLAN; builds.json. ts3fixes (managed) not built.
4. Check v0.3.7 and preview dev 1f53c0881c for the same -2 path and 0-lot write (git show).

Build helpers: C:\ts3wt\save-lock-retry-1229-build.ps1 <cmd> <out>, -run.ps1 <exe>; logs in save-lock-retry-1229-out\.
No runs of mine are alive.

## Alienware read of ad863f78d (claims NOT checked here; all OPEN, no tests)
Their reading: the main case and the same-clock case are covered. Close before merge, check each claim first, each with
a test that fails without the fix. Line numbers are theirs.
1. Older save loaded while newer lists exist: ClUse (~483) takes an earlier list only if it is the newest. After a save
   under -3 (no list of its own) its load can get -2, not owed, and the next save writes 0 lots. Fix idea: a sidecar
   marker under the new save's clock naming the owed list. Test with a newer list present.
2. Damaged list or failed allocation in the read: -2, then a 0-lot list. Never write a 0-lot list after ANY failed open.
   bda9b36cc: damaged returns -4 with a copy, but saves still write. Allocation failure: not looked at.
3. No second read in the session: lots stay empty until the next load after a 1 s lock. Read again shortly after the
   load and before the first save (off the main thread or per tick), then page the lots in.
4. Player builds on such an empty lot: a later page-in may put the old page beside the new objects [inferred]. The
   notice says not to build there; the page-in keeps both sources and never overwrites the player's work.
5. List readable again at the page scan: a same-clock save deletes page and copy in that same save (~3198, ~998-1010),
   not at quit. If still held, g_clKeepAll only lasts for the process: a LATER session's save can delete the page. The
   prune test must cover a later session (probably needs a .keep mark on disk, not the flag).
