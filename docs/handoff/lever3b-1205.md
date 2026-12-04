# Handoff: clouded lever 3b, future-world holders (2026-12-05)

Branch `gaps/lever3-worldtypes-1205`, worktree `.claude/worktrees/lever3-worldtypes-1205`. Docs: docs/370 §46 (holder table), §45, §42
(merged from `gaps/f-desim-stub-1205`). Stopped at the context limit.

## Done
- Merged `gaps/f-desim-stub-1205` (UnloadDesim, `kCloudedDesimStub`).
- Code (all under `kCloudedWorldTypes`, default off, except the `Lot.MoveOut` pre-hook, which is under `cloudedborn`):
  `CloudedWorldTypesCore.cs` (`FutureRefuses(.., pickServed)`, `PickServed`, `Bucket`, `Pin(.., ceDirty)`), `CloudedWorldTypes.cs`
  (`CwtMarkStart`, `CwtRecordPick`, `PickHook` on `FutureDescendantService.BuildAvailableLotLists`, `CwtPickFallback`),
  `CloudedBorn.cs` (mark start call, live scan arg, `Lot.MoveOut` pre-hook).
- Self-check `tools/selftest/cloudedworldtypes` green, 9/9 mutations. Scan flags `--lever3b`, `--desim`; scan self-check ok.
- Offline Oasis Landing: 0+1 -> 11+2 (lever 3b) -> 12+2 (+desim).
- `node tools/setup/build-fixes.ts --on kCloudedBorn,kCloudedVacant,kCloudedWorldTypes,kCloudedDesimStub --tag clouded-lever3b-1205` compiles.

## Left
1. Register the build: rebuild at the commit, then `node tools/builds.ts add build/ts3fixes-on-kCloudedBorn-kCloudedVacant-kCloudedWorldTypes-kCloudedDesimStub.package --name ts3fixes.clouded-lever3b-1205 --commit <c>`;
   check the read-back of all four switches; stage to `game-copy/ts3fixes.package.clouded-lever3b-1205`.
2. Queue `tools/harness/queues/clouded-lever3b-1205.json` from `clouded-all-gape-1205.json` job 0 (asi `clouded-p2h-1205`, ini
   `Clouded.Born=1`, `clearUserDirs`), new repro in `tools/harness/repros.json`: `load_world` Sunset Valley PlayFlow + `picker_play`
   (as `clouded-born-sv`), `portal_prepare`, `travel_future {prepare:true}` (TravelHandlers.cs:467; first arrival of a new save = born
   load of Oasis Landing), soft wait, `travel_home`, round trip check (`CloudedBornCheck` roundtrip). Require `settings on: ...
   kCloudedWorldTypes`, `kCloudedDesimStub`, `cloudedworldtypes: mark ce-dirty=False pick-hook=True`, `cloudedworldtypes: arrival
   pass=`, `cloudedworldtypes: descendant pick served=`, `cloudedborn: roundtrip listed [1-9][0-9]* equal`; forbid
   `cloudedworldtypes: .* threw`, `arrival pass state unknown`, `clouded-desim: household-touched`, `roundtrip .* differs [1-9]`,
   `scriptErrorsMax: 0`. regexCases for each; `node tools/harness/queue.ts --dry-run`.
3. Next holders (offline): Vehicle / BikeRack on NPC homes, role givers, rabbit holes (11), purchasable venues (8); time statue exact
   path (buff at the pass from the mark's statue type, `BuildStatue` at page-in).
4. Ledger: I-660-32 (cost equal between mark and pick: nothing touches a born lot in between) to docs/51 via the registry tool.
