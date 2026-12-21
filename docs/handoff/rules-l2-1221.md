# Rules-to-code lane L2 (guard rows), handoff 2026-12-21

Branch `feature/rules-l2-guard-rows-1221`. Spec: rules-to-code design section L2 (scratch, not tracked).

## Done (all with self-check cases, registered in selftest-all)
- E1 night window 21:00-08:00 PHT everywhere: new `.claude/hooks/night-window.ts` (own `--self-check`, mutants), imported by `night-ask-guard.ts` and `orchestrator-guard.ts` (comment fixed; the expired 12-19 one-off lift removed); `tools/harness/log-guard.config.json` nightStartPht 20 -> 21 (log-request.ts check updated).
- C6 log guard has no off path: env `LOG_GUARD_OFF` and file `.claude/log-guard-off` removed (code, .gitignore, AGENTS.md, CONTRIBUTING.md, docs/index.md, config doc text); the self-check asserts the source has no off path. Same rule on both laptops. `.claude/orchestrator-off` stays (Rodney's override).
- C8 STATUS guard: main Edit/Write of STATUS.md only when the latest user prompt names handoff, status, auto-clear or /ac, max 12 KB (`statusVerdict`; `ctx.userPrompt` reads the transcript tail; unknown prompt = refused).
- Hygiene rows (sub-agent Bash/PowerShell): `merge-side` (A8), `worktree-delete` (D10), `ci-watch` (I4), `launcher-cmdline` promoted warn -> refuse (D7). Already refusing before: follow-tail, sleeps over 60 s, sleep loops, live queue.ts, --no-verify.

## Open (not built, context cap)
A3 gh pr create/edit `--body-file` + AI line (needs Q1 handle), A6 `main-checkout-switch` warn -> refuse with a `git rev-parse --show-toplevel` test, A7 harness merge during job-running, A9/A13 `gh pr merge` draft/handoff label (gh pr view, fail open), C4 model override above frontmatter (ts3-test-auditor has no `model:` in its frontmatter yet), C5 usage 90/95% on Agent, C10 fifth ts3-lane-builder / timing job, D2 name-kill refuse when a chain/job marker exists, D14 hold.ts off for Rodney's hold, D15 `git worktree add` runs `cleanup.ts gate`, F3 TS3W.exe write without .orig.
Plan: add an optional `when(hctx)` predicate to the Hygiene type (hygieneHits(cmd, hc?) keeps regex-only matching when hc is absent) and injectable Ctx state (mainRoot, job marker, prInfo, readFile).
D8 (bare `track.ts stop` needs `--all`) is a track.ts code change in lane L4, not a hook row.

## Deletable once merged
CLAUDE.md line 38 sentence "Small jobs (Rodney 2026-12-20) ..." (guard code is the truth; L3 deletes). AGENTS.md "The Lenovo needs the empty file .claude/log-guard-off" is already cut here. Memory: night-defer-decisions, no-manual-log-reading (log guard has no off), handoff-only-when-needed and status-latest-handoff-only (STATUS guard). The name-kill and A-row memory files only after the open rows ship.
