# Page writer take: review findings (branch bugfix/pw-take-review-1231, 2026-12-31)

Base `merge/pagewriter-mutants-1231` @ 2c06bc6aa3. Review: comment 8254210540 on the private dev repo. Files: `mods/ts3fixes/src/CloudedPwTake.cs`, `tools/selftest/pagewriter/`.
Findings 1, 2, 3, 5, 7, 8, 9, 10, 12 and 13 are fixed; 4, 6 and 11 are below.

## Done
**Finding 1, confirmed (the 4 suggested checks failed before the fix).**
- After the swap only an interrupt replaces a step. A poll answer or a poll that throws is ignored and `Detach` or `Drop` runs in the same `Step`.
- Anything but Done, and More when `now` is set, is a failed try. It is asked again, at most 3 tries (`kTries`). `Differs` is not asked again.
- A drop never follows a failed detach: destroying a container would destroy the kept objects in it.
- When it cannot be done: new phase `Half`, which calls `IPwGame.HalfOut(lot)`. The row and all standing objects stay. End is `PwEnd.Half`.
- Held bit `Live` = the lot is out and its objects stand. If `HalfOut` fails, the lot is owed (`HalfOwed`) and tried on each `Step` and in `Abort` before a save goes on; no take of that lot until then (`half-out`). Quit and load drop it.
- A clock that throws in Detach or Drop finishes the drop in the same call.

**Finding 12: the number repeated (check failed before the fix), the data loss does not occur with the real worker.** `clouded-pw-pack.inl` on `feature/pw-wp2-1231` looks takes up in slots in memory only; `PwPackCancel` finds no swapped or unknown take [read there]. Numbers are now unique in one process (`static sTake`). Across game starts it is a contract on `IPwGame.PackPost` and `PackCancel`. The contract itself is only a comment: the test covers a second runner in one process.

## Contract for the adapter: WP5's adapter must
1. `HalfOut(lot)`: do what `RcDropThrew` does (standing objects stay, `sSgPartial`), stand a second call, return false when not booked. A save of such a lot is not checked: test it in the save matrix.
2. `Detach` and `Drop` go on where they stopped when called again. `RcSliceDetach` sets `GapIds = null` before it compares, so answer `Differs` for "changed before detach", and again on every later call.
3. Never put the take number in a file name. `PackCancel` with an unknown or swapped take does nothing.
4. Every closer stands a repeated call and a half-opened thing; a closer that keeps throwing stops all takes (`unclosed`).
5. Keep calling `Step` with no take running: owed ids, owed bookings and failed closes are asked there.
6. Call `Abort(0, Save)` or `Travel` before a save: it books and takes ids back. It never waits and may leave some owed (`Owed`, `HalfOwed` > 0): check them.
7. `Facts(lot)` must answer again at compare time, after EA's writer; `QuietMiss` is ORed with the begin's.
8. `EaDone` may be called from inside a step; `LotOut` must then be true, so no reattach runs.

## Open findings
| Finding | State |
|---|---|
| 6 task hits have no limit | No change. The proposed limit goes to EA's writer, which is decided against. Today: count capped at 6, pause up to 360 s, lot stays in |
| 4 page-ins not distinct | Open. Needs `Paged(lot, ok)` and a change of the saved counts text. Big: no change (design repeats one lot) |
| 11 unequal page resets `Quiet` | Left: the safe side |

Fixed in this round: 5, 9, 8, 7, 13, 2, 3, 10 (one commit each).

## In play EA's writer is never asked (branch now past 0b6a4ba473)
EA's writer freezes up to seconds (over 200 ms blocks the release). In a real take with the game in play:
- Third drop, `Refused`/`Unknown`, a refusing check, a task at the start: undo, lot stays in, one `pw-take` line (`at=`, `by=`), pause 10 s * n^2, stops at 360 s (n = drops + task hits, capped at 6). Never gives up.
- Failed undo (any state, shadow never releases): `HalfOut(lot)`, `end=Half`, old page kept, `Broken(lot)` true. Reattach is retried (1 s doubling to 60 s); ids back: `Mended(lot)`, then a pause. A lost ref: only `Whole(lot)` after a page-in mends it. `Load` forgets it.
- Outside play (`OutOfPlay()` true) and shadow takes: as before (except the failed undo).

