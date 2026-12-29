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

## Still open (full text of 3-8 is in the first agent's prompt; all read, not fixed)
- 3 BsGroupLoaded: see above; whether object groups load during play is an undecided RE question.
- 4 real by reading. CloudedSaveBarrier.cs SbRun: an unnamed save takes `gone` from the previous SaveRun.Cur.TargetGone.
  Fix: `name == null ? (last != null && !CnThere(last)) : !CnThere(name)`; in SaveRun.MoveReset also `Cur = new SaveRun();`
  (CloudedSaveGuardCore.cs near line 134; check ForHold users and the savebarrier test).
- 5 real by reading. CloudedBornScript.cs BsBind: `sBsHeld.Remove(index)` runs before the bind. Remove it only after
  AddObjectPostLoad returned (or the id already has a logic); rethrow ResetException.
- 7 real by reading. CloudedBornUrn.cs BuPark: move `sCiHeld[...]` and `sBuParked[p.Guid] = p` to directly after DetachObject;
  BuReset also sets `sBuMarkSims = null`.
- 8 not traced (save snapshot matches GUID only; also match the save clock, only if small).
