# Older queues in the gate of test/clouding-combined-1219 (2026-12-19)

Cause: the gate dry-runs every queue that names a changed repro. The combined branch changes 12 existing repros; the sibling branch changed none (0 dry runs). The 11 queues fail on their own old pins, not on the repro changes.

- Archived (replaced): 6 queues, table in `docs/data/queue-archive-2026-12-19.md`.
- Repinned to clouding-combined-1219-ea169 (asi and ini rc1219d-fold-1219-ea169), gateBranch `test/clouding-combined-1219`, not run in game: `clouded-native-defer-1210-1208w` (rewind off), `far-newrepros-1212-far-sim-1213-ea169`, `night-savemark-1214-ea` (smoke job stops the queue), `save-empty-lot-1212`. The dry run of each must have rc 0 before the merge.
- OPEN, still fails: `clouded-savecomplete-1205`. Its Sunset Valley job is covered by `sv-savecomplete-recloud-slot` in the save matrix queue; its Bridgeport job (repro `clouded-savecomplete-bp`) was never run and has no replacement. It needs a new pin, gateBranch, regex cases, rewindGroupBySave and progress guards in the repro (the Sunset Valley repro has them), or a decision to archive it.
