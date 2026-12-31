# pw-slice 0101: drop record for our own lot page writer

Branch `feature/pw-slice-0101` from 74f9c3988a. Switch `cloudedownpage` stays 0.

## Built
- `CloudedRecloud.cs`: `RcDropFacts` (reads only), `RcDropRecord`, `RcDropDue`, `RcDropOut`, shared by both paths.
- `CloudedPwAdapter.cs`: record in `ConfirmGate`, kept check (`PwCheckCore.HasKid`) before the row, side effects after it, `FpoGlobalRelease` then alarm capture, gap armed.
- Partial and hull lots refused (`partial-lot`).

## Open before a page is written in game
- Task states source (`kStates`, other lane).
- `PwPackNat.Row` is a stub; partial marking unknown.
- Native seal counts no objects (`kSealCounted`).
- The own path returns before EA's ids walk-stale check: not checked whether `CiOutGate` covers it.

## Merge
- With `merge/pagewriter-join-1231` @ 70aadd8456, conflicts: `CloudedPwAdapterCore.cs`, `PwAdapterTest.cs`, `pagewriter/adapter.ts`, `pwcheck/run.ts`.
- With `recloud-stampwalk-1231`: the own path's gap arm calls `RcSliceTimers` before the compare. That branch captures after the compare (`GapTimers = AcStamp`), so the arm in `Swap` must take its shape.
