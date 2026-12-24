# RecordSkip player-path gates: census and design (2026-12-24, stopped at the context cap, no code written)

Goal: a lot whose records were skipped is fully paged in before the player can change it.
Base: 9ca3493d0a (WIP, unbuilt, see recskip-player-path-build-1224.md). merge/recskip-on-third-1224 @8eff8f481b not merged in.

## Player paths (decompiled Sims3GameplaySystems; none pages in today)
Only the background drain (`RsTick`, one lot/s, live and unpaused) pages in; no action gates on it.

| Path | Hook (file:line in decompiled) | On failure |
|---|---|---|
| Build / buy / sell / blueprint | GameStates.cs:3004 TransitionToBuildMode(), :3012 (Lot,EventArgs), :3034 TransitionToBuyMode(), :3042 (Lot,EventArgs), TransitionToBlueprintMode(Lot,bool). All UI entries go through these (BuildBuyModel, HudModel, BuyOnThisLot, BuildOnThisLot, EditTown, InteriorDesigner) | do not call original: stays where it was. lot == null: ensure all lots (EA picks the lot) |
| Bulldoze (all kinds) | Lot.Bulldoze(bool,bool,bool,bool) Lot.cs:6534 (BinCommon.BulldozeLot, PlaceLotContents, BulldozeThisLot, MoveLotToGameBin, PlayFlow all end here) | skip original. BinCommon.BulldozeLot is already patched by FpoEtBin, do not patch it twice |
| Place from library (Edit Town) | EditTownModel.BeginPlaceLotContents :1226 | return false |
| Place from library (new game) | PlayFlowModel.BeginPlaceLotContents :1105 | return false |
| Move / rotate lot | EditTownModel.BeginMoveRotateLotContents :1415 (ensure source and target, before Sims are kicked) | return false |
| Save to library / export / move pickup | DownloadContent.StoreLotContents(IExportableContent, ulong) SimIFace :164 (Bin.cs:157, :246, :790, EditTownModel :1440) | return 0 (callers test != 0) |
| Change lot type | EditTownModel.ChangeLotTypeHelper :2015 (both ChangeLotType overloads; the instance one is already patched by FpoEtHook) | return false |
| Place household / furnished household | EditTownModel.PlaceFromGameBin :2148, PlaceFromExportBin :2188 | return PlaceResult.ContentFailure |
| Move in | Lot.MoveIn, already patched: CbLotHook.MoveInHook (CloudedBorn.cs ~3406) | ensure, do not block (a skipped move-in strands the household). Only when cloudedborn patches are applied |
| Merge / split household | household only; any lot change goes through MoveIn / Place above [inferred] | none |
| Sell lot / evict | community lots are not sold; residential use needs a type change first [inferred] | none |

To check: each caller handles the false / 0 return with a visible result and no half state (Begin*, StoreLotContents,
Bin.cs:157). KickSimsOffLotAndBulldoze and KickSimsOffCommunityLot have already kicked Sims when the gate blocks.

## Shared helper (to write)
- Native: RkIcPick op 17 (free on both branches; check again): lot id, 0 = all. RkReconcileList() first, then RkPageInImpl
  per lot with records in g_rkOut; returns records still out for the lot (0 = complete), -6 busy, other < 0 = failed.
  Wrap in CL_GUARDED. Page-in already works paused and in build mode (only refuses while a save is written, -3).
- Managed: pure core `RecSkipEnsureCore.Run(step, canYield, yield, clockMs, cancelled)` so it can be tested offline:
  complete at once = allow; busy + can yield = Simulator.Sleep(0) and retry, bounded (about 5 s); busy + cannot yield = block;
  error or timeout = block; re-entry while one waits = block (repeat); world epoch changed = block (cancelled);
  paged something in: yield once so objects join and init, and if it cannot yield, block with "try again".
  CanYield: RouteBackoff.cs:956. Block message: StyledNotification (non-blocking), not a modal dialog.
- Register the patches in a new ApplyRecSkipPlayer() next to ApplyCloudedSeasonMutations etc.; helper returns allow when !RsOn().

## Count-only measurement (to write)
No new counter or switch slot needed. Op 2 log: add bytes = sum of RkFind(lot,obj)->len (eligible records, game 1, nothing
skipped). RkBefore: add the row len to a g_rkSkippedBytes total and print it in the "recskip: player ..." line. Note this is
serialized record size, not RAM; RAM needs a process memory comparison against a RecordSkip=0 arm.
Expected skipped count may be near 0 (born decides first).

