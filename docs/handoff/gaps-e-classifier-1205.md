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
1. Done: builds registered (447f17a88, read-back true/true), queue dry-run clean, ClDeferPure selftest + mutation caught, census selftest updated.
4. `CbDropArchTwins`: log `path=defer` when `Expect(id,4)` top bit is set and no arch objects existed; only then remove `sCbArch`,
   re-key and the Mark op 5 Stairs/Pool/Platform pre-count (after a run shows `defer=` bits and no `unpaired`).
5. I-660-34: per-object data-keyed readers for the lot's objects (Donatable/Treasure/Tomb) instead of skipping when `others` > 0.
6. RP replays for Potion, SculptingStation, SlidingBookcase, TraitChip (then lift their pins).
7. After the gape2 run: forbid `cloudedhooks: disagree` except the known TreasureChestEP10 / SculptingStation / SlidingBookcase.
