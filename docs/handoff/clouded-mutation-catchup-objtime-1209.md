# Handoff: clouded lane B, re-cloud alarm carry (2026-12-09, context budget reached)

Study: `docs/clouded-mutations-objtime.md` (temp name). Branch `feature/clouded-mutation-catchup-objtime-1209`, now rebased onto
dev `merge/clouded-cost-1208` @ 736211c29. The only conflict was in builds.json (both sides appended; both kept). The rebased tree
compiles and `tools/selftest/cloudedalarmcarry` passes. `kCloudedAlarmCarry` stays default off. The worktree
`../s3m-mut-objtime` is kept with no game-copy junction: recreate it before building and unlink it after (`[IO.Directory]::Delete(p, $false)`).

Decided by the coordinator (12-09): alarm loss at re-cloud is save-visible damage, so it is an exactness defect, not a catch-up nicety.

## Step 1: done

Rebased; tip in the report.

## Step 2: open (EA runnable queue)

1. Try `git cherry-pick <carry commit>` onto dev `ea/clouded-1208l`. If it does not apply cleanly, port it on `bugfix/ea-alarmcarry-1209` off
   `ea/clouded-1208l` in a new worktree `../s3m-ea-alarmcarry` (cleanup gate first). The touched files are `CloudedAlarmCarry*.cs` (new),
   `CloudedRecloud.cs` (AcCapture before `RcSlice sl = new RcSlice();`, AcApply before `CxRecloud` in RcFinish, AcWorldReset at world
   load and quit), `CloudedBorn.cs` (op `catchuprecloud`), `CloudedCatchUp.cs` (op `catchupcarry`), `Instantiator.cs` and the
   `build-fixes.ts` TUNING_XML, the selftest, and `householdexempt/sites.json` (2 rows).
2. EA build: `C:\Users\RPantonial\tools\msvc-dl\ea-build.bat` (never clang-cl), on the clouded-1208l-ea169-sp ts3fixes sources plus
   the carry only. Register the set `clouded-1208l-ea169-sp-ac`: the asi and agent of clouded-1208l-ea169-sp, that ts3fixes, and an ini
   copy (carry ON for the test only; it is a ts3fixes tunable, so use the `--on ...,kCloudedAlarmCarry` package variant, or the
   set's ini mechanism if the EA set switches tunables there).
3. Repin `tools/harness/queues/clouded-alarmcarry-store-1209-ea.json` to that set. Bar = EXACTNESS only, with matching regexCases:
   - Per lot, the out `captured=N` equals the in `restored=N` (no skip). The current in line also prints `startup=`. If a startup
     re-arm should count as back, require `captured == restored + startup`; this needs a per-lot `back=` field in the in line
     (`AcApply`: back = restored + startup) and the regex `back=(\d+)` equal to captured. Simplest: add ` exact=1` when
     `owner-gone + target-skip + threw == 0` and back == captured, then logRequire `clouded-alarmcarry: in lot=.* exact=1` and
     logForbid `clouded-alarmcarry: in lot=.* exact=0`.
   - `owner-gone=0` (logForbid `owner-gone=[1-9]`).
   - Census and ids unchanged: logRequire the re-cloud page-in census line `recloud: in ... census=equal` and the identity diff
     with no differing ids (copy the regexes from the spawngate / pagein-cost queues, which already check both).
   - Do not judge replay timing. Remove from the repro (`clouded-alarmcarry-st`) the `Plant.EvaluatePlantGrowth` and
     `dead=0 weeds=0` requirements, or make them soft.
4. Dry-run: `TS3_MACHINE=ea-laptop TS3_LAUNCH=ea node tools/harness/queue.ts tools/harness/queues/clouded-alarmcarry-store-1209-ea.json --dry-run`,
   which must be clean. Do not start it: the coordinator chains it.

## Step 3: open (remaining coverage)

- Global list (60 persisted sites, F3): `GameObject.Dispose` calls `AlarmManager.Global.OnDispose` only for Sims. A lot object's
  Global timers survive the drop with a dead owner, and `Simulate` drops them at their fire. Capture them from `AlarmManager.Global`
  (owner in the page vector, same rules). Remove the stale timer at capture (private `InternalRemoveAlarm(Timer, bool)` or
  `RemoveAlarm(handle)`) so that its later drop cannot take the restored one with it (same handle). Re-insert on Global at page-in.
  Use a sibling switch or the same switch; same exemptions.
- Other managers (114 sites): sort them in the census CSV (`tools/clouded-mutation-census.ts --csv`). Most are
  `sim.LotCurrent.AlarmManager` / a situation's manager owned by a Sim (never carried: Sim scope) or another lot's manager. Only
  the ones whose owner is a paged object are carryable; classify by owner first, then carry those with the same capture.
- Component-target callbacks: remap the `ObjectComponent` by type on the new owner. They are counted in `target-skip` today.
- Update the study's §2 counts and the census `classify()` (`GAP (global)` -> `carried`) together with selftest cases.

## Counts now

Found 603. Re-cloud: covered 308 (298 carried + 10 startup). Gaps: 60 Global, 114 other managers. Born: 3 replayed, 52 once, 537
n/a (only exist once a Sim acts).
