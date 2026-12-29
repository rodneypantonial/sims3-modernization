# Question batch: open questions no longer hold the auto-clear (12-29)

State: built on `bugfix/question-batch-1229`, not merged, not live. Contains `bugfix/session-cost-hooks-1229` @ d44f788905.

## What it does
- `.claude/hooks/questions.ts` (SessionStart, UserPromptSubmit, Stop): one file per terminal, `.claude/questions/<pid>-<start time>.json`, gitignored. Batch after a start or clear, "1a 2b 3 yes" closed by code, questions of a closed terminal move to the next session that starts, 6 h rule answers. Rules for use: handoff skill, "Open questions".
- `orchestrator-guard.ts`: the main session may Write its own questions file only; the content is checked by `questions.ts` `check()`.
- auto-clear mod 0.3.2: an open question is written down and answered READY at every size; HOLD below the hard limit only for a half-done step that cannot be undone.

## Goes live
With the merge to master in the main checkout: hooks and settings are read from there. Terminals that are open must be restarted for the new hook entries and the mod.

## Known limits
- The model decides whether to write a question down; a question it forgets is only in `handoff-live.md` or lost.
- "answered" is recorded by the model when the reply is not a pure "1a 2b": code cannot check that the user really said it.
- A cited rule line is checked for file, place and content, not for meaning. Each such answer is reported once.
- A pid that is in use again without a known start time counts as alive (Linux, macOS), so its questions wait until it ends.
- `tools/claude-clear-probe/driver/drive.ts` (line 197) still plays the old HOLD for a plain question. Not changed, not run.
- Not run: selftest-all, a live clear with the new hook.

## Mod tests
`claude plugin test .claude/mods/auto-clear` needs about 510 s. Under `timeout 110` two test files are killed ("the file did not load", exit code 143) and count as 2 failures; with 580 s the unchanged code gave 81 pass, 0 fail.
After the change: the full run gave 82 pass, 1 fail; the fail was the new open-question test itself (its 60 s countdown outlasted the test). With `AUTO_CLEAR_WINDOW_MS` set in the two new tests, both pass (run alone). The full suite was not run again after that test-only fix.
