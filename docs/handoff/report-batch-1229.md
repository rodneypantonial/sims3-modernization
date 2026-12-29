# Handoff: session cost reductions (Rodney 12-29), branch feature/report-batch-1229

Stopped at the context limit. Part A is built and tested, part B has only the price fix, part C has a tested patch that is not applied.
Audit tool and numbers: `C:/ts3wt/_audit/audit.mjs`, `result.txt` (7 days, main sessions, $85/day).

## A. Batched agent reports (done, not switched on)

Proof first (measured, engine 2.1.358, headless haiku run with a probe mod): a `prompt.submit` hook that answers `{ drop }` for
`origin.kind === 'task-notification'` starts no turn; both notifications of two background shells were dropped and no `turn.start` followed.
The later merged `$.prompt.submit` could not be seen there (a headless run exits when nothing is left). The auto-clear mod sends its own
prompts the same way in production (410 in the 7 days), so that path is known to start a turn.

Measured from the transcripts (4,217 notifications, 7 days): 3,060 "Agent finished", 796 "is waiting on its own background work" (19%),
354 background commands, 6 failures. Gap between notifications: p25 33 s, p50 72 s, p75 147 s, p90 275 s; 44% under 60 s, 69% under 120 s,
81% under 180 s. Proposed limit: 120 s after the oldest undelivered report (`REPORT_BATCH_WAIT_MS`), 3 reports (`REPORT_BATCH_COUNT`).

Built:
- `tools/report.ts add`: one capped line (under 1.5 KB) per report, one append call. Fields: agent, task, status, result, decisions, next,
  details, urgent. A failure or an open decision is urgent by itself; `--urgent crash|security|dataloss|question|slot` for the rest.
- `.claude/mods/report-batch` (own mod, no file shared with auto-clear):
  - `agent.spawn`: appends the reporting rule to every agent brief (the one place all agent types get, also the types without CLAUDE.md).
  - `tool.call`: an agent's Bash or PowerShell call that names `report.ts` gets `TS3_REPORT_FILE` and `TS3_REPORT_AGENT` in front.
    Without them (mod off) the tool stores nothing and tells the agent to give its normal final report.
  - `prompt.submit`: a waiting notice is dropped; "finished" of an agent with an undelivered report is held; all else passes
    (dead agent, failure, background command).
  - Wake (one prompt with all undelivered reports): urgent, 3 reports, 120 s, no other agent running, or a damaged line.
  - File: `<main checkout>/.claude/reports/<session>.jsonl` (gitignored), delivered count in `<file>.done`, written after the prompt entered.
    Clear: the old file stays in the list. Crash: the next session adopts files with undelivered lines older than 10 min.

Self-checks: `node tools/report.ts --self-check` 6/6 (12 parallel writers, 300 lines, cap, urgent rules).
`claude plugin test .claude/mods/report-batch` 6/6 (limits, three reports one turn and delivered once, dead agent, failure, urgent report,
clear with undelivered reports, crash and damaged line, brief rule). `claude plugin validate` passes.

Not verified live: the `agent.spawn` prompt rewrite, the `tool.call` command rewrite, and that `e.agentId` equals the notification's
`<task-id>` (auto-clear already relies on the last one). A crash between the wake prompt and the `.done` write delivers a batch twice.
A free slot is known only when an agent says so (`--urgent slot`); background commands of the main session pass unheld as today.

Go live: merge, then add `"report-batch@ts3-local": true` to `enabledPlugins` where auto-clear is enabled (settings.local.json of the main
checkout), restart the session. Off again: `REPORT_BATCH=0`. First live check: one agent, one report, look for
`.claude/reports/<session>.jsonl`, the held notification and the `<agent-reports>` prompt.

Saving: waiting notices are 19% of notification turns, about $7 to $10 a day (measured share, matches "turns without a tool call $7/day").
Batching the finished ones: estimated $10 to $20 a day of the remaining ~$40, not simulated; it depends on how many reports are urgent.

