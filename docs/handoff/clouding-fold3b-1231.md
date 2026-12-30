# clouding-fold3b-1231: state at the context cap (2026-12-31)

Worktree C:/ts3wt/clouding-fold3b-1231, branch merge/clouding-fold3b-1231, base 23a40db702. Not pushed. No gate, no game run.

## Done
- b08cf593f9 merge proof-lines-1231 (bd1d0ff70a). 2576c33fb0 wiring check for the part two B lines (fails with `RcProofLine(s, defer);` removed).
- 0955091601 merge proof-npccancel-1231 (c05ae661bb). repros.json by id, 2328 to 2329, 0 lost (our proof-j3-recloud-sv kept, theirs for the two walk-stale entries and the new job). builds.json 3107 to 3108. gateBranch of both queues = merge/clouding-final-1231.
- e807c32645 compiled test exe limit: testPasses never under 300 s; four direct 60 s runs raised.
- rc=0: cloudeddeeds, cloudedmovein, cloudedtwinslot, saveguard, cloudedini, rhquery, cloudedcensus, fixes-require --self-test, check-docs-code.

## slcancel (not merged, waits for its gate PASS)
7ccd68c079 is not in the release build under any commit (no ClSlReap / ClSlMade / LooseId; ClSlCancel destroys nothing). Trial merge (aborted): 20 files, +2092/-24 against the merge base; conflicts PLAN.md (2 hunks), tools/harness/repros.json (1 hunk).

## Left to do
1. recloud and recloudtrigger selftests: stopped before they finished.
2. test-audit `--at write` on proof-npccancel-1231-ea and recloud-walk-stale-forced-1231-ea: hit my 110 s timeout (rc=124), rerun with a longer one.
3. fix-repro-check rc=1: `recloudrefusalrelease: exempt but covered by far-homewake-refuse-sv: drop the exemption` (tools/harness/fix-repro-check.ts:139). Both sides of it are already in 23a40db702.
4. Coordinator addition: merge 116a60e7f6 into this branch; rerun checks of the touched files, fix-repro-check, test-audit at write for changed queues; fast-forward merge/clouding-final-1231 in C:/ts3wt/clouding-final-1231 to the head and push that branch to dev (memory dev-remote-personal-token.md; no force, never master/main). Stop if no fast-forward. Do not merge slcancel before the gate PASS.
5. resort-staff-1228-ea is only partly replaced: release-resortstaff-ea has smoke and keep, not resortstaff-off and resortstaff-sell. So do not retire it as a whole (the usual way would be `"repin": false`). proof-shopstock and homewake-force pins wait for the final set.

## Open, not changed
Direct exe runs with a 20 s limit (bornensure, bornreview, clearnpc, cslreader, petstock, savekept, travelhold) can fail the same way on a busy PC.
