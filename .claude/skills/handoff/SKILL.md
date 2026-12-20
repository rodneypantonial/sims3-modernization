---
name: handoff
description: Resume work after /clear or in a new session from the saved handoff - read the handoff memory and STATUS.md, check what is really running, then continue the next tasks. Use for "handoff", "/handoff", "continue from handoff", "resume". Not for writing a handoff.
---

# Resume from the handoff

1. Read with the Read tool (the orchestrator guard blocks Bash in the main session):
   - `auto-handoff.md` in the auto-memory folder: running agents, active loops with full prompts, last user messages, git. Read `auto-handoff-prev.md` there only if `auto-handoff.md` points to it and no start note says to ignore it: a replaced claude process took the agents in it down with it. If a start note says this session is not the handoff owner, `auto-handoff.md` describes another running session: do not recreate its loops.
   - The newest handoff marked READ FIRST in `MEMORY.md`, unless it says `STATUS.md` is newer.
   - `STATUS.md` in the repo root. If blocks disagree, the newest block wins.
2. Call ListAgents. Agents from before the `/clear` may still run and own work: never start that work again.
   Also call CronList. If the handoff records an active loop ("Active loops" in `auto-handoff.md`) that CronList does not show, recreate it with CronCreate using the same cron and the exact prompt, unless its end condition is met or the user stopped it. Do the same for loops marked NOT RUNNING there: they died with an earlier claude process. If the user stopped one of those, call CronDelete with its job id (the error is expected), which removes it from the handoff. Never recreate a loop whose prompt is marked ALTERED (a secret was removed) or CUT as is: take the original from CronList or ask the user. Never create the same loop twice. Tell the user which loop it was.
3. Launch one read-only Sonnet agent to check the live state: game and chain status, verdicts, gates, branch heads, new PR comments. Skip it if nothing was running and no result is pending. The handoff is not proof; the agent must name the source of each fact.
4. Tell the user briefly: what runs, what finished, what is next, and what needs their decision.
5. When the agent reports, update `STATUS.md` and continue with the next tasks through sub-agents. Decisions the user already made, as recorded in the handoff, stand: do not ask again. Anything not yet approved there still needs their OK.

If the user adds text after `/handoff`, treat it as the priority or as a correction to the handoff.

## Writing a handoff

Record every active loop (cron, exact prompt, job id, end condition) at the top of the handoff.
