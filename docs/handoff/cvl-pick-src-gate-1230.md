# Gate handoff: four queue branches (2026-12-30)

Cause of the gate FAILs: audit `V superseded` in the queue dry run. `P pending-ledger` lines are proposals and do not block.

- safespot-force-1230 (feature/safespot-force-1230 @03ff2fb0eb): gate PASS. Three replaced quit reset queues archived (as a288b46741).
- homewake-force-1230 (bugfix/homewake-force-test-1230 @bdf2bedb3a): gate PASS. Seven queues repinned to cvl-make-body-1230, rerun8 archived.
- cvl-pick-src-1230: same fix, repinned to cvl-pick-src-1230 (same code as r3). Left: `node tools/selftest-all.ts`, push to dev, gate-check.
- vcr-pick-src-1230 @7aa1dc61f3: not started. Run selftest-all, gate-check; expect the same V superseded on the same eight queues: `node tools/harness/repin.ts <newest build in that lineage> --queues <name>` one queue per call, archive rerun8, commit, rerun.
- At the fold, homewake and cvl pin the same seven queues differently: take cvl-make-body-1230.
