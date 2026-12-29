# native-save-review-1229

Review of 8cb94ce3cb (native save code). All five findings confirmed in the code.

| # | Finding | Fix |
|---|---|---|
| 1 | A half-sent household-things list leaks into the next save | cleared at `open` and by a new `ownbegin` line that `HmSave` sends first |
| 2 | `SwKeepNow` did not wait for the flush worker | `FlushWait()` before `SlimWait()`; the worker takes no sim-thread lock, the wait is the one the next save already does |
| 3 | `save-lost.txt` read cut at 1024 characters, later notes dropped | native loads the whole file (heap, under 4 MB, freed at the next load), C# cut handling removed |
| 4 | Any open error of the played list counted as "no file" | only `ERROR_FILE_NOT_FOUND`; an unread file is never written over, each later `played:` line reads it again and adds what memory got. The save is not refused |
| 5 | Played and lost lists renamed without a flush | `FlushFileBuffers` before the rename |

Limit of 4: `saveas` to a different name while the old file is still unreadable writes only what memory holds to the new name (the old file stays).

`bugfix/cvl-review-fixes-1229` fixes the bed list with `bedbegin`; `ownbegin` has the same shape. Its `open` does not clear `g_plBedNewN` (not needed with `bedbegin`).

## Not done (second review of 8cb94ce3cb, not confirmed here)

1. MEDIUM, do first: `ClNamedRows` (`clouded.cpp` about 947): `cap *= 2` happens before `realloc` is known to work; with `unread` given a failed one lets `ClParse` write past the old buffer. Set `cap` after success; test with a failing realloc (`CL_MAX` 512, first size `CL_MAX * (CL_KEEP + 1)`).
2. LOW: `clouded-offload.inl` `CoApply`: a job ending -99 never leaves `g_coPend` / `g_coFlushIds`, so `ClSourceAsk` (`clouded.cpp` about 3597, 3612) stays UNREADABLE. Remove the entries in the -99 case and call `CoPoll` before asking.

## Second round (bb70d9d804)

Points 1 (`ClNamedRows` cap) and 2 (-99 job keeps its lot held) of "Not done" above are fixed and tested. `selftest.exe --clouded` and `--played` pass.

Left open:

- 3 (confirmed, not done): `ClCopyPost` queues every job to the thread pool with no limit, each reads page and copy. Fix: a static `SRWLOCK` around `ClCopyMake` in `ClCopyRun` (pool threads wait, the sim thread never does, nothing dropped). Test: hold the lock, post, assert the copy is not made and `g_clCopyPending` is 1.
- 4 (confirmed data loss, not done): `saveas` to a new name while the old played file is locked writes only memory to the new name, and `g_plBlind` is cleared, so no retry ever reads the old file: the new save loses the earlier played marks. The old file stays. Fix: `g_plFrom` = old key, written into the new file as `# from <key>`, read by `PlLoad`; each later `played:` line tries to read that file and adds its ids (and stone if none), then drops the line. A `saveas` back to `g_plFrom` sets `g_plBlind` instead of writing over it.
- 5: mutant proof of the branch's `// mutant:` lines was running at handoff (result in the agent report). The `FlushFileBuffers` calls before rename (finding 5) have no test: not observable. The C# changes (`ownbegin` send in `CloudedHouseholdMade.cs`, cut handling removed from `CloudedSaveBarrier.cs`) were not proven by taking them out.

Mutant results (each line applied to a scratch copy, then `--clouded` or `--played`): 10 of 11 killed. Survivor: `played.cpp` "an unread file is written over". The test locks the file with share 0, so the rename fails even without the guard. Fix the test with a readable played file over 256 KB (also blind): after `add`, its bytes must be unchanged.

## Third round

- 3 done: PageCopy jobs run on an own thread pool of one thread (`ClCopyEnv`), not behind an SRWLOCK (blocked default-pool threads would make Windows add threads). The sim thread only submits. A backlog keeps `g_clCopyPending` above 0 longer, so renewal answers -8 and "busy" last longer.
- 4 done: `# from <key>` as designed, plus `played: whole` (0 while a file is unread or owed). ts3fixes `sPlayedKnown` = that answer at load: aggressive cleanup, ClearNpc history and born-urn stand down for the session otherwise (before, a locked file at load left them acting on an empty set). A deleted owed file stays owed: the cleanup stays off for that town.
- Limits: two different files locked in two sessions, then Save As back onto the middle one, can lose the older file's marks. An owed file overwritten by another town adds that town's ids (only keeps more households).
- asi and ts3fixes must ship together (`ownbegin`, `whole`; an older asi answers 0: cleanup off).
- Needs a game run: PageCopy under a real backlog, one load showing `whole` = 1 and the cleanup still acting.

## Open at handoff (2026-12-29 12:25)
- Full `selftest.exe` (no args) exceeds 420 s (first run 37 min, 978 CPU s, killed). Log stops after "unseen fallback (docs/202)", i.e. in TestA10..TestRouteWorkerWait or later. `--played` and `--clouded` PASS. Cause unproven: diff touches no routing code [inferred not ours]; HEAD A/B not done (git archive copy needs CRLF on build.cmd).
- `node tools/selftest-all.ts` not run on this commit.
- Untracked, safe to delete: native/ts3native/nsr-nt.cmd.
