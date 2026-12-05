# Lane E handoff: household plan, NPC car, ghost (2026-12-05)

Branch `gaps/lane-e-household-1205` off `gaps/clouded-integ-1205b` (9196a2430). Worktree `.claude/worktrees/lane-e-household-1205`
(game-copy junction made with `New-Item -ItemType Junction`; remove only with `node tools/harness/cleanup.ts worktrees --apply
--branch gaps/lane-e-household-1205`). Design: docs/376 §11.6 (file taken from master into this branch: add/add conflict at the
merge, keep master's text plus §11.6). Ledger docs/51 §673.

## Built (switch `kCloudedHouseholdPlan`, default off, needs kCloudedBorn)
- `CloudedHouseholdCore.cs` (pure): `Verdict` (unknown scope = near; near / planned / active home = hold or page in; far +
  unplanned = hold unless memory tight, then forget), `RouteAroundApplies` (NPC only while on), `CarPins`, `CameraNear`,
  `SegHitsBox`. Selftest `tools/selftest/cloudedhousehold` (rules + 13 source-shape checks, 7 mutants killed).
- `CloudedHousehold.cs`: born live scan (`CbScan`) pages in a clouded lot a household-scope Sim's route crosses (route segments),
  or the camera eye is within 250 m of; unreadable route = hold every lot within 250 m of the Sim. GC-12: NPC preferred cars no
  longer pin (`CldVehPicksFill`); reserved cars still pin.
- Log line `clouded-household: pagein lot=0x.. why=route <name> | route unreadable | lot box unreadable | camera eye`.
- No counters: `tools/registry.ts` refuses (maintainer block <2000 full) and has no 6000-6999 block yet. Add the block to
  registry.ts (`CONTRIB` / maintainer ranges) and raise `kCounterSlots`, then reserve.

## Build
`ts3fixes.hhplan-1205` = build/ts3fixes-hhplan-1205.package, `node tools/setup/build-fixes.ts --name ts3fixes-hhplan-1205 --on
<every kClouded* except kCloudedRecordSkip, kCloudedKeepObjects>` (includes kCloudedHouseholdPlan). Pairs with
native.clouded-integ-1205b (no native change).

## Next (in order)
1. Queue `clouded-hhplan-1205` (copy `clouded-ids-1205.json` job shape; asi/iniBase of integ-1205b; logRequire
   `kCloudedHouseholdPlan` settings line + regexCases; logForbid as ids + `clouded-desim: household-touched`). Repro needs a
   harness op `Fixes.HouseholdPlanCheck(op)` in CloudedHousehold.cs:
   - `hhroute`: re-cloud a venue (`CloudedBornCheck recloud-kind:venue`), then push EA Terrain GoHere on the selected Sim to the
     point mirrored past that lot's centre; expect `why=route` and the lot in before the Sim reaches it (I-673-1).
   - `hhcam`: re-cloud another lot, put the camera eye 40 m above it, target 400 m away; expect `why=camera eye`.
   - `hhhome`: send the household far (go_here 400 m), re-cloud attempts on the home lot must refuse (`active lot|household`
     never logged as re-clouded), then `sim_go_home`: the Sim arrives home (never homeless).
   - `npccar`: `recloud-kind:npccar` with the switch on: the NPC car lot clouds, the NPC told to go somewhere, 0 script errors.
2. GC-10 forget (not built): when memory is tight and a household reference lot is far + unplanned, at page-out cancel unpromised
   dreams whose `NodeSubject.mObject` is on the lot via EA `DreamsAndPromisesManager.CancelDream` (private `mDreamNodes`,
   `mDisplayedDreamNodes`; promised = plan, kept). In `RcFacts` the household walk (`RcHouseLots`) must skip DnP subtrees so
   wishes stop pinning, only under the gate. Opportunity offer check: RE of the offer path first (Opus, ~45 min).
3. Memory gate op: `compaction.cpp CpOp` new op before the `g_cpMode` gate answering `CpBigMB() < g_cpOnMB` (read the ini
   values with Compaction off too), managed `CpAsk(op)` at most every 10 s; no answer = not tight. Native build + selftest.
4. GC-12 leftovers: a car EA spawned for an NPC with no owner left on screen is not removed yet; NPC removal off screen relies on
   the de-sim stub (only on / headed to the lot).
5. Born-script save record (decision 3): not started; belongs to the born-script lane (CloudedBornScript.cs `BsSavePageIn`).
6. Route-around: no gate in Modernization; Atlas route-aware lane must call `RouteAroundApplies` (Atlas parked).

## Decisions for Rodney
- "Household home lot may unload when far and unplanned" vs "active household's home never clouds": with household scope =
  active household (IsPlayerSim), the two cancel out; built as never clouds. Say if other played households' homes count.
- Memory threshold: reuse Compaction ThresholdMB (320) or UserDiag LowSpaceMB (256)?
