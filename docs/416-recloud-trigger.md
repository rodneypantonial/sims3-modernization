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

A retry after a frozen-timeout was refused by the commit check ("the Sim check ran out of time") and the lot was dropped [verified in code]. Now every `(retry)` answer is requeued, one cap of `kWalkRetries` = 3 per lot over all reasons, and a drop logs `born-second-pass drop lot= tries= why=`. The 8 ms Sim-check budget starts after `RtScan` (commit check, route-cancel check, visitor clear); the commit check logs `recloud: sim-check over lot= asked= of= scan-ms=`. A requeued lot waits `kSecondRetryGapUs` = 10 s before its next try, other candidates go first: the only candidate could use all 3 tries in seconds with a Sim on it. No new switch. Build `ts3fixes.package.frozen-requeue-contract-1230`, queue `clouded-frozen-requeue-contract-1230` (requires `recloud out`, FAILs on a drop). NOT RUN. The job's forced frozen-timeout only proves the frozen-timeout requeue; the `(retry)` requeue and the 10 s wait are covered by the unit test and the source check alone.

Static review (diff c219f75893..head, read, not run in game):
- The wait is one time stamp per requeued lot, cleared with the feed and the try counts; bounded by the candidates. A waiting feed only compares times, once per step.
- A queued retry is a live loaded lot, saved as such; the feed waits while a save runs [verified in code].
- No teleport, faked result or save-data change; the household gates of the re-cloud are unchanged.

Pre-mortem:
- Nothing bounds `RtScan`, so a check costs the scan time plus at most 8 ms. A walk alone over 8 ms: the Sim check still fails on every try [inferred]; the `scan-ms=` line shows it.
- A Sim that stays on the lot longer than the 3 tries: the lot stays loaded, the drop line names it.
- Born-lot mark-list bug not touched (bugfix/stereo-keep-1229).
