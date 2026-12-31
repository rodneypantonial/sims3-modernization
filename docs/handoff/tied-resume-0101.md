# tied-resume-0101: give back the trip a re-cloud cancelled

Branch `feature/tied-resume-0101` (from `292cb3b27a`). Behind `cloudedrecloudtiedcancel` (still off by default). No new switch, no counter, no dialog, nothing saved.

## What it does

A re-cloud cancels an invited guest's or an opportunity target's queue (`RtNcCancel`, `RxCancel`). Just before that, a queued `VisitLot` / `VisitCommunityLot` is noted in memory (`TrCapture`). `TrStep` (every `CbStep`) later pushes it once through `FsvPush`:

- after the re-clouded lot is out; or after 60 s with no re-cloud job running if it never went out;
- destination = the re-clouded lot: kept while that lot is out, pushed when it is back in;
- dropped when the Sim or lot is gone, the Sim is household or selected, has other work at resume time, or after 10 min;
- a resume skips only the "lot visited within N h" check; household, relationship and EA's test still apply.

Decision: `RecloudCore.TripStep`. Cleared on world load and quit.

## Log lines (all start with `recloud tied-resume `, 400 per world)

- `kept sim=<id> lot=0x<re-clouded> dest=0x<destination> kind=community|residential`
- `resumed sim=<id> lot=0x.. dest=0x.. after-s=<n> lot-was-out=0|1`
- `refused sim=<id> ...` (same fields; the preceding `farsimvisitlive: <name> does not visit <lot> (<why>)` line gives the reason)
- `dropped sim=<id> ... reason=sim-or-lot-gone|household-or-selected|expired|other-work interaction=<class>|threw <type>`
- `not-a-visit sim=<id> lot=0x.. interaction=<class>[,<class>]`
- `capture threw <type>`

## Unproven (no game run)

- [inferred] A guest's or opportunity target's trip is a `VisitLot` / `VisitCommunityLot` in the queue. `not-a-visit` lines show what else it is.
- [inferred] The Sim is still idle when the lot goes out. The trigger asks a refused lot again after 30 s, and autonomy may queue something by then, giving `reason=other-work`. If that is common, narrow "other work" (for example ignore autonomous priority).
- [inferred] A resumed trip whose route crosses a lot that stayed in can be cancelled again; the existing cancel limits bound this.
- [inferred] The 60 s and 10 min clocks are real time, so they also run while the game is paused.
