# homewake-port-1231 handoff

- Done: re-cloud placeholder retry merged (f2f1b3336a), unloaddesim pin updated for RtStay.
- Step 1 done (02ec298385, foldable alone): Ft4UnloadLot registers a placeholder turned take with sUhRelease.Taken for the lot being cleared; pinned in unloaddesim (failed without the fix). Other sUhNoPh sites (DirectSave load-direct, FarScene take, FarTake load hold, orphan placeholder) are not takes of a lot being cleared; FarTake confirm already registered at the take.
- Step 2 done: homewake-arm / homewake-recloud ops, verdicts, repros far-homewake-on-sv / far-homewake-off-sv and queue homewake-force-1231-ea169.json brought from bugfix/homewake-force-test-1230. The repro already had both steps. rerun24 port dropped. That branch has no gameplay-preconditions row for them.
- Open for the merger: build set and pins in the queue (every OPEN, pinReason, the version line in logRequire); the queue dry-run refuses until then. No fix-ledger or PLAN row yet. NOT RUN.
- householdexempt fails on three CloudedBornUrn.cs lines, fixed elsewhere by 7871d151b8.
