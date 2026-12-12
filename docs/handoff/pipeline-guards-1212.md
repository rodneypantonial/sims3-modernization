# Handoff: feature/pipeline-guards-1212 (2026-12-12, batch branch)

Batch (coordinator 12-12): this branch carries pipeline-guards + bugfix/audit-gaps-1212 (@2e5471b80) + bugfix/audit-gaps2-1212
(@efd01a6ac) + bugfix/repin-inline-1212 (@8b41aa923, in since d8b1882b0) + dev master 11db92593 (stamp carry). Merge to master
once, finish all four branches.

## Done (pushed to dev)
- db998a391 N3 as git notes (`gate-check noteGate`, refs/notes/gates; merger pushes it), rule 22 via `finding()` (lint-repro).
  Mutants: gate-check 9/9, lint-repro 1/1 (blobs before the merges: rerun).
- 4e merge of audit-gaps (3-way keep-both: gate-check rows F4/F5/F7 + checkAudit; selftest-all carry stampResult + partial
  stampFile; lint-repro rule 21 assert; docs/1015 F1 = §8, pipeline-guards = §9). New: `stampName`, a `--carry` run never
  replaces a fresh green full stamp of its tree (writes `<tree>.carried.json`).
- adebe2d3f merge of audit-gaps2 (PLAN, index, docs/1014, test-audit keep-both); wiring test got cases for judge.ts and split.ts.
- eedd114f8 killed-mutant-run safety: run-mutants journal + repair (`probe-out/mutation/inflight`), `mutantHashes` in records,
  gate-check row `mutant-left`.

## Master stamp 04:39Z (coordinator question)
d3dceafd8 stamp with 2 FAIL came from the daily experimental build (`probe-out/experimental/wt`, log
`probe-out/experimental/experimental.log`): FAIL `tools/harness/reap-watchers.ts`, `tools/harness/track.ts`, same pair in
every experimental run since 12-11. Both pass standalone in that worktree: machine-state dependent (live watchers / chains).

## Left (next agent)
1. audit-gaps open items (its handoff on this branch: docs/handoff/audit-gaps-1212.md): reap-watchers "foreign tail" fix
   unconfirmed in a full run; selftest-all self-check "--failed without a stamp" failure; lint-flake survivor assert.
2. `gate-check.ts --run-mutants` on every changed file with its final content: gate-check.ts, run-mutants.ts, selftest-all.ts,
   audit/lint-repro.ts, test-audit.ts, plus audit-gaps2's regex-freshness.ts, audit/judge.ts, audit/split.ts, apply-queue.ts
   (the last three have only internal MUTANTS lists, no `// mutant:` markers: add markers, keep the lists). Checks for audit
   modules: `--check "node <file> --self-check && node tools/harness/test-audit.ts --self-check"`.
3. ONE full `TS3_SELFTEST_PRIORITY=1 node tools/selftest-all.ts --timing`, `gate-check --branch feature/pipeline-guards-1212
   --base master --full-timing`; merge to dev master if no game job runs; `agent-merge.cjs finish` for pipeline-guards,
   audit-gaps, audit-gaps2, repin-inline; push master + `refs/notes/gates`; fast-forward the main checkout. Not public.
4. Note: the audit-gaps-1212 worktree had uncommitted mutant leftovers (gate-check.ts runChecks without checkAudit,
   reap-watchers.ts `killed: 0`) at 13:30 PHT: restore them before finish (`git -C <wt> checkout -- <files>`).
