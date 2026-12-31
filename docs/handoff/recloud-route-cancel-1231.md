# recloud-route-cancel-1231 (WIP handoff)

Base 3d991b8634. Goal: a lot is not refused because of NPC routes (inventory 1231, class 3 rows: 62 / 45 / 25 lots).

## Written (NOT compiled, NOT tested)
- Switch `cloudedrecloudroutecancel`, default OFF (Instantiator, Fixes.cs, ts3agent PatchHandlers list).
- `mods/ts3fixes/src/CloudedRecloudRouteCancel.cs`: `RxCancel(sim, lot, reason)`. Refuses household, selected, unknown (`UdPlayer`), far-event claimed, and whatever `RtNcAsk` blocks (on screen, unknown scope, role / service, pregnant / guest / phone tie, acting with household, protected action, situation). 3 cancels per Sim and lot, then 10 min hold. Failed cancel is logged, counts, lot stays.
- `RecloudCore.RouteCancelStep` (the limit).
- Item 1 (planned route crosses): at the whole check (`over == kRtLate`) in `CloudedRecloudTrigger.RtNpcHold`. The trigger pre-check already cancels these (`cloudedrecloudnpccancel`).
- Items 2 and 3: two lines in `CloudedRecloud.RcRouteClear`.
- Tests in `tools/selftest/recloud` (4 asserts, 3 core mutants, 9 source pins).

## Open
1. `node tools/selftest/householdexempt/run.ts` (slow; started once, result not read). New `UdPlayer(s)` line in RxCancel, and maybe the `!x.Hh` line in the trigger, need entries in `sites.json`. Reason: household, selected and unknown-scope Sims are never cancelled, a failed read counts as household.
2. Compile: `TS3_REF_DIR=game-copy/assemblies-ea169` and `game-copy/assemblies` (Steam 1.67) with `node tools/setup/build-fixes.ts` (separate `TS3_BUILD_DIR` each), plus the ts3agent build. `GetCurrentInteraction()` is unchecked until then.
3. Recloud suite, detached, 60 min limit.
4. Split into the per-item commits if wanted (one WIP commit now). docs/index.md line, PLAN.md.

## Known limits
- Tied Sims that are pregnant, household guests or phone-tied stay refused (RtNcAsk). Romance ties are cancelled.
- "A Sim a running situation names" (CloudedRecloud.cs, the line between items 2 and 3) is untouched: other lane.
- The 3-cancel limit covers this path only; the trigger's npc cancel keeps its own 10 s / 10 min rule.
- No scan budget of its own; each cancel logs ms.

## Game test must show
Switch on: `recloud route-cancel-npc` lines with `cancel=ea` and ms under 200, the lot clouds on a later scan, no household Sim in any line, no visible reset, `route-cancel-limit` rather than repeats, scriptErrors 0.
