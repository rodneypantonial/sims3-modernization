# recloud-route-cancel-1231 (WIP handoff)

Base 3d991b8634. Goal: a lot is not refused because of NPC routes (inventory 1231, class 3 rows: 62 / 45 / 25 lots).

## Written
- Switch `cloudedrecloudroutecancel`, default OFF (Instantiator, Fixes.cs, ts3agent PatchHandlers list).
- `mods/ts3fixes/src/CloudedRecloudRouteCancel.cs`: `RxCancel(sim, lot, reason)`. Refuses household, selected, unknown (`UdPlayer`), far-event claimed, and whatever `RtNcAsk` blocks (on screen, unknown scope, role / service, pregnant / guest / phone tie, acting with household, protected action, situation). 3 cancels per Sim and lot, then 10 min hold. Failed cancel is logged, counts, lot stays.
- `RecloudCore.RouteCancelStep` (the limit).
- Item 1 (planned route crosses): at the whole check (`over == kRtLate`) in `CloudedRecloudTrigger.RtNpcHold`. The trigger pre-check already cancels these (`cloudedrecloudnpccancel`).
- Items 2 and 3: two lines in `CloudedRecloud.RcRouteClear`.
- Tests in `tools/selftest/recloud` (4 asserts, 3 core mutants, 9 source pins).

## Open
1. Game test (below). Nothing of this has run in game.
2. "A Sim a running situation names" (CloudedRecloud.cs, between items 2 and 3) is untouched: other lane.

## Tied NPCs (part 2, 2026-12-31)

Changed in `RtNcAsk` / `NpcCancelBlock`, so it covers the trigger's npc cancel (`cloudedrecloudnpccancel`, default ON) as well as this switch.

| Kind | Why it was excluded | What a cancel can break | Now |
|---|---|---|---|
| Pregnant | `OsPregHolds` counted as a tie | Labour: the NPC cancel's protected list missed HaveContraction, HaveLitter, GoToHospital, TakeToHospital | Cancelled; `Pregnancy` is a protected action, so only a Sim actually in a labour interaction is kept |
| Household guest | `TieGuest`: heading to or in a situation on the home lot, sharing a situation, on a household party's invite list | Arrival of a visitor | Kept only if heading to or in a situation on the home lot (`TieVisiting`); a shared situation already blocks as "with household"; an invitee doing something else is cancelled |
| Phone-tied | `TiePhone(hh)` is not per Sim: any household Sim on any call kept every NPC in town | Nothing: the call is the household Sim's interaction, which is not cancelled; an NPC whose own action targets a household Sim blocks as "with household" | Cancelled |

Kept on purpose, for Rodney to decide: an NPC in labour with no household Sim involved (cancelling a birth could lose the baby). Also: the opportunity tie (`FqOppTie`) was part of the guest test and no longer blocks the cancel. Untouched: other-Sims movers and de-sim still use the old ties.

## Known limits
- "A Sim a running situation names" (CloudedRecloud.cs, the line between items 2 and 3) is untouched: other lane.
- The 3-cancel limit covers this path only; the trigger's npc cancel keeps its own 10 s / 10 min rule.
- No scan budget of its own; each cancel logs ms.

## Game test must show
Switch on: `recloud route-cancel-npc` lines with `cancel=ea` and ms under 200, the lot clouds on a later scan, no household Sim in any line, no visible reset, `route-cancel-limit` rather than repeats, scriptErrors 0.

State at stop: recloud (461 checks, 266/266 mutants, 52/52 wiring), recloudtrigger, othersims-mover, unloaddesim pass. householdexempt: 6 FAIL lines, all CloudedIdentity*.cs (not touched by this branch since 3d991b8634; base not rerun), 135/135 mutants. Not done: selftest-all, gate-check, builds.json registration of ea169/steam167, queue dry-run check.
