# Handoff: gap E, CloudedHooks classifier (2026-12-05)

Branch `gaps/e-classifier-1205` (worktree `.claude/worktrees/gaps-e-1205`). Details: docs/370 §41 (§41.7-§41.10 = gape2),
docs/51 V-660-19..24, I-660-28..35 (duplicate ids renumbered: the §38 rows are now V-660-22, I-660-29..32).

Done (gape2):
- Native: born gates on 9 creator call sites (stairs / pool / platform), late creators after the page-in layer load, `defer=` bits
  in `pagein-native`, `Expect(id, 4)`. Build `out-gape2` (native selftest passed on rerun; one timing flake under a running job).
- Managed: H3 table re-read (§41.8), H3 target replays per lot, world-wide wbd sweep after all queued replays (§41.9).
- `tools/clouded-world-scan.ts`: hook classifier port reading `CloudedCore.cs`; `hooks:` counts + `DISAGREE` (`--disagree-out`).
- Staged `game-copy/ts3native.asi.clouded-gape2-1205`, `game-copy/ts3fixes.package.clouded-gape2-1205` (from
  `build/ts3fixes-on-kCloudedBorn-kCloudedVacant.package`); queue `tools/harness/queues/clouded-all-gape2-1205.json` (asi + package
  repointed, deferral OK line required with regexCases).

Left (next agent):
1. Register both builds in `docs/data/builds.json` (`node tools/builds.ts add <file> --name native.clouded-gape2-1205 --commit <c>`;
   ts3fixes with `--name ts3fixes.clouded-gape2-1205`), check the tuning read-back shows kCloudedBorn/kCloudedVacant true, then
   dry-run the queue (`node tools/harness/queue.ts --dry-run ...`), and commit (separate commit, as fc55899ab did).
2. Mutation for the native gate: `ClDeferPure` has no selftest yet (add to `clouded-test.h`: born id skips, req id runs, id 0 runs,
   unknown id runs; flip one to see it fail).
3. CloudedCensus selftest (`tools/selftest/cloudedcensus`) may assert old H3 pins (Phone etc.): update if selftest-all fails.
4. `CbDropArchTwins`: log `path=defer` when `Expect(id,4)` top bit is set and no arch objects existed; only then remove `sCbArch`,
   re-key and the Mark op 5 Stairs/Pool/Platform pre-count (after a run shows `defer=` bits and no `unpaired`).
5. I-660-34: per-object data-keyed readers for the lot's objects (Donatable/Treasure/Tomb) instead of skipping when `others` > 0.
6. RP replays for Potion, SculptingStation, SlidingBookcase, TraitChip (then lift their pins).
7. After the gape2 run: forbid `cloudedhooks: disagree` except the known TreasureChestEP10 / SculptingStation / SlidingBookcase.