## Selftests (to write)
tools/selftest/recskipensure/{run.ts,Test.cs} (pattern: tools/selftest/saveguard): page-in fails, busy until timeout,
cannot yield, repeat during wait, cancelled. Shape pins that each hook above calls the helper. Native: op 17 per-lot count
in clouded-test.h.

## Queue (to write, not armed)
Job A: new game, count only (`recskip: player list .* written=`). Job B: second new game, `skipped=[1-9]` else HOLLOW,
then buy mode and bulldoze on a listed community lot right after load, paused; object census, save, reload, compare with a
RecordSkip=0 arm. Do not call the harness op "pick" (it overwrites the player list).

Also still open from recskip-player-path-build-1224.md: PatchCounters size vs 9710, registry rows, docs, compile check.

## State 2026-12-24 (second agent, stopped at the context cap; nothing compiled or run)
Done:
- Step 1, 4e011ebe54: count only. `recskip pick-written rows= bytes=` (eligible, game 1), `recskip: player ... bytes=` and
  `skipped-bytes=` (skipped), Stat(10). Repro `clouded-recskip-count`, queue `clouding-recskip-count-1224`. Bytes are serialized size.
- Step 2, 120d18321c: merge of 8eff8f481b. Conflicts only in clouded-recskip-ops.inl, both sides kept. Read, not compiled.
Next:
1. Build native + ts3fixes (check `track.ts status` first) as `.recskip-player-1224`, register both, dry-run the count queue
   again (today it fails only on the two missing builds; its regexCases are otherwise unchecked).
2. Steps 3-6 of the brief: none written (helper, op 17, gates, block message, selftests, main queue).
3. Main queue: ts3agent `build_mode` only takes the home lot and there is no bulldoze op. Cheapest: two ops in
   `CloudedRecSkip` (buy mode / Lot.Bulldoze on the first RsLotOk lot with records out), no agent build.

## State 2026-12-24 (third agent: count mode built)
- `ts3native.asi` / `ts3fixes.package` `.recskip-player-1224` built (0.36.376-recskipplayer1224), registered with lineage
  `recskip-player` (not `register`ed, so no queue repinned). Native selftest passes; queue dry run rc 0. Not run in game.
- The merged `clouded-recskip-ops.inl` has no lost or doubled line (line counts against both parents). The merged selftest
  had a shadowed local and a leftover-copy clash between two blocks; both fixed.
- Not run: full `selftest-all` (only the tests that name the touched files), mutants, gate-check. Skipped-bytes increment in
  `RkBefore` has no selftest (needs a fake engine stream); the queue prints it.
- Next: helper, RkIcPick op 17 (check it is still free), buy/bulldoze gates, block message, their selftests, main queue
  (needs two `CloudedRecSkip` ops: buy mode and Lot.Bulldoze on a listed lot).
- Targeted selftests: 17 of 18 pass. OPEN: `tools/selftest/householdexempt` fails on 3 sites of the player-list writer in
  `CloudedRecSkip.cs` (`RsWritePlayer();`, the `IsPlayerSim` loop, `RsHasPlayerSim(l)`) not listed in its sites.json.
  Review them and list them before selftest-all or a gate.

## State 2026-12-24 (fourth agent: gates written, stopped at the context cap)
- Done: household sites listed (code was right). RecSkipEnsureCore.cs + CloudedRecSkipPlayer.cs (build / buy / blueprint / bulldoze
  gates, block message, test ops gatebuy / gatebulldoze), native ops 17 / 18, RkNoteSkipped with its byte test, selftest
  recskipensure (13/13 mutants), repro clouded-recskip-gates, queue clouding-recskip-gates-1224. Native build + selftest pass
  (build/rsp; from PowerShell with the VS Installer folder on PATH).
- NOT done: ts3fixes package build (CloudedRecSkipPlayer.cs never compiled), register .recskip-gates-1224 (native + package),
  queue dry run, docs/index.md, PLAN.md, ledger, gate-check, full selftest-all.
- Risks: EA's Patch may refuse a small static TransitionTo* (inlined), then no player list is written. A gate may block where the
  caller cannot yield (the queue requires "allow" lines). Design-table paths still ungated: place from library (both), move /
  rotate lot, save to library / export, change lot type, place household; move-in ensure.
