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

## Step 6b (head 838e7e3cc)
Done: stamp = the page header CRC in the paged manifest row (9th column, `ClLot.seal`; born.<ticks>.txt, never the save).
87843d820: copy loads with header unreadable or page gone only if it matches the seal; native --clouded PASS.
838e7e3cc: repro clouded-damaged-page-hdr-copy-sv + a job in both queues; page-files.ts --self-test ok.

## Missing
3. Mutants: `python out-pc/mut.py` (16 incl. base, one at a time, compiles copies in native/m-*, source untouched) started,
   log out-pc/mut.log; stopped at the context cap before any result: rerun. Delete native/m-* afterwards (untracked, never commit). Not covered by any
   selftest: `row.seal = h.headerCrc` in the re-cloud write (only the hdr repro in game).
4. asi 1.67 (`native/ts3native/build.cmd <out>`) and EA (`out-pc\ea.cmd`), copy to game-copy
   `ts3native.asi.lotpagecopy1228[-ea169]`, `builds.ts add ... --lineage lotpagecopy[-ea169]`, also ini pins
   `ts3native.ini.damaged-page-repro-1228[-ea169]`; EA ref check tools/static/refs-resolve-check.ts; queue dry-runs.
5. docs/1061 section 9 (seal, pre-mortem: row without seal is refused; static review), PLAN.md, fix-ledger.jsonl.
Later: selftest-all, push, gate. Merge with lot-repair-page-1228: try this copy before an older page.
