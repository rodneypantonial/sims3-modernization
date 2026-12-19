# Handoff: clouding gaps A2 (2026-12-19), lane test/clouding-gaps-a2-1219

From test/clouding-gaps-a-1219 @30dabd5be4 (that branch is owned by A1). Switches: kCloudedTimeStatue, kCloudedHolidayLights, kCloudedProtestPage.

## Done
- `mods/ts3fixes/src/CloudedGapsA2.cs`: test-only ops, reached only through `CloudedBornCheck("gapa2-...")` (one dispatcher line in CloudedBorn.cs after the `venuetele` line). Compiles (build-fixes.ts, refs-resolve-check 0). No new ts3agent command, so no gameplay-preconditions.csv row. No counter slot needed (reads 6163).
  - `gapa2-portal` (TimeStatue): calls EA's `TimePortal.TrySpawnTimePortal` by reflection now instead of waiting for the 12:00-14:00 intro [unverified: static or instance, parameters; keep the old TimePortalExists wait as fallback].
  - `gapa2-lights-set` / `gapa2-lights-out` (HolidayLights): light one loaded NPC home, then force its re-cloud through the normal path (`RcOutList`); `recloud-in` pages it in, `CloudedSpawnerCheck lights-read` reads it.
  - `gapa2-protest` / `gapa2-protest-poll` (ProtestPage): EA's `ImprovedProtestSituation.Create` on a born community lot (park or City Hall first), NPC organizer, start +1 sim hour; EA's alarm runs `StartImprovedProtest.Run`, the hook pages the lot in. Poll prints the counter 6163 delta and exits the protest.

## HolidayLights setup-step cause [inferred, no run log in this worktree]
Repro clouded-timed-lights never re-clouds the lit lot (its note says "natural re-cloud passes"; step 15 `recloud-in` has no preceding re-cloud and `recloud: in asked N` also matches N=0), so `holidaylights in` is never printed (HOLLOW). Also `lights-set` needs a loaded (not born) NPC home (`CbIndex<0`), which Bridgeport game 2 may not have (NPC homes far-Sim). Fix = the new ops: set, `gapa2-lights-out`, wait for the out line, `recloud-in`, `lights-read`.

## To do (next agent)
1. Repro entries (text insert before the final `]` of repros.json): `clouded-gapa2-statue-ol` (copy clouded-timestatue-ol; steps 4-5 and 15-16 get a `gapa2-portal` reflect_call before the TimePortalExists wait; keep step 22 `build`; add the log proof `cloudedtimestatue: pass served=[1-9]` and `replay lot=`), `clouded-gapa2-lights-bp` (steps 0-9 of clouded-timed-lights, then `gapa2-lights-set`, `gapa2-lights-out`, wait `^recloud: out`, `recloud-in`, `lights-read` with engine=1), `clouded-gapa2-protest-bp` (same start, `gapa2-protest`, speed ultra, poll `6163delta=[1-9]`, HOLLOW when 0 after ~20 sim hours).
2. Queue tools/harness/queues/clouding-gap-a2-1219.json from `git show bugfix/clouding-gap-tests2-1219:tools/harness/queues/clouding-gap-steam-1219.json`: three jobs, each with the switch's `settings on` line, proving lines (`cloudedtimestatue: pass served=[1-9]`; `holidaylights in lot=0x.. engine=1 recorded=1` or `reapplied=1`; `cloudedborn: protest lot lot=0x.. paged=1`), `scriptErrorsMax: 0`, `^FAIL\b` forbid, regexCases per regex, gateBranch test/clouding-gaps-a2-1219. Dry-run.
3. Register `fixes.clouding-gaps-a2-1219` in docs/data/builds.json (sha256 of build/ts3fixes.package, built with `--tag clouding-gaps-a2-1219`; the `--on` set must match the template queue's rc1219d pins, check). game-copy in the worktree is a junction to the main checkout's.
4. Sessions: Oasis Landing (statue), one Bridgeport game (lights + protest).
