---
name: handoff
description: Resume work after /clear or in a new session from the saved handoff - read the handoff memory and STATUS.md, check what is really running, then continue the next tasks. Use for "handoff", "/handoff", "continue from handoff", "resume". Not for writing a handoff.
---

# Resume from the handoff

1. Read with the Read tool (the orchestrator guard blocks Bash in the main session):
   - `auto-handoff.md` in the auto-memory folder is an index with one line per claude process. Read only the file of your own session: the start note names it ("Auto-handoff file of this session"). No start note: find your session id in the index, and if it is not there, ask the user instead of taking another line: active loops with full prompts, loops marked NOT RUNNING or MISSED, agents, last user messages, git. The other lines belong to other terminals: never recreate their loops.
   - The newest handoff marked READ FIRST in `MEMORY.md`, unless it says `STATUS.md` is newer.
   - `STATUS.md` in the repo root. If blocks disagree, the newest block wins.
2. Call ListAgents. Agents from before the `/clear` may still run and own work: never start that work again.
   Also call CronList. If the handoff records an active loop ("Active loops" in that file) that CronList does not show, recreate it with CronCreate using the same cron and the exact prompt, unless its end condition is met or the user stopped it. Do the same for loops marked NOT RUNNING there: they died with an earlier claude process. A self-paced loop (NOT RUNNING, restart with /loop) is restarted with the loop skill, not with CronCreate. MISSED is a one-shot whose time has passed: ask the user before doing it now. If the user stopped one of those, call CronDelete with its job id (the error is expected), which removes it from the handoff. Never recreate a loop whose prompt is marked ALTERED (a secret was removed) or CUT as is: take the original from CronList or ask the user. Never create the same loop twice. Tell the user which loop it was.
3. Launch one read-only Sonnet agent to check the live state: game and chain status, verdicts, gates, branch heads, new PR comments. Skip it if nothing was running and no result is pending. The handoff is not proof; the agent must name the source of each fact.
4. Tell the user briefly: what runs, what finished, what is next, and what needs their decision.
5. When the agent reports, update `STATUS.md` and continue with the next tasks through sub-agents. Decisions the user already made, as recorded in the handoff, stand: do not ask again. Anything not yet approved there still needs their OK.

If the user adds text after `/handoff`, treat it as the priority or as a correction to the handoff.

## Writing a handoff

Record every active loop (cron, exact prompt, job id, end condition) at the top of the handoff.

## Keeping STATUS.md short

Every new session reads all of `STATUS.md`. Layout (`docs/STATUS-template.md`): `## Standing`, `## Now` with short `### YYYY-MM-DD HH:MM UTC, topic` blocks, newest on top, then `## After v...`.
- A new fact replaces the old one in place: one block per topic, never a second block that "wins over" an older one. Give an updated block the new time and move it to the top.
- Keep a block to a few lines and link to the doc, log or PR for the rest. Delete a block when its topic is done.
- Over 20 KB, the auto-clear mod moves the last blocks of `## Now` to `.claude/status-archive-<time>.md` just before it clears. What must stay goes under `## Standing`.
