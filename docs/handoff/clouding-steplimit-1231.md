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

## Step line format (for repros; built)
One line per outermost step over 50 ms in ts3native.log (a log prefix may precede it, so match unanchored):
`clouding-step: ms=<%.1f> path=<name> lot=0x<16 hex> objects=<n> state=<play|pause|load|save|unknown> inner=<a>b, or -> inner-ms=<%.1f>`
Example: `clouding-step: ms=250.5 path=cb-step lot=0x0000000000000000 objects=0 state=play inner=run-checks>pagein-finish inner-ms=220.0`
Regex: `clouding-step: ms=([0-9.]+) path=(\S+) lot=0x([0-9A-F]{16}) objects=(\d+) state=(\w+) inner=(\S+) inner-ms=([0-9.]+)`

Declaring a limit: NOT BUILT YET. Planned job key in the queue JSON (queue.ts rejects unknown keys today, so do not use it before
it lands): `"stepLimit": { "maxMs": 300, "why": "reason text" }`; no key = 200.

## Plan for the open items (worked out by the third agent, no code changed)
- Time shared callees, not each caller: rename the CbPageIn body and time it in a `CbPageIn` wrapper (path `pagein`; covers save,
  travel, recloud-in, unit and harness calls). Anchors to move: `static bool CbPageIn(` in selftests cloudedsliced, cloudedcensus
  (:60, :639), cloudedspawngate, csldeferredcatchup.
- `SpiSliceRest` path `flush`; `UdTick()` call (CloudedBorn.cs:3116) path `desim` (holds DrTick return and UhTick take);
  `CbFinish` call at CloudedRecloud.cs:3151; `RtCheckWhole` (single return) `sim-check`; move `CbListStep(now)` inside the cb-step
  try (cloudedlistowed pins that text).
- Far frame: time the `FsFrame()` call at FarSimShadow.cs:211 as `far-frame`; split a `CsTick()` (summary part of CsRoot) and call
  it there too, so a far-only job writes a summary. Inner: `far-t4` (Ft4Frame; farview pins `Ft4Frame(now);` order) and `far-scan`
  (the FsOne slice + FsPassEnd block).
- Verdict (queue.ts beside `simCheckMax`, over `ruleLog`): state play or unknown over maxMs = FAIL; over 50 = REPORT with worst;
  clouding work lines (`cloudedborn: `, `clouded-sliced`, `recloud`) but no `clouding-step summary:` = HOLLOW; add `stepLimit` to the
  Job type and JOB_KEYS with validation. Jobs on builds older than this lane have no summary: they need the key or will read HOLLOW.
- Repro: `public static string CloudingStepHarness(string ms)` (reflect_call, clamp 1000): busy wait inside CsBegin / CsEnd(kRepro);
  smoke job with `expectFail` + `expectFailSeen` on `clouding-step: ms=.* path=repro .* state=play`.
- Native flush line: native cannot tell the state; left open.

## Fourth agent (2026-12-31): this replaces the item 3 and 4 notes above
- Item 3 BUILT (6a59747e1a): `stepVerdict` in `tools/harness/queue.ts`; job key `stepLimit: {maxMs > 200, why}` is now accepted.
  play or unknown over the limit = FAIL; all step lines listed; a job expecting clouding work (stepLimit key, "cloud"/"desim"/"far-sim"
  in id, logRequire or run, or re-cloud work lines) with no `clouding-step summary:` = HOLLOW. `queue.ts --self-check` rc 0, the four
  new mutants killed (run by hand on a copy of each replacement, 600 s each).
- Item 4 HALF (721bf8356d): harness op `CloudedBornCheck("stepstall:<ms>")` (1 to 1000 ms, path=repro, test only). `build-fixes.ts`
  rc 0 for Steam 1.67 and EA 1.69 (`TS3_REF_DIR` must be an ABSOLUTE path).
