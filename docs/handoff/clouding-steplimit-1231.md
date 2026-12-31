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

## Checks (2026-12-31, second agent)
- `build-fixes.ts` rc 0 with `TS3_REF_DIR=game-copy/assemblies-ea169` (EA 1.69) and with `game-copy/assemblies` (Steam 1.67: ScriptCore, UI and GameplaySystems hashes match the contributor's Steam zip).
- `cloudedmodplaced` was ours (the `finally` after `CbFinish`); regex now allows exactly that `finally`, b26feb331d.
- Red on base f1e9048594 too: `cloudeds2`, `cloudedtimestatue` (fill scan line lacked the `FevPageHold(id)` term in their regex), fixed in 77b9bd2df5. Still open: `cloudedcensus` (§220.4).
- Slow suites rerun with a long timeout, all rc 0: `cloudinggates`, `farsimshells`, `householdexempt`, `recloud`, `rhhousehold`, `saveaudit`, `savebarrier`.
- Mutants NOT run (lane runs refused). Native not touched. No game run, gate-check, `selftest-all`, registered build, PLAN.md or docs/index.md entry.
