# recloud-slices-1231 handoff (2026-12-31, part 3 stopped at the context cap)

Branch `feature/recloud-slices-1231`, pushed to dev. Not gated, not merged, NOT RUN in game.

## Done
- Statics scan and page set in 5 ms steps (`cloudedrecloudstaticsslice`, `cloudedrecloudpageslice`, both ON).
- Commit recheck now also reads the parent of every world object and seeds those parented to a vector or first-linked object
  (a child on a bone or non-containment slot, not in the lot's ids, was on no list: by reading, it could be missed and be
  destroyed with its parent without being in the page). Test, wiring mutant, 2 core mutants. `recloud: page-recheck` logs `world-us=`.
- Restored LF line endings of `RecloudTest.cs` and `fix-ledger.jsonl` (the port had flipped them to CRLF).

recloud suite with these changes: 594 checks pass, 1 of 274 mutants survived (equivalent, then removed with a comment). Rerun it for the clean count.

## Left
1. Suites one at a time, background: recloudtrigger, frozenpageout, hbsail (pin updated, never run), cloudedspawngate.
2. Compile ts3fixes again (EA 1.69, Steam 1.67: `CloudedRecloud.cs`, `RecloudCore.cs` changed) and ts3agent (`PatchHandlers.cs`).
3. docs/51 sec. 888 and docs/12391 still say the recheck does not read every world parent: update. Measurement that
   shows whether the case occurs: `page-recheck ... diff=` lines > 0 in game. Cost of the new read: `world-us=`.
4. Mutation record. Queue: start from `recloud-commit-sizes-rerun2-1230-ea.json` (3 lots, repro `recloud-commit-sizes-sv`),
   pins of this branch, forbid `recloud: page-recheck us=([2-9][0-9]{5}|[0-9]{7,}) ` (200 ms; target 50), report
   refusals `page set changed while sliced` against commits. Dry run, `test-audit.ts`, do not start.
5. selftest-all, gate-check. Build and register (`<kind>.recloud-slices-1231`, `-ea169`, lineage clouding-release).
   Native sources differ from the commit of `ts3native.asi.recloud-commit-1230` (check which asi this branch needs).
6. Untracked scratch files `recloud-slices-*`, `build-recloud-slices-*.log` in the worktree root: not committed.
