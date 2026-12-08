# Handoff: clouded world / calendar mutations, lane A (2026-12-09)

Branch `feature/clouded-mutation-catchup-seasons-1209` on dev `merge/clouded-cost-1208` @ `59dc10d06` (`736211c29` is not on the
dev remote). Study, table and what is built: `docs/clouded-mutations-seasons.md`. Nothing run.

Remaining, in order: (1) festival page-in: `IsKickNeeded` once when a season boundary was crossed (M2), egg-hunt controller as
`Lot.ChangeSeason` + `RefreshEggs` pre-hook skipping out lots (M5); (2) memory log of `kSeasonTransition` times + page-in season step:
Wildflower winter fade (M6), LeafPile rot (M8), FacePaintingBooth `UpdateParts` (M13); (3) re-cloud wildflower pick (M7), H9
marker dedupe on re-cloud (M17), Edit Town / resort conversion pre-hook (M18); (4) repros + queues (Steam SV, EA store world),
counters via `tools/registry.ts reserve fixes`; docs/51 ledger entries listed in the study.
