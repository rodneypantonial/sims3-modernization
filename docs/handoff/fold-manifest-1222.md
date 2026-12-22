# fold-manifest-1222: native review findings of the clouding fold

Branch `bugfix/fold-manifest-1222` from `merge/clouding-fold-1221` @452f90531f, worktree `.claude/worktrees/fold-manifest-1222`.
**Status: items 2, 4, 5 and 3 are fixed (commits in the table), not run in game, mutants not run (waived until 12-25); item 1 belongs to a separate agent.**
All line numbers are `native/ts3native/clouded.cpp` at 452f90531f unless another file is named.

| Item | Finding | Status |
|---|---|---|
| 1 MAJOR | failed manifest write only logged | confirmed by reading, design below, open points |
| 2 MAJOR | page accepted with ctx flag 0 | **fixed in a3c6798b2f**, selftest green, not run in game |
| 3 minor | rows appended without checks | **fixed in de59e73282**, selftest green, not run in game |
| 4 minor | failed ledger read rewrites the file | **fixed in 75eb923af2**, selftest green, not run in game |
| 5 minor | nested -2 frees the running load | **fixed in 702e308b94** (same lot id only), selftest green, not run in game |

## 2. ClOutWriteImpl (start here: smallest MAJOR)
- [verified, docs/51 V-827-1 and I-827-5] EA ignores the return value of the lot write (vtable +0x28). Success is ctx+0x14: the context constructor 0x7D76F0 sets it to 1, writes AND their result into it (V-827-6), and the lot save returns `bl & [ctx+0x14]`. So gate on `ctxOk` only and **never on `r`**.
- Fix: after the `cycleOpen` check, `if (!ctxOk)` log, `DeleteFileW(g_clOut.temp)`, return -21. No row is written at that point. CloudedRecloud.cs already handles any non-zero answer except -20 / -99 with `CiReattach`, "lot untouched", and returns before the drop.
- Not read: whether the table save 0x7D6710 also updates the flag, and whether the package commit in `ClOutTear` reports an error. The page-written log line does not print the flag, so old logs cannot show that good pages have 1; add it to that line.
- Test: put the accept decision in a small pure function and cover flag 0 / 1 with a complete package.

## 1. Manifest before the save
- Confirmed: `ClSavePost` (2585) runs after `g_saveGameOrig` (savewrite.cpp:492); on -1 it only logs. The ledger line is written only after a manifest that worked (2512).
- Place for the new write: `SaveInfoHook` (savewrite.cpp, after the keep copy, when `r == 0`). It already refuses with `SW_KEEP_REFUSED` (11) before EA writes anything. This replaces the reviewer's "before g_saveGameOrig": a refusal there would skip EA's own cleanup path (docs/51 "Safety copy failed = save refused").
- Shape: a prepare step writes and flushes `born.<ticks>.pending`; `ClSavePost` renames it to `born.<ticks>.txt` on result 0 and deletes it on any other result. Ledger line and `ClPrunePages` stay after the rename: a ledger line after a failed first save would make the next load report missing pages (-2).
- `ClWriteAll` skips its own flush when the offload flush is on (`CoFlushOn`): the pending file needs a real flush.
- `ClSaveRow` changes the live row. Prepare must work on a copy; change the live rows only after success.
- `ClPrunePages` reads only `born.*.txt`: pages named only by a `.pending` file must be kept too.
- Load (`ClOpenImpl`): with no exact manifest, take a `.pending` of exactly this clock. Both can exist for one clock (two saves while paused, crash in the second). Idea [inferred, check]: the pending one belongs to the save when the save's .nhd is newer than it, because EA writes the working copy after it and CopyFileW keeps the write time.
- Who may refuse: only managed code knows whether EA ignores the result (`CloudedSaveGuardCore.Written(travel, kind)`: travel save, unstoppable town move). `SgKeepWrite` returns early when no lot needs a copy, so it does not arm native for an ordinary save: arm the manifest strictness separately, before that early return, through `ClIcCarry` (ops 12 to 14 are the existing arm, result and count; check that new op numbers are free). Not armed (older ts3fixes): write the save, as today.
- Not refusable: retry the write in `ClSavePost`, and tell the player through `SgNotice` if it still fails.
- Open: `SgKeepWrite` notes that Save As over an existing name and the Passport delete the old save before this point, so a refusal there would leave no save at all. Find out how to recognise them; until then they must be written with a warning.
- Open: when ts3fixes pushes the clock (`ClIcClock`, 3103) relative to the info step, and whether anything between the info step and `ClSavePost` changes the rows or the lots' object counts.
- Tests: the fake save in clouded-test.h (about 865 to 1000) already runs `SaveGameHook` with `SaveInfoHook`; saveguard selftest for the managed side. New counters: reserve through tools/registry.ts.

