# Handoff: clouding work that was off, the Alienware's share (2026-12-13)

Branch `feature/clouding-off-alienware-1213` from `merge/integration-1212e-fold2` (e224fe3fc). **Stopped at the context limit. Not run in the game, no build registered, full selftest and gate-check not run.**

## Done
- **`kCloudedTravelHold` default ON** (source and package tuning). The two open gates are closed (`CloudedTravelHold.cs`):
  - Trip home (`GameStates.ReturnFromVacationWorld`, before EA changes anything): goes only after a good hold. Stuck: the household stays, EA's "the trip is off" notice, two more rounds a minute apart while the town plays on. The last round may load a deferred lot beside what stands there (`SgLastTry`). Then given up until the next request.
  - Edit another town and the way back (hook moved to `GameStates.EditWorld`, before its state is set): stuck = Edit Town stays open, its exit button and height map come back.
  - A throw in either no longer lets the trip go.
- **`kCloudedHbSailLive`, `kCloudedRecloudRouteCross` default ON** in source and tuning (Rodney's rule of 12-13). HbSailLive does nothing until the ini has `RecloudKeep=1` (Lenovo, L2).
- `NEVER_LOG` (harness) has `travel-hold: STUCK `: any job fails when a lot holds a trip.
- Checked: travelhold, saveguard, hbsail, recloudtrigger selftests, harness self-check, Steam compile. Mutants killed: 6 of 6 (hold core), 18 of 18 (hold), 114 of 114 (save guard).

## Pre-mortem of the travel hold
- All household Sims dead abroad and a lot that never loads: nobody asks for the trip home again after three rounds. The player can only quit without saving. Saves there are refused for the same reason.
- `LeavingUpdate` and a routing rebuild run although Edit Town stays [verified in code]; that this is harmless is [inferred].
- EA sends the end-of-trip request again each day [inferred]; a term end and a death ask once, hence the rounds.
- The four method names on EA 1.69 are not checked: `travel-hold: SKIP` there means no hold. Require `travel-hold: hooks in` in the queue.

## Left, in this order
1. Ini rows in `native/ts3native/ts3native.ini`, not changed yet. No fault was found for any of them in the docs; the code was not reviewed again:
   - `Offload=1` (docs/395; read pool stays 0 until this passed). Detection for `NEVER_LOG`: `cloudoff: worker fault`, `cloudoff: drain timeout`, `cloudoff verify diff`, `cloudoff io flush-fail`.
   - `CloudWarm=1` with `CodeKB=14336`, `CloudWarmKB=3072`, `CloudWarmSlots=1352` (docs/396, Rodney 12-09; Steam only). Detection: `jit: fault .*CloudWarm drain`.
   - `PageInRequests=1` (docs/1008): nothing asks until Apex has PR loinyx/Sims3-ApexRadiance#215 (its lot streaming must call `ts3native_lot_pagein_request` and skip clouded lots). Leave Apex alone.
   Look for selftests that pin the old values.
2. Census from finished logs (not started): lots held per pin class, gnome lots, venues without a tag, per world, from `cloudedcensus` lines. Table to PR #3.
3. Two queues, dry-run only: one trip out and home with the hold (require `travel-hold: hooks in`, no `STUCK`), one sweep with the rest.
4. docs/51 rows for the [inferred] lines above (reserve ids with `tools/registry.ts`), fix-ledger row, docs/index.md, `docs/handoff/travel-save-hold-1213.md` sections 3 and 4 (trip home and edit town now refuse).
5. `selftest-all --changed` through `waitfor.ts` after the fold and the master merge, build and register, gate-check, final comment on PR #3.

Commands need `TS3_REF_DIR=<main checkout>/game-copy/assemblies` (the worktree has no game-copy).
PR #3: claim posted as comment 7668590412; the answer was not read yet. The Lenovo's L5 and L6 name the same items.
