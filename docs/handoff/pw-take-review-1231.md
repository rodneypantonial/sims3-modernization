# Page writer take: review findings (branch bugfix/pw-take-review-1231, 2026-12-31)

Base `merge/pagewriter-mutants-1231` @ 2c06bc6aa3. Review: comment 8254210540 on the private dev repo. Files: `mods/ts3fixes/src/CloudedPwTake.cs`, `tools/selftest/pagewriter/`.
Findings 1 and 12 are done. The others are **not fixed and their tests were not run**; the notes on them come from reading the code. The agent stopped on its token limit.

## Done
**Finding 1, confirmed (the 4 suggested checks failed before the fix).**
- After the swap only an interrupt replaces a step. A poll answer or a poll that throws is ignored and `Detach` or `Drop` runs in the same `Step`.
- Anything but Done, and More when `now` is set, is a failed try. It is asked again, at most 3 tries (`kTries`). `Differs` is not asked again.
- A drop never follows a failed detach: destroying a container would destroy the kept objects in it.
- When it cannot be done: new phase `Half`, which calls `IPwGame.HalfOut(lot)`. The row and all standing objects stay. End is `PwEnd.Half`.
- Held bit `Live` = the lot is out and its objects stand. If `HalfOut` fails, the lot is owed (`HalfOwed`) and tried on each `Step` and in `Abort` before a save goes on; no take of that lot until then (`half-out`). Quit and load drop it.
- A clock that throws in Detach or Drop finishes the drop in the same call.

**Finding 12: the number repeated (check failed before the fix), the data loss does not occur with the real worker.** `clouded-pw-pack.inl` on `feature/pw-wp2-1231` looks takes up in slots in memory only; `PwPackCancel` finds no swapped or unknown take [read there]. Numbers are now unique in one process (`static sTake`). Across game starts it is a contract on `IPwGame.PackPost` and `PackCancel`. The contract itself is only a comment: the test covers a second runner in one process.

## Contract for the adapter (WP5)
1. `HalfOut(lot)` is new: do what `RcDropThrew` does (standing objects stay, `sSgPartial`), stand a second call, return false when not booked. Not checked: that a save of such a lot is whole; test it in the save matrix.
2. `Detach` and `Drop` go on where they stopped when called again. `RcSliceDetach` sets `GapIds = null` before it compares, so a second call would skip the compare: the adapter must answer `Differs` for "changed before detach", and again on every later call.
3. The take number is never part of a file name. `PackCancel` with an unknown or swapped take does nothing.

## Open, in this order
| Finding | Read in the code | Proposed fix |
|---|---|---|
| 5 owed ids have no limit | `PayAll` retries for ever, `Begin` retries without a timer | After a limit, send the lot to EA's writer (a failed undo with EA's writer already does that). First read whether EA's write and a save are right with released ids |
| 6 task hits have no limit | `TaskHits` stops at 6 and never goes to EA | At the limit `Drop` goes to EaWrite; EA's gate `RcTaskRefusal` still refuses a lot with a task |
| 9 interrupt stored in `PayAll` | `mPend` stays; a Load does not call `Forget` | Handle `mPend` at the end of the pay calls. **`PayHalf` (new) sets `mIn` too and needs the same** |
| 8 undo of a release that never ran | `Held \|= Ids` in the transition out of Check | Set Ids only when Release starts |
| 7 closer that throws | the bit is cleared before `Close` | Keep the bits that failed and close again on the next `Step`; test `Closers` expects one call each |
| 13a Save then Quit in one step | Quit replaces Save | Save and Travel rank above Quit |
| 13b `EaDone` inside a step | ignored while `mIn` | Store it as `LotGone`; the undo must not reattach for a lot that is out |
| 2 `QuietMiss` read at `Begin` only | yes | Read `Facts` again in Compare |
| 3 interrupt inside Compare still counts | yes | Do not count while `mPend` is set |
| 4 counts per event | design section 5 asks for 150 distinct lots, "the 734-object festival lot at least 10 times" and 50 own pages. So Big repeats one lot by design; for page-ins it does not say distinct | Big: no change. Page-ins: lot id in `Paged` is the safe reading |
| 10 Compare shares the 60 s | yes, safe direction | Own start time for Compare |
| 11 `Quiet` not reset by an unequal page | section 5 step 3 only asks for no native difference with a quiet stamp | Resetting is the safe side |

## Tests
- `node tools/selftest/pagewriter/run.ts`: ok, 306674 checks. Mutants: 95 in the list (79 old, 16 new). Full run: 94 killed, 0 survived, 1 not proven (old anchor of "an endless drop"). That anchor was corrected and the mutant was killed alone with `--only 72`. There is no single run with 95 of 95.
- Not run: EA 1.69 and Steam 1.67 compiles (the file is behind `#if TS3_PAGEWRITER`, only the selftest compiles it), selftest-all, gate-check. PLAN.md, the fix ledger and the docs index have no entry yet (the task limits edits to these files).

## Pre-mortem
`HalfOut` wired as a log line only; `Detach` that answers Fail for a changed lot, so the second try skips the compare; `Step` not called without a take, so an owed booking waits for the next save.
