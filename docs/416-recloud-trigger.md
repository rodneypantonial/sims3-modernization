# 416. In-play re-cloud trigger (2026-12-11, built, NOT RUN)

Branch `feature/clouded-recloud-trigger-1211` (off `feature/far-clouding-1208y-1211` baa2c92e0). Switch `kCloudedRecloudAuto`
(default ON in the clouding line, needs `cloudedrecloud`). Counters 6265-6270 (scans, starts, outs, refused, cooldown waits,
tight starts). Ledger docs/51 §813. Files: `RecloudTriggerCore.cs` (pure), `CloudedRecloudTrigger.cs`, one call in `CbStep`.

## 1. Policy
- Every 10 s real time (not paused, live mode, no save, no re-cloud job / slice / freeze, world not damaged, active household and
  selected Sim known, no harness re-cloud op in the last 120 s) one scan of the loaded lots.
- Skip: `FarLotExempt` (household home, active lot, selected Sim's lot, a household-scope Sim on it, unknown scope), NPC homes
  (until far-Sim takeover, docs/410 S6), clouded or re-clouded lots, unreadable lots.
- Busy (idle clock restarts): held by the preload ring or a page-in check; seen (`UfLotSeen`); within the household
  distance (default 370 m) of a household-scope Sim or its route end, or within the camera distance (default 390 m) of the camera
  target or eye (both configurable, sec. 1c).
- Ready: idle 120 s (the ring's release hold), 30 s when memory is tight (native op 7, `HpTight`, docs/376 §11.8), no cooldown.
- The farthest ready lot goes to the existing job `recloud:<id>`: frozen sliced page-out (docs/399, docs/370 §114) with every
  never-re-cloud rule (RecloudDecide, object refusals, no de-sim, see below). Refused: 10 min cooldown; "(retry)": 30 s.
- Save while pending: the job waits (RecloudCore.StepRuns); docs/370 §67 save-complete pages in changed out lots.
- Harness (test only): `CloudedBornCheck("recloud-auto:off|on|now|status")`.

- No Sim on the lot and none heading there (queued target, exit slot, posture container, planned route): the trigger never de-sims,
  cancels or fades anyone. `RtNpcHold` reads this in the pre-check, before the facts act and in the same step as the commit (no yield
  up to the native write). An NPC that sets off in between keeps its action; the lot is given up and asked again after 30 s. The
  same holds for object users (`FpoResetScan`), routes (`RcRouteClear`) and arrivals (`FpoArriveCancel`) of a triggered job.
  Built 2026-12-12, trigger selftest green (83 mutants killed), ts3fixes NOT compiled with it yet, not run.

## 1b. Stutter design and the refusal-input stamp (c716db986, 5ae18a320)
- Pre-check first (cheap facts, no Sim walk), then the job walks in 1 ms slices (~700 steps, ~0.7 s of wall time spread over frames); one Destroy stays unsliced (counter 6280).
- Stale stamp = the INPUTS of the refusal rules, not 1 m position cells: per household-scope Sim (UdPlayer) one word (near band, route-end band, on lot, queued target on lot, posture container on lot); other Sims only while on the lot; camera band; the lot in-use set; object ids vs the census (RcStale). A stamp change aborts the walk and retries (never commits stale; counter 6284).
- Bands flip at the release radius minus kStampMarginM = 20 m (anchors 350 m, camera 370 m at the default distances of sec. 1c), so a Sim walking inside a band never aborts.
- Not stamped: NPC routes elsewhere, the refs the walk reads, the census, seed+write.
- Harness (test only): recloud-auto:stale-probe, recloud-auto:cam-home, status hh-out=; queue.ts cloudedrecloudauto is OFF per job except trigger jobs (recloudAuto true).
- Idle: 120 s, 30 s tight [inferred] (I-813-1: 30 s is enough relief without thrash; no data yet).

## 1c. Distance settings (2026-12-12, compiled, selftest cases written, NOT run)
- `kCloudedRecloudDistance` (370 m) and `kCloudedRecloudCamDistance` (390 m). In use: the larger of the setting and the page-in ring in
  force + 20 m, read at every use. Missing, NaN, infinite or <= 0 = the default; larger values are used as they are.
- Household ring 310 m (preload ring): bound 330 m. Camera ring: the larger of 330 m and `CldCamNearM` (docs/1007, 1.415 x Lot LOD
  distance + 32 m): bound 350 m, 476 m at Lot LOD 300. The fixed 390 m of before lay inside that 456 m ring.
- A lot the preload ring itself loaded stays held until 370 m (`PlHeld`), whatever the setting.
- `recloud-auto: distance household|camera set= used= page-in ring=` once per world and again when the value changes; `out-m= cam-m=`
  end the start and out lines and stand before ` round=` in the status.

## 6. NPC homes, minimum live time, cap (2026-12-12)
`kCloudedRecloudHomes` (default ON since 2026-12-24, feature/recloud-homes-1224): an NPC home with no Sim on it and none heading there; gate, household-scope
resident, unknown scope and the live scan's own rule keep it in; nobody is de-simmed. A lot stays in 300 s after any page-in and goes
out at most 3 times per rolling real hour (ledger §843). Open game check: docs/handoff/integration-1212d.md, Homes.

2026-12-24 (feature/recloud-homes-1224, compiled, not run in game):
- Default ON. The commit check repeats the home gate and the household-scope resident test; `recloud-auto: sum` tallies skipped lots per cause.
- Resident with no live Sim while the home is out, spawned later onto it [verified by reading]: `UdDescHook` (`unloaddesim`, which homes require) pages the lot in before `SimDescription.Instantiate(Lot)` / `InstantiateOffScreen(Lot)` run, and `PosHook` does the same for the position overload; `Sim.InternalOnSetLotCurrent` (`CaArrive`) pages in any Sim that lands on an out lot. Page-out never touches the SimDescription or `LotHome`, so no Sim is lost. Not tested in game.
- Kept in: a home with a Sim on it or heading there, until the lost-Sim lane is proven in game.
- Queue `recloud-homes-1224` (not armed, not run), build `ts3fixes.package.recloud-homes-1224b`: job `sv-rcauto-homes-1224` counts before, after and after reload; job `sv-rcauto-homesave-1224` saves and reloads while the home and the suburban park are out (added after the rule review: the first repro saved only with the home back). No home paged out = HOLLOW. The counts pass on `lost=0` (no snapped object missing) and `gone=0`; new objects and new Sims do not fail.
- Not covered by any repro: two homes out at one save (the second home's residents cannot be named from a repro step).
- Static review: diff against this section; no new patch, no new save data. Pre-mortem: an object the game replaces with one of another class between snap and diff counts as lost (triage); objects are compared by class, so a lost object hidden by a new one of the same class is not seen; after a reload the snapshot must still be in the script statics, else `REFUSED counts, no snapshot` fails the step.

## 8. Routes near the lot, and the summary line (2026-12-13, branch bugfix/recloud-route-refusal-1213, NOT RUN)
Run sv-rcauto-visits, 1212d, about 1229 s from the first start [counted in its log]: 127 starts, 29 outs, 97 retries "a Sim routes to the
lot", 1 stale walk. All 97 were `route=near`: a non-household Sim was routing within 250 m of the lot. None was `route=reach`.
38 named a wild animal, 59 one of 23 other NPCs. 13 waits ended in an out (median 107 s, longest 699 s, times interpolated between log anchors).
The near rule is asked only after the job's own walk, so each refusal also froze the lot for about 1.5 s.
- Needed for safety: a Sim on the lot, using it, with a queued target or route end on it (`RtNpcHold`), or whose planned route crosses it.
- `kCloudedRecloudRouteCross` (default off): `RtNpcHold` also refuses a planned route that meets the lot's box grown by 5 m (pre-check,
  facts, commit, every Sim), and `RcRouteClear` lets a non-household near router pass when its route does not. No route, a blind or
  unreadable route (since 2026-12-14 for an NPC: within 250 m), a rider, or a seated Sim in a standing vehicle holds the lot. A route longer than its segments holds only lots within
  its length + 5 m of the Sim (2026-12-13; before: every lot, 52 rounds refused in sv-rcauto-visits 1212e); a household, selected or
  unknown-scope Sim's route holds every lot as before. The refusal line names the branch: `held=<branch> segs=<n> len=<m>`.
  Household, selected and unknown-scope Sims block as before (`PendingRoutes`). Nobody is cancelled, faded or moved.
- Blind routes (2026-12-14, NOT RUN): a known NPC whose route (or whose vehicle's route) cannot be read holds only the lots within 250 m
  (`BlindHolds`), the near rule from before this switch; household, selected and unknown-scope Sims hold every lot as before. Runs
  sv-rcauto-hh and sv-rcauto-stale (set fold-mbx-1214b, EA) refused every ready lot in 17 of 18 rounds; 89 of the 130 refusals came
  from an NPC with a blind route (often one NPC for the whole round), mostly seated in a car that was not routing or had no readable segments.
- `recloud-auto: step max us=N at=<phase> route-walk-us=N` names the step behind each new maximum over 2 ms (round and job).
- Always: `recloud-auto: sum min=N out=N refused=N asks/lots: reason=asks/lots; ...`, at most one line per 10 minutes.
- Pre-mortem: segments that are not straight (length check, ledger §859); a Sim that replans across the lot after the commit meets an
  out lot as on any other day (`CaArrive`).
- Rabbit holes (design, not built): `RtNpcHold` counts every Sim with `LotCurrent == lot`, also NPC workers kept inside, so with
  RabbitHoleCloud=1 the trigger cannot take such a lot while one is inside. Fix: skip `RkStays` Sims at the facts and the commit and
  `RkHiddenOn` Sims in the pre-check; first prove that a worker who leaves between facts and commit (`RkExit`) stops the job.

## 8b. Route cross for every re-cloud op (2026-12-22, branch bugfix/fold-savematrix-1222, NOT RUN)
Port of 7689d3859a (gap2-far-away rerun13, HOLLOW: an agent `recloud:` op treated every NPC routing within 250 m as a blocker, cancelled
13+ pass-by NPCs and ended `lot-limit: queued-take-out ... ms=66611 end=refused`). The fold filtered only the trigger's and the §187 feed op.
- `RcRouteClear`: `cross = RtCrossOn()`. The trigger's op asks its last check; every other op takes one `RtFeedScan` per call, bound to the
  op's lot. One scan and one rule: `RtCrossesOp` of 7689d3859a is not ported. The fold's tied-Sim and situation lines are unchanged.
- Holds as before: a scan that throws, a Sim missing from it, a blind route near the lot, no lot box. Household, selected and unknown-scope
  routers never reach the filter (`!x.Household`).
- Static review: the diff only widens the pass-by filter; nobody new is cancelled, faded or moved. Cost: one unsliced `RtScan` per call of
  such an op (not measured). Switch unchanged (`cloudedrecloudroutecross`).
- Pre-mortem: an NPC that replans onto the lot after the op passed it meets an out lot (`CaArrive`); a scan of another lot is never used
  (`sRtFresh.LotId`); a slow scan on a crowded world would show in `scan-us`.
- Open [inferred from the code]: for a non-trigger op, a tied or situation-kept NPC only near the lot does not hold it even when its route
  crosses (the fold's keepnear rule).
- With `cloudedrecloudroutecross` off nobody reads a near-only route: the trigger's op now refuses for a tied or situation-kept NPC near the
  lot (`!RtOurs || RtCrossOn()` before the keepnear `continue`), as it does for any other NPC. Before, the lot could go out under its route.
- Tests: tools/selftest/recloudtrigger/run.ts, route cross shape checks (the old line fails them); mutants listed there, not run on this branch.

## 8b-alt. Route cross for every re-cloud op (RcRouteClear keeps RtFeedScan since the third fold; RtCrossesOp serves the route wait) (2026-12-21, branch bugfix/gap2-faraway14-1221, NOT RUN)
gap2-far-away rerun13 (HOLLOW) [verified in its log and the code]: `RcRouteClear` asked `RtCrosses` only when `RtOurs(lot)` (the trigger's
own op). Born-second-pass and agent `recloud:` ops treated every NPC routing within 250 m as a blocker: one op cancelled 13+ pass-by NPCs
(`route=near scope=npc cancel=ea`) and hit `lot-limit: queued-take-out ... ms=66611 limit-ms=60000 end=refused`; a situation-kept NPC
(`DhKeeps`) on a community lot refused 5 homes in a row.
- `RtCrossesOp(s, lot, ref scan)`: the trigger's op asks its last check as before; any other op takes one `RtScan` of every Sim, bound to
  the op's lot box, once per `RcRouteClear` call. A scan that throws, a Sim missing from it, a blind route or no box: holds (as before).
- Household, selected and unknown-scope routers never reach it (`!x.Household`); nobody new is cancelled, faded or moved; fewer NPC cancels.
- Static review: the diff only widens the pass-by filter to non-trigger ops; every hold path of `RtCrosses(RtMover, box)` is reused; cost one
  scan per call (same as the trigger's last check, ~ms); switch unchanged (`cloudedrecloudroutecross`, default on).
- Pre-mortem: an NPC whose route replans onto the lot after the op passes it meets an out lot as on any other day (`CaArrive`); a stale
  scan cannot be reused across lots (local per call); far-claims-tied ca914df93 changes the same line (`cross`, `RtFeedScan`): at the fold keep
  this rule, `RtFeedScan` becomes redundant.
- Tests: tools/selftest/recloudtrigger/run.ts shape check + 3 mutants (scan throw passes, missing Sim passes, other ops ask the stale check);
  householdexempt sites.json pin updated. Queue clouding-gap2-rerun14-faraway-1221.

## 8c. Wait for cancelled routes inside the try (2026-12-21, branch bugfix/gap2-faraway15-1221, NOT RUN)
gap2-far-away rerun14 [line verified in its log, mechanism inferred from the code]: `lot-limit: queued-take-out lot=0x6C11001AF257C5D0
ms=67607 limit-ms=60000 end=refused`. Each retry of a born-second-pass take-out repeats the ~10 s sliced walk, meets another passing NPC,
cancels it and answers "route cancel in flight (retry)", so 60 s hold about 5 tries.
- `RcOutIter`, sliced walk only: after such an answer the op steps on (`yield return false`) until the cancelled Sims stopped
  (`RcRoutersLeft`), at most 2 s (`RecloudCore.RouteWaitStep`, `kRtCeilingUs`). All stopped: `RcStale`, `RcObjectsRefusal`, go on.
  Past 2 s a near Sim passes unless its route crosses the lot; a reach, crossing or unreadable Sim left = the retry of before.
- Switch `cloudedrecloudroutewait` (`kCloudedRecloudRouteWait`), default ON; off = the whole block is skipped. Counters 9668 waits, 9669
  cleared, 9670 ended in a retry. Log `recloud route-wait lot= sims= left= ms= end=go|retry`.
- Static review: no new cancel, teleport, fade, fake or save change; household and unknown-scope routers refuse in `RcRouteClear` before
  this block. `sRcOp` is restored in `finally`. The one-call path (no `sw`) never enters it. The 60 s limit and the allow rule are unchanged.
- Pre-mortem:
  - A Sim starts routing to the lot during the wait: not in `sRcRouters`; the commit's `RcStale` and `RtNpcHold` (fresh scan of all Sims)
    refuse, the lot stays loaded.
  - The world changes during the wait: `RcStale` runs again before the op goes on.
  - The freeze cap (`FrozenPageOutCore.kCapUs`, 30 s): walk ~10 s plus 2 s stays under it; a walk near 28 s would now be cancelled.
  - The NPC gets a new route at once from its situation: it still counts as left, the op ends in the old retry after 2 s (9670 counts it).
  - 60 s can still run out when a reach Sim blocks every try: the end is a refusal, the lot stays loaded.
- Tests: tools/selftest/recloud (`RouteWaitStep` cases, 5 mutants; 203 of 203 caught), recloudtrigger (shape checks, 184 mutants, 0
  survived), householdexempt (591 sites, 139 of 139). The "docs/399 S2 off path" check counts 9 `if (stepped` texts since 7452da07f, where the
  10th became `CloudedCore.RecloudSlicedWalk(stepped, ..)`; it pins that call as well. Queue clouding-gap2-rerun15-faraway-1221.

## 8d. A far route no longer cancels a re-cloud after a save (2026-12-29, branch bugfix/recloud-walk-stale-1229, NOT RUN)
Switch `cloudedrecloudfarroute` (default ON): in the refusal-input stamp a household-scope route ending far from the lot counts as no route;
near and unreadable ends still cancel. The commit (`RtNpcHold`, `RtRouteTo`) walks the far route's references itself; an unfinished walk holds.
Cause [inferred, ledger docs/51]: most "walk stale" cancels after a save are far routes starting or ending.

Static review (diff 607302678..63764bf79) [read]: a stamp is compared only in sliced jobs (`RecloudSlicedWalk` = stepped), and each of them
runs `RtNpcHold` in the commit step. Household-scope Sims are never `RtFar` (`BlindHolds`), so `RtRouteTo` reads every one not already held.
Household exemption unchanged. The safety does not rest on the cause; the gain does.

Pre-mortem:
- Cause wrong (stale is a band, target, camera or objects change): no harm, no gain. The off arm's `recloud: stale lot=... changed:` lines decide.
- The added reference walk runs on the commit step within the Sim-check budget: on a large household it may refuse with "route" or
  "the Sim check ran out of time (retry)", turning a stale cancel into another refusal. Cost not measured.
- A route that starts and ends inside the sliced job is read by neither stamp nor commit walk (same before the change).
- With the switch on, the stale log never shows `route-end=far`: compare arms by the other parts.

## 9. Route samples for NPC homes (2026-12-23, branch bugfix/pathholds-npc-sample-1223, NOT RUN)
- Problem: `PathHolds` saw only route segment ends. If the segments covered under 95% of the route length, it held every lot within length + 5 m (`longer-than-segments`). NPC homes then rarely clouded out.
- Fix, for NPCs in this one case only: read the real route every 5 m (`Route.GetPointAtDistanceOnRoute`) and test the line between samples with a 10 m pad. At most 300 samples, once per route per scan. Any failed check keeps the old hold. Household, selected and unknown-scope Sims are unchanged.
- Switch `cloudedrecloudroutesample`, default ON, needs `cloudedrecloudroutecross`. Counters 9842 released, 9843 still held, 9844 fallback.
- Log: `held=sampled`, `held=longer-than-segments sample=<reason>`, and `rt-sample released` (only with the route log on).
- State: EA compile OK, selftest recloudtrigger 17/17. Never run in game, no gate.
- Unproven: a normal walk has exactly one queued route action (if not, it always falls back). A spiral stair leg carries the stair's ObjectId. The posture container or interaction target is the stair during use.
- Commits: b27eb47c3 logic, 924ec7ed2 reader and counters, b84ad4374 switch, db4672932 selftests.

### 9a. Household routes are sampled too (Rodney 2026-12-25, branch bugfix/route-sample-household-1225, NOT RUN)
- Decision: a household Sim's route is sampled like an NPC's, so only the lots it crosses stay loaded; any doubt keeps the old hold. This replaces "NPCs only" and "household, selected unchanged" in sec. 9.
- Change: `Samples(why, anywhere)` lost its household test. Still never sampled (`Anywhere`): unknown scope, an unreadable carrier link, a household group in a carpool or service vehicle. Switch and counters 9842-9844 unchanged.
- Order for a household Sim: blind route or unreadable destination holds every lot; then `dest-lot` (every leg end, the Sim's and its vehicle's end); then segments; only then a length hold is sampled. A passenger who does not route himself is `blind-vehicle`.
- Outside the sampler, unchanged: `FarLotExempt` (home, active lot, a household Sim's lot), 370 m around each household Sim and its route end, the camera and seen tests, the reference walk of the household's routes and interactions (`PendingRoutes`), lots within 250 m of a routing household Sim. `RcRouteClear` still refuses a household router near the lot: a distance rule, not a skipped sampling.
- Length limit: stays 300 samples (1495 m). rerun2 `held=longer-than-segments len=800` had no `sample=` reason: the household test held it, not the cap. A longer route keeps the old hold (`sample=too-long`).
- Own car (corrected 2026-12-25): the drive is one `VehicleFollowSubPathRouteAction`, which the drive check accepts, so an undisturbed own-car or taxi drive is sampled. A passenger takes the driver's answer (rider rule below), except a passenger of unknown scope, who stays `blind-vehicle`. Not run in game.
- Static review: one condition removed, no new read, teleport, fake or save change; every `Fell` answer is still a hold for every scope; the last check before a take-out scans afresh, which clears the samples.
- Pre-mortem: a re-route after the take-out crosses an out lot (`CaArrive` pages it in, as for an NPC; now a player can see it); the next route of a trip is not planned yet and its lots are held only by the reference walk; the sampled line differs from the driven one by more than the 10 m pad; one more route sampled per scan and household router (up to 300 native calls, counted in `route-walk-us`).
- Tests: recloudtrigger (household, selected, unknown scope, unreadable carrier, each doubt; mutants).

**Drive check and rider rule (2026-12-25, NOT RUN; static read, 1.67 IL).** [verified] An own-car or taxi drive is one `VehicleFollowSubPathRouteAction` in the driving Sim's list, on the Sim's own route. What held every lot is the passenger who does not route himself (`blind-vehicle`). [inferred, I-416-17] He travels the driver's route.

- A Sim in a vehicle (household or NPC) is sampled only if: exactly one action; its exact type is `VehicleFollowSubPathRouteAction`; its `RoutingObject` is that vehicle; its route is the one read; the vehicle is `CarOwnable`, `Taxi` or `HoverTaxi`, not `CarUFO` or `CarMovingVan`. The check applies only to a route in the Sim's own routing component; a car that routes itself (carpool, service) is sampled by the single-action rule as before.
- A non-routing Sim in such a car (car's component not routing) takes the `RtCrosses` answer of the one routing mover with the same vehicle in that scan (`RtPair`, taken from the whole list, so scan order cannot matter), and only if that mover passes the drive check. Otherwise the old hold. His own home, active lot, camera, 370 m and destination-lot protections are unchanged; the last check before the take-out reads again. A rider of unknown scope is not released. The rider's check does not count the driver a second time in the 9380 and 9842 counters.
- Log (`kCloudedRecloudRouteLog`): `rt-rider released sim= driver=`; refusals `blind-vehicle rider-<no-driver|several-drivers|no-routing-component|drive-kind|drive-actions|drive-type|drive-vehicle|drive-route>`, `rider <driver's hold reason>`, and `sample=drive-*` for a refused driver. Release and hold lines carry `lot=0x<16 hex> desc=<SimDescriptionId>` (riders also `driver-desc=`).
- Old hold stays: carpool, service, moving van, bicycle, motorcycle (extends `AdultBicycle`), boat, hover train, UFO, food truck, subway, the get-in phase.
- Static review: the diff matches the rules above. Pre-mortem: a replan after parking changes the last walk (dest-lot still holds the destination); a driver whose vehicle link cannot be read is not counted (his group is unknown and holds by itself); `GetPointAtDistanceOnRoute` side effects not read.
- A game repro must show: an own-car passenger (or taxi ride) on a long drive, `rt-rider released` for a lot away from the route, `rider ...` for a lot on it, and no refusal from a second action during an undisturbed drive.

### 9c. Review fixes (2026-12-30, branch feature/route-sample-1230, NOT RUN in game)
- UFO and moving van (both `CarOwnable` in the selftest stubs) keep the blind hold: `RoutePlan` now asks `!RtRideCar`, not `!RtSelfRouted`.
- `cloudedrecloudroutesample` off brings the old household rule back: a household Sim's length doubt holds every lot.
- Cap: at most 8 routes are sampled per scan (`kSampleRoutes`); a further one logs `sample=cap` and keeps the length rule's hold. The cache is cleared per scan, so a commit's scan samples the same number again. Time per scan is not measured. Its cost per scan is logged (`recloud-auto: rt-sample cost us= routes= holds= max-us=`, `RtSmpFlush`): on a new maximum, else at most once a minute; a scan is written at the start of the next one.
- Known limit, not fixed: with sampling on, a lot more than the route length + 5 m from the Sim is free. A portal or subway jump can put the middle of a multi-leg route on such a lot. Holding every lot for any portal leg was not done: doors are expected to be portal legs too [inferred], which would hold nearly every household route. The page-in on arrival (`CaArrive`) loads the lot.
- Sections 9 to 10 above are copied from the source branches; their gate and selftest counts are theirs, not this branch's.

## 10. Own car and taxi are not blind (2026-12-24, branch bugfix/rd-owncar-fix-1224, NOT RUN)
Job rd-owncar was HOLLOW: a household driver in own car held every lot (`held=blind-vehicle`), because `RoutePlan` wanted the car`s own route.
- Allow-list `RtSelfRouted`: `CarOwnable`, `Taxi`, `HoverTaxi`. Only for these is a not-routing vehicle not blind while the Sim itself routes; the Sim's route is then read as for a Sim on foot, and an unreadable one still holds. Every other vehicle that is not routing stays blind (food truck, boat, bike, carpool, service, NPC and moving van cars). The preload-ring caller keeps the old rule. `RtDriven` is unchanged and only sets `Anywhere`.
- [verified, EA 1.69 IL] `GetInVehicleRouteAction.PerformAction` and `IsRouting`: the Sim's own route carries the own-car and taxi drive. `Taxi` is a subclass of `CarNpcWithNpcDriver`.
- [inferred] The car's own component never routes over a whole household drive, and `HoverTaxi` behaves the same (docs/51 I-416-15). That Sunset Valley spawns class `Taxi` is also inferred. No run yet.
- Static review: the only widened case is a routing Sim in a not-routing `CarOwnable`, `Taxi` or `HoverTaxi`. No new teleport, fake or save change.
- Pre-mortem: one of the three classes could route its drive in some other way, leaving the trigger to judge by the Sim's route only; a passenger in another Sim's car is unchecked; a self-routed vehicle class missing from the list still holds every lot (safe side).
- Tests: tools/selftest/cloudedhousehold, recloudtrigger, householdexempt; the food truck, boat and bike rows fail with the deny-list. Repros route-dest-{owncar,owncar-pagein,taxi}-sv forbid `held=blind-vehicle` for the traveller and require a lot to go out during the drive; owncar waits out the 30 s retry cooldown before its second `recloud-auto:now`. Queues rd-owncar-rerun1-1224-ea, rd-owncar-savematrix-1224-ea.

## 2. Static review
Diff read against §1: every rule maps to one core line, each with a mutant (25 killed, 0 survived). Household-scope Sims are
only anchors; no household Sim is touched by the trigger itself.
Static review of c716db986 + 5ae18a320 against 1b: RcGen reads only UdPlayer/household words and writes nothing; stale abort leaves the lot loaded; the three test ops refuse household, selectable and unknown-scope Sims and are off unless a harness call; each core rule has a mutant (74/74 killed: core 47, wiring 27).

## 3. Pre-mortem
- Default ON: existing repros far from the household may see extra re-clouds after 120 s idle (mitigated: any harness re-cloud
  op quiets it 120 s; `recloud-auto:off` for repros that need a fixed world).
- Each refused ask walks Sim references on the sim thread (~0.7 s worst, docs/370 §29): cooldown 10 min bounds it.
- Stale rate now only on band crossings and camera moves: a camera pan near the lot aborts (retry 30 s); an NPC arriving on the lot aborts; walk ~700 steps at 1 ms.
- Walk longer than expected (I-813-4 ~0.7 s) would spread over more frames: queue c3 reports job-max-step-us (target under 2 ms).
- 370 m on small worlds may leave no candidate (no gain, no harm).

## 4. Tests
`node tools/selftest/recloudtrigger/run.ts [--mutate]` (74/74). Queues (dry-run, 0 reachability errors, not armed): recloud-trigger-c1-1211 (out + save/reload), c2 (household 15 min, hh-out=0), c3 (stale walk), hitch (timing ABBA ON/OFF on Baseline-BP-Spring, -pc package with kCloudedBornIdentity off, needs quiet machine; the Baseline-BP-Spring save must be in Saves/). Generator tools/harness/gen/recloud-trigger-1211.mjs. Counters 6279-6284.

## 5. The household walk in a full household (2026-12-31)
[verified, Steam 1.67, a played save with a household of eight] Every re-cloud in the town was refused with "unknown fact": the walk over the
household's references ended at its cap of 60,000 nodes (`house-complete=False`), so no lot was known to be free. EA's wishes filled it: 1,005 to
1,166 active nodes per Sim, 12 walk nodes each.

| Walk | Nodes for eight Sims |
|---|---|
| before | over 60,000: incomplete |
| without `DreamsAndPromisesManager.mReferenceList` | 59,725 |
| and without a wish's data list and idle listener | 44,720 |

The last two rows reach the same 44 lots. What is left out cannot name another lot: `mReferenceList` holds the nodes of `mActiveNodes` by their
three ids (EA adds and removes both together and rebuilds it at load), the data list holds texts and ids, and the listener names only the wisher
while it has no target and no completion event. The cap is 100,000 now, as in the other reference walks. A walk that still passes it logs
`recloud: household walk over its cap ... most: <type> x<count>, ...`.

**Game test `route-sample-1230-ea` (written 2026-12-30, NOT RUN).** Jobs: smoke (load, status answers), walk (household), car (own car and passenger), npc (out and back). Each trip job binds `rt-sample released ... lot=X` to `recloud-commit: lot=X` by the id text, for a Sim with no earlier release line, and checks the Sim is still routing, arrives, is not destroyed, and the target lot is loaded.
- HOLLOW: already sampled before the trip, no released lot went out, lot-out only seen after the trip, `sample=cap` (8 routes per scan) refused the Sim and it was never released, npc not at home or its route too short, no lot 600 m away. A missing car or household step (`own_vehicle`, `make_household`) reads as FAIL.
- Not proven: route lots other than the destination are loaded at arrival (only one `held=sampled` line); no reset (inferred from arrival and no script errors); number of held lots and sampling time per scan (no counter exists: status totals `rt-sample-released/held/fallback` and `route-walk-us` on slow steps only). Count of `sample=cap`: `grep -c sample=cap` on the job log.
- Needs set `route-sample-1230-ea169` (asi, fixes package): not built or pinned. Agent is pinned to `clouding-final-1229b-ea169`; rebuild and repin with the set.

## Route sampling game test: how the walk, car and npc repros judge (2026-12-30, not run)

- PASS needs `rt-sample released` for a lot, then `recloud-commit` of that lot with no `FAIL drop`, while the trip still runs, for a Sim not sampled before; then arrival at a loaded target (waited 30 s).
- `recloud-auto:now` is asked every few seconds until that pair appears (240 s). These rounds are forced: `now` skips the 10 s scan gate, the 120 s idle and the 300 s minimum time in, so a PASS proves the release rule, not natural timing. HOLLOW is likely from: refusal cooldown, 3 outs per hour (per lot, as are the cooldowns), a lot the length rule never held, trip over first, `sample=cap`.
- NPC: a resident 700 m or more from the active Sim, target within 300 m of it; a `recloud npc-cancel` of him ends HOLLOW.
- Reset signal: the Go Here interaction id is unchanged after the lot-out (not rechecked at arrival).
- Not covered: an error from `make_household` or `own_vehicle` reads as a plain step FAIL (no setup label without a harness change).
- Walk and car FAIL (not HOLLOW) when the Sim has no release line and a `held=longer-than-segments sample=<reason>` refusal with a reason other than `cap`. All three FAIL without the `rt-sample cost` line.
- Trip job limits are the ceiling of their waits: walk 65, car 80, npc 75 min.

## 11. Sim check that finishes (2026-12-30, lane visitorclear-check-resume)

**Fault** (run clouded-visited-lots-1228a-rerun8, `cvl-child-1228`): `pre-refused ... the Sim check ran out of time (retry)` 4 times on the held lot. `VcClearNow`, `RtNcCancelNow` and the commit check `RtNpcHold(lot)` built a new list each try and had to look at the whole town within `kMaxMs` = 8 ms wall clock, list building included; out of time, everything was thrown away [verified, code]. NOT measured: the real duration, and which caller logged the line (same text).

**Hook-and-flag cache (Rodney's idea), evaluated.** Facts the check reads per Sim and who writes them:

| Fact | Writers | Hooked or cached by us | Flag possible |
|---|---|---|---|
| destroyed, spawned | EA create and destroy | `kSimDestroyed` listener (DeadRefs.cs:304, VehicleLeaks.cs:80) | not needed: fresh Sim list each step |
| `LotCurrent` | follows position and parent, natively [inferred] | `Sim.OnLotChangedEvent` exists (EA; named in Batch582fLogic.cs:224), no index of ours | partly |
| position, vehicle position | native movement every frame [inferred] | none | no |
| route planned, replanned, cancelled | native planner; managed funnel `OnAboutToStartFollowingRoute` (ActDelay.cs:35), replans and vehicle routes not proven to pass it [inferred] | no route index | not proven complete |
| queued interaction target | queue funnel `InsertInteraction` (ActDelay.cs:24); a target changed after insert passes no funnel [inferred] | no | not proven complete |
| exit slot `RouteCurrentObject`, posture `Container` | field writes (read by reflection) | none | no |
| group scope (household, parent, routing parent, ride) | many, partly native parenting | none | no |
| rabbit-hole hidden, kept-inside | EA rabbit holes | read per call | read fresh |
| save load | world load | `RtReset` | cache cleared there |

A missed writer that leaves a flag "clear" can lose objects or Sims, and position, the exit slot and routes have no proven writer set. A flag cannot prove "clear"; a short direct check of "the Sims that matter" needs the same complete writer set to know who matters. No hook, no hot-path cost, no compare mode.

**Carried route verdicts, built and then dropped** (WIP 2940842297). "This route does not hold this lot" was carried over steps, keyed by the route's values. `RouteHolds` also reads the Sim's or vehicle's current position ("at-lot" within 5 m, and the reach test `distance <= length + 5 m`), so a carried "clear" goes stale as the Sim moves; position in the key would change every step [verified, RecloudTriggerCore.PathHolds]. A wrong "clear" can lose objects or Sims.

**Built.** The check an act follows (`RtCheckWhole`: commit, visitorclear, npc-cancel) lists every Sim, reads every fact and every route in one step, with no time stop, and carries nothing. It cannot starve. The pre-check, which only asks, stays sliced as before.

**Frame time, changed rule, NOT approved by Rodney.** `kMaxMs` no longer stops this check, so a step can exceed 8 ms by the whole check (list, facts, routes). No waiver is added. Log, one per acting check: `recloud sim-check caller= lot= held= list-ms= check-ms= route-ms= total-ms= worst-ms= sims=k/n` (`check-ms` without route reads; `worst-ms` = largest total of the session). Only a game run shows the size; queue.ts prints the job REPORT line `recloud sim-check: lines= total-ms max= worst-ms max=`.

**Test build (NOT RUN).** `ts3fixes.package.visitorclear-check-resume-1230` (lineage `cvl-make-pick-r2`), queue `tools/harness/queues/clouded-visited-lots-1228a-vcr-1230.json` (`cvl-child-1228` only; needs a `held=0` sim-check line, the child taken and the lot out).

**Static review.** Callers of `RtNpcHold`: pre-check (`over` = `kRtMore`, unchanged), `RtCheckWhole` (`over` = null). No new switch, no cache, household rules unchanged. With the route cross switch off, `RtRouteTo`'s walk past the 8 ms mark still gets 1 ms per Sim and holds when unfinished, as before.

**Pre-mortem.** (1) The check is long in a big town or on a weak PC: one long frame per acting check; the log fields show it. (2) The starvation had another cause than the time stop: the rerun still refuses and the refusal line names it. (3) Pre-check still reads routes over several steps: it only asks.

**Seconds-long "frozen cancel step=pre-write ms=..."**: `ms` is the time since the freeze began, over all the job's steps [verified, FpoCancel], not one stall. A commit-check timeout cancels such a job (one cause of the wasted freeze); the duration itself is the job's length. Separate, not changed.

## 2026-12-30 gate finish (bugfix/vcr-pick-src-1230)

- [verified] A rebuild at 51f008ca32 equals ts3fixes.package.visitorclear-check-resume-1230 except PE timestamp, one compiler GUID and MVID. The vcr queue never pinned cvl-make-pick-r3 as its package; only the asi and ini carry that name.
- Rule review of 51f008ca32: PASS. Minor, open: with RtCrossOn off, RtRouteTo (CloudedRecloudTrigger.cs:713) still uses the 8 ms limit, later route walks get 1 ms and an unread route holds the lot (errs safe).
- The check step can take over 8 ms: no waiver, the game run measures it.

Static review: no code changed on this branch (queue gateBranch, this section). Pre-mortem: the game run can fail the 8 ms check; that is the measurement, not a harness fault.
## Born second pass: requeue after a frozen-timeout or a save (2026-12-29, bugfix/recloud-frozen-timeout-1229)
A born second pass re-cloud that ends "walk stale", "cancelled (save)" or "cancelled (frozen-timeout)" says nothing about the lot. The lot goes to the back of the feed (`SaveAllCore.SecondRequeue`, at most `kWalkRetries` = 3) and keeps its keep set. No new switch. Test op `recloud-tmo:<lot>`, queue `clouded-frozen-requeue-1229`. Build `ts3fixes.package.recloud-frozen-timeout-1229`. NOT RUN.
Static review (diff 72f9b9a7d7..head, read, not run in game):
- Retry count per lot, capped; `sCb2Tries` and the feed clear on reset and on a new world epoch. One entry per lot at most.
- `sRcKeepWant` stays only while a retry is queued; the last answer removes it.
- `FpoTmoOp` refuses a lot that `FarLotExempt` rejects (household, selected, unknown scope); it does nothing until the op is sent and `FpoReset` clears it.
- The native change only logs the sync plan callers on their own line.
Pre-mortem:
- Each retry can freeze up to 30 s again and redo route cancel and fade on lot NPCs (up to 4 freezes) [inferred]. The forced timeout hits the first freeze step, so the queue does not prove the repeat.
- A save during the freeze and the keep set across a retry have no job.
- A lot that always times out stays loaded after 3 retries: same memory as before the change.
## Born second pass: every (retry) refusal goes out (2026-12-30, bugfix/frozen-requeue-contract-1230)
A retry after a frozen-timeout was refused by the commit check ("the Sim check ran out of time") and the lot was dropped [verified in code]. Now a `(retry)` answer is requeued, one cap of `kWalkRetries` = 3 per lot over all reasons, and a drop logs `born-second-pass drop lot= tries= why=`. The 8 ms Sim-check budget starts after `RtScan` (commit check, route-cancel check, visitor clear); the check logs `recloud sim-check caller= lot= held= list-ms=`. A requeued lot waits `kSecondRetryGapUs` = 10 s before its next try, other candidates go first: the only candidate could use all 3 tries in seconds with a Sim on it. No new switch. Build `ts3fixes.package.frozen-requeue-contract-1230`, queue `clouded-frozen-requeue-contract-1230` (requires `recloud out`, FAILs on a drop). NOT RUN. The job's forced frozen-timeout only proves the frozen-timeout requeue; the `(retry)` requeue and the 10 s wait are covered by the unit test and the source check alone.
Merged behaviour (join2): `RecloudCore.GameStay` turns the answer for a lot that a Sim holds from `(retry)` into `(stays)`, and `(stays)` is not requeued. A check that ran out of time keeps `(retry)`.
Decided 2027-01-01 (main session): a Sim-held lot from the feed is marked "(stays)" and r7 does not queue it again (RecloudCore.cs:1376, DesimReturn.cs:243); only a timed-out check requeues it, the auto trigger (on by default) brings the others back.
Trip capture (review 2027-01-01): a queue `TrLost` cannot read holds the lot in `TrHeld`, so the 3-throw give-up in `TrCapture` is rarely reached from the route cancels. Kept on purpose: `TrCapture` reads less than `TrLost`, so a capture that works does not prove that the cancel loses nothing, and the give-up cancels without a trip. The cost is a lot that stays loaded.
NPC cancel: `RtNcAsk` refuses a Sim that its id does not find (`c.S != s`). The caller then answers "heads there (retry)"; before, the cancel skipped the entry and answered `sent=0` without `(retry)`. It is not read as "nobody holds the lot": the same step's scan saw that Sim.
Static review (diff c219f75893..head, read, not run in game):
- The wait is one time stamp per requeued lot, cleared with the feed and the try counts; bounded by the candidates. A waiting feed only compares times, once per step.
- A queued retry is a live loaded lot, saved as such; the feed waits while a save runs [verified in code].
- No teleport, faked result or save-data change; the household gates of the re-cloud are unchanged.
Pre-mortem:
- Nothing bounds `RtScan`, so a check costs the scan time plus at most 8 ms. A walk alone over 8 ms: the Sim check still fails on every try [inferred]; the `recloud sim-check caller=` line shows its times.
- A Sim that stays on the lot longer than the 3 tries: the lot stays loaded, the drop line names it.
- Born-lot mark-list bug not touched (bugfix/stereo-keep-1229).
