# managed-born-review-1229 handoff

Base 8cb94ce3cb. Code reading only, no game run.

## Done
- Item 1 (CloudedBorn.cs forced replay): real by reading. Catch per lot in CbSaveFlush and CbRunChecks. Commit 7b8e7d8c5f.
- Item 6 (pre-start lots replayed by a forced save): real, same commit.
- Item 2 (second trip-home request): real, commit ae877790db. Automatic ends that can ask again while the hold runs
  [inferred]: Household.OneDayPassedVacationUpdates (GameStates.UpdateTelemetryAndTriggerTravelBackToHomeWorld),
  the last Sim's early departure, TimePortal. PlayerMadeTravelRequest is only set inside EA's ReturnFromVacationWorld,
  which our task has not reached yet during the hold.

## Left
- Item 3 (CloudedBornScript.cs:63 BsGroupLoaded): not decided. Hook is LoadSaveManager.ObjectGroupLoaded
  (CloudedBorn.cs:373); native calls ScriptCore BeginLoadObjects, which makes a new mObjectGroupReader per load.
  Whether that happens during play is native; see docs/370 near lines 261, 3480, 7134-7161 and docs/399 line 794.
  BsCapture resets all held state (BsReset), so if it does happen the finding is real. Proposed guard
  `if (sCbWorldStarted) return;` (false again at world quit/load: CloudedBorn.cs:490, :558; true at :3554).
- Item 4 (CloudedSaveBarrier.cs:431 / SaveRun.Cur; CloudedSaveGuardCore.cs:134 MoveReset). The save-review branch
  also edits CloudedSaveBarrier.cs (near :617): keep the edit small.
- Item 5 (CloudedBornScript.cs:181-197): index removed before the bind; keep it until success.
- Item 7 (CloudedBornUrn.cs:219-229, BuReset :49,60).
- Item 8 (CloudedBorn.cs:3224-3243).

## Tests run (all rc=0)
saveaudit, travelhold, pageincollections, cloudedworldtypes, cloudedidentity, cloudedcensus, bornensure (see report).
Not run: selftest-all, gate. Other tests that read CloudedBorn.cs were not run.
