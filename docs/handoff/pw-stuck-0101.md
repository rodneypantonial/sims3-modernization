# Lane pw-stuck-0101: a lot whose booking keeps throwing (2027-01-01)

Branch `bugfix/pw-stuck-0101`, worktree `C:/ts3wt/pw-stuck-0101`, from 4032f1d9bb.
**State: fixes 1 to 4 are in and compiled (EA 1.69 and Steam 1.67). Nothing ran in the game.**

## Checks
- `pagewriter/adapter.ts --mutate`: 16 of 16 stuck mutants, 44 of 44 wiring, 75 of 75 adapter mutants killed.
- cloudedhouseboats, rhcloud (with mutants), saveguard: pass. saveguard needed the pin of 0c8c1bbc6b and the two page writer stubs of 3e054ee1f5; `saveguard/run.ts` is now the same file as on merge/pagewriter-final-0101.
- `build-fixes.ts` for both games: exit 0, 0 unresolved.
- Two text pins followed fix 3 (`r.Dropped.AddRange(v)`): recloud/run.ts and tokenprune/run.ts.
- recloud: pass from a copy of run.ts with its core mutants switched off; its wiring pins and their mutations ran.
- `pagewriter/run.ts`: pass, 148 of 148 mutants killed.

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
