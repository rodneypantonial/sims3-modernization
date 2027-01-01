# Release gaps 0101: handoff (2027-01-01)

Branch `bugfix/release-gaps-0101` from c57228f05c, worktree `C:/ts3wt/release-gaps-0101`. Stopped at the context limit.
Docs are done; NO tool or queue file is changed yet. Plan and chain table: `release-queues-0101.md`.

## Done
- Point 4: proof-routetied-cancel-0101-ea is in the chain table as chain 11.
- Ledger row that corrects FloorOwnerScrub, index lines, status of `join2-review-0101.md`.
- The EA control result in `floor-owner-scrub-0101.md:11` already reads "reported HOLLOW, no result file found": not changed.

## Left

### 1. `--recloud-auto` in save-matrix.ts, then rerun6
Source: `git show bugfix/floor-owner-ea169-0101:tools/harness/save-matrix.ts`, lines 555-575 (`autoOuts`, `triggerOut`), 639-650 (wait before a
save), 867-878 (self-check), 2059-2068 (start, FAIL row). Commits 2d792739bf and a2b927b3c0. Never merge that branch.
- Here the census is `Record<string, LotObj[]>` from `takeLotCensus(ag)`, keyed by lot hex, not the source's `Map<string, LotCensus>`.
- Smallest place: `putOut` (about line 3140). Every save and the start go through it. With the option it must not call `recloudFirst`, and
  must not move the camera: it waits for the trigger's own line, checks `recloud-instate` clouded=1 and a shorter object list, sets `cloudOut`,
  and returns `recloud-first: PASS recloud out lot=<hex> ...` or `FAIL: hollow repro: ...`. A forced op silences the trigger for 120 s.
- A lot that is still out from before must be accepted again (after the first line no new line comes). Keep the census taken while it was loaded:
  a clouded lot lists nothing.
- `save()` calls `ensureClouded(lot)`; it returns at once while `cloudedLots` is empty, so it forces nothing.
- The wait is up to 600 s and must be added to `deadline`, or the case times out.
- Refuse the option without `--recloud-first`, and with `--lot`, `--refuse-first` or `--set kCloudedOtherSims`.
- Self-check: a log with only the forced `recloud out` line fails; natural line passes; one case with `--path-loads` census rows.
- Queue: copy `clouding-savematrix-recloud-frozen-1229-rerun6-20261231.json` from that branch. `--path-loads` goes into the job
  `bp-savematrix-recloud-frozen-1230-rr6` (`--recloud-first --travel`), raise its timeoutMin 150 to 210 (6 more loads of at most 8 min).
  `--recloud-auto` is in another job, `bp-savematrix-reload-recloudauto-1230-rr6`, which already has `recloudAuto: true`.
  The first two jobs need `offOnPurpose` for the trigger (copy the reason from the EA quiet-town queue). Change `gateBranch`, and say in the note that
  the pins are old and must be replaced with the Steam set.

### 2. FloorOwnerScrub queues
Source: commit 4a25a312ea (same as fixrun c4c5d0ac7c plus `"repin": false`), files `floor-owner-scrub-0101.json` and `floor-owner-scrub-control-0101.json`.
- BLOCKER found: both run `save-matrix.ts --cases bm-loop --bm-lot --bm-rounds --bm-recloud`. This branch's save-matrix.ts has no `bm-loop` case and none of
  these options. Port them from the same commit (4a25a312ea) first. Check also that the agent commands the case uses exist here.
- Fix queue: remove `EaCrashFixes.FloorOwnerScrub` from `ini` in all three jobs and keep the required log line
  `^OK   ea fix floor owner scrub \(FloorOwnerScrub=1\)`: it then proves the default. Code default: `TS3A_PICK(1, 0, 0)` (eafix-test.h:534).
  The iniBase must have no active FloorOwnerScrub line; the old pin savematrix-join-1230 was not checked.
- Control: keep `EaCrashFixes.FloorOwnerScrub: 0` explicit.
- Remove `"repin": false` from both, or the final set never reaches them. Change `gateBranch`. Version line `0.36.377-v037into` must match the final asi.
- Estimates from the notes: fix 8 + 30 + 22 min. Control: read its notes. Add to the Steam section.
- No EA control: it proves nothing without Apex.

### 3. recskip reruns
`clouding-recskip-count-rerun1-1224` and `-gates-rerun1-1224`, one job each: add the trigger setting, pins of the final EA set, one dialog window of at most
900 s, then a chain row (limit 45 min each, no estimate). Background: `recskip-player-path-gates-1224.md`. Not opened in this session beyond ids and pins.

### 4. Review point: a path save with no clouded lot
`reCloud` with `notCovered` (travel-away, travel-home) writes only a `skip` row, `queuePath` then stores `cloud: undefined`, and the load at line 2991
writes another `skip`. queue.ts `pathLoadsLine` still counts it in "N of M saves reloaded".
- In `pathLoadsLine`, name every `path-*` entry with a save but no `cloud.lot` ("no clouded lot: travel-away") and make the line a hollow FAIL.
- Self-check: one path with a lot and one without is hollow and names the second; all with a lot pass. Build mode refused by the game stays left out.

### 5. Checks, one at a time
save-matrix and queue self-checks, queue-wiring, repro-wiring, `test-audit.ts` on each changed queue (unregistered-pin is expected). None run yet.
Then the chain table and totals.
