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

## Now (2026-12-28 ~11:05 PHT, head 0bd106e36 + this commit)
- Done: failed-read retry is in (ClReadAll sets err on a failed read, dc53fae6c) with a test; copy and renewed page keep the page's
  write time; docs/1061 section 9 has stamp, pre-mortem and merge notes with step 6a (9.3).
- Mutants: `out-pc/mut.py` now runs TestClPageCopy alone, 2 at a time, own TEMP per mutant (~2 min each). Caught: first-damaged,
  both-damaged, wrong-lot, half-written, copy-time (base passes). Run the rest by name: renewal older-refused stamp-wrong stamp-none
  good-page-same memo-off openfail stale-tmp-age tmp-delete seal-not-written row-unstamped stamp-on-fail busy-written-off
  no-retry-window seal-not-read read-fault renewal-time copy-time. `timeout 590 python -u out-pc/mut.py <names> > out-pc/mut3.log`.
  native/m-* are copies: never commit.

## Left
1. Rest of the mutants (above).
2. asi 1.67 (`native/ts3native/build.cmd <out>`) and EA (`out-pc\ea.cmd`), copy over game-copy `ts3native.asi.lotpagecopy1228[-ea169]`
   (the files there are from before the last source changes), `builds.ts add ... --commit --lineage lotpagecopy[-ea169]`, ini pins
   `ts3native.ini.damaged-page-repro-1228[-ea169]`, EA `tools/static/refs-resolve-check.ts`, queue dry-runs, `test-audit.ts`.
   No managed change: the queues keep the pinned copy-first-save-1227 packages.
3. PLAN.md line, ledger row commit update. Later: selftest-all, push, gate.
