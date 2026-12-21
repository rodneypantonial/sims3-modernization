# claude-autoclear

Claude Code plugins that keep long sessions cheap and recoverable.

| Plugin | What it does |
|---|---|
| `session-handoff` | Keeps a handoff of each session on disk (loops, agents, last messages, git state). At a context limit, or after idle time, it saves a handoff, waits 60 s for a cancel, runs `/clear`, then `/handoff`. Logs turns whose prompt cache was cold. Optional size guard for the status file. |
| `context-trim` | A skill that trims CLAUDE.md, memory and the status file. Same advice as "Keeping context small" below. |
| `lean-agent` | A small subagent (`lean`) for one known-file job. It starts without CLAUDE.md, skills or MCP. |

## Requirements
- Claude Code 2.1.287 or later (the auto-clear mod needs mod support), Node.js 22.18 or later (hooks run as `node file.ts`, no build step, no npm packages), git.
- Windows, Ubuntu or macOS.

## Install
```
/plugin marketplace add rodneypantonial/claude-autoclear
/plugin install session-handoff@claude-autoclear
/plugin install context-trim@claude-autoclear
/plugin install lean-agent@claude-autoclear
```
Restart Claude Code. In a session: `/auto-clear on|off|cancel|status`, `/handoff` to resume.

## Config
Optional file `.claude/claude-autoclear.json` in the project. Every key is optional:

| Key | Default | Meaning |
|---|---|---|
| `tz` | system zone | IANA zone for times in handoffs (`"Europe/Berlin"`) |
| `tzLabel` | zone short name | suffix after the time |
| `statusFile` | `STATUS.md` | file in the repo root the handoff updates and the guard checks |
| `statusCap` | 12288 | bytes allowed in the status file |
| `liveCap` | 4096 | bytes allowed in `memory/handoff-live.md` |
| `statusSections` | `[]` | `##` headings the status file must have, in order (`[]` = not checked); also needs exactly one `###` block under `## Now` |
| `mainWarn` / `autoClearAt` / `hardLimit` | 120000 / 140000 / 180000 | context tokens: warning, auto-clear, deny |

The size guard (a PreToolUse hook on Write, Edit, Bash and PowerShell) enforces only when this file exists, so it never blocks writes in a repo that did not opt in. Environment overrides for the mod: `AUTO_CLEAR=0` (off), `AUTO_CLEAR_TOKENS`, `AUTO_CLEAR_HARD_TOKENS`, `AUTO_CLEAR_WINDOW_MS`, `AUTO_CLEAR_IDLE_MIN`, `AUTO_CLEAR_IDLE_CTX`.

## Why these limits
- **Cache-cold rule.** The `Stop` hook logs a turn as cold when the first API call after your prompt has `cache_read / (cache_read + cache_creation) < 0.75` and more than 10000 tokens. A backtest of 8776 turns showed a 1 h cache time-to-live: a session stays warm up to about 60 min idle. A cold resume rewrites the whole context at about 2x input price (1 h cache write) against 0.1x for a warm read.
- **Idle handoff at 52 min.** After 52 minutes without a turn, prompt or tool call and at least 70k context tokens, the mod runs the same handoff and `/clear` flow, before the cache expires. Below 70k a cold restart costs about the same as a fresh start. The 1 h time-to-live becomes 5 min when the account is in usage overage, so 52 min assumes no overage. `AUTO_CLEAR_IDLE_MIN=0` turns it off.
- **Context limits.** Warning at 120k, auto-clear at 140k, deny at 180k.
- **Subagent advice.** On subagent tool calls, a cost model compares keeping the agent's context against a handoff and a restart, and past 120k asks the agent to write a handoff file.

## Keeping context small
- **CLAUDE.md** holds standing rules only, about 8 KB at most (it is paid on every turn). Details go to `docs/<topic>.md` behind one index line each.
- **Memory** holds handoffs only. Rules go to hooks, docs or agent definitions, where they are enforced or read on demand.
- **MEMORY.md** is a one-line-per-entry index, 4 KB at most (it is in every prompt).
- **handoff-live.md**: 4 KB at most.
- **STATUS.md**: 12 KB at most (it is read in full on every resume), exactly one current block. Archive the old file before a rewrite.
- Archive moves use `git mv` and never break links.

## Source
These plugins are generated from a private working repository by an export script; changes here are overwritten by the next export. Issues are welcome.

## License
MIT, see LICENSE.
