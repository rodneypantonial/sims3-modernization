# Handoff: clouding step limit (2026-12-31)

Branch `feature/clouding-steplimit-1231`, worktree `C:/ts3wt/clouding-steplimit-1231`, based on `merge/clouding-join-1231` f1e9048594.
Rule: a clouding or far-Sim step in play blocks the main thread at most 200 ms, target 50 ms; over 200 ms blocks the release.
Cause list: `clouding-freeze-inventory-1231.md` in the ts3wt `_selftest-logs` folder.

## Built (item 1, and part of item 2)
- `CloudedStepCore.cs` (pure): nesting, longest inner chain, totals, state rule, texts, mutant markers. `CloudedStep.cs`: clock, state, log.
- Over 50 ms, outermost step only:
  `clouding-step: ms=250.5 path=cb-step lot=0x.. objects=7 state=play inner=run-checks>pagein-finish inner-ms=220.0`
- `clouding-step summary: at=start|minute|quit over50=N yielded=N <path>=<longest ms> ...`: first frame of a world, once a minute, world
  quit. The last line of a world holds its totals; they start again at world quit, so a job with a reload has several. Path times in the
  summary count nested and paused steps and have no state: judge by the step lines, not by the summary.
- `state`, read when the step ends: `save` = `OptionsModel.SaveGameInProgress`; `load` = `LoadingScreenController.IsLayoutLoaded()` or the
  world / game shutting down; `unknown` = save barrier alone, travelling, world not started, a mode other than live or Edit Town, or a read
  that threw; `pause` = game speed Pause; else `play`. The save barrier alone is not `save`: a trip hold sets it before any screen
  [inferred from the SaveFreeze callers; no run yet]. A save's work before EA sets its flag can therefore read as unknown [inferred].
- Timed: whole CbStep (`cb-step`; must-loads, fill and `CbScan` are inside it), CbRunChecks, CbFinish (the call in CbRunChecks), SpiRestore,
  SpiSlice (2 frame calls), RcStep (`recloud`), CbPageAll, CbFirst, choose-lot (before EA's dialog, which sleeps), `Ft4Frame` (`far-frame`).
- `objects` is filled only for restore and choose-lot (there it is the number of candidates); elsewhere 0.

## Not built
1. Item 2, rest: visitor check (`CloudedRecloudTrigger.cs:560`; name `sim-check` exists, no caller), the rest of the far-Sim frame
   (`FarSimShadow.cs`, around Ft4Frame: FsOne passes, FsPassEnd, VwFrame), far take and return (FarTake.cs, DesimReturn.cs), CbFinish from
   `CloudedRecloud.cs:3151`, CbListStep, direct CbPageIn calls outside CbStep, `SpiSliceRest` outside CbStep, the save and travel
   page-ins, native flushes (`clouded-sliced-ops.inl:243`; native cannot tell the state).
2. Item 3: verdict in `tools/harness/queue.ts` beside `simCheckMax`, with unit tests. play and unknown over 200 ms = FAIL, 50-200 ms =
   REPORT, no summary line in a clouding job = HOLLOW, per-job key with a reason text. Read all log copies (`ruleLogs(row)`).
3. Item 4: repro step that forces 250 ms (name `repro` exists, no caller), smoke queue, dry run, `test-audit.ts`.

## Checks (WIP commit, suites are RED)
- `build-fixes.ts` rc 0 for EA 1.69 references and for the default ones (`game-copy/assemblies`, taken as Steam 1.67, not confirmed), BEFORE
  the last edit (the CbRunChecks call in CbStep). After it both runs hit an 80 s timeout on the busy PC (rc 124): compile again first.
- Suites naming the edited files: 79 found, loop stopped part way, so the rest has not run. `bornreview` and `costlines` rc 0 after the fixes.
- `cloudedcensus`: its wiring failure was ours and is fixed; it now stops at "§220.4", whose test is also false on the base file.
- `cloudedmodplaced` (MpQueue must follow CbFinish in CbRunChecks): not looked at, probably ours (the CbFinish call line changed).
- `cloudeds2` and `cloudedtimestatue` (CbBackedOff / fill scan): not looked at, not compared with the base.
- Mutants NOT run: `run-mutants.ts` refuses on a lane (only the merger sets `TS3_SELFTEST_FULL`).
- Native not touched, not built. No game run, gate-check, `selftest-all`, registered build, PLAN.md or docs/index.md entry.
