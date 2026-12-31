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

- Not covered: `CloudedRecloudTrigger.cs` cancel near line 782 (other lane's file), route fade (`UdFade`), and the other `CancelAllInteractions` sites (venue, visitor, pets, rabbit hole, marine).
- No separate "event over" test: a party or wedding already blocks the cancel; otherwise the lot gates in `FsvPush` (`refused`) and the 10 min expiry end a stale trip.
- [inferred] A `GoHereWith` NPC is in `GoHereWithSituation` while walking; a destination that stays clouded for 10 min expires the trip.
- No game run.

## NPC cancel and review fixes (second pass)

- `RtNcCancel` asks `TrLost` before the first send; a held Sim means nobody is cancelled and the lot is asked again. Line: `recloud tied-resume held lot=0x.. sim=<id> <name> reason=npc-cancel interaction=<class>` (once per Sim and lot; count distinct `lot=`).
- A capture that throws cancels nothing. A cancel that throws forgets the trip. A Sim already on the destination is dropped (`reason=already-there`). No expiry push at a lot a job is clouding. Trips are stepped once a second.
- The resume follows `cloudedrecloud`, not `cloudedrecloudnpccancel`: the re-cloud's own route cancel and the keeper cancel (`CloudedRecloud.cs`) are captured too, so turning the NPC cancel off does not turn the resume off.

## ts3agent repro actions (test-only, no game run)

`Handlers/NpcTripHandlers.cs` and `ThrowParty` in `StoryHandlers.cs`. Managed fx and agent build for 167 and 169.

- `throw_party {include:<NPC>}` or `{host:"household"}`: household party (selected Sim or another adult member hosts, home lot), include first on the list. Returns `host, lot, guests, included, includedId`. Calls without these args are unchanged.
- `os_visitor {do:spawn, kind:burglar|police|repo, lot?}` returns `id, name, lot, sim_lot, situation, type`; `{do:state, id}` returns `situation, type, lot, body, sim_lot`.
- `service_order {do:place, kind:maid|repairman|pizza|PizzaDelivery, lot?}` returns the spawn fields; `{do:order|state, kind}` returns `lot, requested, workers[], on_home_lot`.
- EA entry: `Service.MakeServiceRequest(lot, true, ..)`, plus `Service.Simulate()` for spawn and place. Burglar's class is private, taken from `Services.AllServices`.
- [inferred] EA assigns a worker in that one `Simulate`; if not, the action fails. `order` takes whichever pool NPC EA picks, not necessarily the one `place` made.

## Built: pending trips kept over save and load (not tested in game)

Owner `trip` in the per-save row store, key = SimDescriptionId, values `[1, dest lot, clouded lot, wasOut, time left us]`. Codec, restore decision and row set (cap 40): `RecloudCore.cs`; wiring: `CloudedRecloudNpcCancel.cs` (`TrRestore`, `TrDrop`, `TrWorldReset`). No native change, no new switch.

- Rows are written at capture and about once a second; removed when a trip is resumed or dropped. World quit keeps them.
- Restore once per world, live and not saving. A live trip is not overwritten. Refused rows are removed and counted.
- A restored Sim that is not spawned waits while time is left, and at least 60 s after the load. A missing Sim description is dropped.
- Log: `recloud tied-resume saved n=`, `recloud tied-resume restored n= waiting n= dropped n=`.

Game run: cancel a trip, save, reload, grep `tied-resume saved|restored|resumed`. Also check a Sim not spawned at load, quit to menu and reload, travel and return. Known limits: town move loses the rows; a cancel still queued at save time drops as `other-work`.
