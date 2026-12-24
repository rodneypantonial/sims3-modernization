# save matrix `identical` FAIL, third fold (bp-savematrix-third-fold, 2026-12-24)

- Verified: only `06b981ed` (OBJS, the world's script state) in the `.nhd` differed between off save 3 and on save 1. The release-mode arms differ only in `routeasync` and `discourage`. Control pair and per-fix (each switch alone, off saves around) were identical. The saves were deleted, so bytes and records are unknown.
- Inferred: a one-time change of script state between the two saves, not caused by the switches. Data loss is not shown and not ruled out. `bp-savematrix-v036rc4b-steam` had `identical: FAIL` too (resource unknown); rc5 passed.
- Next: run `tools/harness/queues/save-matrix-third-fold-rerun1-1224.json` from this branch. On a FAIL the line `identical evidence` says whether the closing off save matches the on save, and the saves are kept in `probe-out/save-matrix/kept/<t>`. Diff: `DETAIL=1 TS3_USER=<that dir> node tools/harness/save-diff.ts <off> <on>`, then name the OBJS classes with `save-sources.ts`.
- Do not release the fold on a clean rerun alone: three PASSes do not explain the FAIL.
