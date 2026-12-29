# native-stale-review-1229 handoff (from 8cb94ce3cb)

Done: findings 1, 2, 3, 7, 8 (first part). Check with `native/ts3native/build.cmd out`, then `out\selftest.exe --clouded`.
No dedicated test for 3, 7 and 8 (3 needs a world).

Left, all confirmed by reading `clouded-stale.inl` / `clouded.cpp`:

- **4** Locked newest page, lot without a row: `ClStaleSeen` lets the busy page replace a readable older candidate, `ClStaleHold` needs a row, so nothing retries. Plan: keep the best proven candidate (header, gen, time) in `ClStaleLot`; in `ClStaleApply`, when `s.wait`, the lot is empty and the row is missing or older than it, add that row (the existing hold then retries the newest, older loads after 30 s). `ClStaleCarry` since fix 3 carries the mark for lots with a born row, not for lots with no row: carry those while `s.wait`. Do not add rows mid-session (managed id reserve is set at load only).
- **5** `ClRetryRead` / `ClOlderRead` return 0 on a read error. Return -1; in `ClStaleSeen` treat an unknown mark as busy when the page is not already ours, never write or delete it then (the `mine` loop must use `mn > 0`); `ClOlderAt` returns unknown without writing; `ClStaleCarry` needs `k <= 0`; page-in answers -8 (`ClOlderRow` near `behind =` in `ClPageInPrep`).
- **6** `ClOpenImpl` reads the manifest without `err`. Pass it and retry about 2 s. Managed (`CloudedBorn.CbWorldLoaded`): n = -2 means no born-mark, no id reserve, lots only from page evidence.
- **7 rest** `g_rkChecked` stays set after a refused save (check returned short lots). Clearing it then makes `RkSavePre` page in again and set `g_rkUnsafe`; decide first what that does to the save (`g_rkUnsafe` consumer near `clouded-recskip-ops.inl:370`).
- **8 second part** `clouded-recskip-ops.inl` about line 37: `RkOpen` deletes a good index after a failed read. Read with `err`, delete only when `err == 0`.

Overlap with `bugfix/native-save-review-1229` (at 1d8c732c54): both edit `clouded-test.h` only; it does not touch `clouded.cpp`.
