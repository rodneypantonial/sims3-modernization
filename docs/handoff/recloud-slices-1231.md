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
- Recloud suite on this tree: rc=0, 595 checks, 273 of 273 mutants, wiring 54 of 54. NOT recompiled since the source change.

## Part 5 (compiles, suites, queue)
- Compiles rc=0, 0 errors: ts3fixes EA 1.69 and Steam 1.67, ts3agent. Outputs under `build/recloud-slices-*`, not registered.
- Suites rc=0: recloudtrigger (50/50, 129 checks), frozenpageout (wiring ok, no fail printed), hbsail (mutants 25/25), cloudedspawngate (wiring ok).
- Queue `tools/harness/queues/recloud-slices-measure-1231-ea.json` plus repro `recloud-slices-big-lr` (BigSave-LR). NOT RUN, pins OPEN, do not arm.
  Dry run refuses only the OPEN pins; with the clouding-final-1229 pins as stand-ins the only FAIL is the new `page-recheck` line and switches missing from that old build.

## Left
1. Register the merged build, fill `asi`, `fixesPackage` (and add `agentPackage`), dry run, `test-audit.ts --at write`.
2. Mutation record: not written. Since 2026-12-18 mutation records are needed at fold and master only; the merger runs `gate-check.ts --run-mutants` on the joined files.
3. selftest-all and gate-check on the joined branch.
4. Big-save job is [inferred]: that `recloud` puts out vacant homes of BigSave-LR with no sidecar has not been run.
5. Untracked scratch `recloud-slices-*`, `build-recloud-slices-*.log`: not committed.
