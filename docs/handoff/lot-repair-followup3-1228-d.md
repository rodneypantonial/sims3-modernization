# Lot repair follow-up 3, lane 6f: load of a list older than its save

## Prune question: yes, it could delete the only good page [verified by reading]
Save with the list unwritten, load it (older `born.*.txt` taken, `ClOpenImpl`), save again: `ClManifestWrite` ->
`ClPrunePages` -> `ClPruneRun` (`clouded.cpp`, page loop) keeps only pages named by the live set or a `born.*` file, so
the lot clouded after the older list lost `page.<id>.<gen>.pkg` (+ `.hdr`, `.ids`). Same for gen N+1 of a lot the older
list named at gen N (which also loaded the older gen silently).

## Change
- `clouded-stale.inl` (new), called from `ClOpenImpl`: pages no list names, written after the list read and not after the
  loaded save, header good and `simTicks` <= this save's clock: empty lot -> row added / raised to that page; else kept,
  player told. Stale or no list: every unnamed page gets `<page>.keep`; `ClPruneRun` never deletes a marked page.
  Mark not writable: no prune until quit.
- Carry op 30 + `SgStaleTell` (`CloudedSaveManifest.cs`, called after Open in `CloudedBorn.cs`): notices with lot names.
- `TestClPend` block in `clouded-test.h` covers restore, unsaved-session page, earlier list, unproven, non-empty, no list.

## Open
- Native selftest `--clouded` 1.67: PASS (it first failed on the no-list case: a page was restored with no lower bound; fixed).
- ts3fixes C# (1.67 and EA 1.69) not compiled; saveguard and saveaudit / cloudinggates / householdexempt / travelhold /
  savekept not run; native 1.69 compile not run.
- docs/51 not updated. No selftest for `SgStaleTell`.
- A lot holding kept objects (keep row) is only told about, never restored.
- Merge with lot-page-copy-followup-1228 @4bd023788: it factors the row loop of `ClPruneRun` into `ClNamedRows` and adds
  `ClCopyOrphans`; take theirs, then re-add the `seen` callback and the `ClKeepMarked` check in the page loop.
  `ClOpenImpl` and `clouded-test.h` may conflict textually. Stale restore reads `page.*` only, not `copy.*`.
- Left from 6e: build ts3fixes 1.67 and EA 1.69.

## Follow-up (compile, tests, keep marks)

- ts3fixes 1.67 and EA 1.69 and ts3native 1.69 compile; no code fix needed. saveguard needed stubs for `LotManager.AllLots` and
  carry op 30, and now tests `SgStaleTell`.
- `.keep` release (`ClStaleRelease`, called in `ClManifestWrite` before the prune) [verified by selftest]: the mark goes when the
  written list names the lot at the kept page, or at a newer one holding at least as many objects. Limit: a lot never clouded
  again, or since with fewer objects, keeps its pages for good.
- The newest write before the save now wins over the highest generation.
- Refused by the header check: another game, world or game build (kept, told) [verified by selftest]. Not told apart: a Save As
  branch or a quit session of the same game in the same world. Their page can be restored into an empty lot when the list is
  stale and the write time falls between the list and the loaded save [inferred, not run].
- `--clouded` cases in `TestClPend`: each of 12 protections removed in turn fails it.
