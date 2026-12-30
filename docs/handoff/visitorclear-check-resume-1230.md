# visitorclear-check-resume-1230: handoff (context cap)

Branch `bugfix/visitorclear-check-resume-1230` from 0576710331, worktree C:/ts3wt/vcr-1230 (`game-copy` there is a junction: unlink, never follow). Design: docs/416 sec. 10.

Done: fix, selftests (recloudtrigger ok, visitorclear no FAIL), `node tools/setup/build-fixes.ts` rc 0.

Open, in order:
1. `node tools/selftest-all.ts` (incremental), no `--full`.
2. Register the build in docs/data/builds.json (`ts3fixes.visitorclear-check-resume-1230`, sha256 of build/ts3fixes.package, lineage of cvl-child-1228's build).
3. Rerun queue for `cvl-child-1228` (smoke first, forced scenario), `"gateBranch"`, dry-run; give the start command, start nothing.
4. Fix ledger and PLAN.md lines, gate-check.
5. Queue should grep `recloud sim-check` lines (regexCases) to get the measured list-ms / check-ms.
6. No mutant yet for `RouteSeen` in recloudtrigger/run.ts.
