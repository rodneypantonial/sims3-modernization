# Handoff: second born-mark pass (docs/370 §171), 2026-12-09

Stopped at the context limit. Code, tests and docs are committed on `feature/clouded-second-mark-1209` (worktree `../s3m-secondmark`,
game-copy junction inside: unlink it before any removal). Target fold: 1208q. No game runs were made.

## Done
- `mods/ts3fixes/src/CloudedSecondMark.cs` (new), hooks in `CloudedBorn.cs` (`Cb2Reset`, `Cb2Defer`, `Cb2Arm`, `Cb2Step`),
  core in `CloudedCore.cs` (`SecondHomeGate`, `SecondRowGate`, `SameRead`, `SecondPassDue`, `SecondPassLine`, reason `kChangedSinceMark` 27).
- Switch `kCloudedSecondMark` (Instantiator, default off) + `TUNING_XML` entry in `tools/setup/build-fixes.ts`.
- householdexempt: 23 cases, 60/60 mutants (9 new), 35 shapes, 3 new sites. `build-fixes.ts` compiles (Steam refs).
- docs/370 §171, docs/51 §741 (reserved via registry), PLAN entry.

## Resumed 2026-12-09 (feed into the §75 re-cloud)
- Rodney: pass-2 rows are not persisted (closes the household risk); the candidates feed the existing §75 in-load re-cloud once the
  household is known. Built: `CloudedCore.SecondFeedDue` + `Cb2FeedStep` (one `recloud:0x<id>` op per candidate via `RcHarness`, so
  `RecloudDecide` runs again on live facts), harness op `CloudedBornCheck("secondpass")` (`done=True` when the pass ran and the feed
  is empty). Feed needs `kCloudedRecloud` (own switch, default off). householdexempt 64/64 mutants (13 for §171), 316 sites.
- docs/370 §171 rewritten (no row, feed, races, pre-mortem 9-12), docs/51 §741 updated, PLAN entry updated.
- Steam: ts3fixes `clouded-second-mark-1209` (travel-home-1209's 52 keys + kCloudedSecondMark), repro `clouded-secondpass-sv`,
  queue `clouded-second-mark-1209.json` (RUN FIRST, correctness; pin preflight needs the Steam machine: 1208o asi not here).
- EA: `feature/ea-second-mark-1209` fast-forwarded to dev `bugfix/ea-travel-home-1209` d18538113, code cherry-picked, set
  `clouded-1208l-ea169-sp-fix2d-sm`, repro `clouded-secondpass-st`, queue `clouded-second-mark-1209-ea.json` (RUN FIRST).

## Risks for Rodney
- A feed op mid-drop when the player travels: the re-cloud's own travel / save page-in paths (§67) cover it; the EA Egypt job travels
  right after Play to exercise it.
- Many candidates x NPC de-sim waits (up to 60 s each) keep the feed busy for minutes; harness re-cloud ops wait behind it.
- If EA changes NPC homes between world start and Play, `skipped-changed` eats the gain (forbidden in the queues as the §741 check).
