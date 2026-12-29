# Question batch: open questions no longer hold the auto-clear (12-29)

State: DESIGN ONLY, no code written. The first agent reached its 120k stop while reading. Branch `bugfix/question-batch-1229`, worktree `C:/ts3wt/question-batch-1229`, based on `bugfix/session-cost-hooks-1229` @ d44f788905 (another agent merges that one: do not commit to it).

## What Rodney asked for
1. Below the hard limit too, a merely open question does not hold the clear: write it down, then READY. HOLD stays for a half-finished irreversible step.
2. One questions file per terminal, gitignored: id, time asked, full text with options, state. Terminals never read or overwrite each other's file. Open questions survive a clear.
3. Right after a clear: ONE numbered batch with lettered options. "1a 2b 3 yes" closes those, a partial reply leaves the rest open. Asked at once only: what blocks all work, or concerns security or data loss.
4. Open over 6 h: may be answered only from a rule Rodney already set, citing where it is, and reported to him as answered that way. Never for release, merge, saves, security or money. No matching rule: stays open.
5. Handoff skill and rules updated; the orchestrator guard lets the main session write its own questions file and nothing more, all other refusals unchanged.

Limits: smallest change; leave the 140k and 180k limits, caveman and notification settings alone. New scripts: TypeScript run with node, no dependencies, Windows, Ubuntu and macOS. No selftest-all, gate, merge, posts, or install into the live mod.

## Facts read in the code
- `.claude/mods/auto-clear/hooks/auto-clear.ts`: lines 505-507 hold the two endings of the handoff request; 975-979 handle READY and HOLD; 620 reads "## Open questions" back only `if (isHard)`; 626 passes them to /handoff to ask again. `lacks()` needs a non-empty "## Open questions" section.
- `handoff-live.md` is shared by all terminals, so it cannot be the questions file.
- `.claude/hooks/auto-handoff.ts` `identify(inp, env)` (line 207) already gives a key per claude process, `<pid>-<start time>`. It stays the same across /clear, while the session id changes. It returns null for sub-agents, SDK sessions and sessions of another checkout. Neither it nor `alive()` is exported; importing the file is safe (entry check at the bottom).
- In the mod, `hookKeys(index, sessionId)` gives the same key. Read it before the clear: the session id is new afterwards.
- `orchestrator-guard.ts`: `decideMain` (642) case Edit/Write ends in `writePathOk || statusPathOk`, which does not cover `.claude/questions/`. `decideCore` (605) handles sub-agents first. Grep and Glob are allowed for main; Read is allowed for short files or a limit of 200.
- The handoff turn may use only Read, Write and Edit (plus CronList, ListAgents, ToolSearch), so the model cannot run a script to record a question.
- Hooks run from the main checkout (`.claude/settings.json` resolves the git common dir). `claude plugin list` shows the mod `auto-clear@ts3-local` is read from the main checkout's `.claude/mods/auto-clear` too.
- `chain-attention.ts` is named in `tools/selftest-all.ts`, `tools/selftest-inputs.json`, `tools/selftest-pure.txt` and `tools/public-strip.json`: a new hook most likely needs entries there.

## Proposed design (not tested)
New `.claude/hooks/questions.ts`, file `.claude/questions/<key>.json` in the main checkout, `.claude/questions/` in `.gitignore`.
- Entry: `{ id, askedAt, text, options: [], state: "open" | "answered" | "rule-answered", answer?, rule? }`. The model writes only text, options and state for a new one; the hook adds `id` (highest + 1) and `askedAt` at Stop, so the model cannot backdate the 6 h.
- Registered at SessionStart, UserPromptSubmit and Stop. Export `identify` from auto-handoff.ts for the key. Atomic write (temp file and rename).
- SessionStart: gives the file path and, if any are open, the batch, to be shown at the end of the first answer. The ids are the batch numbers, so they stay right after a partial reply. Mark the batch as shown.
- UserPromptSubmit: close questions by code only when the batch was shown and the whole message fits a strict form (`<open id><letter>` or `<open id> yes|no`). Unknown letter, the same number twice, or yes/no where the options do not start with it: stays open. Any other text: the model records it. A number that is closed already: say so.
- 6 h: a validator called by the guard on Write refuses `rule-answered` unless `askedAt` is over 6 h ago, `rule` is `<path>.md:<line>` and that line exists and is not blank, and no forbidden word (release, publish, ship, tag, deploy, push, merge, save, security, secret, token, password, money, price, cost, pay, buy, licence) is in text, options or answer. A false match only keeps it open. Such an answer is listed to Rodney once.
- The validator also refuses invalid JSON, a dropped open question, and a changed text or askedAt. Allow Write only on this file, no Edit, so the whole result can be checked.
- Damaged file: keep it as `bad-<key>-<time>.json`, say so with the path, never overwrite it silently. The word for word copy in handoff-live.md is the backup.
- Guard: main may Write only the file of its own key; another key, and any sub-agent, is refused; Read of another key is refused.
- Mod: one ending for both limits (write the question to the questions file and word for word under "## Open questions", answer READY). Below the hard limit add: HOLD only for a half-finished step that cannot be undone. Drop `if (isHard)` at 620. When the questions file has open entries, point /handoff at the batch instead of repeating the questions, else keep today's text, so nothing is asked twice. Change the HOLD toast at 979. Raise the version in plugin.json.
- Skill: file format, batch rule, ask-at-once exceptions, 6 h rule. `handoff-size-guard.ts` needs no change as far as read (lines 1-90 of 165).

Open design points: a terminal that is closed with open questions gets a new key (take over by session id on `--resume`, only if the old process is dead); an open AskUserQuestion dialog keeps the turn running and so most likely still holds the clear, so the skill should limit it to the ask-at-once cases.

## Self-checks to write
Two terminals; partial reply; damaged file; forbidden 6 h topic; 6 h answer without a real rule line; under 6 h; dropped open question refused; guard cases (own key, other key, sub-agent, other `.claude` files still refused). In the mod: a HOLD test, a below-limit open question that clears and is asked again, the request text.

## Baseline before any change
- `orchestrator-guard.ts --self-check`: ok, 789 cases.
- `claude plugin test .claude/mods/auto-clear`: 32 pass, 2 fail in 109 s, under a `timeout 110`. The names of the 2 were not captured and the cause is not known: run it again with more time before changing the mod.
- `auto-handoff.ts --self-check` and `handoff-size-guard.ts --self-check`: ok.
