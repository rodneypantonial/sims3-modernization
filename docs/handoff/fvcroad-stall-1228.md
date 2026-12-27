# Handoff: fvcroad-stall-1228 (EA road search stalls the sim thread)

Branch `bugfix/fvcroad-stall-1228`, from 2889e88e80, fast-forwarded to bugfix/syncroute-caller-1227 @aa14266d64 (caller diagnostic).
State: WIP. Source fix and selftest committed; NOT compiled as ts3fixes, not built, not queued, not reviewed, no selftest-all.

## Fix
- `FvcRoad` calls `FsbRoadInView`; neither asks EA's road search. With a settled farview view: `sVwRoads` (probe points on the
  world lot and in view). Farview off or not settled: the same 17 probes asked on the spot (`VwRoadAt`, FarView.cs), so both
  features keep working. `sVwRoads` is street or open ground, not proven road: the trigger can pass with no road in view.
- `FarRoadAsk` (FarWalk.cs): after a search of 500 ms or more, no further one for 60 s counted from its END (one log line
  `farroad:`). `FarWalkCore.RoadHold/RoadHeld`, mutants listed there (not run). A single slow call still stalls once.

## Other callers of the EA search
| Caller | Sim thread, how often, retry | Action |
|---|---|---|
| FwkWhere (FarWalk) | 1/s while street Sims < 2, up to 6 asks, no back-off before | FarRoadAsk |
| FsbStart (FarSchoolBus) | per bus try, every 10 s, up to 6 asks | FarRoadAsk; held = try not used |
| EcSpot (EventCrowd.cs:266) | up to 1/s per short event, up to 6 asks | NOT done: needs `FarRoadAsk(p, ..., 30f, out pos)`; held = existing no-spot fallback after 10 s |
| VfwRoadSpot (VhomeFadeWalk) | per fade event, and FarSimSearch Place up to 8 per source, 2 asks each | FarRoadAsk; held = EA's fade / EA's search answer |
| FsbAim (FarSchoolBus) | test command only | left |
| UnseenTraffic ExitHook | replaces EA's own ask, once per drive-away; a second far one only if all known bad | left |

## Left
1. EcSpot (above), then add `direct('EventCrowd.cs') == 0` to tools/selftest/farwalk/run.ts.
2. Fast selftests passed before this handoff: farwalk, farschoolbus, farview, eventcrowd, farsimsearch, belongings, farlease.
3. Build ts3fixes Steam 1.67 and EA 1.69 (worktree needs the game-copy junction; how v037into did it: docs/handoff/v037-into-master-1227.md),
   and the EA asi (the diagnostic changed native source). Register with a lane note and new lineage `fvcroad` (not `v037into`: `V superseded`).
4. Queue fvcroad-stall-1228: the 2 fireblastbake jobs of syncroute-caller-1227 (both PASS, no `sync burst first:` naming
   FindPlaceOnRoadOffScreen), bp-steam, sv-steam, ageupabort from v037into-steam-smoke-1227, farwalk and farschoolbus repros,
   `"gateBranch": "bugfix/fvcroad-stall-1228"`; dry-run, read the full output. Never `propagate.ts fix-pending`.
5. PLAN.md, docs/index.md line, fix ledger; ts3-rule-reviewer on the final head; `node tools/selftest-all.ts`.
6. `probe-out/edit.mjs`, `edit2.mjs` are scratch (ignored; a hook refused the delete).
