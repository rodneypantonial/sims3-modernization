# Handoff: lot-page-copy-1228 (step 6b, second source for a damaged clouded lot page)

WIP. Branch `feature/lot-page-copy-1228`, worktree `C:\ts3wt\lot-page-copy-1228` (game-copy is a junction). Base fcc0bc3a8 merged.
Design, pre-mortem, static review: docs/1061 section 9.

## Done
- Copy, fallback, renewal of the damaged page, orphan-copy prune, cap log with counts.
- Harness: page_files and repro.ts taken from test/damaged-page-repro-1228 (18b832a16), plus op `healed` (self-test ok);
  repro `clouded-damaged-page-copy-sv`; queues `tools/harness/queues/lot-page-copy-1228-{steam167,ea169}.json`.
- PLAN.md, fix-ledger, index line.

## After the review FAIL of 680f3e162 (fixes in the tree)
- Copy used only with the page's own header, byte for byte; unreadable page header refuses it (lot marked bad by the -4 path).
  Good page with a different copy: copy rewritten. Retries read/post once per (lot, generation). A failed open while a copy
  job runs returns -8, not -6. Failed writes delete their .tmp; older .tmp swept at prune. PageCopy state log line.
- Item 1 (renewal and 1 GB cap log): both already in the code.

## Missing
1. Selftest: `cmd /c out-pc\st.cmd` (builds, runs --clouded, prints CLOUDED_OK); log out-pc/st.log.
2. Both asis again (`native/ts3native/build.cmd <out>`, `out-pc\ea.cmd`), copy to game-copy `ts3native.asi.lotpagecopy1228[-ea169]`,
   `builds.ts add ... --lineage lotpagecopy[-ea169]` (the builds of 680f3e162 were dropped).
3. Dry-runs: only failure seen was unregistered ini pins `ts3native.ini.damaged-page-repro-1228[-ea169]` (builds.ts add).
   EA packages: ref check is tools/static/refs-resolve-check.ts; the builds.json note of fixes copy-first-save-1227-ea169
   records 0 unresolved. Agent package is byte-identical for Steam and EA: not re-checked.
4. Mutants (out-pc/mut.py needs new patterns for first/both/half/renewal; add stale-copy `memcmp(own, h` off, header-unreadable
   `!own` off, good-page `!same` off, memo off, ClOpenFail, .tmp delete, ClStaleTmp age). Then docs/1061 section 9 text.
5. selftest-all, push, gate: not this lane step. Merge with lot-repair-page-1228: try this copy before an older page.