- LEFT for item 4: (a) repro `cloud-step-stall` in `tools/harness/repros.json` (save Baseline-SV-Spring): `set_speed` `{"speed":"normal"}`,
  then `reflect_call` `{"path":"Ts3Fixes.Fixes.CloudedBornCheck","args":["stepstall:250"]}` with mustMatch `^cloudedborn: stepstall 250 ms$`.
  (b) Build the EA package (last EA run leaves it at `build/ts3fixes.package`), copy to
  `game-copy/ts3fixes.package.steplimit-1231-ea169`, register with `tools/builds.ts add` then `register steplimit-1231-ea169 --lineage clouding-steplimit`.
  (c) Queue `tools/harness/queues/cloud-step-stall-smoke-1231-ea.json`, modelled on `grave-save-1231-ea.json` (asi, iniBase, agentPackage
  `clfinal1231d-ea169`), `gateBranch` this branch, job: `expectFail: true`, `logRequire` and `expectFailSeen`
  `clouding-step: ms=[0-9.]+ path=repro .*state=play`, also require `clouding-step summary: `, regexCases for both.
  (d) `queue.ts <file> --dry-run`, `test-audit.ts`. Do not start it. (e) Rerun selftests that anchor on `CloudedBornCheck` / `CloudedStep`.

## Open (unchanged)
Rest of item 2: visitor check, far-Sim frame and scans, far take and return, direct page-ins; native flush lines. Also `cloudedcensus`
red, mutants of items 1 and 2, gate, PLAN.md and docs/index.md entries.

## Fifth agent (2027-01-01): far frame timed (replaces the far-frame plan line above)
- `far-frame` = the whole `FsFrame()` in `FsTask` (via `CsRoot`, so a far-only world writes summaries); inner `far-t4` (Ft4Frame)
  and `far-scan` (FsOne slice + FsPassEnd, or pending poll). Path codes 13 and 14 added.
- Checked: `build-fixes.ts` rc 0 on EA 1.69 and Steam 1.67; selftests costlines, farview, farsimshells, farsimown, worldquitreset,
  farschoolbus, farsimbuffs, farsimsearch rc 0. Not run in game.
- Serial run of the anchored suites before this change: 83 green, 1 red: `cloudedcensus` (§220.4, movie-set mark tables).
  It is the open red above; `selftest-all` is therefore NOT at 0 FAIL and this is a WIP commit.
- Still open: item 4 (b) to (e), rest of item 2 (visitor check, far take and return, direct page-ins, flush), mutants, gate,
  PLAN.md and docs/index.md entries.

## Sixth agent (2027-01-01): rest of item 2, verdict paths (replaces "Not built", "Open" and the sites above where they differ)
- Timed: `sim-check` (`RtCheckWhole`, from the caller's Sim list on), `far-take` (`UhTick`), `far-return` (`DrTick`), `pagein` (`CbPageIn`
  wrapper, body now `CbPageInNow`), `flush` (`SpiFlushAll`, `SpiSliceRest`), `recloud` for a direct `RcOut` outside `RcStep`, `page-all` for
  the multi-lot loops `RhPageRows`, `CbShellPageIn`, `MtNeed`; `CbFirst` from its first line; `CbListStep` inside the frame.
- Native: `path=native-flush` for a flush by EA's own lot load (state unknown = judged as play) or save (state save). It is not in the
  managed summary. If managed code causes that lot load inside a timed step, both lines show the same freeze.
- Summary: a path that never ran reads `-`. Verdict: `stepLimit.paths: [..]` = expected paths, never reported = HOLLOW; without the key
  only `cb-step or far-frame` is required. No existing queue lists paths yet.
- Not timed as one step (each page-in is timed alone): loops in `CloudedWorldTypes.cs` (cause-effect pass, descendant pick),
  `CloudedSaveGuard.cs`, `CloudedSaveAll.cs`, `CbHolderFind`. Not checked: other clouding tasks and event handlers without a page-in.
