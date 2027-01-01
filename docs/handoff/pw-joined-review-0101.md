# Review findings on the joined page writer (2027-01-01)

Branch `bugfix/pw-joined-review-0101` from f60ec7f1af. One commit per finding. Nothing ran in the game.

Shadow smoke: no risk to the save found by reading, and the result is usable. Take the finding 4 commit in first.

| Finding | Verdict | State |
|---|---|---|
| 1 refs given back during our drop | confirmed | fixed: `PwDropping` in `CiOutEnd` and `RcDropPending` |
| 2 cancelled detach booked half out | confirmed; without the fallback the lot would also have stayed "half" forever | fixed: `PwPort.HalfOut` |
| 3 swap fails with the row in | confirmed; cause of the second throw: the booking read a null `Vector` | fixed: `PwPort.Swap` |
| 4 doubled drop list | confirmed | fixed: `NatHand` |
| 5 shadow in one step | confirmed (20 s bound), cost not measured | open: a 150 ms stop would end most shadow takes, so measure `shadow=` first |
| 6 four steps without a time limit | confirmed in the code shape, cost not measured | open: needs the same numbers |
| 7 records of the seal unchecked | confirmed | fixed: `Untyped()` runs again after `RecSeal` |
| 8 door ids read once | confirmed | fixed: read again in `PwAdapter.Confirm` |
| 9 types by name only | confirmed (`CloudedPwKeep.cs` `Proven`) | open: needs the list of assemblies the keep tables come from; a replaced EA assembly has the same name, so a name test does not catch it |
| 10 cancel reason lost | confirmed | reason fixed in `FpoFDrive` (no test of its own); 30 s freeze cap against 60 s take cap left as is: a timeout before the swap leaves the lot in |

## Open
- Fixes 1-4 are in game code that no offline test can run: they are pinned in the text by `adapter.ts` wiring rows, each with a mutant.
- While the game is paused, a sliced page-in of a lot in our own drop waits for the drop (`RcSliceFlush` does not finish it); saves and trips do finish it. Not run.
- If the booking itself keeps throwing, `RcDropPending` stays true for that lot and the trip wait sees it as progress.

## Risks and rest (0101, not run in game)
- Done: page-in finishes our own drop (0e98e7d249); throwing booking no longer blocks page-ins (89032c020b); kTakeMs 25 s under the 30 s freeze cap (cda537e425).
- Finding 9 open: tables (`pw-offline-compare-<ed>.tsv`, type/state/verdict) carry no assembly names. Kept-type roots: Sims3.Gameplay, Sims3.SimIFace, Sims3.Store, Sims3.UI, ScriptCore, System, System.Collections, 6 without namespace. Needs the assembly per type from the page class table or the game DLLs; do not guess a root-to-assembly map.
- Mutants 155 to 148: the 7 `ready without *` went with `KeepReady` in 00994c8656 (replaced by the keep list), on purpose.
