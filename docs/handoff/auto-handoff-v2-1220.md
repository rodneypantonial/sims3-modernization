# Handoff: auto-handoff hook v2, 2026-12-20

Branch `feature/auto-handoff-v2-1220`, from 1bdd30ed19. **The new hook is not written.** `.claude/hooks/auto-handoff.ts`, the settings and the
handoff skill are unchanged on this branch. Done: the measurements below, the test driver, and the design. The first agent reached its context limit.

## Measured (Claude Code 2.1.353, Windows 11, Haiku, real interactive sessions; 3 runs: f1, d1, p1)
- Stop always carried `session_crons` and `background_tasks`; with nothing running both are `[]`, not omitted (every Stop in the 3 runs).
- `session_crons[]`: `id`, `schedule` (a cron expression), `recurring`, `prompt`, `next_fire_at` (ms). Prompts over 1,000 characters end in `… [+109 chars]`.
- A ScheduleWakeup job is listed too: own id, `recurring: false`, `loop: true`. Its `next_fire_at` equals `tool_response.scheduledFor` of the call,
  so that links the two (1 job).
- `background_tasks[]`: `id` (the agentId), `type: subagent`, `status`, `description`, `agent_type`. The end of an agent starts a turn, so a Stop follows.
- PostToolUse, full input plus a structured result:
  - CronCreate: `tool_input.{cron,prompt,recurring}` (prompt not cut), `tool_response.{id,recurring,durable,nextFireAt,maxAgeMs}`; recurring: 30 days.
  - CronDelete: `tool_response.id`. ScheduleWakeup: `tool_response.{scheduledFor,clampedDelaySeconds}`.
  - Agent: `tool_response.{isAsync,status:"async_launched",agentId,description}`. `tool_input.prompt` was 4.7 KB: do not journal it.
- **A CronDelete that fails (unknown id) fires no PreToolUse, PostToolUse or PostToolUseFailure** (2 calls; all three hooks registered for 1 of them).
  Only PostToolBatch and the transcript show it. Deleting a lost loop is exactly this case.
- `/clear`: SessionEnd `reason: clear`, then SessionStart `source: clear` after the SessionEnd hooks end. New session id, same pid, loops and agent go on.
- `--resume` and `--continue` (1 each): same session id, new pid. After a kill `session_crons` was `[]`: loops are **not** restored.
- `taskkill /F`: no SessionEnd. Closing the terminal: SessionEnd `reason: other`. `/exit`: `prompt_input_exit`. Esc in a turn: no Stop.
- SessionEnd got its time: with `timeout: 20` a hook lived 18 s on `/clear` and on `/exit` (it stopped by itself). After a closed terminal it lived at
  least 15 s, **while the next session had already started**: a dead process's hook can still write after its file was adopted.
- Hooks get `CLAUDE_PID`. `~/.claude/sessions/<pid>.json` already exists at SessionStart; its `procStart` equals the OS start time as a Windows file
  time (1/1). It is gone at SessionEnd of `claude -p`.
- `claude -p`: `CLAUDE_CODE_ENTRYPOINT=sdk-cli`, also with `cli` and a foreign `CLAUDE_PID` in its parent environment (1/1). Its session file says
  `kind: interactive`, so `kind` is useless as a test. Sub-agent tool hooks carry `agent_id`.

## Design, settled but not built
Files in `memory/auto-handoff/`, key `<pid>-<procStart>` (`procStart` from the session file, else from the OS):
- `<key>.jsonl`: journal, append only, never truncated, prompts redacted before writing. Events: create, delete, wakeup (or stop), agent launch.
- `<key>.md`, then `<key>.json`: temp file + rename, with a short retry on EPERM (a virus scanner may hold the file).
- State: `session`, `savedAt`, `liveAt`, `loops`, `agents`, `lostLoops`, `lostAgents`, `users`, `read` (transcript name to offset), `adopted` (keys).
- `auto-handoff.md`: only an index, rebuilt from the state files on each save, one line per file with session id and save time. Two writers do no harm.
  Rename an old-format `auto-handoff.md` once and link it, so the switch to v2 loses nothing.

One function gives what a process had: last live list, plus journal events after `liveAt`. Used by save, SessionEnd and adoption, so a crash in the middle
of a turn is covered. A cut prompt is filled from the journal by id, or by `next_fire_at` for a wakeup. No live list: keep the last one and say so.

Transcript: read only from the saved offset (first time: last 4 MB). It gives the user messages, the ids given to CronDelete, and CronCreate prompts
as a second source. Keep the last 10 messages over `/clear` and adoption.

Adoption, at SessionStart only:
- Dead: the pid is gone, or the start time differs. Unknown counts as alive. Do the slow OS check before taking the lock.
- Under a lock (`mkdir`, stale after 30 s) write the own state with the key in `adopted`. That one write is the commit; the dead file is not changed.
  A file is free when no state names it in `adopted`. This also covers the late SessionEnd write and a crash between two steps.
- Inherit `adopted` from the dead file. Prune only adopted files older than 14 days, and old `.tmp` files.

A lost loop goes away when its id was given to CronDelete, when the same prompt exists again (several lost loops with that prompt: same cron too), or when
it expired: recurring after 30 days. A one-shot whose time passed while nothing ran is shown as MISSED for 24 h. `next_fire_at` replaces `firedBetween`.
Lost agents go after 24 h, or when the id is live again.

Removed by this: `claim`, `otherOwner`, `sameProcess`, the prev file, `settle`, most of `scan`, `firedBetween`.

## Interface for the auto-clear mod (proposed, not built)
It now reads `auto-handoff-state.json` with `owner.session` and `at`; both go away. New: find the line with its session id in `auto-handoff.md`, read the
`.json` named there, require `session` = own id and `savedAt` >= the time of the turn, and the same `savedAt` in the `.md`.
Not checked: whether a mod can read `CLAUDE_PID`, which would name the file directly.

## Next steps
1. Write the hook; keep `redact()` and its cases from the current file. Baseline: 685 lines in total.
2. Redaction still to add: opaque value after a bare key word (`use token <32 hex> for the api`), `docker login -p`, `sshpass -p`, `key=<hex>`,
   `my PAT: <hex>`, SAS `sig=`, Discord webhooks. `basic Ts3Mono123 setup` must stay.
3. Settings: PostToolUse with matcher `CronCreate|CronDelete|ScheduleWakeup|Agent`. Update the handoff skill.
4. Self-check, and proof that it fails when each main rule is reverted. Measure Stop (limit 1 s).
5. Live cases, none run yet: `/clear`, kill and new start, `--resume`, second terminal, `claude -p`, loop stopped by the user.

## Driver: `tools/claude-handoff-lab/`
Copy it to a scratch folder outside the repo, `npm i`, `mkdir runs`, then `node facts.ts <name>` (also `del.ts`, `pid.ts`). `node sum.cjs runs/<name>` prints
the hook inputs, `tr.cjs` the cron calls in the transcript. `lab.ts` has the session class; `project()` takes a second hook command, so a copy of the hook
with `MAIN_SLUG` set to the run folder's slug can run beside the probe. Its memory folder is then that slug's own, not the real one.
It kills only processes it started. Each run leaves a trust entry and a transcript folder.
