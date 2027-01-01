# SvLock selftest assert (selftest.cpp:2349), 01-01

- `SvLock` is a test helper, not a save lock: it opens a fake save file with share mode 0 to act as another program holding it.
- Both failing runs stop after `savekeep 6 ok`: the caller is `TestSaveKeep(7)`, the `Meta.data` lock right after the folder is renamed back.
- Reproduced alone (`--savekeep 7`, loaded PC): 2 of 92 runs, error 32 (sharing violation). The Restart Manager listed no holder when asked right after.
- Inferred: something outside the selftest (scanner or filter driver) has the just renamed file open for a moment. In this test no product
  worker runs (flushReady=0, saveMode=0, no save slim), and the page writer is not part of it.
- Fix (test only): `SvLock` waits out error 32, then takes the same exclusive lock. A forced reader held 200 ms before it asserts
  without the wait (err 32) and passes with it.
- `TestSaveKeep`, `SvLock` and `savewrite.cpp` are identical in candidate 2f075ac980: it can hit the same assert.
- Not a product lock fault. Aside, not changed: `FlushPath` (savewrite.cpp) opens a freshly copied file with share 0 and no retry; a held
  file there makes that copy count as failed (the game's own step runs instead). Same on master.
- Checks: native selftest Steam (build.cmd) passed; `--savekeep 7` 34 of 34 with the fix. EA 1.69: see the commit follow-up or rerun
  the ea.cmd of the pagewriter checks with this worktree's paths.
