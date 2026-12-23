---
name: handoff
description: Resume work after /clear or in a new session from the saved handoff - read the handoff memory and STATUS.md, check what is really running, then continue the next tasks. Use for "handoff", "/handoff", "continue from handoff", "resume". Not for writing a handoff.
---

# Resume from the handoff

1. Read (Read tool; the orchestrator guard blocks Bash): in the auto-memory folder only YOUR `auto-handoff.md` file (the start note names it; not in the index: ask the user, never take another line; other lines are other terminals, never recreate their loops). Then repo-root `STATUS.md`, then `handoff-live.md` only if newer than STATUS.md.
2. ListAgents: agents from before /clear may own work, never restart it. CronList: recreate recorded active loops and ones marked NOT RUNNING with CronCreate (same cron, exact prompt) unless the end condition is met or the user stopped it (then CronDelete the job id, the error is expected). Self-paced (restart with /loop): use the loop skill. MISSED one-shot: ask first. Prompt marked ALTERED or CUT: take the original from CronList or ask. Never two copies of a loop. Tell the user which loop.
3. One read-only Sonnet agent checks live state (game and chain status, verdicts, gates, branch heads, PR comments), naming the source of each fact. Skip if nothing runs and no result is pending, or game runs are paused.
4. Tell the user briefly: running, finished, next, needs decision.
5. Continue the next tasks through sub-agents. No STATUS.md edits mid-session unless the user asks (handoffs only at auto-clear). Recorded decisions stand; unapproved ones need OK. Text after `/handoff` = priority or correction.

## Writing a handoff

Record every active loop (cron, exact prompt, job id, end condition) at the top. First copy the old STATUS.md to `.claude/status-archive-<MMDD>-<HHMM>.md` (never `git add`). `.claude/hooks/handoff-size-guard.ts` enforces: STATUS.md <= 12 KB, sections Standing/Now/After v0.3.6, one `###` block under `## Now`; `handoff-live.md` <= 8 KB (waiting work: one line each, pointing at the repo doc or handoff file that holds its details), only the auto-clear first line, loops, running agents, half-done steps, newest decisions not in STATUS.md.

The auto-clear handoff also needs a required `## Dead ends` section (failed attempts and ruled-out causes, each with why); `handoff-live.md` still obeys the 8 KB cap.
