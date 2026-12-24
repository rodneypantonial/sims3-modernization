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

## State 2026-12-24 (fifth agent: compiles; ungated-path census done, no new gate code; context cap)
- 24ebbb1848: ts3fixes package compiles (the game's mscorlib has no Func / Action(): own delegates in RecSkipEnsureCore).
  recskipensure ok after it (13/13 mutants, 12 shape pins). The package in build/ is from that source, not registered.
- Offline patcher check (ReflectionOnly IL read of EA targets and RsGateHooks against InlineShape): the five TransitionTo*
  methods are 44 bytes, Lot.Bulldoze(4) 446, hooks 19-30 bytes: all shape 0, so docs/293 refuses none. Static only; the
  runtime "already compiled" refusal cannot be checked offline.

### Census for the open gates (decompiled Sims3GameplaySystems; write these next)
Refactor RsGate to take a lot id (0 = all); add a quiet mode for move-in.
1. EditTownModel.BeginPlaceLotContents(UIBinInfo, ulong, out int) bool: false, rot 0. UI EditTownPlaceTool.cs:345
   (AutoPlaceLotTask, forced EP venue) ignores the result: on block also set mPlacementLot = null so it cannot place on a
   stale lot (EA then NREs in that task; it is a sim task, so the gate can wait and normally allows).
2. PlayFlowModel.BeginPlaceLotContents(IExportBinContents, ulong, out int) bool: false. Caller checks.
3. EditTownModel.BeginMoveRotateLotContents(UIBinInfo, ulong, out int) bool: page in info.LotId and lotId before EA kicks
   the Sims; false. EditTownMoveRotateTool.cs:213 checks.
4. SimIFace DownloadContent.StoreLotContents(IExportableContent, ulong) static: return 0. All 4 callers handle 0
   (Bin.cs:157 ExportHousehold, :246 ExportLot, :790 StoreLot, EditTownModel:1440). Shape-check it offline.
5. EditTownModel.ChangeLotTypeHelper (private static, 6 args) bool: false. Note: EditTownController.cs:888 reads false as
   "has invalid objects" and asks to delete them; a block there shows that dialog after ours.
6. EditTownModel.PlaceFromGameBin(UIBinInfo, ulong, PlaceAction) and PlaceFromExportBin(.., .., .., bool):
   PlaceResult.ContentFailure. New game also needs BinCommon.PlaceFromExportBin(Household, ExportBinContents, Lot,
   PlaceAction, bool, ref Sim) (PlayFlowModel.cs:849 and :1140 bypass the model).
7. Lot.MoveIn is already CbLotHook.MoveInHook (CloudedBorn.cs:3407): page in with `if (!bOnLoad)`, ignore the answer
   (blocking strands the household), no message. Only there when the cloudedborn patches are on.
- Why upstream gates matter: Lot.Bulldoze is also called inside place / move / cancel (BinCommon.cs:823, EditTownModel
  :1379 :1479 :1563). A block there leaves EA placing onto an unbulldozed lot. With 1-6 paged in first, those calls see
  nothing out and pass.
- Still to do: gates 1-7 + tests/mutants, register .recskip-gates-1224, queue dry run, docs/index.md, PLAN.md, ledger,
  selftest-all, gate-check.

## State 2026-12-24 (sixth agent: all census paths gated; code and targeted tests only)
- Gated (CloudedRecSkipPlayer.cs, 15 patches): place from library (EditTownModel and PlayFlowModel Begin), move / rotate
  (source and target), StoreLotContents (returns 0), place household (game bin, export bin, BinCommon for a new game), change
  lot type (at EditTownController.ChangeLotTypeTask, so EA's "delete invalid objects" dialog is never reached), forced venue
  (at EditTownPlaceTool.AutoPlaceLotTask; blocked = UI restored, wizard step prompts again). Move-in: quiet page-in in
  CbLotHook.MoveInHook, never blocks. Records that stay out remain listed: the 1/s drain retries (stops after a hard
  page-in fail), and a game save still lacking them is refused once, then written after a safety copy (read in code, not run).
- Verified: ts3fixes package compiles; recskipensure 13/13 core mutants, 18/18 wiring mutants, 24 pins; householdexempt ok
  (no new filter site). Patcher check (offline, `powershell.exe` 5.1, not pwsh): all 15 EA targets and hooks have inline
  shape 0. One dependency failed to load ReflectionOnly there; every target was still listed.
- Not gated: RealEstateManager resort purchase calls the static EditTownModel.ChangeLotType in live mode and deletes invalid
  objects without a page-in [verified call, effect inferred].
- Not checked: in-game behaviour; callers' UI answer to false / 0 / ContentFailure was not re-read beyond the census; the
  venue restore is untested at runtime.
- Next: register `.recskip-gates-1224` (rebuild package), queue dry run, docs/index.md, PLAN.md, ledger, selftest-all,
  gate-check.

## State 2026-12-24 (seventh agent: resort purchase gated)
- c0a2a02947: `RealEstateManager.BecomeResortOwner` gated whole (lot 0 = every skipped record) before the lot picker and the
  payment; `ConvertToResort` gated on its lot. 17 patches. Callers of BecomeResortOwner: Computer and Phone interactions.
  Blocked = EA's method not called, no money moved, the free-resort prompt is not used up.
- BuildBuyModel's resort-desk prompt also changes the lot type, but only from build mode, gated on entry [inferred].
- Not gated: plain venue purchase (changes ownership only). Its price may read lot objects [inferred].
- Smoke queue stays `clouding-recskip-gates-1224` (buy, bulldoze, "gates NOT all patched" forbidden). The resort path is a
  dialog: no test op, not run in game.
- Built and registered (`builds.ts add`, lineage `recskip-player`, no repin): `ts3native.asi.recskip-gates-1224`
  (d2808d0631d7, 0.36.376-recskipgates1224) and `ts3fixes.package.recskip-gates-1224` (212578e2e742), from c0a2a02947.
  Native selftest ok, queue dry run done, recskipensure (13/13 core, 20/20 wiring, 26 pins) and householdexempt ok.
- Next: docs/index.md line, PLAN.md, fix ledger, docs/51 (the two [inferred] above), full selftest-all, gate-check, run the queue.
