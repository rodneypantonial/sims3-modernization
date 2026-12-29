# Save file locks: unread clouded list (tests a to f written; two points open)

Branch bugfix/save-lock-retry-1229. No registry, PLAN, gate, EA or ts3fixes build yet.

## Proven (selftest.exe --clouded, Steam, green; full build.cmd / selftest-all NOT run on this head)
Block "lost-lots" in clouded-test.h TestClPend. Old code = 09f280733 with the same block (CLT_OLD).

| case | old | new |
|---|---|---|
| a held, save later clock | FAIL | pass |
| b held, same clock, quit, prune, later session | FAIL | pass |
| c older save, newer list present | FAIL | pass (c2, no own list: pass on both) |
| d damaged list | FAIL | pass after the ClParse fix below |
| e ClReread, also lot with objects | not applicable | pass |
| f1 no list yet, write fails | save goes through, said, page kept | same (see Open) |
| f2 .pending held | FAIL | pass |
| longest call, all files held | 16 ms (12 calls 109 ms) | 328 ms (12 calls 406 ms) |

Fixed: a list cut mid row parsed as a shorter valid list; ClParse now needs the closing newline.
Not detected: a list cut exactly at a line end (no row count in the header).

## Rule, as now in code (clouded.cpp)
- Any use list that does not open and parse (held, damaged, no memory): -3, g_clOwed, no list written or replaced, no re-cloud,
  nothing pruned until quit, no page scan.
- A save made meanwhile writes born.<save clock>.<list clock>.owed (empty). A load of that clock follows it when it is newer
  than born.<clock>.txt, takes rows beside what the player built (exact), and falls back to .pending.
- Carry op 32 = ClReread: one try, no wait; when the list parses, the world is opened again. -3 still owed, 0 nothing owed.
- Scan-only rows are now counted when there is no list at all (returns g_clSetN).

## Taken out of bda9b36cc (no test case needs them)
.kept copies; page .retry rescue + late-write thread; earlier .pending scan; .damaged copy and -4; prune's sticky
g_clKeepAll on an unreadable list. Kept: the held-wait window cap (10 x 25 ms per 10 s).

## Open
1. f1, not asserted: first list write fails (no list yet): the next load returns 0 although L2's page and header are on
   disk. The page is kept. Cause not looked at (test setup of ClStaleScan, or ClStaleSeen refusing it). A born
   non-paged lot has no page at all: it would stay empty (not tested).
2. b control: a page no list names (L1 gen 2) is not deleted by ClPruneRun in this setup, so "page still there" does not
   show the list is what kept it. Cause not looked at.
3. ClReread with a fallback (older clock) list and an unpaged row the player built over: row dropped [inferred, not tested].
4. Mutation lines not run. The newline rule has no mutant run.
5. CloudedBorn.cs NOT updated: drop the -4 line; -3 text: "The list of clouded lots could not be opened, so those lots show
   empty for now. Their saved contents are kept. Do not build on them until this save is loaded again." CbTask: while n == -3,
   call CloudedIc.Carry(32,0,0) every 2 s and at save start; on r != -3 run CiResWorld(r > 0), CbAdvKeysLoad(r), tell once.
6. Full build.cmd (Steam), EA (build-retail.cmd via C:\ts3wt\save-lock-retry-1229-build.ps1), ts3fixes; builds.json; PLAN.
7. Damaged list: that save never re-clouds again (by the rule).

## WIP after debacad65: points 1 and 2 written, selftest FAILS (4 checks, selftest.exe --clouded)
- Code: ClStaleLost (clouded-stale.inl). No list, or only later clocks have one, and a lot short of its page (same game and
  world, page clock and write time not after the save): -3, no list owed, nothing loaded, written over or pruned.
- Test b FAILS: at the new fresh-unnamed-page prune g_clKeepAll is 1 although quit() reset it, so the second load set it
  (or the first prune did). Who sets it is not found.
- Test f1 FAILS: k 0 load returns 0, not -3. Not diagnosed. Check first: the blocking directory born.*.pending.tmp is still
  there at the load, and ClPruneRun may bail inside ClStaleScan (ClNamedRows), so nothing is scanned. If so, RemoveDirectoryW
  before quit(), and consider the same bail in game (one unparsable born.* list stops the whole page scan).
- Points 3 (newline in v0.3.7 writers), 4 (cut at a line end), 5 (hold time: 297-344 ms, where it runs), 6 (builds) not done.
- Note: selftest prints are buffered; DBG lines cannot be matched to test cases without a marker of their own.

