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
