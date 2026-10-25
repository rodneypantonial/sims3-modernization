# 200. CC stress in Build/Buy and Edit Town

Status: static design + agent actions built (2026-10-26), no game run. Part of docs/191 (memory work is stress testing only since 2026-10-26, Rodney: the long CC soaks are dropped). Goal: saturate the game with CC to find growth that survives removal; live mode was covered (cc-use-setup, 8b924b13), Build/Buy and world editing were not.

Claims are marked **[verified static]** (read in the decompiled script DLLs, `game-copy/decompiled/`), **[inferred]** or **[community]**.

## 1. What the agent already had (inventory, 2026-10-26)

| Area | Actions | Path |
|---|---|---|
| Buy mode | `buy_open`, `buy_category`, `buy_close` (CasHandlers), `catalog_search`, `catalog_objects` | the Buy button / category button handlers |
| Objects | `buy_object` / `sell_object` / `move_object` / `place_object` / `replace_object` (live or Buy), `place_objects` / `remove_objects` (town-wide, 8b924b13) | direct create: `CreateObjectOutOfWorld` + `FindGoodLocationNearby` + `AddToWorld`; delete = `Destroy` |
| Build mode | `build_mode`, `tool_select` (tool 0 wall, 1 wallpaper, 2 floor, 4 object, 12 sledgehammer, 16 stairs ...), `tool_drag` (mouse events at window pixels from a floor-pick homography), `build_level`, `build_presets`, `auto_roof` | the game's own native tools (`UserToolGeneric` + forwarded mouse) |
| Memory loops | `catalog_loop` (Build catalogue pucks), `buy_sell_loop` (live, direct create + sell), `mem_mark`, `mem_gc` | |
| CAS / outfits | `wear_parts`, `cas_pool`, `restore_outfit` | special outfit |
| Edit Town | none (only `load_world` / `load_save` state `EditTown`, `enter_live_mode`) | |

Gaps found: no object placement through the Buy cursor in a loop (everything created objects directly), no sell tool, no mode enter/exit cycle, no Edit Town lot action, inventory objects not removable by id.

## 2. How Build/Buy placement and delete work

- **Catalogue click** = `BuildBuyModel.SelectBuyProduct(product, hide)` -> `UserToolUtils.SetCurrentUserTool(4, productKey, ...)` + `StartForwardingEventsToUserTools` [verified static, Sims3GameplaySystems `BuildBuyModel.cs`]. Tool 4 is the native hand / placement tool; the object is created by native code when the click lands and reported back through `World.OnObjectPlacedInLot(objectId, lotId)` (WorldEvent `OnObjectPlacedInLot`) [verified static: callback registration in `World.cs`; that the native tool fires it for a Buy placement is inferred from the name, checked by the `placed` count of the first run].
- **Pattern presets**: `SelectBuyPreset` -> `UserToolGeneric(2, key, preset)` for floors, `(1, ...)` for walls, `(51, ...)` other [verified static].
- **Sell / delete**: the Buy sell button is `UserToolGeneric(12)` (`BuyController.OnSellTool`), a click on an object sells it; the native tool then raises `OnHandToolSold`, which `LotManager.OnHandToolSold` and the Interior Designer career listen to [verified static]. Hand tool = 4 with an empty key, design tool = 11, clone (eyedropper) = 22.
- **Undo stack**: native only; script sees only lengths via `World.OnUndoRedoStateChange(undoLen, redoLen)` and no script code subscribes or clears it [verified static: no subscriber in the DLLs]. Whether the native list holds deleted objects (and their resources) until mode exit is open [inferred risk, the `-empty` mark after exiting to live mode separates it from in-mode growth].
- **Catalogue icons**: docs/193 L1 (the `mCustomControlInstanceDict` pin) is refuted; L2 (cell layouts freed only by finalizers) stays, covered by `catalog_loop` and the forced-GC pairs.
- **Build items**: walls (tool 0, 25 room), floors (2), wallpaper / paint (1), doors and windows are objects (tool 4 with a wall-object product), stairs (16), terrain paint (design / terrain tools, not driven). Resource paths: products from the catalogue (`UserToolUtils.GetProductList`, `GetFloorPatternPresetListByType`, `GetWallPatternPresetListByType`); textures through the ResourceCache (docs/39, docs/198 §4).

## 3. Edit Town and lot counts

