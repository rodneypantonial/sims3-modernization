# recloud-slices-1231 handoff (2026-12-31, part 3 stopped at the context cap)

Branch `feature/recloud-slices-1231`, pushed to dev. Not gated, not merged, NOT RUN in game.

## Done
- Statics scan and page set in 5 ms steps (`cloudedrecloudstaticsslice`, `cloudedrecloudpageslice`, both ON).
- Commit recheck now also reads the parent of every world object and seeds those parented to a vector or first-linked object
  (a child on a bone or non-containment slot, not in the lot's ids, was on no list: by reading, it could be missed and be
  destroyed with its parent without being in the page). Test, wiring mutant, 2 core mutants. `recloud: page-recheck` logs `world-us=`.
- Restored LF line endings of `RecloudTest.cs` and `fix-ledger.jsonl` (the port had flipped them to CRLF).

recloud suite with these changes: 594 checks pass, 1 of 274 mutants survived (equivalent, then removed with a comment). Rerun it for the clean count.

## Part 4 (stopped at the context cap)
- World parent read made cheaper: `Slots.GetParentId` instead of `o.Parent`; docs/12391 has the cost estimate (11k objects about 6-17 ms, 60k about 35-95 ms, not measured). docs/51 sec. 888 and docs/12391 updated.
- Dropped mutant checked by reading: equivalent (ClassifyLinked takes every InVector node; a later vector object is a seed, so a new line). A direct ChildOfPage check was added to RecloudTest.
- Recloud suite on this tree was still running at the commit: log `recloud-slices-recloud.log` (worktree root). Expect 0 survivors of 273. NOT recompiled since the source change.

## Left
1. Suite result above.
2. Compile ts3fixes (EA 1.69, Steam 1.67) and ts3agent.
3. Suites one at a time: recloudtrigger, frozenpageout (3 known fails, compare with base), hbsail, cloudedspawngate.
4. Queue from `recloud-commit-sizes-rerun2-1230-ea.json`, pins of this branch (needs builds registered as `<kind>.recloud-slices-1231`, lineage clouding-release; check which asi the branch needs). Its forbid `recloud: out ... (refused|fail|FAIL)` must let `page set changed while sliced` through so refusals can be counted against commits (check where the recheck refusal is logged, near CloudedRecloud.cs 2077-2165). Require `recloud: page-recheck us=` lines (HOLLOW without a re-cloud); forbid `recloud: page-recheck us=([2-9][0-9]{5}|[0-9]{7,}) `. `world-us=` is on the same line; commit step is on `recloud stage=done max-step-us=`. Dry run, `test-audit.ts`, do not start.
5. Mutation record, then selftest-all and gate-check on the joined branch.
6. Untracked scratch `recloud-slices-*`, `build-recloud-slices-*.log`: not committed.
