# Re-clouded lots come back nearly empty (2026-12-13)

Branch `bugfix/recloud-drop-settle-1213` from `merge/integration-1212d` (b87fec520). Found in `ip-clouded-sweep-1208x3`, build 0.36.348-int1212c.

## Facts [verified, log]
- Final object counts after the page-in: 0x08F3005353628460 1/22, 0x3A7A005540D45F10 5/122, 0x3A7A005540D45F00 5/102, 0x08F3005363F382A0 1/14 (two NPC houseboats and their ports). Nothing filled them until the next world load.
- Native read `objects 1 (vanilla 22)` from a page written with 22 objects (check passed), rc -21. `ClRowEnds` ends a row at rc -21 with objects > 0, so no retry follows.
- All four page-ins came right after the unit's drop ended by itself (`must-load: near the camera`). In 202 native logs of 9 days no other page-in has this pattern.

## Cause
- [inferred] The game finishes a drop's destroys between frames; a page-in before that loads almost nothing. docs/370 section 114 has the same symptom for a flushed drop and waits 1 s. A drop that ended by itself had no wait.
- Why EA skips the records is not known (`identity collisions=0`).

## Part 1, done
`RcSliceEnd` stamps every drop end, so the 1 s wait covers it. Recloud selftest passes (mutations caught). ts3fixes NOT compiled, full selftest-all NOT run, NOT run in the game.

## Part 2, design only (not small: the row ends in native before the managed census)
1. Native `ClDoneImpl`: for a `CL_PAGED` row with rc -21 ask managed before the row ends. The page's count minus its native-only effects is the floor (effects are not reloaded: 35/47 with 12 effects is normal). Pass the effect count with the row at the page-out.
2. Below the floor: keep the row and its page, return a new rc (not 0 / -21), so `CbPageIn` uses its counted backoff and `sRcLots` keeps the census. `RcFinish` must not run.
3. Retry from the same page with `ClBesideSkip` (objects already there are skipped). On EA 1.69 the skip is off: there `SgHold` must hold the lot and refuse the save.
4. Retry fails too: stay marked short, log `recloud: FAIL page-in short lot=`, add it to `NEVER_LOG` in queue.ts, leave the entry for the save guard.
5. Household scope: no skip and no cut, only the exact page content.
6. Selftest: 1 of 22 from a good page keeps the row and retries; 35 of 47 with 12 effects ends it; 22 of 22 ends it; a second failure is short.

## Save guard in 1212d [read in code, not run]
`RcFinish` calls `SgJudge(k, r.Census, ...)`, so a short re-clouded lot is counted (9335). It refuses the FIRST save only; later saves write the short lot unless `kCloudedSaveRefuseShort` is on.

## Proof run
`ip-clouded-sweep-1208x3` first, on a build with this branch. Wanted: `pagein-after-flush lot=` deferred lines for lots whose `recloud: sliced lot=` line has no `flushed-by`, then `recloud in ... census=equal`. To prove the trigger: a build without this line and a forced page-in in the frame of the drop end gives `objects 1 (vanilla N)`.

## Open
- clouded-sweep-ip step 12 (recloud asked while a unit is busy) is NOT fixed; sv/bp/ap entries not checked.
- Refused snapshot (`thread 36128 (start msvcr80.dll+29e1) exited after the snapshot`) and the stall at step 15 (left 5, 102 s): not investigated. Step 15 ran after the world went back to a snapshot or a fresh load.
- BP movie set 0xF590003350CDCE20: slot empty (`has=0x0/none:own=0xA820F8A6`), kept piece alive: the case `CbMovieSetReslot` repairs. Not run.
