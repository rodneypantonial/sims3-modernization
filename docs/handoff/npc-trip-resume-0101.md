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

## Next: keep pending trips over save and load (not built; design from reading the code, no code changed)

Use the existing per-save row store (`SimRows.cs` / `SimRowsCore.cs`, native `simrows.cpp` in `played.cpp`, `docs/handoff/clouded-sim-rows-1228.md`). It can carry this as is: no second file, no native change.

What the store already does [verified in code]:
- Rows live in `ts3native\played\<key>.txt`, never in the save. Written by `rowsave` from `PlayedSeal` after a save that returned 0 and is not a travel save (`CloudedBorn.cs` about line 2177). No new wait at save.
- Each row has the save's mark: a load takes only the loaded save's rows. A crash between save and sidecar gives no rows.
- Save As: `RowSave` takes the key from the written file; the old file keeps its own rows.
- Travel (`rowload 1`): live rows stay in native memory, keyed by world. Damaged row: CRC, skipped, native log.
- Limit: 200 rows shared with `butler` and the mummy owner; `rowput` fails when full. Lines go through `[UserDiag]` (`Enabled=1` shipped).

To build (managed only, all in `CloudedRecloudNpcCancel.cs` plus pure codec in `RecloudCore.cs`):
1. Owner `trip`, key = SimDescriptionId, values `[ver=1, dest lot, clouded lot, wasOut 0/1, remaining us]`. Trip kind is not stored: `FsvPush` picks it from the destination lot. "Remaining" is on the existing clock (unpaused real time, `kCancelKeptUs`), not sim time.
2. `TrPut` at capture and about once a second in `TrStep` (keeps `remaining` and `WasOut` current, so nothing runs at save time). `RowRemove` wherever a trip ends (`TrForget`, both `sTr.Remove` in `TrOne`, the catch in `TrStep`). World quit and `CbWorldReset` must NOT remove rows. Cap mirrored trips (about 40) so `butler` rows are not starved.
3. Restore once per world in `TrStep`, before the `sTr.Count == 0` return, only when `RowsReady()` and live state, never during load: `RowKeys("trip")`, decode, `At = now - (ceiling - remaining)`, `Old = new List<InteractionInstance>()` (must not be null), then clear the flag in both reset sites. `TripStep` / `FsvPush` then do the checks (Sim, household or selected or unknown scope, lot, already there, expired, job running). A restored trip must not overwrite a live one for the same Sim.
4. Decode refuses: length != 5, version != 1, dest or lot 0, wasOut > 1, remaining > ceiling. Refused row is removed and counted.
5. Log `recloud tied-resume saved n=` (rows mirrored; log it after `RowsSave` in `PlayedSeal`) and `restored n= dropped n=` (one line, also n=0 when rows were refused). Rows not ready = memory only, as today.

Expected behaviour (inferred until tested): reload restores; quit to menu then load restores what the loaded save had; travel keeps them in memory and restores on return home, no time used while away; Save As carries them to the new name; household switch without a world load keeps `sTr`, and a newly selected Sim is dropped at resume; town move (`rowload 0`, other world hash) loses them.

Open edges: a cancel still queued at save time comes back as a visit, so the trip drops as `other-work`. A trip to the lot that was clouded (`dest == lot`, not out) waits for the 10 min expiry after a load. A Sim with no instance yet at the first live step is dropped as `sim-or-lot-gone` [inferred; check in the game run].

Tests to add: codec and restore cases in `tools/selftest/recloud/RecloudTest.cs` with mutants in its `run.ts`; then run `recloud`, `simrows`, `savebarrier`, `householdexempt`; build fx 167 and 169. Game run: cancel a trip, save, reload, grep `tied-resume saved|restored|resumed`.
