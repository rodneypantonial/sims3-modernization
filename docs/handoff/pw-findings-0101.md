# Lane pw-findings-0101: review findings on our own page writer (2027-01-01)

Branch `bugfix/pw-findings-0101` from `9c68d0d946`. Stopped at the context limit: **findings 5, 6, 8 (second half) and R5 are not built.** Not run in the game. Switch defaults unchanged (0).
Checks: `_selftest-logs/pwf-checks.sh`, logs `_selftest-logs/pwf-*.log`.

## Built
- R2: after a take of ours that ended without a page, one more yield before EA's gates, seed and write (`CloudedRecloud.cs`, `pwRan`). EA's path asks census, stale walk and id walk again; the page set recheck now also runs after our take when `cloudedrecloudpageslice` is off.
- R3, and the open half of 10: `frozen-timeout` ends the take as its own Cap (`PwTakeRun.Expire`, `PwPlay.Expire`, called in `PwLeave`). It counts as a drop, the pause grows, and in the pause EA's writer may have the lot. After the swap it still finishes the drop in that call, as before.
- R4: `PwPlay.HoldMs` answers at least 1 while a take is open or unclosed, and `CloudedRecloud.cs` asks `PwWaitMs` again at the commit, for partial and hull lots too.

## Left, in this order
1. **6, still holds** (read). One call each: Seed (`PwRecGame.Seed`: world walk and statics), RecSeal (`RwsDriver.Seal`: rest, rewrites, rehash of every record, tables), RecStale (`NamedStatics`), NatSeal (one native call). Open (baseline and `Hold`) too.
   The review's claim that the Check estimate leaves out children and task states no longer holds: `UsSeal` and `UsHold` include them.
   Idea: the rehash in `RwsDriver.Unchanged` is repeated by the final Check over all records, so it can be sliced. Seed, statics and NatSeal need slices of their own.
   Until then a stop: in `PwPlay.Step`, when a step before the swap passes 200 ms, log lot, step and ms, call `Expire("slow-step")`, and send the lot (for Seed and statics: every lot) to EA's writer for `kPauseMaxMs`.
   This limits the repeat, not the first slow step.
   Today's log line `pw-own lot=... longest=... total=...` gives the longest step but not which one: the step's name must be added.
2. **5, still holds** (read). `PwShadow.kBoundUs` = 20 s in one sim step, test switch only. Plan: 150 ms by default, with a tunable for the smoke, which needs whole takes to count objects for `kSealCounted`.
   The bound is asked between steps, so one long step can still pass it.
3. **8, half done before this lane.** Stale ids are caught in `PwAdapter.Confirm`. Still open: swapped slots, or a wrong offset that names another door of the same lot. Needs a second source for the front door id to compare with.
4. **R5, still holds** (read). `PwEaTypes.mTypes` keeps a yes. Counting the loaded assemblies at each record is too dear: count once per `Untyped()` pass and clear the cache when the number of that name changed.

## Pre-mortem
- The extra yield lets a cancel (household, save) end the freeze before EA writes: the lot stays loaded and waits for the next round.
- Below about 10 fps the first round or two end in the timeout before EA gets the lot: if the pause has run out when the next freeze reaches the writer, our take starts again.
