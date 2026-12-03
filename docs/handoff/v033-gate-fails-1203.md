# Handoff: v0.3.3 gate FAILs (2026-12-03)

Queue `release-verify-v033-m1203` (Steam, set m1203, DoorFast Mode=2 ini). Branch `bugfix/v033-gate-fails-1203` (from `release/v0.3.3` 809c047f9), worktree `.claude/worktrees/v033-gate-fails-1203`. Rerun queue: `tools/harness/queues/v033-gate-rerun1-1203.json` on that branch (dry-run clean, NOT started).

## 1. bp-rel-matrix-rc1119: per-fix FAIL, harness bug (not new code, not DoorFast)

- Log: `per-fix: FAIL ... routeasync alone vs off identical: differs: 00b2d882 (ridgeport_0x09ffe3d7.nhd 00b2d882:00000001:0007000000000000 only in B)`; same for discourage. `identical` (all off vs all on) PASSED.
- 00b2d882 = EA DDS image (tools/harness/save-sources.ts). Resource index of every Matrix save: absent in off-1/off-2/off-3/on-1/pf-off-1 (06:27:52-06:28:35 UTC), present in every save from 06:28:44 on, including all-off `reload-off-1` (06:30:55). So the game wrote the image ~2.5 min into live mode, whatever the fixes; per-fix compared against one off save taken before it.
- Fix (harness, save-matrix.ts): per-fix takes a closing off save; a type fails only if the fix save differs from both off saves (`judgeBracket`, self-check cases: drift passes, only-in-fix-save fails, differs-from-both fails).
- Lenovo EA PASS on the same source fits: timing-dependent image.

## 2. bp-wdasync-stuck-repro-rc1119: 1 new script error, our bug (regression since v0.3.2; not DoorFast)

- Repro itself passed (`watchdog idle verdict: Wogan Hemlock A1 False`, fixesRequire PASS).
- ScriptError D6528224: `System.StackOverflowException: The maximum stack depth for the interpreter has been exceeded.` NPC Renee Littler (Littler household, not active), Eat Out -> RabbitHole route -> DoRoute -> outfit spin -> LaundryManager one-shot -> `SetLogic` error -> ErrorTrap overflow at 64 frames (limit 63, docs/130 §1).
- 8 of 64 frames ours: ErrorTrapLoopHook, NsSimHook, SflRouteHook (stairflow, new since v0.3.2, ships on), UfFinishActionHook, BuRouteHook.DoRoute + BuRouteHook.AlwRoute, RabbitHoleHook.RouteOutside, RheEnterHook. Same path as docs/130 §11 incident 2 (11-24), which the fold had brought to 62.
- `AlwRoute` (alibiwalk import c23e6fea8, 11-27, default off) ran EA's DoRoute body one helper frame deeper on every planned walk. Fix: RouteHook calls `AlwBefore` + `RouteOrig` itself (same statements, -1 frame). Package `game-copy/ts3fixes.package.v033gf1203` (sha a18c322f113e, tuning 9b3a7a4fe5d3).
- Not proven: at 63 frames ErrorTrap can report the first exception inside `SetLogic` (EA's laundry one-shot, cause never logged) instead, which would still be 1 script error. A rerun may still FAIL on this natural, rare path; next cut per docs/130 §11: floor hooks (RouteOutside, NsSimHook) or log the SetLogic inner exception.

## Open steps

1. After PID 40580 (release-verify-v033-m1203) ends: from the worktree, `node tools/harness/queue.ts tools/harness/queues/v033-gate-rerun1-1203.json` (needs its save-matrix.ts).
2. Register `ts3fixes.package.v033gf1203` in docs/data/builds.json (`node tools/builds.ts add game-copy/ts3fixes.package.v033gf1203 --name ts3fixes.package.v033gf1203 --commit <sha>`); dry-run reports "not in DB" (not a refusal).
3. Merge the branch into release/v0.3.3 if the rerun passes; release kit needs the rebuilt ts3fixes.