- Stall repro and smoke queue exist (95e8b9879b); left: EA build, register, pin `fixesPackage` on both jobs, dry run (no result seen here).
- Checks: both managed editions and native build + selftest rc 0; `queue.ts --self-check` ok. `recloud` timed out under load (150 s): rerun.
  `cloudedcensus` not rerun (known red), its two anchors changed to `CbPageInNow`. New mutants not run.
- Left: the above, `selftest-all`, gate-check, PLAN.md and docs/index.md entries.

## Seventh agent (2027-01-01): page loops timed as a whole (items 1 to 3 of the last plan)

- New paths `save-pages` (19) and `event` (20) in CloudedStepCore. `event` has no user yet.
- `page-all`: PassHook's loop, PickHook (released body kept as PickHook_v037), CbHolderFind.
- `save-pages`: ScPageInAll, CslPageInDeferred, SgRetry with SgLastTry, RcSavePageInAll. One shared step (CsSaveOpen / CsSaveClose,
  CloudedStep.cs): SgRetry and RcSaveWait close it before a wait and open a new one after it, in a finally.
- stepVerdict reads path `save-pages` as a save, whatever its state.
- ChooseLotHook: an earlier commit here changed its body and `hookbodies` was red; the released body is kept as ChooseLotHook_v037.
- Checks: costlines, saveguard, hookbodies, queue.ts --self-check green. oldframes timed out at 280 s (no verdict).

Open:
- The `// mutant:` lines (saveguard, costlines, queue) are written, not run (gate-check.ts --run-mutants).
- Not run: oldframes to its end, waitinglocals, the other suites that read the changed files, recloud, cloudedcensus, both compiles.
- Double line: no managed reader of spFlushes was found (it is only written, clouded-sliced-ops.inl:286). Neither line prints a flush
  number, so nothing was changed and both lines stay.
- Handlers (path `event`), not built: one line wrappers for CbWorldLoaded, BsGroupLoaded, HsWorldLoaded, HmLotChanged, RhHhOnMapView,
  FevWorldLoaded, FevScanAll (alarm), FevDueNow, FarHubMode, FarHubTask (body before its Sleep), FsbHeldTick, LsPass (LostSim.cs), and
  the CloudedOtherSimsSituationScope.cs:104 task after its SfWait.
  Tests read the text `+= BsGroupLoaded;`, `+= HmLotChanged;` and the body of FsbHeldTick: keep the names on the wrappers, rename the
  bodies, and point farschoolbus/run.ts at the new body name. FarHubTask.Simulate and FsbTask.Simulate sleep: check oldframes.
  Skip, they yield: FlKickTask (CloudedFestivalLots.cs), HsRunTrip (CloudedHbSail.cs).

## Eighth and ninth agent (2027-01-01): handlers timed, red suites fixed (replaces the "Handlers" bullet above)

- Handlers timed (path `event`): CbWorldLoaded, BsGroupLoaded, HsWorldLoaded, HmLotChanged, FevWorldLoaded, FevScanAll, FevDueNow,
  FarHubMode, the far object lane step (FoStepTimed), FsbHeldTick, LsPass.
- Untimed (gap): `RhHhOnMapView` (oldframes: can sleep yes, and saved frames hold it), the `CloudedOtherSimsSituationScope.cs:104`
  task after its SfWait, `FlKickTask` (CloudedFestivalLots.cs), `HsRunTrip` (CloudedHbSail.cs). The last three yield.
  Also untimed: `FarHoldSweep` and the rest of `FarHubCore.Frame` (released saved frames can hold both, and `FarHubTask.Simulate`).
- A saved frame names a method: keep the released body under its name and attach a separate `...Timed` wrapper (CbWorldLoadedTimed,
  BsGroupLoadedTimed). `FarHubTask.Simulate` sleeps: keep it and those callees unchanged.
- Test pins that followed renames: saveaudit `SgRetryRun`, waitinglocals `PickHook_v037` and `RcSavePageInRun`, cloudinggates
  indentation of the refused flush, CsSaveOpen / CsSaveClose stubs in savekept and recloud.
- `cloudedcensus` stays red (§220.4); a6f84e250c in the join fixes it.
