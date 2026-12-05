# Lane B re-cloud (2026-12-05): handoff

Branch `gaps/lane-b-recloud-1205` (worktree `.claude/worktrees/lane-b-recloud-1205`), off `gaps/clouded-integ-1205b` (9196a2430).
Pushed to remote `dev` only. Design + status: docs/370 §78, ledger docs/51 §674.

## Done
1. **rc1k root cause** (§78.1): `RcSeed` seeded EA's 1-based `mVisited` with `AddObject`'s 0-based slot, so every outside
   reference read the record before its token (PlantDef = neighbour plant or null). Fix: `RecloudCore.VisitedIndex`. Page-in
   line now reports `changed=` (identity compare) next to `nulled=`; the PlantDef set-back stays as a logged backstop.
   **Atlas P1 `PagedLots.Seed` has the same bug** (Atlas repo, not changed: Atlas is parked).
2. **Houseboat units, native half** (§78.2): `CloudedNative.PagedExt` icall (`ClPagedExtImpl`), native selftest asserts.
   `build.cmd out-laneb`: selftest ok.
3. **Retry throttle** (§78.3): `RcStep` and `ScStep` retries wait `RetryGapUs` (100 ms .. 1 s) instead of rerunning per frame.
   Selftest `recloud`: 25 mutations caught (3 new).

## Not done (next agent, in order)
1. **Builds + queue (none registered yet):** rebuild `native/ts3native/build.cmd out-laneb` and
   `node tools/setup/build-fixes.ts --on <integ-1205b switch list> --name ts3fixes-laneb` (same `--on` list as
   `ts3fixes.clouded-integ-1205b`, docs/handoff/clouded-integ-1205b.md), stage + register `native.lane-b-recloud-1205` /
   `ts3fixes.lane-b-recloud-1205` in builds.json, then queue `tools/harness/queues/recloud-laneb-1205.json` = copy of
   `recloud-rc1k-1204-r1` repinned to these builds, plus: `logForbid` `recloud in .* (nulled|changed)=[1-9]` and
   `Plant\.StartVFX`; `scriptErrorsMax: 0`; version read-back; household-untouched check. Dry-run, do not arm.
2. **Houseboat unit re-cloud, managed half** (design in §78.2): unit op (houseboat lot out, then port lot, `PagedExt(unit)` after
   each `OutWrite`), `CloudedHouseboatsCore.Candidate` gate, re-bind `World.ParentLotToHouseboat` after the houseboat lot's
   page-in (no §27 replay for page rows: verify static first). New switch default off (`kCloudedRecloudUnits`), counters from
   maintainer block 6000-6999 via `node tools/registry.ts reserve fixes ...`. Repro: IP, docked NPC-free houseboat unit,
   recloud + recloud-in + save/reload; add to the queue above.
3. Selftest-all: was running at handoff (`.tmp-laneb-st.log` in the worktree); check 0 FAIL before merge.

## Risks
- The fix changes which record every outside reference names; anything that "worked" by the shift (nothing known) changes.
- Retry gap: a page-out after Sims leave happens up to 1 s later than before (not a vanilla-visible state).
