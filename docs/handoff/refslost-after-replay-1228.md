# refs-lost after replay (bugfix/refslost-after-replay-1228, 2026-12-28)

## Finding
- [verified, log] `refs-lost` UberBoxPedestal.mViewIop x2 (job ip, chain save-matrix-sepsave-rerun1-r2-1228) came from the save path:
  `recloud save wait lots=1`, `in-why why=save`, `recloud in`, FAIL, `recloud save page-in`.
- [verified, code] RcSaveFinish ran CbFinish without CbWorldStartReplay. The log has no replay line, so it cannot show whether the
  check task replayed during the wait. [inferred] it did not.

## Fix
- RcSaveFinish replays (CbDropArchTwins, CbWorldStartReplay, CwtReplay) once before CbFinish when not replayed and not pre-start.
  All before the write. No Sleep/Yield or interaction push in CloudedReplay.cs; EA methods it calls were not audited.
  CbSaveFlush already replays during a save.
- Selftests: saveaudit `save-replay` (two mutants killed), saveguard pass. ts3fixes builds for 1.67 and EA 1.69.

## Open
- `ae6e360ee` (bugfix/recloud-pedestal-view-1226, unmerged) restores mViewIop at page-in by reusing the pair still on the object.
  EA's AddInteractionsToDisplayedObject (replay step) may then add a second pair [inferred, not checked]. Merge both; check ae6 runs
  first or the menu has one "View".
- CbSaveFlush marks a check replayed without CwtReplay, so that step is lost for a born lot flushed by a save.
- v0.3.7 has the same gap (RcSavePageInOne); kCloudedBorn and kCloudedRecloud are false there.
- No in-game check. builds.json not registered. No gate, selftest-all or queue.
