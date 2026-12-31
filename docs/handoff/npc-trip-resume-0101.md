# npc-trip-resume-0101: a cancelled trip comes back

Branch `feature/npc-trip-resume-0101` (from `7b290a108c`). Extends `docs/handoff/tied-resume-0101.md`. No new switch, registry counter or saved data.

## What changes

- Every `VisitLot` / `VisitCommunityLot` cancelled by the NPC cancel (`cloudedrecloudnpccancel`, on by default), the route cancel (`cloudedrecloudroutecancel`), the re-cloud's own route cancel (`RcRouteClear`) or the keeper cancel (`RcRouteCancelEarly`) is noted and pushed again. Independent of `cloudedrecloudtiedcancel`.
- The route cancel (`RxCancel`) does not cancel, and the lot waits, when the queue holds something that cannot be pushed again: a Sim in `GoHereWithSituation`, a non-visit interaction aimed at a lot, a second visit elsewhere, or a pushed / higher-priority action.
- A lot that never went out: the trip is pushed at the 10 min expiry instead of dropped.
- Save / load / quit: pending trips are memory only, held during a save and forgotten on load or quit. The Sim keeps no state from us; its queue is just empty and EA autonomy takes over. The trip itself is lost there.

## Game test: log lines (prefix `recloud tied-resume `)

`kept`, `resumed`, `refused ... reason=`, `dropped ... reason=sim-or-lot-gone|household-or-selected|expired|other-work|threw`, `held ... interaction=<class>` (once per Sim and lot), `not-a-visit ... interaction=` (first 50), `capture threw`. Counted lines end with `totals=kept:N,resumed:N,refused:N,dropped:N,held:N` (world totals).

## Open

- The NPC cancel (on by default) still cancels a `GoHereWith` walk or a non-visit trip to a lot, and cannot give it back. Making it wait (call `TrLost` in `RtNcCancel`'s first pass) refuses more lots: decision needed.
- Not covered: `CloudedRecloudTrigger.cs` cancel near line 782 (other lane's file), route fade (`UdFade`), and the other `CancelAllInteractions` sites (venue, visitor, pets, rabbit hole, marine).
- No separate "event over" test: a party or wedding already blocks the cancel; otherwise the lot gates in `FsvPush` (`refused`) and the 10 min expiry end a stale trip.
- [inferred] A `GoHereWith` NPC is in `GoHereWithSituation` while walking; a destination that stays clouded for 10 min expires the trip.
- No game run.
