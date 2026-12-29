# Flaky native selftest (clouded-test.h:933, saveslim-test.h:216): WIP, cause not proven

Branch bugfix/save-selftest-flake-1229 from 09f280733. This commit holds diagnostics only, no fix.

## Seen (logs in the clouding-final build folder, read only)
- m-native.log: `z != INVALID_HANDLE_VALUE`, clouded-test.h:933. The test opens a page it just wrote with share mode 0.
  Error code was not logged. Inferred: something else held the file (ERROR_SHARING_VIOLATION); holder unknown.
- m-native3.log: saveslim-test.h:216. One assert with five conditions, so "temp file left behind" is not shown:
  a failed rewrite step (SlimFailed) fits as well. Which case and which step: unknown.
- The Alienware's selftest hang is a separate, test-only cause (bugfix/native-save-review-1229); it leaves these two alone.

## Shipped code, read, not measured
- saveslim.cpp SlimRewrite: MoveFileExW of the temp file over the ExportDB has no retry (SvOpen has one, 8 x 200 ms).
  A scanner holding either file without delete sharing would give "rename failed"; the save stays as the game wrote it,
  slimFails counts, and DeleteFileW(tmp) can leave ts3native-slim.tmp (next run overwrites it). SaveSlim is Enabled=0.
- Page open: ClOpenFail/ClBusy answer -8 (ask again) on a locked page. ClWriteAll (clouded.cpp:585) renames without retry.

## Added
- DIAG lines: clouded-test.h:933 (error, holder PIDs, copy jobs), saveslim-test.h:216 (case, step, Windows error).
- saveslim.cpp: g_svErr, logged when a pass fails. `selftest.exe --saveslim` runs that part alone.

## Next
1. Build, then loop selftest.exe (own TMP/TEMP) with and without CPU load until a DIAG line appears.
2. Scanner stand-in: a second process opening new files under TEMP with FILE_SHARE_READ only (ctypes CreateFileW).
3. If the holder is external: bounded retry in SlimRewrite for errors 32 and 5, logged, plus a test holding the
   ExportDB ~400 ms that fails without it (case 7, read-only target, must still fail). Test-side lock at 933: retry
   only on error 32.
4. 20+ full runs with and without load; selftest-all. Not done yet, and no selftest-all before this WIP commit.
