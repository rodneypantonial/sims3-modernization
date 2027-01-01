# Release gaps 0101: handoff (2027-01-01)

Branch `bugfix/release-gaps-0101` from c57228f05c, worktree `C:/ts3wt/release-gaps-0101`. Stopped at the context limit.
Sections 1 and 2 are done; 4, 6 and 3 are not started, in that order. Plan and chain table: `release-queues-0101.md`.

## Done
- Point 4: proof-routetied-cancel-0101-ea is in the chain table as chain 11.
- Ledger row that corrects FloorOwnerScrub, index lines, status of `join2-review-0101.md`.
- The EA control result in `floor-owner-scrub-0101.md:11` already reads "reported HOLLOW, no result file found": not changed.

## Left

### 1. `--recloud-auto` and rerun6: DONE in 8eaa8d3375, not run in game
- save-matrix.ts: `autoOuts`, `autoOut` (pure, self-checked) and `waitAuto`, called first thing in `putOut`. 4 mutants, all killed.
- Limit: the census is taken at the start of the wait, so an object that ends while the clock runs (up to 600 s) can give a false FAIL.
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
  line `^ts3native 0[.]36[.]377-v037into ` in logRequire and regexCases (final-repin-1231.js does not know the `[.]` form). iniBase must have no active
  FloorOwnerScrub line. The smoke and both full fix jobs fail without `FloorOwnerScrub=1` in the log.
- The control needs the same final builds (its pinReason is removed). No hit in the control = HOLLOW, not a PASS.

### 3. recskip reruns
`clouding-recskip-count-rerun1-1224` and `-gates-rerun1-1224`, one job each: add the trigger setting, pins of the final EA set, one dialog window of at most
900 s, then a chain row (limit 45 min each, no estimate). Background: `recskip-player-path-gates-1224.md`. Not opened in this session beyond ids and pins.

### 4. Review point: a path save with no clouded lot
`reCloud` with `notCovered` (travel-away, travel-home) writes only a `skip` row, `queuePath` then stores `cloud: undefined`, and the load at line 2991
writes another `skip`. queue.ts `pathLoadsLine` still counts it in "N of M saves reloaded".
- In `pathLoadsLine`, name every `path-*` entry with a save but no `cloud.lot` ("no clouded lot: travel-away") and make the line a hollow FAIL.
- Self-check: one path with a lot and one without is hollow and names the second; all with a lot pass. Build mode refused by the game stays left out.

Edit, queue.ts:2007 `pathLoadsLine(matrix, sides, ran)`, its only caller is line 5543, where `pend` (reload-pending.json) is in scope or can be
read: add a fourth parameter `pend`, `const bare = sides.filter(s => s.startsWith('path-') && pend[s]?.save && !pend[s]?.cloud?.lot)`, and make the
line bad when `bare.length`. First check the key under which the path entry is stored (`queuePath`, save-matrix.ts, search `pathSaves.set`).
Self-check beside queue.ts:3183.

### 6. final-repin-1231.js and the `[.]` version form: CONFIRMED by reading, not fixed
- The replace loop knows only `0.36.377-v037into` and the JSON text `0\\\\.36...`, so `0[.]36[.]377-v037into` stays in logRequire and regexCases.
- The refusal does not catch it either: `/ts3native (?:OPEN|0\\?\.\d)/` does not match `0[.]3`, and the include test strips only backslashes.
- Fix: one more `.split('ts3native '+old.replace(/\./g,'[.]')+' ').join(...)` in the OLD reduce, and in the refusal read the regex through
  `re.replace(/\\/g,'').replace(/\[\.\]/g,'.')` for both tests. Self-check: run the version replace on a text with all three forms, and the refusal on
  an unknown old version in `[.]` form (move both into small functions). Rows in `--self-check` mode skip builds.json.
- Its queue list Q has -ea queues only. The Steam queues (rerun6, both FloorOwnerScrub queues) are not in Q and stay a hand repin.

### 5. Checks, one at a time
save-matrix and queue self-checks, queue-wiring, repro-wiring, `test-audit.ts` on each changed queue (unregistered-pin is expected). Run and green after section 2 (also check-docs-code); repeat after each further step.
Then the chain table and totals.

## Steam totals, as it stands
- 13 jobs in the six queues listed in `release-queues-0101.md`: 954 min of limits, no estimates.
- Build mode, 5 jobs: 112 min estimated (fix 8 + 30 + 22, control 30 + 22), 285 min of limits (fix 25 + 65 + 65, control 65 + 65).
- rerun6, 3 jobs: 145 min estimated (10 + 110 + 25), 310 min of limits (40 + 210 + 60).
- Sum 21 jobs, 1549 min of limits. Estimates exist for 8 jobs only: 257 min.
