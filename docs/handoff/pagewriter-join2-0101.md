# Lane pagewriter-join2-0101: merge of 2b65a396ae into the page writer branch (2027-01-01)

Branch `merge/pagewriter-join2-0101`, worktree `C:/ts3wt/pw-merge-0101`, from 303a684e28. Logs: `C:/ts3wt/_selftest-logs/pw-merge-0101-*`.

## Done
- Merge committed. `node tools/setup/build-fixes.ts`: exit 0, refs-resolve 0 unresolved (log `pw-merge-0101-fx.log`).
- `CloudedRecloud.cs`: RcGenQuiet / RcGen(id, note) kept with join2's sRcOurs block; RcDropFacts call kept (join2 moved AcRunning above);
  OutWrite uses sl.Census, sl.Same and `| failBit`; RcDropRecord / Due / Out kept, RcSliceTimers takes join2's comment.

## Left
1. Own-page path (`why == null && PwOn()` in RcOutIter) returns before join2's new commit gates, so it lacks them:
   `RcPageRecheck` (join2 slices the page set over steps: `cloudedrecloudpageslice`; without it the own page can be built from a stale
   `kinds` / `kept`), `RcPetSettle(id, lot)`, `AcRefusal(lot)`, and the SameIds census check. Decide where each goes in `pl.Gates` / `pl.Confirm`.
   `sRcFailAfter` and `RcTaskAfterFail` are EA-path only. Then reread both sides once for other lost lines (not done).
2. `ts3addr-ea169.h` / `ts3addr-retail167.h`: join2's side taken as is. Regenerate with `tools/addr-codemod.ts gen` (no map CSV found in
   `out*/exe-addr-map/`) and check that no page writer address is lost.
3. `tools/harness/repros.json`: rebuilt by id (join2 rows plus our `pw-shadow-sv`), written as JSON.stringify(rows, null, 2); check that `sweep-*` is last.
4. Step 2 not started: pins (cloudedspawngate, cloudedidentity, resortstaff, keepkinds, bornensure), icguard (PwCheckNative::Stamp, Hash; count 11),
   swapinvoke (RecloudWriteSliceRecords.cs:106,156,214), farobj (same file), hide-spawns, fix-repro-check (cloudedownpage, cloudedownpageshadow in
   PatchHandlers.cs), proven-fixes excluded block, selftest-lock SCANS, check-docs-code (docs/handoff/pw-take-review-1231.md:65), tuned-gate-check.
5. Step 3: native builds (EA, Steam, retail) not run, so the C++ merge is uncompiled; no suite run. Also run pagewriter/run.ts, adapter.ts --mutate,
   savebarrier, recloud, householdexempt, simrows, frozenpageout and the suites expected fixed by join2.
