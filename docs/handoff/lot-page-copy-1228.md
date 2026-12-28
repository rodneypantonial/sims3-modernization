# Handoff: lot-page-copy-1228 (step 6b, second source for a damaged clouded lot page)

WIP. Branch `feature/lot-page-copy-1228`, worktree `C:\ts3wt\lot-page-copy-1228` (game-copy is a junction). Base fcc0bc3a8 merged.
Design, pre-mortem, static review: docs/1061 section 9.

## Done
- Copy, fallback, renewal of the damaged page, orphan-copy prune, cap log with counts.
- Harness: page_files and repro.ts taken from test/damaged-page-repro-1228 (18b832a16), plus op `healed` (self-test ok);
  repro `clouded-damaged-page-copy-sv`; queues `tools/harness/queues/lot-page-copy-1228-{steam167,ea169}.json`.
- PLAN.md, fix-ledger, index line.

## Missing
1. (done) Full build.cmd: selftest ok, `out-pc\n167\ts3native.asi` built (includes the new tests); not yet registered.
2. EA 1.69 asi: `out-pc\ea.cmd` (writes out-pc\ea169). Copy both asi to game-copy as `ts3native.asi.lotpagecopy1228` and
   `-ea169`, register in docs/data/builds.json (branch in the note). Then `queue.ts <queue> --dry-run` for both.
3. Mutants: `python -I out-pc\mut.py <name>` one at a time (base first-damaged both-damaged wrong-lot half-written renewal);
   each must fail, base must pass. None has run to completion.
4. `node tools/selftest-all.ts`, push, gate. Merge with lot-repair-page-1228: it must try this copy before an older page.