### The adapter must also
- `OutOfPlay()`: true only for a known loading screen, save, travel or quit. Unknown = false.
- Ask `Broken(lot)` before ANY writer, EA's too (save included). Ask `OutOfPlay()` again before running EA's writer for phase `EaWrite`; if back in play, call `Step()` instead (ends the take, no pause).
- `Mended(lot)`: take the `HalfOut` booking back; stands a second call. Never call `Mended` itself from a page-in: report `Whole(lot)`.
- `HalfOut` must accept a lot whose row is not swapped (old page is the last good one).

### A half-out lot at a save
`Abort(0, Save)` books it and tries the reattach once. If that works, the lot saves as usual. If not, it stays `Broken`: no writer may write it, so the save keeps its last good page and the objects changed since then are not in it. Nothing is deleted. Nothing is saved to disk about `Broken`: after a load only the old page exists. The save hook that leaves a broken lot's page alone is the adapter's and is not built or tested; put it in the save matrix (warn, copy, never refuse).

## Pre-mortem
`HalfOut` wired as a log line only; `Detach` that answers Fail for a changed lot, so the second try skips the compare; `Step` not called without a take, so an owed booking waits for the next save.

## Tests (in-play round)
- `node tools/selftest/pagewriter/run.ts`: ok, 473609 checks (new checks failed before each change).
- Full mutant list once: 130, 126 killed, 4 survived, 0 not proven. 3 test gaps closed and rerun with `--only` (killed); the 4th was a dead line (ids never held in `EaWrite`), removed with its mutant. No second full run.
- ts3fixes with `/define:TS3_PAGEWRITER` (temporary edit, reverted), refs `game-copy/assemblies-ea169` (EA 1.69) and `game-copy/assemblies` (Steam 1.67 [inferred]): both rc 0.

## Save path for a half-out lot (second round)

**What this branch does.** `SbPass` calls `PwSavePass(travel, ref owed)` outside the `sFpoIt` test (Duet finding 3). `SbSnapshot` calls it again right before the write; if anything is still owed, one `SgNotice` per save and the previous save is kept (`SbCopyOld`). The save goes through. Wiring check in `tools/selftest/pagewriter/run.ts`.

**The adapter must add** (without it both calls compile to nothing):

```csharp
static partial void PwSavePass(bool travel, ref int broken)
{
    PwLeave(0, travel ? "travel" : "save");
    if (sPwPlay != null) broken = sPwPlay.Run.Owed + sPwPlay.Run.HalfOwed;
}
```

