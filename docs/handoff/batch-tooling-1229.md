# Handoff: land merge/batch-tooling-1229 (stopped at the context limit, 2026-12-29)

State: NOT landed. Worktree C:/ts3wt/merge-batch-1229. master and dev/master 1168df4853 untouched.

## Done
- Merged question-batch, report-batch, resume-recheck-1229, main-ledger-edits-1229 (ce7702b391, all rows).
- 162 `commit` values kept: each is the branch tip, the convention of `propagate.ts add` and `fix-pending`; 157 tips carry the row in their own ledger, the other 5 checked against the branch log.
- fix-ledger row 475 marked dead (duplicate of dead row 317; the fix is 02a6a334a8 on master).
- docs/12396 (reserved doc-12396; 1059 is taken on other branches), index, PLAN line.
- ts3-rule-reviewer on 0a5730e4a6: FAIL for a merge without the trailer (fixed) and no doc reservation (fixed).
- report.ts: 3 `// mutant:` lines.

## Left
1. Gate rows still FAIL: selftest, mutation, review, pushed. docs, build+queues, household, test-audit, side passed.
2. Mutation records for drive.ts, chain-resume.ts, chain.ts, propagate.ts, report.ts, selftest-all.ts: `TS3_SELFTEST_FULL=1 node tools/harness/gate-check.ts --run-mutants <file>` in the worktree. drive.ts needs `--check "node <script>"` that must not start the live driver: drivecheck-1229.mjs in the user temp folder (runs only the folder-guard line of drive.ts on an existing folder).
3. selftest-all, incremental, only when no other one runs (two ran at handoff time: `--self-check`, and C:/ts3wt/recloud-frozen-timeout `--carry`).
4. ts3-rule-reviewer on the final head, push the branch and `refs/notes/gates`, gate-check.
5. On PASS: fast-forward master, push dev. Main checkout: compare its fix-ledger.jsonl, registry-reservations.json, registry.md with ce7702b391 first and carry newer rows over (it already has newer reservation rows: doc-12396 reserve and release). No reset, no stash.

## Found, not fixed
`node tools/harness/propagate.ts status` throws `Cannot read properties of undefined (reading 'split')`: ledger rows without `scope` (about 120, also on master) reach `inScope`. One-line guard in `scopeTokens`.

## Turn on report-batch (after landing)
Add `"report-batch@ts3-local": true` to `enabledPlugins` where auto-clear is enabled (.claude/settings.json or settings.local.json of the main checkout), restart the session. Off: `REPORT_BATCH=0`.
