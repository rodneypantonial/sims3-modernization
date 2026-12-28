# Handoff: lot-page-copy-1228 (step 6b, second source for a damaged clouded lot page)

WIP. Branch `feature/lot-page-copy-1228` from 573ab5d52, worktree `C:\ts3wt\lot-page-copy-1228` (game-copy is a junction).

## Choice
An exact second copy of the same page. Pages are immutable per generation, so the copy loses no progress and brings no stale ids.
Keeping the previous page instead would do both.

## Built [verified: `selftest.exe --clouded` PASS incl. TestClPageCopy; full native build log not yet checked; not run in game]
- `native/ts3native/clouded-pagecopy.inl`, `[Clouded] PageCopy=1` (default 1, ts3native.ini).
- `copy.<lot>.<gen>.pkg` + `.hdr`, written and read back on a pool thread (QueueUserWorkItem): after OutWrite, and after a
  good page check (covers pages written before). A good copy is never overwritten.
- Page check fails (-4 path, `ClPageFile`): the copy is checked and loaded; the damaged page gets a hard link `*.pkg.damaged`; logged.
- Prune deletes a copy only together with its page (so bad.txt lots keep both). `ClNextGenIn` skips a generation a copy holds.
- Native test `TestClPageCopy` in clouded-test.h: over the cap, first damaged, both damaged, wrong lot, half written, page gone, prune.

## Disk use (measured on this machine's clouded store, 5496 pages of all test worlds)
Total 1.09 GB, average 198 KB per page, largest 766 KB. A copy is the same size plus 64 B, so disk use about doubles.
Cap 1024 MB of copies per world folder; over it no new copy is written, nothing is deleted. The cap is not an ini key.

## Missing
1. Full `build.cmd` result (full selftest was still running at handoff; `--clouded` alone passed).
2. Mutants (suggested: copy not read back; good copy overwritten; fallback skips the check; prune keeps or drops the copy alone).
3. PLAN.md, docs/data/fix-ledger.jsonl, design doc with "pre-mortem" and "static review", docs/index.md line, builds.json row.
4. One damaged-page game job per edition (Steam 1.67, EA 1.69), written, not started, dry-run. Flip one byte of
   `page.*.pkg` of a re-clouded lot, then expect `recloud page-copy used` and no `recloud page-refused`.
5. `node tools/selftest-all.ts` (check tools/selftest/cloudedini/run.ts for the new ini key), push, gate.
6. Merge with lot-repair-page-1228 (a1e50cea520265810): it must try this copy (inside `ClPageFile`) before repairing from an older page.

## Known limits
- After a copy is used, it is the only source until the lot is re-clouded to a new generation; the page itself is not rewritten.
- A prune between the copy job's read and write leaves an orphan copy (counts toward the cap).
