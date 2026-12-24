# Household leftovers that keep a lot from paging out (2026-12-24)

Branch `feature/household-leftovers-1224` from `merge/follow-up-fold-1224` @4213112333. Stopped at the context limit after the fact step.
No code, build, selftest or queue. Claims are read from code, not run. Paths under `mods/ts3fixes/src/`.

## What the check tests
`OhRefusal` / `OhHousehold` (`CloudedOwnedHold.cs:26-73`) walks every object of the page and everything inside it (Sims aside).
An object holds the lot for the first of these:

| reason | test | is it a household leftover? |
|---|---|---|
| grave | urn whose original household is the active one (or unknown) | yes, but must stay |
| recorded | id taken out of a household inventory, OR new on a foreign lot while a household Sim was there (`CloudedHouseholdMade.cs`, `HmSettle`) | mixed: the second half also takes in other Sims' food, trash and service objects; the record cannot tell the two apart |
| unknown-origin | no whole sidecar record: any carriable thing belonging to the lot, not spawned, not a shelf book | not proven: mostly the lot's own things |
| no-owner | no owner lot | not proven |
| household-owner | owner lot's household is the active one (or active unknown) | yes |
| empty-or-bought-home | owner lot is an empty home or a bought property | not proven (any empty home counts) |

So the check is a "could be the household's" test. Only `GetOwnerLot() == ActiveHousehold.LotHome` is proof.
Which reason dominates in play: not measured (no census result in committed docs; `CloudedOwnedHoldCheck("census")` gives it).
The one recorded hit is a probe on a `TrashcanOutside` whose owner the test had set (docs/handoff/clouding-gap-rerun-1219.md).

## Kinds and the decided action (act only when owner lot == household home)
Counts: not measured for every kind.

| kind | how it gets there | action |
|---|---|---|
| food, dishes (`PreparedFood`) | brought from home, dropped | delete (perishable); unspoiled `Cake`: return |
| food bought or cooked on the lot | owner = that lot, holds as `recorded` | leave |
| trash (`TrashPile`) with home as owner | dropped | delete |
| newspaper | brought from home | return |
| homework, books, instruments, toys, collectibles, placed decor, tent, stroller (if it has `ItemComp`) | carried and put down | return |
| any `Vehicle` (car, bike, boat, broom) | parked | leave |
| `Plant` the household grew | planted | leave |
| `Urnstone` | death or placed | leave |
| item inside an inventory or container that is not itself being acted on (consignment register, bin) | placed on purpose | leave |
| thing on a lot the household owns (home, business, vacation home, deed) | - | leave (`kHouseholdProperty` already refuses) |
| Sim, minor or stray pet Sim | - | not part of this check |
| object of a household Sim who is there or has a queued interaction on the lot | in use | leave |
| anything without `ItemComp` that is not trash or food | - | leave |

## Design to build
- Switch `cloudedleftovers` (`Instantiator.kCloudedLeftovers = true`, case in `Fixes.cs` near line 2603). Write Rodney's 2026-12-24 approval at
  the code and in docs/1024.
- Pure `CloudedLeftoversCore` (leave / return / delete, lot gate) plus shell `CloudedLeftovers.cs`.
- All or nothing: plan every held object first; one `leave` = touch nothing. A slot child (`x.Parent == g`) or inventory content that is not
  in the plan also means `leave`. Act deepest first.
- Lot gate: household known; lot is not home, household-owned, deeded (`HhDeedHolds`) or active; no `UdPlayer` Sim on it; no household Sim with a
  queued interaction (`InteractionQueue.InteractionList`) whose target stands on it.
- Returns first: `Household.SharedFamilyInventory.Inventory.CanAdd` for all, then `TryToAdd`, then verify `Contains` (both unparent and remove
  from world inside EA). Any failure: stop, delete nothing. `Destroy()` only after every return is verified.
- Hook in `CloudedRecloud.cs`: (a) pre-decide, about line 1597: do not refuse when the plan resolves every held object; (b) about line 1750,
  where `OhRefusal` is the last gate to answer: act, then still refuse this attempt with "(retry)" so the next one takes a fresh census.
  Note `RhRecloudGate` and `CiOutGate` run after that point and can still refuse the retry.
- Log kind, id, lot, returned or deleted (`ShortcutLog` + `DiagLine`). One `StyledNotification` per lot per session with the returned names
  (see `CloudedSaveBarrier.cs` `SgNotice`); clear that set in `HmWorldQuit`.
- Selftests: every row above, unknown kind returned, return fails, container with contents, Sim on the way, object in use, owned lot.
- Queue (not armed): book, plate and instrument with home as owner on a community lot, page out, check family inventory and lot, save, reload.
  Start from `OhPark` and `tools/harness/queues/lenovo/coh-1214a.json`.

## Limits of the design
- A lot with one `recorded`, `unknown-origin`, `no-owner` or `empty-or-bought-home` thing stays refused. Without a whole record that may be most
  community lots, so run the census before judging the gain.
- A return that fails after earlier returns succeeded leaves those in the family inventory (logged, not lost).
