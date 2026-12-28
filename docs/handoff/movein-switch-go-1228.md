# Handoff: move-in and family switch always go through (2026-12-28, WIP)

Base ebdecdca7, branch `bugfix/movein-switch-go-1228`. No game run, no compile of the managed packages yet.

## Done
- Wait cut from 20 s to 2 s on both routes: `kCmiCeilingMs` (CloudedMoveIn.cs, also used by the Edit Town switch) and
  `CloudedPlayPickCore.kCeilingMs` (picker). Selftests cloudedmovein, playpick, movefix exit 0.

## Answer: EA's Apply while the target lot is still out
Not built: the move-in still refuses after the wait. Reading of the code, nothing run:
- `CbClearEnsure` (CloudedBorn.cs, `hhLot && !half`) returns -7 for the active household's home before it looks at what stands there.
  [verified, our source]
- It is only reached when native answered -7: any object on the lot beside its kept ones (`ClBeforeOk`, clouded.cpp). The native count
  is the lot object vector, which holds Sims too (docs/370). [verified, source and doc] A lot with the moved family, or with the
  EnsureLotObjects placeholders, therefore stays refused while the family lives there. [inferred: not run]
- EA's `Lot.MoveIn` calls `Mailbox.MoveIn` on the target. [verified, EA 1.69 IL]
- A save after that goes through the guard: one refusal, then a full copy of the old save and the write, possibly without the house
  (docs/handoff/family-switch-1227.md). The old copy keeps the house; nothing was found that brings it back into the new line.
  [inferred] After a reload the lot has a household, so it is not listed again.

## Proposed way (not built, needs a decision and a game run)
For a lot accepted through a move or "Yes": `CbClearEnsure` destroys nothing, marks everything standing (`CloudedIc.Mark(5, ...)`)
and lets the page load beside it, instead of returning -7. Then: copy (`KeepFrom` + op 19, as `SgCopyLoaded`), one notice, EA's Apply.
Risks: a second mailbox or trash can, walls loading around standing Sims, the census check holding the lot half loaded.
The same change would fix item 3 (objects placed after "Yes" block page-in). Look at `bugfix/lot-source-keep-1227` first
(head 2500ca613); it was not read.

## Left
- Family switch: a save started during the wait still returns "stay" with no word (`CloudedFamilySwitch.cs`, `FsMayLeave`,
  `SaveGameInProgress`); no-Sim case tells the player but does not pick another place.
- Item 3 (not fixed, described above).
- Whether the cloudedmovein step still exits 1 at 5b4528e17: not checked (passes here at this head).
- New mutant lines in cloudedmovein/run.ts ("limit 0.2 s", "limit 25 s") not run as mutants separately.
- Compile 1.67 and EA 1.69, design doc pre-mortem and static review, PLAN.md, fix-ledger.