- **Lot plots are fixed by the world file** [verified static for the script surface]: `World` exposes no call that creates a lot except `World.CreateHouseboatLot(width, height, type, subtype)` / `DeleteHouseboatLot`; `EditTownModel` has place-contents, bulldoze, change type, evict, move, export, but no new-plot call. New plots are made in Create-a-World [community: CAW is a separate program that writes the `.world` file].
- **The only in-game plot growth is houseboats (Island Paradise)** [verified static]: `Gangway.ChangeHouseboatSize` creates a houseboat (+ its own lot) at a port, one per gangway; when a houseboat sails off, `Helm` / `Houseboat.UnsetPortGangway` frees the port, so another houseboat can be bought there. No houseboat count cap was found in script [verified static: no constant or check]; a native cap in `CreateHouseboatLot` is not checked [inferred open]. So the lot count is bounded by the world file everywhere except IP houseboats, where it is bounded only by what the player does (and by docs/66 address space).
- **Lot placement from the library** (`EditTownPlaceTool.PlaceLotTask`) [verified static]: `BeginPlaceLotContents(info, lotId)` (import of an export-bin package or the game bin's `LotContents`; sets the plot's lot type to the entry's) -> `UpdateRoutingData` -> `PlaceLotContents(angle, position, progress)` (`BinCommon.PlaceLotContents`) -> `EndPlaceLotContents` (commercial / residential subtype, flush of a temporarily imported export package, `EnsureLotObjects`, dirty-thumbnail update). **Bulldoze** (`EditTownBulldozeTool`) -> `EditTownModel.BulldozeLot` -> `KickSimsOffLotAndBulldoze` (`SendObjectsToProperLot`, `BinCommon.BulldozeLot`, thumbnails, 4 s sleep). Household placement uses `PlaceFromGameBin` / `PlaceFromExportBin` (pay, move-in) on top; not driven (household state, evictions).
- **What can grow in Edit Town** [inferred]: per placed lot the imported contents and their resources, lot thumbnails (`UpdateDirtyLotThumbnails`), routing data rebuilds; all bounded by the plot count, so a leak shows as growth per place + bulldoze cycle on one plot.
- **CAW automation verdict**: not with ts3agent. CAW does not run TS3W.exe's script VM with our plugin; plot creation would need driving a separate editor UI (GUI automation) and a world rebuild per test. Not worth it: the game loads a fixed plot set, so world-editing growth is measured per plot cycle in Edit Town instead.

## 4. Synthetic CC gap (tools/cc-gen.ts)

cc-gen clones OBJD objects (and their OBJK, VPXY, meshes, footprints, textures, thumbnails) and CASP parts. Build CC it does not make:
- **Wall / floor patterns**: catalogue resources of their own (wall and floor pattern entries with a preset and texture / material) [inferred: resource types not confirmed in this repo]; cc-gen would need those types in its container set, a source pick from the base-game pattern families and an STBL name. ~1 h + a load check. Not built: first see whether `bbp-*` repaint cycles with EA patterns grow at all.
- **Doors / windows**: OBJDs with the wall-object flag; cc-gen can already clone one with `--source objd:<instance>` [inferred]; `bb_cc_cycle` skips wall objects (`Placeable`), placing them needs a wall run first (tool 0) and a wall-face click. Not built.
- **Terrain paints, fences, stairs, columns**: other catalogue types; not needed before a first result.

## 5. Built (ts3agent, 2026-10-26)

All STRESS (labelled, not a player flow: the counts and the loop are the agent's, each step is the player's path). Every loop marks `<prefix>-full` after the fill and `<prefix>-empty` after the removal, each followed by `gc-before` / 2 forced collections / `gc-after` (as `mem_gc`). The same tag every cycle, so `node tools/mem-report.ts report --log <ts3native.log>` "repeated marks" lists each against its previous cycle: growth in every cycle = leak lead, only in the first = cache fill; `gcDeltas` pairs the forced GCs.

- **`bb_cc_cycle`** (`MemStressHandlers.cs`) `{name: "CCGen", objects, cycles, skip, mode: buy|build, paint_presets, dwell_ticks, prefix: "bb"}`: per cycle enter Buy (or Build) mode on the home lot (`GameStates.TransitionToBuyMode` / `ToBuildMode`), camera over the lot centre; per object the catalogue click (`SelectBuyProduct`) and one click at a free spot (an out-of-world probe of the same product finds it with `FindGoodLocationNearby`, then is destroyed); placements counted from `OnObjectPlacedInLot`; mark; sell tool click on each placed object, missed ones destroyed and counted (`fallback_deletes`); exit to live; mark. Build mode: an optional 4x4 floor patch round the lot centre tile repainted with floor preset (c-1) mod k each cycle (same tiles, new pattern).
- **`et_lot_cycle`** `{cycles, bin, lot, dwell_ticks, prefix: "et", stay}`: enter Edit Town (`GameStates.TransitionToEditTown`), pick a lot-only game-library entry and an empty unowned plot of the same type it fits, then per cycle the place tool's model calls (§3), mark, `BulldozeLot`, mark; back to live mode.
- **`buy_object sim_inventory`** now tracks the objects it adds, so `remove_objects` removes them (inventory add / remove cycle).
- Repros (`tools/harness/repros.json`): `live-cc-cycle` (3 cycles: 400 objects over the town + up to 150 Sims dressed -> `live-full`, remove all + `restore_outfit all` -> `live-empty`; 100 inventory objects -> `inv-full`, remove -> `inv-empty`), `bb-cc-cycle` (5 Buy cycles x 40 objects `bb-*`, 3 Build cycles x 20 + repaint `bbp-*`), `et-lot-cycle` (5 lot cycles `et-*`).
- Queue `tools/harness/queues/cc-build-stress.json` (dry-run ok, not run): cc-2k set, asi `ts3native.asi.rctrim` (0.36.80 includes 0.36.79 memlite), `bp-cc-live-trimoff`, `bp-cc-live-trimon` (`[ResourceCache] TrimAfterCleanup=1 TrimEveryMin=1`: no trim-now op exists on the 0x87 channel; the per-minute trim is the cheap stand-in, a native op 6 "trim now" would let the repro trim right after each removal), `bp-cc-buildbuy`, `bp-cc-edittown`; 15 + 15 + 12 + 8 = 50 min of play, ~65-70 min with loads.

Risks [inferred, to check in the first run]: tasks keep running while Build/Buy/Edit Town pause the clock (catalog_loop and EditTownModel's own tasks rely on it); the native placement tool may want more than one move event before a click lands (then `click_misses` = objects); the save must have free ground round the home lot centre and a lot-only library entry that fits an empty plot (else the actions fail with that reason).
