# Release gaps 0101: handoff (2027-01-01)

Branch `bugfix/release-gaps-0101` from c57228f05c, worktree `C:/ts3wt/release-gaps-0101`. All sections are done, nothing was run in game. Plan and chain table: `release-queues-0101.md`.

## Done
- Point 4: proof-routetied-cancel-0101-ea is in the chain table as chain 11.
- Ledger row that corrects FloorOwnerScrub, index lines, status of `join2-review-0101.md`.
- The EA control result in `floor-owner-scrub-0101.md:11` already reads "reported HOLLOW, no result file found": not changed.

## Left

### 1. `--recloud-auto` and rerun6: DONE in 8eaa8d3375, not run in game
- save-matrix.ts: `autoOuts`, `autoOut` (pure, self-checked) and `waitAuto`, called first thing in `putOut`. 4 mutants, all killed.
- Limit: the census is taken at the start of the wait, so an object that ends while the clock runs (up to 600 s) can give a false FAIL.
  Not fixed, not a small change: the trigger logs nothing before its out line, and a census polled while a lot goes out can already miss objects (a
  false PASS). It needs a census at the commit in the product, or ids in its log.
- Queue rerun6 is Steam only. Pins are old (join-1230, keepclear-1230): replace all four and the `0[.]36[.]377-v037into` line in logRequire and
  regexCases. The dry run stops at 12 missing files for those pins, nothing else.
- The note named switches the jobs turn off, which gave two V dead-switch rows; the note is reworded.

### 2. FloorOwnerScrub queues: DONE in 146abf60e6, not run in game
- save-matrix.ts has the case `bm-loop` (`--bm-lot --bm-rounds --bm-recloud`), without the `--bm-mem`, `--bm-idle`, `--bm-no-build` and `--bm-clouded` options of the source.
- This branch's agent has no `lot` in `build_mode`, no `build_lot` in `camera` and refuses `camera` in build mode. The case reads
  `LotManager.sActiveBuildBuyLot.LotId` and the home lot with `reflect_get` instead, so the final agent package works
  [inferred: that path was not read in game; the smoke stops in round 1 as hollow if it cannot be read].
- Self-check: 4 mutants (draw mismatch, build lot, destroyed list, page-in pending) all killed. Audit: only unregistered-pin.
- Steam only. Before the run replace asi, iniBase, fixesPackage and agentPackage with the final Steam set in BOTH queues, and the version
  line `^ts3native 0[.]36[.]377-v037into ` in logRequire and regexCases (by hand, not in the list of final-repin-1231.js). iniBase must have no active
  FloorOwnerScrub line. The smoke and both full fix jobs fail without `FloorOwnerScrub=1` in the log.
- The control needs the same final builds (its pinReason is removed). No hit in the control = HOLLOW, not a PASS.

### 3. recskip reruns: DONE, not run in game
- Both queues: `edition` ea, all four pins OPEN, `^ts3native OPEN ` in logRequire, `recloudAuto: true`. Chain 12 in `release-queues-0101.md`.
- Both repros: one `dialog_expect` window of 900 s that names the two listed new-game dialogs. The menu step clicks only "Mod Scripts Found" (`expect`).
  Any other dialog in the world gets its rule, its only button or the safe word, or blocks the job.
- To do: repin by hand, or add both to the queue list Q of final-repin-1231.js (they have `"repin": false`, so REPIN_ANYWAY too).

### 4. A path save with no clouded lot: DONE in d99ac2a238
- queue.ts `pathLoadsLine` names it ("no clouded lot: travel-away") and the line is a hollow FAIL. Self-checked, mutant killed.

### 6. final-repin-1231.js and the `[.]` version form: DONE in d76e0932b2
- `setVersion` replaces all three forms, `keepsOld` refuses a left-over in each. Self-checked, 2 mutants killed.
- Its queue list Q has -ea queues only. The Steam queues (rerun6, both FloorOwnerScrub queues) are not in Q and stay a hand repin.

### 5. Checks, one at a time
save-matrix and queue self-checks, queue-wiring, repro-wiring, `test-audit.ts` on each changed queue (unregistered-pin is expected). Run and green after section 2 (also check-docs-code); repeat after each further step.
Then the chain table and totals.

## Steam totals, as it stands
- 13 jobs in the six queues listed in `release-queues-0101.md`: 954 min of limits, no estimates.
- Build mode, 5 jobs: 112 min estimated (fix 8 + 30 + 22, control 30 + 22), 285 min of limits (fix 25 + 65 + 65, control 65 + 65).
- rerun6, 3 jobs: 145 min estimated (10 + 110 + 25), 310 min of limits (40 + 210 + 60).
- Sum 21 jobs, 1549 min of limits. Estimates exist for 8 jobs only: 257 min.
