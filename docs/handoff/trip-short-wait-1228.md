# trip-short-wait-1228: a stuck lot no longer holds a trip

Branch `bugfix/trip-short-wait-1228`, base 64c7d9324. Code and travelhold selftest done; docs and queue not.

## What changed
- `CloudedTravelHoldCore`: one attempt and one retry without progress (`kDryTries` 1), 200 ms gap.
- `CloudedCore.SaveRetry`: while `TripWait` is set, the page-in wait ends after 1100 ms with no lot coming in. Before this, each
  attempt could wait `kSaveRetryTravelMs` (30 s) inside `SgRetry` [inferred from code, not measured]. The flag stays on after a
  stuck hold so the trip's own save does not wait again; it ends with a good hold, a cancelled trip or a world quit.
- Trip home: the 60 s rounds were unreachable (`ThTry` never returns false) [verified by reading]; removed. The one hold now sets
  `sThLast` (loads beside, as the last round was meant to).

## Static review (own diff)
- Household rule: no new teleport, fake or save-data path; only how long a page-in is waited for.
- Full copy before a stuck lot is written over: the trip's own save calls `SgCopyDeferred` (`CloudedSaveGuard.cs:944`), unchanged.
- `TripWait` is a static: a save that ran between a stuck hold and the world quit would also get the short wait.

## Pre-mortem
- A lot that needs more than 1.1 s with nothing else coming in is now left out and warned about, where it would have come in before.
- `sThLast` in the trip home hold can leave a doubled spawn on a lot (same rule as a travel save).
- One slow `CbPageIn` of a stuck lot is not interrupted: the 1.5 s is a wait limit, not a measured total.

## Left to do
1. Top-level design doc (number via `registry.ts reserve`), docs/index.md line, PLAN.md, fix-ledger rows.
2. EA queue, dry form only: one lot forced out, trip, save away, return, lot whole; HOLLOW if no lot was clouded at departure
   (see worktree trip-return-hold-1228).
3. Mutants not run (two new lines in `CloudedTravelHold.cs`, `TripMore`/`SaveRetry` in `CloudedCore.cs`).
4. Confirm the EA 1.69 compile used `game-copy/assemblies-ea169`.
