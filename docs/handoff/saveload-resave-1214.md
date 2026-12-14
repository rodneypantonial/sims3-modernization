# Saves after a save-load deferral: handoff 2 (2026-12-14)

Branch `bugfix/saveload-resave-1214` from d36df9111. State: code for all three points written, NOTHING compiled, no suite, no mutant and no gate run. The suites below fail until their stubs are updated.

## Written
1. **Binds read before the call** (`clouded.cpp` `ClLoadNowImpl`): the page-in call is on its own line. Case and mutant are in.
2. **The guard's lists** (`CloudedSaveBarrier.cs`, `CloudedBorn.cs`): `SgShortReset` runs only in `CbWorldQuit`, no longer in `SbReset`, which `CbWorldLoaded` also reaches. Save, Save As, queued and travel saves pass the one barrier write that asks the guard. New gap found and closed: `ThWork` / `ThLeft` (`CloudedTravelHold.cs`) did not count `sSgNoScript`, so a trip or town move was not held for such a lot. A travel save itself is still written once EA runs it (existing rule, unchanged).
3. **-21 in the workday job**: `ClPageInEnd` judges a deferred lot by the object ids the save wrote for it (`ClDeferWhole`): the same set or -21, also for one object too many. Without an id line the row's count decides, as before. `saveload ids-differ` names a difference. Managed asks the same list (`SgRowLost`, `DeferRow` 4 and 5) right after the page-in (`CbCheck.RowLost`, judged in `SgPageShort`) and after load-now (`SgRowShort`).

Third object: five lots (stage lines `objects=2 native=3 random=1 late=1`), taken out by `CbLateObj` (loose Spirit, footprint Null, pole or station piece). No log line shows its class. The `parts` line now ends with `late-objs=[class id key hidden parent]` (`CbLateName`); the creator is only in the `clouded-create` line of the session that makes it.

## Next
1. Suite stubs and cases:
   - `saveguard/SaveGuardTest.cs`: `CbCheck.RowLost`, `CbCheck.Why`, `CloudedIc.Version` and `CloudedIc.DeferRow`; cases for lost, back again, unknown list, taken later by a Sim, load-now.
   - `saveguard/run.ts`: the shape "reset at world quit" looks for `SgShortReset` in `SbReset`; it must now require `ScReset(); SgShortReset();` in `CbWorldQuit` and no other caller. Add a case that the lists survive `CbWorldLoaded`, and a mutant that puts the reset back into `SbReset`.
   - `cslreader/CslReaderTest.cs`: stub `SgRowShort`, case "load-now calls it only for lots that are in", mutant.
   - `travelhold/run.ts`: shape that both functions count `sSgNoScript`, two mutants.
2. Native selftest (new block after the `DeferRow` 5 case in `clouded-test.h`; may need `<initializer_list>`), then all `// mutant:` lines of the changed files.
3. Point 3 of the task is only half done. Looked at: the argument order in `ClPageInPrep` / `ClPageInEnd` / `ClLoadNowImpl` (no second case found). Not looked at: whether `CbWorldLoaded` clearing `sCbHhBorn`, `sCbMust`, `sCbFails` loses a protection set during the load.
4. Queue `save-savedefer-1214-ea.json`: in `sv-mbx-guid` only, move `defer-match NO` from forbid to require (the job swaps the guid) with a regex case; the other jobs keep the forbid. Order: guid, workday-resave-on, smoke, twogames. Forbid `saveload ids-differ` and `saved-ids lost=`.
5. Builds EA 1.69 and Steam 1.67 managed, EA and retail native through the scratch `capped.ps1`, one at a time, after the two v0.3.5 agents. Register the EA set, repin the queue, then selftest-all and `gate-check --base d36df9111`.
6. Which test builds that were given out contain 1 and 2 (1212e, 1214, fs16): not checked.
7. Open from handoff 1: the +41 / +31 objects between the kept MbxA saves are not explained and the workday saves are not compared, so "no save damaged" is not shown.

Assisted with AI
