# tied-resume-0101: give back the trip a re-cloud cancelled

Branch `feature/tied-resume-0101` (from `292cb3b27a`). Behind `cloudedrecloudtiedcancel` (still off by default). No new switch, no counter, no dialog, nothing saved. Since `bugfix/npc-trip-minors-0101` (NOT RUN in game): the give-back has its own switch `cloudedrecloudtripresume` (default on; off drops a due trip); a Sim is not cancelled again within 10 min of its give-back; a held Sim keeps the lot on "(retry)" for 60 s; after 3 capture throws in a row the cancel goes out without a trip.

## What it does

A re-cloud cancels an invited guest's or an opportunity target's queue (`RtNcCancel`, `RxCancel`). Just before that, a queued `VisitLot` / `VisitCommunityLot` is noted in memory (`TrCapture`). `TrStep` (every `CbStep`) later pushes it once through `FsvPush`:

- after the re-clouded lot is out; or, if it never went out and is not the destination, after 60 s with no re-cloud job running;
- destination = the re-clouded lot: pushed only after that lot went out and came back in, else it expires (the trigger never gives a lot up, it only cools it down and asks again);
- dropped when the Sim or lot is gone, the Sim is household or selected, has other work at resume time (not autonomous, above autonomous priority, or another visit; a plain autonomous action is not, the visit queues behind it), or after 10 min. Both clocks leave out time `TrStep` was held (pause, build/buy, save); one hold gives back at most 10 min (`kHoldCreditUs`);
- a resume skips only the "lot visited within N h" check; household, relationship and EA's test still apply.

Decision: `RecloudCore.TripStep`. Cleared on world load and quit.

## Log lines (all start with `recloud tied-resume `, 400 per world)

- `kept sim=<id> lot=0x<re-clouded> dest=0x<destination> kind=community|residential`
- `resumed sim=<id> lot=0x.. dest=0x.. after-s=<n> lot-was-out=0|1`
- `refused sim=<id> ... reason=<why>` (same fields; a resume writes no `farsimvisitlive:` line and does not use its cap of 20)
- `dropped sim=<id> ... reason=sim-or-lot-gone|household-or-selected|expired|other-work interaction=<class>|threw <type>`
- `not-a-visit sim=<id> lot=0x.. interaction=<class>[,<class>]`
- `capture threw <type>`

## Unproven (no game run)

- [inferred] A guest's or opportunity target's trip is a `VisitLot` / `VisitCommunityLot` in the queue. `not-a-visit` lines show what else it is.
- [inferred] The Sim is still idle when the lot goes out. A user-directed or higher action queued by then gives `reason=other-work`.
- [inferred] A resumed trip whose route crosses a lot that stayed in can be cancelled again; the existing cancel limits bound this.
- [inferred] `CbStep` ticks while the game is paused (`RcStep` relies on the same), so the hold is noted.
- [inferred] A `VisitLot` pushed behind a long autonomous action passes EA's test at push time and starts when that action ends.
