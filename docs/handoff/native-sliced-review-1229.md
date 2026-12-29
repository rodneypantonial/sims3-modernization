# Handoff: native sliced review (branch bugfix/native-sliced-review-1229, from 8cb94ce3cb)

Done: findings 1-5 and 6a, 6b. `native/ts3native/selftest-only.cmd` passes. No game run, no selftest-all, no gate.

Left:
- 6c (saveslim, off by default): clouded page files are never scanned, so outfits used only by a clouded lot can be
  dropped. Fix: no drops (`known = false` or `st.drops = false`) while the manifest has `CL_PAGED` rows. saveslim also
  builds into saveslim-tool.exe, so it needs its own way to read that. Test in saveslim-test.h.
- 6b has no test (needs a FindNextFileW seam).
- The new tests were not each run against the unfixed code.
- Note only: a page of 16 MB or more is still refused (-21); no CRC streaming.
- A quit drop that happens after the quit still restores the old script context vtable word (ClLayerTeardown).

Needs a game run: a sliced page-in with the lot check on (slice times; the walk is once per slice).

## Review fixes (2026-12-29)
- Sliced drop rc is now -30 (CL_PI_LOTGONE): no damage mark, row and page kept; a later ask that finds no lot gets -5 and ends the row, so an old page never goes into a later lot. A lot back under the same id counts as the same lot. Codes and readers: comment above ClPageInPrep's helpers in clouded.cpp. RepairRetry takes -30.
- Per-slice lot check uses the ClFindLot memo (plain reads, walks on a mismatch).
- Tests added: Done after the drop (clouded-test.h), quit refused inside a slice (clouded-sliced-test.h pass 2). Neither run against the unfixed code.
- Not done: record-skip test still asserts g_clStageN only (needs commit true: pending file plus nhd in a fake world folder, then g_clPendRes == 1); 6c.
- Expected conflicts: CloudedSaveGuardCore.cs RepairRetry line (managed-save-review); clouded.cpp ClRowEnds / ClDoneImpl mark line (native-stale-review).
- Needs a game run: sliced page-in slice times; leave the world or Edit Town mid-load.
