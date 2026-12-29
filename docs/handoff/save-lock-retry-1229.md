# Save file locks: unread clouded list (small fix, tests a to f NOT written)

Branch bugfix/save-lock-retry-1229. No registry, PLAN, gate, EA or ts3fixes build yet. Nothing below is proven by a new test.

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
1. Selftest GREEN (build.cmd Steam rc 0, one run) on this code; leftover state reset by TestDropOwed and in clouded-offload-test.h.
2. Tests a to f in clouded-test.h TestClPend (lambdas manifest/save/lots/rows), each also run against 09f280733:
   held during load + later save (the old loop covers it), same clock + quit + prune + later session, older save with newer
   list present, damaged (-3, never 0 rows), ClReread after a hold (and lot with objects: CL_FOREIGN), list write fails with
   no list yet, .pending unreadable and unrenamable. Measure longest hold with GetTickCount64, all files held.
3. CloudedBorn.cs NOT updated: drop the -4 line; -3 text: "The list of clouded lots could not be opened, so those lots show
   empty for now. Their saved contents are kept. Do not build on them until this save is loaded again." CbTask: while n == -3,
   call CloudedIc.Carry(32,0,0) every 2 s and at save start; on r != -3 run CiResWorld(r > 0), CbAdvKeysLoad(r), tell once.
4. Build Steam and EA (build-retail.cmd via C:\ts3wt\save-lock-retry-1229-build.ps1), ts3fixes; builds.json; PLAN.
5. Damaged list: that save never re-clouds again (by the rule). Alienware item 4 (player builds, later page-in) rests on
   CL_FOREIGN, not tested.
