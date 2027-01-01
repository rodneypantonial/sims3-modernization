# npc-trip-resume-0101: a cancelled trip comes back

Branch `feature/npc-trip-resume-0101` (from `7b290a108c`). Extends `docs/handoff/tied-resume-0101.md`. No new switch, registry counter or saved data.

## What changes

- Every `VisitLot` / `VisitCommunityLot` cancelled by the NPC cancel (`cloudedrecloudnpccancel`, on by default), the route cancel (`cloudedrecloudroutecancel`), the re-cloud's own route cancel (`RcRouteClear`) or the keeper cancel (`RcRouteCancelEarly`) is noted and pushed again. Independent of `cloudedrecloudtiedcancel`.
- The route cancel (`RxCancel`) does not cancel, and the lot waits, when the queue holds something that cannot be pushed again: a Sim in `GoHereWithSituation`, a non-visit interaction aimed at a lot, a second visit elsewhere, or a pushed / higher-priority action.
- A lot that never went out: the trip is pushed at the 10 min expiry instead of dropped.
- Save / load / quit: pending trips are held during a save and kept in the per-save row store, in home worlds only (section "Built" below) [inferred: not run in game].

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

Owner `trip` in the per-save row store, key = SimDescriptionId, values `[3, dest lot, clouded lot, wasOut, time left us, refused before, destination wait used us, visit stamp ticks]` (version 1 and 2 rows of earlier test builds are removed at load). Codec, restore decision and row set (cap 40): `RecloudCore.cs`; wiring: `CloudedRecloudNpcCancel.cs` (`TrRestore`, `TrDrop`, `TrWorldReset`). No native change, no new switch.

- Rows are written at capture and about once a second; removed when a trip is resumed or dropped. World quit keeps them [inferred].
- Restore once per world, live and not saving. A live trip is not overwritten. Refused rows are removed and counted [verified: offline tests].
- A restored Sim that is not spawned waits while time is left, and at least 60 s after the load. A missing Sim description is dropped [verified: offline tests]. Pauses do not use up the wait [verified: offline tests].
- No trip rows in vacation, university or future worlds: trips there are memory only. The 200 rows are shared by all worlds and managed code cannot see another world's rows [verified: `simrows.cpp` `RowLine`]. At most 40 trip rows per home world; rows pending at a town move stay [inferred].
- A trip with no row (over the cap, put refused, travel world) is counted as `unsaved n=` on the saved line.
- Log: `recloud tied-resume saved n= unsaved n=`, `recloud tied-resume restored n= waiting n= dropped n=`.

Game run: cancel a trip, save, reload, grep `tied-resume saved|restored|resumed`. Also check a Sim not spawned at load, quit to menu and reload, travel and return. Known limits: town move loses the trips [inferred]; a cancel still queued at save time drops as `other-work`.

## Refused pushes are tried again (not tested in game)

Before: the trip was dropped before `FsvPush`, so one refusal lost the visit. Now `RecloudCore.TripPush` decides, and the trip and its row go only after an accepted push or a final refusal.

- Final: Sim or lot gone, household / selected / unknown scope, a household owns the community lot, no household on the lot, relationship below zero, and EA's limits `too late to visit`, `visited on its own too recently` (3 days), `visited someone within a day`.
- For now: `destination-out` (the destination is out, being clouded or paging in; nothing is pushed), every other refusal of EA's test, and a push that threw. EA's test gives no reason, so "Sim busy" or "routing not ready" cannot be told apart. A Sim with other work still drops the trip (`other-work`).
- Pace 10 s. Bound: the trip's time left (at least 60 s after the first refusal). A clouded destination stops that clock for at most 10 min per trip; the used part is saved. The older wait of a visit to the re-clouded lot itself still uses up the 10 min.
- No double visit: EA's `InteractionQueue.Add` can throw after it inserted the visit [verified: call order in the IL], so the queue is read after a refusal, and a queued visit counts as sent.
- A trip to another lot that is clouded was pushed before; now it waits. An NPC home that stays clouded ends as `expired`.

Lines, once per trip and reason (again after a reload):

- `recloud tied-resume refused sim= lot= dest= after-s= lot-was-out= dest-out=0|1 retry=0|1 reason=<why> totals=..`
- `recloud tied-resume dropped sim= .. reason=expired last-refusal=<why> totals=..`

## The visit's own stamp no longer blocks it (not tested in game)

The gap was real [verified: IL of `Sims3GameplaySystems`, EA 1.69]: `VisitLot.Run` writes `Sim.LastAutonomousVisitDate` at IL_00a5, before any routing, and `Lot.CommonVisitTest` (IL_005e) refuses an autonomous visit for 3 days after it. A home visit cancelled on the way was a final refusal.

- `TrCapture` notes the stamp with the trip (`TripRec.Stamp`, also in the row). `RecloudCore.TripOwnStamp`: on a resume, a stamp not newer than the noted one does not block. A newer one (a later visit) blocks as before.
- Only then the visit is pushed with EA's own flag `VisitLot.Definition.mShouldTestTimeOfLastVisit = false`, so EA's test before the run passes too. EA's stamp is never written by us.
- That flag also skips "visited someone within a day" and "houseboat not docked"; `FsvOwnGate` still refuses both (the houseboat for now, the other for good). The household guard runs before all of it.
- Game test: cancel a home visit on the way, expect `kept` then `resumed`, not `visited on its own too recently`.

Still to run on this head: full `recloud --mutate` (the last full run missed 5 of 339, fixed since, never repeated; 7 mutants are new), and `savebarrier` to its end (a 150 s limit cut it off). Then merge into `merge/clouding-join2-fixes-0101`: merge open, a `selftest-all --self-check` was running in that worktree.
