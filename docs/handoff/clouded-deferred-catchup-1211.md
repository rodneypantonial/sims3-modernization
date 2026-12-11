# Handoff: clouded deferred catch-up (2026-12-11, second agent stopped at its context cap)

Branch `feature/clouded-deferred-catchup-1211` (dev remote). Analysis (answers a-d) is in git history of this file (62f9d6dbb); copy it into docs/418 §4.1.

## Done
- Fix compiles (build-fixes.ts). Due-at-save edge fixed: `CloudedCore.CslDueAtT0` (whole-day alarm, vH <= 0) tags the handle in
  CslAlarmBackIf (`sCslAtOff`), the catch-up snapshot sets `CatchUpAlarm.AtOff`, `CatchUpFirst(..., atOff)` keeps a phase landing exactly
  on off (fires at virtual 0); born-lot rule unchanged (4-arg overload). Tag dropped after CatchUpBegin (`CslAtOffDrop`).
- Selftest `tools/selftest/csldeferredcatchup/` (registered in selftest-all.ts): plant/spoil/honey/nectar N steps for N=1..5, the edge,
  216-case grid vs vanilla, not-due shift, wiring pins (park in CslHold, back before CxCatchUp, save net before the write, raw back = exact
  inverse, household/unknown no model move), 9/9 mutants killed. cloudedcensus + cloudedtimestatue selftests pass.
- Harness ops (no switch): `saveload-pageone:alarms` (deferred lot with most parked alarms, sets sCxPick for `catchupstate`),
  `saveload-parked` (`cloudedsaveload: parked P far F timers T managers M`, far = lot timer > 100000 h out).
- Repro `clouded-saveload-catchup-sv` in tools/harness/repros.json (32 steps, regexCases): save, reload, parked>0, clock_hour x6 (60+ h),
  pageone:alarms, catchupstate, save, parked 0 far 0, reflect_set kCloudedSaveLoad false, reload, parked 0 far 0.
- builds.json: `ts3fixes.package.clouded-deferred-catchup-1211` registered at 35fc5683e, BUT built before `saveload-parked` existed:
  rebuild (`node tools/setup/build-fixes.ts --tag ts3fixes.package.clouded-deferred-catchup-1211`, BelowNormal priority), copy to
  game-copy/, replace that builds.json line (builds.ts add), `builds.ts check`. The worktree needed a game-copy junction (made).
  Default tuning on this branch = the 1208z tuning (kCloudedSaveLoad ON), no --on list needed.

## Left
1. Rebuild + re-register (above); run csldeferredcatchup selftest again.
2. Queue `tools/harness/queues/clouded-deferred-catchup-1211.json` (do NOT arm): copy job `sv-saveload` of
   clouded-saveload-source-1209-1208x.json, set asi/ini/agent = clouded-cost-1208z, fixesPackage = the new build, repro
   clouded-saveload-catchup-sv, `"gateBranch": "feature/clouded-deferred-catchup-1211"`, logRequire: kCloudedSaveLoad read-back,
   `cloudedsaveload: alarms parked [1-9]`, `cloudedsaveload: alarms back lot=0x[0-9A-F]{16} n=[1-9]\d* model=yes`,
   `clouded-catchup: .*fires=[1-9]`; logForbid as the template; regexCases for each; dry-run.
3. docs/418 §4.1 (answers + fix + edge + static review + pre-mortem: not-settled save leaves a lot deferred with alarms un-parked after
   the write = old gap for that lot, counter 6077; AlarmHandle tag reuse is lot-scoped and dropped after Begin), docs/51 entries
   ([inferred] spoil/honey/nectar same Simulate rule), docs/370 §10.2 note, PLAN.md, fix-ledger, index line.
4. `node tools/selftest-all.ts --changed`, then `gate-check.ts --branch feature/clouded-deferred-catchup-1211 --json`
   (record mutation: `--record-mutation tools/selftest/csldeferredcatchup/run.ts --killed 9`).
