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
