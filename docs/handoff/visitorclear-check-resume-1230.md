# visitorclear-check-resume-1230: handoff 2 (context cap)

Worktree C:/ts3wt/vcr-1230 (`game-copy` is a junction: unlink, never follow). Design: docs/416 sec. 10.

Done: carried route verdicts removed (stale: `RouteHolds` reads the Sim position). The acting check has no time stop, logs `recloud sim-check`. recloudtrigger (101 source checks, 2 new mutant rows, not run) and visitorcount selftests ok. PLAN.md, docs/index.md, docs/416.

Open, in order:
1. `node tools/selftest/recloud/run.ts` result not seen.
2. `node tools/setup/build-fixes.ts` (again, the source changed), copy to `game-copy/ts3fixes.package.visitorclear-check-resume-1230`, `builds.ts add ... --lineage cvl-make-pick-r2` (not `register`: it repins other queues).
3. Queue `tools/harness/queues/clouded-visited-lots-1228a-vcr-1230.json`: from `...-rerun8-20261230.json`, job `cvl-child-1228` only; `gateBranch` = this branch; `fixesPackage` = the new package; asi/ini stay `cvl-make-pick-r3-1230`; add logRequire `^ts3fixes: recloud sim-check caller=visitorclear lot=0x[0-9A-F]{16} held=[01] list-ms=[0-9.]+ check-ms=` (regexCases too; confirm the `ts3fixes: ` prefix on a DiagLine line in an existing queue). Dry-run.
4. Fix ledger (`propagate.ts add`, scope this branch only, so no waiting line picks it up unfolded).
5. `node tools/selftest-all.ts`, then gate-check.
6. Open for Rodney: a step can now exceed 8 ms. Not approved, no waiver.
