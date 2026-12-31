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

## Left for a new agent: ts3agent repro actions (not started)

Test-only code in `mods/ts3agent/src/plugin/Handlers`; `throw_party` is in `StoryHandlers.cs` (`ThrowParty`, registered in `RegisterStory()` with `Dispatcher.Register`; errors are `McpException`; guests are a `List<SimDescription>`).

- `throw_party {include:<sim name>}`: that NPC on the household party's invite list. Draft call: `{"include":"Jamie Jolina","hours":6}`. Note the current action makes a townie host's party, not a household one.
- `os_visitor {do:spawn|state, kind:burglar|police|repo}`: draft calls `spawn` (keeps `id`, `lot`) and `state {id}` (matches `"situation":true|false`).
- `service_order {do:place|order|state, kind}`: drafts use kinds `Maid`, `Repairman`, `PizzaDelivery` (accept `pizza` too); `place {kind, lot:<hex>}` keeps `id`; `state {kind}` returns `on_home_lot`.
- Check EA names against the 1.67 and 1.69 script DLLs in game-copy. Drafts: `C:/ts3wt/_selftest-logs/npc-game-tests-0101/`.
- Then build fx and agent for 167 and 169 and run `householdexempt`; no managed build was run for the second pass.
