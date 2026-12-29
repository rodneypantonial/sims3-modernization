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

## Second agent (context cap)

Fixed by reading, commit "cloudedborn: second review findings" (no new behaviour test yet: add them, shown to fail without the fix).
The seven findings of agent a144cdba08db19456 (P1-P7):
- P1 CbDropKeepTwins records sCiTwinDropped, so holders keep the original.
- P2 a held or non-empty-inventory twin candidate is kept. Kept-spawn and mark ids are NOT excluded: the docs/370 219.9 twin may carry a world-file id.
- P3 sCbKeepLive cleared at world quit and before each page-in.
- P4 mark lists cleared when a world load has another game guid (sCbMarkGuid, refreshed at each save).
- P5 CbPageAll catches per lot, ResetException goes through.
- P6 both twin drops use CbDestroyGated.
- P7 CbMark records keep ids (Mark 6) and mark lists before the calls that can throw.
Not compiled against the EA DLLs: check tw.InInventory / tw.Inventory.IsEmpty with the managed build.

## Third agent
- 4 fixed (94a784bb0e): unnamed save asks `!CnThere(last)`; `SaveRun.Cur` reset in MoveReset. Cases in SaveOverlapTest.
- 5 fixed (2f895518e8), 7 fixed (9f3892c216), P1-P7 tests (c6c70e40e1): tools/selftest/bornreview.
- Mod compiles against the EA DLLs; `tw.InInventory` / `tw.Inventory.IsEmpty` compile.

## Still open
- 3, RE question (not solved): in TS3W.exe, does any caller of ScriptCore `LoadSaveManager.BeginLoadObjects` (new
  `mObjectGroupReader`, then `ObjectGroupLoaded`) run while a world is already playing (after `OnWorldLoadFinished`,
  e.g. lot import, household move-in, travel companion load), or only during a world load? Start: docs/370 near lines
  261, 3480, 7134-7161 and docs/399 line 794. If it runs in play: `BsGroupLoaded` (CloudedBornScript.cs) calls BsCapture,
  which resets all held state; guard `if (sCbWorldStarted) return;`.
- 8 not traced: the save snapshot (CloudedBorn.cs, the pre-save snapshot / CbSnapClear users) matches by GUID only; check
  whether a snapshot of another save of the same game can be taken as current, and if so also match the save clock.
- P4 rest not traced: CbMarkDataFor keeps the mark lists for another save of the same game guid (an older save loaded in
  one session reads newer lists: sCbMarkIds, sCbMarkLv, sCbMarkOut).

## Needs a game run
Save As then plain Save (safety copy taken again); travel / town switch then save; born new game urns and script-state
binds after page-in; keep-twin drop.
