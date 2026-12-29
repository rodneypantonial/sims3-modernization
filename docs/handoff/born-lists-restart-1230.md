# Born mark lists lost at a restart (bugfix/born-lists-restart-1230, base 7179e1350c)

State 2026-12-30: core edits made, NOT compiled, not tested, not built. Stopped at the agent's context cap.

## Claim (code read, not measured)
- `sCbMarkNoScript` (CloudedBorn.cs) is memory only, filled by the mark (CloudedBorn.cs ~809, CloudedHouseboats.cs ~368). `sCbEnsureBase` (re-cloud) is memory only and cleared at both world resets (~634, ~652).
- `CbWorldLoaded` never marks on a save load (`savedLoad = !GameStates.IsNewGame`, ~528); born rows come back from native's manifest.
- After a restart `CbEnsureBase` answers -1 (`via=none`); `EnsureState` reads that as 0, so a lot with any script-less object is `unbound` and held.
- Changed content: a paged-in lot's row is gone; a later re-cloud writes a new row from a new page-out count, so nothing stale.

## Designs
- A: count stored per row, beside the list. Done here in bits 23-30 of the row's existing `ext` word (skip list, manifests, page rows already carry it): value count+1, 0 = unknown, over 253 = unknown. No native or format change; older builds mask other bits.
- B: derive from the object's script class. No managed read of that found; needs native. Not taken.

## Done
EnsureBits / EnsureBaseOfExt (CloudedCore.cs); written at mark (born, houseboat) and after a re-cloud page-out (PagedExt, which the unit re-cloud now ORs instead of overwriting); read at page-in into `sCbEnsureList`; base order recloud, list, mark, none.

## Left
1. Check: `CbEnsureFromRow` is reached by every page-in path (unit, load-now, CloudedBorn.cs ~1492); `PagedExt` right after the page-out row exists (CloudedRecloud.cs ~2044); no other writer overwrites ext after it (grep PagedExt / MarkExt).
2. bornensure: BornEnsureTest cases (restart with marks, save load, second new game, ext 0 / ~0 = unknown, over 253, lost script still held); run.ts `need` at line 54 anchors `sl.FxSlots = fxSlots;...\n sCbEnsureBase[id]` and now FAILS (one line added between: update the regex); line 73 mutant text now has the list line between; add mutants for the encode, the list branch, the clear and each writer.
3. Build EA 1.69 + Steam ts3fixes, builds.json (lineage), fix-ledger, PLAN.md, docs/51, design doc (pre-mortem, static review), index line.
4. Queue tools/harness/queues/born-lists-restart-1230-ea.json with control arm (see the task brief), dry-run, test-audit base 7179e1350c.

## Not covered
- Rows written by older builds stay unknown (held as before) until re-marked or re-clouded.
- Save-load deferred rows: native zeroes `ext` (clouded.cpp:2088) and staged rows write 0 (~4798); those lots still fall back to memory / none. Needs a native change.
