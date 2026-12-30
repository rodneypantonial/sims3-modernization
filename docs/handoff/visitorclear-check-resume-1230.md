# visitorclear-check-resume-1230: handoff 3 (context cap)

Worktree C:/ts3wt/vcr-1230 (`game-copy` is a junction: unlink, never follow). Design: docs/416 sec. 10.

Done:
- Diff reviewed: the check and the act are one step (VcClearNow, RtNcCancelNow; commit path has no yield from RtNpcHold to OutWrite). Household conditions unchanged. Stale "at most kMaxMs" comment and check label fixed. `RtRouteTo` still takes `until`: with the route cross switch off an unfinished walk holds the lot.
- Selftests: recloud (226/226 mutants, wiring ok), recloudtrigger (101), visitorcount ok; both new mutant rows KILLED. `queue.ts --self-check` ok.
- Package `ts3fixes.package.visitorclear-check-resume-1230` (sha 4d2703c2fbec, tuning 5ea1cc902af8 as r3, lineage cvl-make-pick-r2, `builds.ts add`).
- Queue `tools/harness/queues/clouded-visited-lots-1228a-vcr-1230.json`: dry-run ok; `test-audit.ts --at write` P lines only (ledger "pending" rows of other branches).
- queue.ts: REPORT line with max total-ms / worst-ms of `recloud sim-check` (tools/harness change).
- Fix ledger row 400adf313 (propagate.ts add writes it in the MAIN checkout's docs/data/fix-ledger.jsonl).

Open, in order:
1. `node tools/selftest-all.ts` on the head (not run).
2. ts3-rule-reviewer, then gate-check (not run).
3. On PASS, from inside the worktree: `TS3_PROPAGATE=0 node tools/harness/chain.ts start <name> <abs queue> --after clouded-visited-lots-1228a-rerun9` (refused because another chain waits there: `--after clouded-cvl-census-rerun9`). Never `chain.ts stop`; do not wait on the run.
4. Open for Rodney: a step can now exceed 8 ms. Not approved, no waiver.
