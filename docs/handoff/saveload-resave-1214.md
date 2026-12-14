# Saves after a save-load deferral: handoff 3 (2026-12-14)

Branch `bugfix/saveload-resave-1214` from d36df9111. State: built and registered, suites green, native full selftest and all marker mutants still to run.

## Written
1. **Binds read before the call** (`clouded.cpp` `ClLoadNowImpl`): the page-in call is on its own line. Case and mutant are in.
2. **The guard's lists** (`CloudedSaveBarrier.cs`, `CloudedBorn.cs`): `SgShortReset` runs only in `CbWorldQuit`, no longer in `SbReset`, which `CbWorldLoaded` also reaches. Save, Save As, queued and travel saves pass the one barrier write that asks the guard. New gap found and closed: `ThWork` / `ThLeft` (`CloudedTravelHold.cs`) did not count `sSgNoScript`, so a trip or town move was not held for such a lot. A travel save itself is still written once EA runs it (existing rule, unchanged).
3. **-21 in the workday job**: `ClPageInEnd` judges a deferred lot by the object ids the save wrote for it (`ClDeferWhole`): the same set or -21, also for one object too many. Without an id line the row's count decides, as before. `saveload ids-differ` names a difference. Managed asks the same list (`SgRowLost`, `DeferRow` 4 and 5) right after the page-in (`CbCheck.RowLost`, judged in `SgPageShort`) and after load-now (`SgRowShort`).

Third object: five lots (stage lines `objects=2 native=3 random=1 late=1`), taken out by `CbLateObj` (loose Spirit, footprint Null, pole or station piece). No log line shows its class. The `parts` line now ends with `late-objs=[class id key hidden parent]` (`CbLateName`); the creator is only in the `clouded-create` line of the session that makes it.

## Done in handoff 3
- Set `savedefer2-1214-ea169` (asi 0.36.366-savedefer2, fixes; ini and agent bytes of savemark-1214b-ea169) and `ts3fixes.package.savedefer2-1214-steam167`, built at c80da17be. Retail native compiles (not registered).
- Green: saveguard (25 shapes), cslreader (37/37 mutants), travelhold, cloudinggates, savebarrier (7/7), recloud, frozenpageout, cloudedsliced, cloudedcensus (11 mutants). EA `selftest.exe --clouded` passes.
- householdexempt failed on two unlisted sites of the base (`CdPlaceholders`, `CloudedCreate.cs`). Reviewed (a household lot or an unknown active household pages in) and listed; **not rerun**.
- The Steam native selftest did not compile (a lambda hid `lot`, `clouded-test.h`); fixed in a701da82a, **not recompiled**. The product asi sources did not change.
- EA full native selftest stops in MonoThread M5 (access violation); `docs/handoff/beside-skip-on-ea-1213.md` names the same stop, not looked at again here.

## Next
1. Run the waiting job: scratch `rs2/run.sh c` (householdexempt, Steam and EA native with full selftest and `--clouded`, then the marker mutants of CloudedTravelHold, CloudedSaveBarrier, CloudedSaveGuard and clouded.cpp; result `rs2/c.log`). It was still waiting for the machine when this was written; check that it is not running before you start it again. It edits product files while a mutant is in: no build and no `git add -u` beside it.
2. The mutant "retried lot not noted for re-cloud" (CloudedSaveGuard.cs) has two places; only the first is mutated (so in the base too).
3. Point 3 of the task is only half done. Looked at: the argument order in `ClPageInPrep` / `ClPageInEnd` / `ClLoadNowImpl` (no second case found). Not looked at: whether `CbWorldLoaded` clearing `sCbHhBorn`, `sCbMust`, `sCbFails` loses a protection set during the load.
4. Queue `save-savedefer-1214-ea.json`: in `sv-mbx-guid` only, move `defer-match NO` from forbid to require (the job swaps the guid) with a regex case; the other jobs keep the forbid. Order: guid, workday-resave-on, smoke, twogames. Forbid `saveload ids-differ` and `saved-ids lost=`.
5. Repin the queue to `savedefer2-1214-ea169` (asi version read-back too), then selftest-all and `gate-check --base d36df9111`.
6. Which test builds that were given out contain 1 and 2 (1212e, 1214, fs16): not checked.
7. Open from handoff 1: the +41 / +31 objects between the kept MbxA saves are not explained and the workday saves are not compared, so "no save damaged" is not shown.

Assisted with AI
