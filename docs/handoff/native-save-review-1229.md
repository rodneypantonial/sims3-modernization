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
