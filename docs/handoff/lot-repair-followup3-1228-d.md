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

## Review fixes (bugfix/lot-repair-followup3-1228)

- A kept page's mark now goes only when the written list (the rows really written) names that page, or names a newer one after this
  session restored it. Object counts are no longer proof; a later session knows no restore and keeps the page.
- A stale-page scan that cannot read a list or `bad.txt` prunes nothing until the game quits; a file that stays unreadable
  means no pruning in any session.
- A bad lot's page gets its mark and notice and is never restored; each stale load logs the count of kept pages.
- Inferred Save As risk: docs/51 I-1074-3.
- NOT done, next step: merge the second-copy branch 1e51d0501. Its finding: use `ClPageOrCopy` in `ClStaleSeen`; no
  `ClCopyOrphans` while `g_clKeepAll` or `g_clStaleAll`.
- No selftest-all, gate, game run or push.
- State at the context cap: `selftest --clouded` passes on 5deb24c0e. Full native selftest failed once on the timing assert
  `p5b-test.h:466` (`adm2 < adm1`), not rerun. Steam 1.67 asi compiled. NOT done: full selftest rerun, ts3native EA 1.69
  (`/DTS3A_TABLE`), ts3fixes 1.67 and EA 1.69 (`tools/setup/build-fixes.ts`, `TS3_REF_DIR`), selftests saveguard, saveaudit,
  cloudinggates. Mutants run and killed: restored, restored gen, written rows, scan bail, bad seen, bad not restored.
  Not run: failed save (its anchor `if (!commit) ClPendDrop();` occurs twice), rename.