## 3. ClOpenImpl append (2670)
- Deferred rows can already be in `g_clSet` when the manifest is read (`g_clSetN > g_clDefN` lets them through), so duplicates and more than CL_MAX rows are possible.
- Fix: skip an id that `ClFind` already finds, and stop at CL_MAX with an error line.
- Open choice: on a duplicate, keep the deferred row or the manifest row. `ClManifestWrite` never lists a deferred lot, so a duplicate points to an earlier manifest and the deferred row looks right [inferred]. A row that does not fit leaves its lot empty without an owner: the load should report it as a failure (-2 path), not only log it.

## 4. ClFileLine (612 to 620)
- `ClReadAll` answers NULL for: file missing, sharing violation, empty file, 16 MB or more, no memory, short read. The code then writes a file with only the new line.
- Fix: write only when the read worked, the file does not exist, or it is empty; otherwise log and leave the file. Other caller: the create-seen list at 3131.
- A failed read also makes `ClLedger(false)` answer "never had born lots", so a load with an empty manifest folder stays silent. Report that case instead.
- Test: hold ledger.txt open without sharing, add a line, check that the old lines are still there.

## 5. Nested ClExportPageIn (2185)
- A nested call for another lot is already safe (`g_clReq == id` check). For the same lot, `ClPageInImpl` answers -2 and `ClDoneImpl(id, -2, 1)` clears `g_clReq` and runs `ClQtDone` / `ClImpDone` while the one-call load runs.
- Fix: extend the guard at 2180 with `rc == -2 && g_clReq == id && g_clInPageIn == id`. Do not refuse on `g_clReq` alone: a Done with -2 is also what frees a mark whose own Done never came. `g_clInPageIn` is declared at 3207 and must move up.
- The lot race test (clouded-test.h, `ClDoneImpl(0x4F3A21, -2, 1)`) still has `g_clInPageIn` set from above: set it to 0 there and add the nested case before it.

## Decided code for items 4, 5, 3 (second agent, 2026-12-22; read in the code; written as below, see the table)
Order 4, 5, 3; one commit each. Line numbers moved by about +11 in clouded.cpp after item 2.
- **4.** `ClReadAll(path, len, DWORD* err = NULL)`: err 0 when read, empty, or ERROR_FILE_NOT_FOUND / ERROR_PATH_NOT_FOUND; else the open error, or ERROR_READ_FAULT for short read, no memory, 16 MB or more. `ClFileLine` gets a `DWORD* err` out: with add and err it logs and does not write. `ClLedger` answers `has || err`: `ClManifestWrite` then writes its 0-lot manifest (safe: without it the next load takes an older manifest), and `ClOpenImpl` answers -2 with its own log text ("ledger not readable"). `ClIcSeen` stays as it is (new pair = 1). Managed Open only logs a negative answer (CloudedBorn.cs, world loaded), so -2 blocks nothing. Test with `g_clRoot` on a temp folder and ledger.txt held open with share 0.
- **5.** At the top of `ClDoneImpl`, after the slice check: `rc == -2 && g_clReq == id && g_clInPageIn == id` logs and returns -1; declare `g_clInPageIn` beside `g_clReq`. New point: a fault leaves `g_clInPageIn` set, and a later -2 for that lot would then never free `g_clReq`. So `rc == -99 && g_clInPageIn == id` must clear `g_clInPageIn` in Done. Keep the text `if (g_clReq == id) g_clReq = 0;` (a mutant line names it).
- **3.** Helper `ClSetAdd(row)`: 1 = `ClFind` has the id (the row already there stays), 2 = `g_clSetN >= CL_MAX`, 0 = added and `g_clGen++`. Use it for the append in `ClOpenImpl`; count both, one ERROR line for rows that did not fit, duplicates in the manifest-read line's own extra line. **Do not return -2 when the set is full** (this replaces the note in section 3): managed calls `CiResWorld(n > 0)`, so -2 would switch the id reserve off for the up to 512 live rows.

## Checks still to run
Item 2 ran: `node tools/selftest/bornensure/native-check.ts` (builds selftest.exe, runs --clouded), saveguard and hook-sites --check, all green. recloud: its 295 + 63 checks passed, but `recloud/run.ts` runs its own mutants by default and was cut off there by a timeout, so its source rows did not run as a set; the new row was checked on its own. **Do not start recloud/run.ts while mutation runs are waived** (it has no skip flag). The full selftest.exe did not run.
Items 4, 5, 3 ran: native-check.ts (--clouded) at each commit, saveguard and hook-sites --check on the last one, all green.
Still to run:
Native selftest-only build, clouding and save selftests, ts3fixes compile if managed code changes, hook-sites --check. No full selftest, gate, mutants or game run (task rules).
