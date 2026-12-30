# epvenue-port-1231

Branch `bugfix/epvenue-port-1231`, base `0b0fabfad7` (merge/clouding-final-1231). Hand-port from `bugfix/epvenue-second-newgame-1228` (not merged). Code and selftests only: no build registered, no queue, no gate, no game run.

## Changed
- Second new game on one world (confirmed by reading: `sCbMarkPending = n == 0 && ...`, `sEvrKept` filled only by `CbMark`): the venues EA places are collected at placement (`EpUnmarked`).
- `native begin -7` while a page-in flies now answers `... (page-in busy) (retry)`. Already clouded, set full and every other code stay final.
- Unlike the 1228 design, no job waits: the ep-venue lot goes back into its queue, is not tried while a page-in flies, hard maximum 600 s (`kPageInMaxMs`). No `sRcPageInSeen`, no `RcStep` change.
- Save, trip, Edit Town, family switch during the wait: no job is held (`sRcJob == null`), so nothing they test sees it. World quit drops the queue (as before). Read in code, not run.
- Save-complete and the trigger already treat `(retry)` as "ask again" (60 s window, trigger cooldown). Harness, second-pass and stone owners: not checked.
- Houseboat unit (`CloudedRecloudUnit.cs:177`): the port's -7 has no " in flight", so `UnitKeepsHalf` is false, the houseboat lot pages back in at once and the answer ends `(undone)`. No 600 s half-out unit. The unit is not re-asked by the answer itself.

## A game test must prove
1. New game, quit to menu, second new game in the same world without restarting: log `ep-venue unmarked new game targets=`, then each venue `out`.
2. A -7 during a page-in: the lot is handed again and ends `out`, no `stays in`.
3. A save during that wait goes straight through.

The 1228 branch has a repro and two queues (`epvenue-second-newgame-1228-ea*.json`); not ported. They expect the `ep-venue recloud done queued=` line and the `job=` suffix, which this branch does not log, and the old wait design: adapt before use.

## Merge with homewake-port-1231
Its `CloudedRecloud.cs` hunk is near line 1830, ours one line near 1994: no conflict expected (not trial-merged).
