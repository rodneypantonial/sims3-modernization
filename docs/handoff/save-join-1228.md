# save-join-1228 handoff (2026-12-28), WIP: nothing built, nothing tested

Branch bugfix/save-join-1228 = save-keep-old bffbb7326 + merge of lot-list-norefuse 4cd0127b5. Stopped at the context cap.

## Done (unverified)
- savewrite.cpp: keep-old side taken; SwKeepAside is the one set-aside path (SwAsideNow wraps it). Lot-list inline rename removed.
- Rename waits for SaveBackupHook (g_swAsidePending, no backup worker then). Target without .nhd: in SaveInfoHook, 3/4 = refused.
- SaveBackupHook !bakFree: 3/4 = return 0 (not "backup worked").
- clouded.cpp ClSrcMoved repoints g_clDefSrc/g_clDefFrom after rename, copy and split move.
- Op 25 clash: keep-old keeps 25 (rename), lot-list backstop result is now op 28; managed calls updated (Carry(19, aside) -> 25/19).
- Managed: DesimSave = lot-list side; Barrier/Guard/GuardCore = both sides by hand. Selftest conflicts = lot-list side taken blindly.

## Open
1. Build native (MSVC, below normal), selftest.exe --clouded, --savekeep 1..14, full native selftest.
2. Native tests for points 2 and 3 (none written): failed package write, target without .nhd, page-in after rename,
   two renames, full disk (op 26 = 1, op 27 = .keep name). Each must fail without its change.
3. Managed selftests (saveguard, savebarrier, saveaudit, clearnpc, cloudedindex, directsave): HEAD-side test changes dropped
   in conflict hunks; reconcile. Check DvRecheck / SaveRun.Yield still compile against lot-list's DesimSave.
4. Design decision 1 (new free name, managed) not started. Until then a refused aside ends the save unwritten.
5. Merge lot-list's later managed fixes.

Design: docs/12392-save-held-file.md on docs/save-held-design-1228.

## Second pass (2026-12-28, stopped at context cap)
Restored/updated: directsave `sSgTrip` in recheck shape; cloudedindex `ClSrcSwap{}`; savebarrier `sSgTrip` accessor + `SaveSleep`;
saveaudit old lane's SwKeepNow..SwKeepCopy wiring, Yield/Back stub, TargetGone; SaveGuardTest `ReleaseSettings()` call.
Fixed: SaveOverlapTest stub aside = op 25; clouded-test.h backstop result = op 28; savewrite.cpp marker "an earlier copy counts unread".

Open:
- saveaudit: 4 savewrite mutants survive: "a renamed save is not followed by page-ins", "the old save is renamed before the package write",
  "a target without .nhd is written over unkept", "a pending rename is dropped" (no wiring rule covers them: the next step's tests).
- saveguard FAILs: "always throws: written and told, no new copy", "household / unknown scope: never refused for good, copied first",
  "out: copied, warned, written", "out: later saves do not warn again", "no scripts: told, copied, then written". Cause not looked at
  (check SaveGuardTest.cs stubs for the aside op 25 first; ReleaseSettings() is newly called).
- savebarrier: not rerun to a result after the stub fix.
- Native build FAILS: savewrite.cpp(562) C2086 redefinition of g_swAsidePending and g_swAsideOwn (two declarations from the join; drop one, rebuild).
- selftest.exe --clouded, --savekeep 1..14, full native selftest and managed compile not run.