## B. Dynamic clear limit (only the price fix is done)

Done: `handoff-cost.json` `pRead` 0.1 to 0.05 ($0.20 read / $4 input). pWrite 2 and pOut 5 already match $8 and $20.

Not built. Design to verify, in dollars per token of context growth:
`cost(L) = pr * (L + R) / (2 * g) + C / (L - R)`, minimum at `L = R + sqrt(2 * g * C / pr)`.
R = start context after a clear (audit p50 48k), g = context growth per request (estimate from audit medians: (184k - 48k) / 71 = 1.9k),
C = cost of one clear (audit: $19/day over about 150 clears a week = $0.89), pr = $0.20 per MTok.
Result with these: L = 48k + 131k = 179k (the rough estimate was 190k). All three inputs are estimates: measure g and C per session
in `handoff-stats.ts` (it reads subagent transcripts only today; add a `main` row), then compute L in `auto-clear.ts` at session start
in place of the fixed `limits.tokens`, clamp to 140k..240k, and fall back to 140k when the row is missing or stale.
Context window: not settled. `autoCompactWindow` is "auto" in the user settings (the model's own limit), and the audit saw a main session
at 366k, so the window is above that; read `contextWindowSize` at run time and keep `hard <= window - 40k` before 240k is allowed.
Guard: `orchestrator-guard.ts` blocks Agent/SendMessage at 180k and warns at 120k, `auto-clear.ts` has `hard: 180_000`. They must move
together: soft L, warning L - 20k, hard and Agent block L + 40k (room for the handoff turn, about 5k tokens out plus its reads).
Overlap: bugfix/question-batch-1229 edits auto-clear, the handoff skill and the guard; it had not pushed (local head 12c46ead28, a design
handoff only). Rebase on it before touching those files.

## C. Caveman once per session (patch tested on a copy, not applied)

The per-prompt text (132 tokens, 6,140 times, $14 in 7 days) comes from `caveman-mode-tracker.js` (UserPromptSubmit). caveman-lean 4.0.1
has no setting for it: the only switches are `CAVEMAN_DEFAULT_MODE`, `CAVEMAN_DEBUG`, `CAVEMAN_SESSION_TTL_MS` and a repo
`.caveman.json` `defaultMode: "off"`, which also removes the rules at session start.
caveman-lean is Rodney's own copy: source `~/.claude/local-plugins/caveman-lean`, the plugin cache is built from it, so an edit in the
source survives the daily update (it is lost only when the files are copied again from upstream caveman, as its README describes).

Options:
1. (recommended) One line in the source, `plugins/caveman-lean/src/hooks/caveman-mode-tracker.js`:
   `const context = [notice, ruleset, process.env.CAVEMAN_REINFORCE === '0' ? null : reinforce]...`
   plus `"CAVEMAN_REINFORCE": "0"` in the `env` of `~/.claude/settings.json`, and a line in the plugin README.
   Tested on a scratch copy: rules at startup 2,812 bytes, at clear and compact 2,368 bytes (unchanged); plain prompt 509 bytes before,
   0 after; a switch (`/caveman` after "stop caveman") still gives the rules (2,443 bytes); `/caveman status` answers; "stop caveman" works.
2. Remove the UserPromptSubmit hook from the plugin's `plugin.json`: no text, but the mode switch, status and "stop caveman" stop working.
3. A repo `.caveman.json` with `defaultMode: "off"`: also drops the rules at session start. Not what was asked.
Saving: about $2 a day (measured: $14 in 7 days).

## Next steps
1. Switch A on in one session and check the three unverified points.
2. Build B after question-batch-1229 is pushed (about 1 to 2 h: stats row, formula, guard, self-checks for missing data and bounds).
3. Rodney or an agent with access applies C option 1 in `~/.claude/local-plugins` and runs the plugin update.
