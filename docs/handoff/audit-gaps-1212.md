# Handoff bugfix/audit-gaps-1212 (docs/1014 must-fix 4-9), 2026-12-12

Worktree `.claude/worktrees/audit-gaps-1212`, pushed to dev. Source of the task: docs/1014-harness-verify.md §6 rows 4-9 and §3
(on branch docs/harness-verify-1212 @e0dd70661). Items 1-3 are on bugfix/audit-stoppers-1212 (budget, hook queue-live, flake
lines, PROMOTE_AT): avoid queue-lint budget, history.ts rule 34, lint-flake output, env.ts PROMOTE_AT; merge master before the stamp.

## Done (committed + pushed)
- #4 code: gate-check.ts full-timing gate needs `ran: true`; word-match "mutants" exemption removed; self-check covers both.
- #6: builds.ts `lineageOf` / `lineageFor`; `add` stamps or refuses a lineage for set builds; 216 current entries backfilled
  (one row per line); self-check asserts every set build since 2026-11-28 has one and rc-final-1211 supersedes rc-v034-1210.
- #7: env.ts `folderPin` + `Env.folder` (sha256 -> builds.json name, repo or main game-copy); pins.ts runs all pin rules on
  resolved folder pins, unknown sha = unregistered-pin. Fixture '7 folder pins' in test-audit.ts. Live: autonomy-idle.json
  now gets V unregistered-pin for game-copy/asi-v027 (old folders are not registered; expected, a risk for re-runs of old EA queues).

## In flight (uncommitted)
- A helper agent adds `// mutant:` markers + killing asserts to chain-resume.ts, night-plan.ts, track.ts, verdict.ts and runs
  `gate-check.ts --run-mutants` on each (diffs may be in the worktree). Check `git diff --stat` and rerun --run-mutants on any
  of the four whose final content has no ran:true record.

## Left
- #4 markers: history, hollow, lint-flake, lint-machine, lint-repro (+ an assert for rule 21 repro-sim-wait, it survives today),
  lint-save, lint-timing, lint-util; also every file this branch changed (test-audit.ts, regex-freshness.ts, env.ts, pins.ts,
  builds.ts, gate-check.ts) needs a ran:true record at the end: `node tools/harness/gate-check.ts --run-mutants <file>
  [--check "node <module> --self-check && node tools/harness/test-audit.ts --self-check"]`.
- #8: regex-freshness.ts sourceStrings: a .cs literal under mods/ts3fixes is emitted as `ts3fixes: <literal>` (native
  userdiag.cpp:725 `Log("ts3fixes: %s", t)`), so prefix it (unless it already starts `ts3fixes: `) before litsOf; fixture from a
  real line (BarCloseOrphan.cs `DiagLine("barcloseorphan: " + s)`) and the 12-12 `^stonepin \d+` shape. Add a `rules` export.
- #9: test-audit.ts self-check wiring section: one temp git repo (builds.json, ledger, repros.json, game-copy folder pin,
  probe-out/queue jsonl rows, two selftest stamps, a savewrite.cpp commit) and per plugin a queue that must give >= 1 finding
  through `audit()`; assert the wired set == plugins(). lint-machine needs a test-only `TS3_AUDIT_PROCS` input. Each plugin gets
  a marker `["audit() dead", ...]`.
- #5: gate-check `checkAudit` row running `<wt>/tools/harness/test-audit.ts --at gate --base <base> --repo <wt> <queues with
  saveMatrix>`; test-audit: allow `--at gate` with no queues, skip plugins whose `rules` lack 'gate' at the gate moment; test
  with a temp repo touching native/ts3native/savewrite.cpp (FAIL) and none (PASS).
- Speed tools: J lines in test-audit (hollow-risk, over-budget, 2+ hollow) for ts3-test-auditor; `--failed` + lane mode in the
  ts3-lane-builder / ts3-merger / ts3-fail-triage briefs; fold-queue/queue-merge `--apply` if small; both-laptop split proposal.
- Docs: docs/1014 status, PLAN.md, fix ledger rows, pre-mortem + static review; full selftest-all --timing, gate-check
  --full-timing, merge to dev master, agent-merge.cjs finish, push, fast-forward main checkout.

## Pre-mortem
- Folder-pin unregistered V can refuse re-runs of old EA/perf queues that pin unregistered folders (register them or repin).
- Backfilled lane lineages are coarse (`clouded-p2b` etc. one build each): harmless, no supersede.

## Static review
- Not done yet for this branch; next agent reviews the diff against docs/1014 §6 before the gate.
