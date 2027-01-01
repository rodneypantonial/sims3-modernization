# Lane pw-stuck-0101: a lot whose booking keeps throwing (2027-01-01)

Branch `bugfix/pw-stuck-0101`, worktree `C:/ts3wt/pw-stuck-0101`, from 4032f1d9bb.
**State: only fix 1 (clock) is in the tree, as WIP. Fixes 2 to 4 are written in a script, not applied and never run.** The agent stopped at its context cap.

## Go on here
The edits are in `C:/ts3wt/_selftest-logs/pwstuck-apply.mjs <stage 1..4>` (each anchor must match exactly once, else it throws and writes nothing to that file). Stage 1 is applied already.
1. Fix the one failing mutant of stage 1, "first throw on the live clock": in `tools/selftest/pagewriter/PwStuckTest.cs` change `long Now = 1000000;` to `50000000`
   (with the small value, wall clock minus Live passes the same limits). The test itself passes; 2 of 3 mutants die.
2. For each stage 2, 3, 4: apply, `node tools/selftest/pagewriter/adapter.ts --mutate`, commit on its own.
3. Then pagewriter/run.ts with mutants, cloudedhouseboats, recloud (limit 1500 s or more), rhcloud (stage 3 edits its RcLotOf pin), fx 1.67 and 1.69 builds. None of these has run.

## The fixes
1. Clock: `mUnbooked` and `Stuck` use `CbNowUs()`, not `Live` (CloudedPwAdapter.cs).
2. Houseboats: `HbPageUnit` leaves a stuck member out of ids and defers only it. A stuck port lot (or an unknown lot) still holds the unit: hull and gangway come with the port lot, and the houseboat lot is parented to the hull (docs/370 sec. 44).
   It asks `PwStuck`, not `RcDropStuck`, which also answers for EA's path. It returns false when the asked lot itself is the stuck one.
3. `ConfirmGate` makes the `RcLot` before the swap (`RcSlice.Rec`); `RcDropThrew` refreshes it in place, the list keeps its room. Growth of the `sRcLots` table itself can still fail.
4. Notice: `PwStuckTell` from `RcStep`, also while paused, not during a save, once per lot in a world session.

Checks: `tools/selftest/pagewriter/stuck.ts` with `PwStuckTest.cs` (the real methods against stubs), called by adapter.ts.

## Game test for later (design only)
Switch: `kCloudedOwnPageBookThrow`, test only, ships 0. While on, `RcDropThrew` throws before the `sRcLots` entry for one named lot that is neither the household's nor of unknown scope.
It needs the own writer to run for real (`Ready()` is false today).
1. Harness save, full copy first (`backup-docs.ts --full`). Pick a far lot with kept objects; log the ids and count of its kept and its dropped objects.
2. Switches on, re-cloud the lot and make its drop throw part way, so that `HalfOut` runs and throws.
3. Ask for a page-in of the lot and of another lot. Wait 6 s, once running and once paused.
4. Save under a new name while stuck, switch still on. Reload that save with the switch off and page the lot in.
5. Repeat with the switch turned off before the save, so that the retry books the lot.

Pass: one "This lot cannot be shown yet" notice; the other lot pages in; the save finishes; after the reload each kept object is there exactly once (by id, and by type and position) and the dropped objects are all there;
no second copy, scriptErrors 0, household lot unchanged. Fail: a kept object missing or doubled, or a wait that does not end.
