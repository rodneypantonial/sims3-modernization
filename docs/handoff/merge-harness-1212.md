# Handoff merge/harness-1212 (combine agent, stopped at the context cap)

Worktree `.claude/worktrees/merge-harness-1212` (game-copy junction linked), branch `merge/harness-1212` pushed to dev, based on
dev master a90b5ffba. No background runs of this agent are alive.

Folded (each gated vs master: only the selftest-stamp row failed, by design one combined stamp; finish run after each):
docs/test-harness-audit-1212, bugfix/verdict-chainpath-1212 (d7a5113a2), docs/agents-integration-repin-1212,
feature/test-audit-1212, feature/audit-regex-1212, feature/audit-hygiene-1212, feature/auto-repin-1212,
feature/managed-waits-1212 (local 9ab6dc799, ahead of dev), feature/audit-history-1212, feature/chain-resume-1212,
feature/audit-lint-1212, feature/world-coverage-tool-1212 (gate PASS on its own).
Not folded: feature/selftest-failfast-1212 (not pushed to dev yet; local ref = ddba0be57).

Done on the fold besides merges:
- test-audit open items: `.claude/agents/ts3-test-auditor.md`, docs/1011 statuses + build note, register moment batched (~25 s -> ~2 s),
  NO_SELF_CHECK entries for audit library modules, PLAN / index / ledger.
- regex-freshness: regex-cases only on not-started queues (AuditCtx.started, filled by test-audit.ts from worktree + main checkout).
  Over 1244 queues: 0 crashes; findings 1039 V regex-cases (143 not-started queues), 913 P rewind, 579 V unregistered-pin, 154 P order,
  59 P budget, 47 P clouded-group, 38 P merge, 3 V regex-version.
- repin.ts: auto-repin queueDryRun kept + TS3_AUDIT_EXIT=0. Agent briefs now point to `repin.ts --auto`.
- chain.ts self-test bug fixed: its propagate-failure case ran `git merge --abort` in ROOT (aborted this fold's live merge once).
- Doc clash: audit-lint's doc renumbered 1012 -> docs/1013-audit-lint-rules.md (refs fixed).

Left (in order):
1. Fold feature/selftest-failfast-1212 if pushed (poll window ends ~3 h after 01:38).
2. Mutation records for merged blobs: run `node tools/harness/gate-check.ts --branch merge/harness-1212 --base master --no-stamp`
   (was stopped before it printed) and record each FAIL mutation row (`test-audit.ts --self-check --mutants` covers env/pins/
   queue-lint/proposals; regex-freshness `--mutate` 13/13; audit/types.ts is type-only: needs a gate exemption or a record).
3. `TS3_SELFTEST_PRIORITY=1 node tools/selftest-all.ts --timing`, fix honestly; then gate-check --full-timing.
4. Merge to dev master when `track.ts status` shows no game job; `agent-merge.cjs finish merge/harness-1212`; push; fast-forward
   main checkout (stash/pop docs/ai-usage.md + docs/data/registry-reservations.json).

Finish blockers (not worked around): verdict-chainpath-1212 worktree has untracked `.claude-selftest.log`; managed-waits-1212 and
chain-resume-1212 worktrees are "referenced by a running chain / queue / process".

Coordinator asks not done (not small): cleanup.ts misses processes whose cwd (not cmdline) is the worktree: auto-repin's worktree was
removed by `agent-merge.cjs finish` while its selftest ran (a cwd-only node process; Windows needs PEB reads for cwd). Proposed fix:
selftest-all writes `<main>/probe-out/selftest/running/<worktree>.json` {pid} for the whole run, cleanup refuses while that pid lives.
Slot EPERM collisions in probe-out/selftest/slow/slot-N between concurrent runs: not looked at.
