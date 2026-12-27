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

## State 2 (2026-12-28, second agent)
Done: EcSpot asks through FarRoadAsk; a road probe needs terrain WorldRoad (before: any world-lot point, so cars could trigger
with no road in view); 129 probes (8 rings of 16, 8-64 m); hold on 500 ms of search time summed over 1 s, not only one call;
one line per FvcRoad call `farviewcars: road=<0|1> us=<n>` (capped by kFwkLogCap, its own count is shared with the trigger
lines, one call per 10 s of settled view). Selftests farview, farwalk, eventcrowd, farschoolbus passed (mutants not run).
Worst case per frame: under 0.5 s of searches plus one more (about 1 s seen), about 1.5 s, then none for 60 s. Not covered:
UnseenTraffic ExitHook (EA's own ask, up to 2 searches per drive-away, no hold), FsbAim (test command).
Built, NOT registered: native/ts3native/out-steam167/ts3native.asi + ini (selftest ok), native/ts3native/out-ea169/
ts3native-ea169.asi, build/ts3fixes.package (includes this commit), build/ts3agent.package (Steam).
EA ts3fixes/ts3agent: game-copy/assemblies-ea169 is absent on this PC. The game-copy junction is in the worktree.
build-ea.log / build-steam.log in native/ts3native are untracked scratch (a hook refuses the delete).

## Left
1. Register set fvcroad-stall-1228-steam167 (asi, ini, ts3fixes, ts3agent) and the EA asi, lineage fvcroad / fvcroad-ea169.
2. Queue (2 fireblastbake jobs, bp-steam, sv-steam, ageupabort, farwalk, farschoolbus repros, gateBranch), dry-run, not started.
   The repros may expect road points: check against the road-tile rule.
3. Run mutants of FarWalkCore/FarViewCore; consider one for the summed hold (it is in FarWalk.cs, pinned by source only).
4. PLAN.md, docs/index.md, fix ledger, docs/51 ([inferred]: GetTerrainType gives WorldRoad on every road point; 8 m rings hit a
   road). ts3-rule-reviewer on the head, then `node tools/selftest-all.ts`.
5. Lenovo's open branches also touch EventCrowd.cs / FarWalk.cs: the second to fold rebases (the diff here is small there).