**Adapter faults seen on `feature/pw-wp5-adapter-1231` @ 87caaae7c8 (read only, not changed).**
- `PwPort.HalfOut` returns false when the row is not swapped (`mOut` is set in `Swap`), against contract 1: such a booking stays owed for ever and no take of that lot starts.
- Nothing there asks `Broken(lot)` before another writer (EA's, classic re-cloud). Only swapped lots are covered, through `RcDropThrew` and `sSgPartial`.
- Its `CloudedPwTake.cs` is older than this branch: Duet finding 2 is already fixed here.

**What is on disk for a `Broken` lot** (read from the phase order, not run): `Detach` and `Drop` run only after `Swap`, so objects are partly gone only when our swapped page is the lot's row, and that page stays. Before the swap all objects stand, the save writes the lot whole, and only refs held in `sCiOut` can be missing from it (the warning above). Not verified: that no load path treats a swapped, half-out row as stale. It needs the matrix row.

**Save matrix row "page writer, half-out lot".** Own page on; force `Drop` to fail after the swap on one non-household lot; save; load; page the lot in; compare object count and owners with the count before the take; save again; load; compare again. Pass: no missing and no doubled object, one `end=Half` line, the save completes. A normal run cannot prove it (it needs two failures in a row), so it needs a forced repro: a test switch in the adapter, OFF in every ini.

**Open.** A save that never settles skips `SbSnapshot`, so no owed warning there. No test runs `SbPass` itself.

## State at commit
- Reshaped: the owed-page warning is now `PwSaveWarn(travel)` in `CloudedSaveBarrier.cs`.
- After the reshape: savebarrier rc=0, savecomplete rc=0, pagewriter ok (473610 checks).
- saveaudit, saveguard, savekept exit 1 both with and without the `CloudedSaveBarrier.cs` change (saveguard 1 FAIL line each; the other two print no FAIL line). Cause not checked.
- Not run on this head: `selftest-all`, gate-check, a managed DLL build/registration, any game run.

## Second review (PR comment 8256256451): analysed, NOT fixed (context limit)

No source changed in this round. Read in `CloudedPwTake.cs` at 0f7c90d41f; the findings hold as written unless noted. Planned fixes, each needs a test that fails on the old code:

| # | Plan |
|---|---|
| 1 (save data) | A failed undo never calls `HalfOut`: `PwPhase.Undo` fails only for a lot that is in, so end there with `Ids` held and `PwEnd.Half` (no `Live`, no `PwPhase.Half`). `mOwed` already makes it `Broken`. Then `IPwGame.Mended` has no caller: remove it. `PayHalf` loses its `mOwed` test; line 203 keeps only `PwState.Row` on Quit. Core test: update the `p == PwPhase.Undo` checks. |
| 2 (save data) | `Whole`: clear `mLost`, `mHalf`, `mGap`; keep `mOwed` and set it due now, so only `IdsHeld == 0` removes it. Change the checks at `PwTakeTest.cs` "a page-in makes it whole". |
| 3 (save data) | At `Save`/`Travel` only: `IdsHeld == 0` mends a lost ref, logs it and counts it (`LostRefs`), so the adapter can still warn and copy. Basis: `CiReattach` removes dangling refs from the held list (read); that EA's load would bind the same is not verified. |
| 4 (no save data) | `WaitMs(lot)`: no side effect; > 0 for pause, owed, half out. The adapter asks it before `RcOut`, with a refusal text without " in flight". |
| 5 | A `Stopped` end of a real take pauses `PauseMs(1)`, except after Save, Load, Quit (flag set in `Interrupt`). |
| 6 (save data only if the adapter ignores `Broken`) | Partly right: no core bug found, the comment at `Begin` is wrong ("shadow: the caller runs EA's writer" must say "unless Broken(lot)"). "Ask OutOfPlay again before EaWrite" is for real takes only. Comment/doc only, so no failing test is possible. |
| 7 | `PwPhase.Undo` done: `return s.Ending == PwEnd.Retry \|\| !s.EaOk ? Drop(ref s) : PwPhase.EaWrite;` |
| 8 | `Drive`: note a `Save`/`Travel` taken from `mPend`, then `PayHalf` and `PayAll(true)` after the loop. |
| 9 | `mGap` doubling for bookings (`mHalf` as lot -> next try) and for `CloseAgain`; a save forces bookings. |

Earlier 5 and 9 close with findings 3 and 8. 12: no core change; across game starts it stays a contract on `PackPost`/`PackCancel`. 6 (task hits): no change; outside play the next take finds the task at Open and goes to EA's writer.

Mutants to renew with these: "a failed undo is not half out", "a failed booking of an undo is forgotten", "a quit in the booking forgets the ids", "the booking is never taken back", "a page-in mends nothing", "a lot with ids out is not booked", "a mended lot keeps its booking owed".

### saveaudit, saveguard, savekept (rc 1 on this branch)
Run at 0f7c90d41f. saveaudit: the mutant anchor `sl.Detached = RcDetach(kept, empty);` is not found; the merge base 9fb9bab60b and ce56f605ff have it, this branch changed `CloudedRecloud.cs`. So not only an old base. savekept: `savekept.cs(112,183) CS0103 MuDue`. saveguard: `FAIL shape: the world load keeps a lot given up on out of the background fill`. Causes of the last two not traced; ce56f605ff is 115 commits ahead, so compare after a merge with it (not done).

## Second review fixes (2026-12-31)

| Finding | Commit | Test (PwTakeTest.cs) | Mutants (run.ts) |
|---|---|---|---|
| 1 failed undo booked half out | 849cdca114 | FailedUndo, Core; failed on the old core | "a failed undo books the lot", "a failed undo is not half out" |
| 2 `Whole` forgot owed ids | 1cf454b35a | "a page-in forgets owed ids"; failed on the old code | "a page-in forgets owed ids", "a page-in does not make owed ids due" |
| 3 lost ref kept the lot Broken | 81001022f6 | "at a save only a lot with a ref lost...", "lost ref at Save/Travel"; failed on the old code (with a `LostRefs` stub) | "a save keeps a lost ref broken", "any interrupt mends a lost ref", "a trip keeps a lost ref broken", "a lost ref mends with ids held", "a mended lost ref is not counted" |
| 6 wrong comment at `Begin` | cd68a7bb70 | "begin on a broken lot"; passes on the old code too (core was right) | the existing "a take of a lot that owes ids" and "not booked yet" |

Contract changes for the adapter: `IPwGame.Mended` is gone; `HalfOut` is only asked for swapped lots (so the `PwPort.HalfOut` fault above no longer matters); after a save or trip read `LostRefs`, warn and copy. That EA's load binds a lost ref as `CiReattach` leaves it is not verified.

Open: findings 7, 8, 9, 5, 4 (plan table above); full mutant list, `selftest-all`, gate-check, game run.

Results at 8ae4280020: savebarrier rc=0 (93/93), savecomplete rc=0, pagewriter rc=0 (443093 checks), `--only` mutants for the changed lines 15/15 killed, ts3fixes with `/define:TS3_PAGEWRITER` (temporary edit, reverted) built for EA 1.69 and Steam 1.67 assemblies, both rc 0. Findings 7, 8, 9, 5, 4 not started (context).

## Third agent (2026-12-31): findings 7, 8, 9, 5, 4 and 6 still open (context limit)

No source changed. Head of the code is still 8ae4280020. Edits below were worked out from reading `CloudedPwTake.cs`; none is compiled or tested. One commit each, test that fails on the old code, mutant.

- **7.** In `case PwPhase.Undo`: `return s.Ending == PwEnd.Retry || !s.EaOk ? Drop(ref s) : PwPhase.EaWrite;`. Test: `World.BackInPlay` flag, `Reattach` sets `Away = false`; `Away = true`, `Say[Confirm] = Refused`, `RunPlay` must not reach EA's writer and ends `Retry`. Mutant: drop `|| !s.EaOk`.
- **8.** `Drive`: `bool save`, set where `mPend` is taken (`Save` or `Travel`); after the `finally`: `if (load) Forget(); else if (save) { PayHalf(true); PayAll(true, true); }`. Tests: owed lot, then a second lot with `At = Check, Inside = Save` (no `Now` advance) must end with `Owed == 0`; a booking refused in `Half` with a save inside `Detach` gives `Halves == 2`; `LostRefs` for `UndoMode 2`; same with `Travel`.
- **9.** `mHalf` becomes `Dictionary<ulong,long>` (lot, next try). Shared `long Gap(ulong lot)` over `mGap` (keep the text `Math.Min(gap * 2, kOwedMaxMs)`, a mutant anchors on it). `PayHalf(bool all)`: ask `LotOut` every time (remove at once when in), gate only `HalfOut` on the time; `Step` passes false, `Abort` true. `CloseAgain`: first retry at once, then `mCloseAt`/`mCloseGap` doubling, reset when all closed; `LiveMs` may throw there. `Finish` adds `mHalf[mLot] = now + Gap(mLot)` only when not there. Existing tests in `AfterSwap` (k == 0) and `PayInterrupts` need `Now` advanced; mutant anchors with `mHalf` and `CloseAgain();\n            PayHalf();` in `run.ts` must be renewed.
- **5.** `PwState.Free` (name free), set in `Interrupt` with `|=` for `Save` and `Quit` (`Load` calls `Forget`, a flag for it would be an equivalent mutant). `Finish`: a `Stopped` end of a non-shadow take without `Free` keeps the `mWait` entry even with 0 drops and sets `Until = now + PauseMs(1)` (not over a `Retry`/`Half` pause). Test over all `Ints`.
- **4.** `public long WaitMs(ulong lot, bool shadow)`, no side effect: the largest of the pause (not for shadow), the owed next try, the half-out next try (both at least 1 while present), and `mCloseAt - now` while `mUnclosed != 0` (needs 9). A clock that throws answers `kOwedMs`.

**Adapter contract for 4 (do not edit the adapter here):** ask `WaitMs(lot, shadow)` before `RcOut`; above 0, do not freeze the lot, and use a refusal text without " in flight". `Begin` stays the final check.

**8 adds a limit to write down:** `Abort` called from inside a step returns before it has paid, so `Owed`/`HalfOwed` read right after that call can be old.

**6, not looked at yet:** read `CiReattach` (`CloudedIdentity.cs:821`) and its callers, `docs/1000` around line 103, `docs/370` line 3187.

Tools for the next agent, in `build/scratch/` of the worktree (git-ignored): `node build/scratch/idx.mjs "<mutant name>" ...` prints the `--only` numbers; `node build/scratch/ed.mjs <file> <pairs.json>` does exact one-time replacements.

## Fifth agent (2026-12-31): finding 6 (first review, task hits without limit) fixed
- Wrong: outside play a task absent at Open and present at Seal, Check or Confirm was a retry for ever (`Drop`). Now the third hit goes to EA's writer outside play. In play unchanged by design: EA's writer is never asked, the lot stays in, pause up to 360 s (no save data).
- `WaitMs` is also above 0 while any take runs.
- Adapter calls (not edited here; `feature/pw-wp5-adapter-1231`):
  1. `PwPlay`: `public long WaitMs(ulong lot) { Hold h; long ms = Run.WaitMs(lot, false); if (mHold.TryGetValue(lot, out h)) ms = Math.Max(ms, h.Until - P.LiveMs()); return ms; }`
  2. `CloudedPwAdapter.cs`: `static long PwWaitMs(ulong id) { return PwOn() && sPwPlay != null ? sPwPlay.WaitMs(id) : 0; }`
  3. Top of `RcOut(id, sliced)` (`CloudedFrozenPageOut.cs`, before the freeze): `if (PwWaitMs(id) > 0) return "recloud: REFUSED own page pause lot=0x" + id.ToString("X16");` (no " in flight"). `Run.Begin` stays the final check; `PwTick` keeps calling `Step`, which pays what is owed.
  4. After a save or trip read `Run.LostRefs`, warn and copy. Remove `IPwGame.Mended`.
- Lost ref vs EA's load: **not the same in every case.** `Career.OnLoadFixup` binds the saved rabbit-hole id, else the first location or none, and `FixUpCareersAndCareerLocations` repairs and reassigns school [verified, docs/370 line 1728]. `CiReattach` drops a ref that cannot attach and keeps `CareerLoc` null, guid kept [read, `CloudedIdentity.cs:821`]. So after a load EA may bind a job that stayed unbound in the session [inferred]; no case seen in game.

## Fourth agent (2026-12-31): 7, 8, 9, 5 and 4 fixed (one commit each); 6 still open
`CloudedPwTake.cs` only, `cloudedownpage` stays 0. Limit: `Abort` called from inside a step returns before it has paid, so `Owed`/`HalfOwed` read right after that call can be old.
Adapter (not edited): ask `WaitMs(lot, shadow)` before `RcOut`; above 0, do not freeze the lot, and use a refusal text without " in flight". `Begin` stays the final check.

Fifth agent results: pagewriter rc=0 (445921 checks), mutants `--only` for the changed lines all killed (8/8, then 4/4), savebarrier rc=0 (93/93), savecomplete rc=0 (16/16), ts3fixes with `/define:TS3_PAGEWRITER` (temporary, reverted) built for EA 1.69 and Steam 1.67, both rc 0. Not run: full pagewriter mutant list, selftest-all, gate-check, game.
