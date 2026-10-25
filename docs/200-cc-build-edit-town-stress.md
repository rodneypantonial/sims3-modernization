# 200. CC stress in Build/Buy and Edit Town

Status: static design + agent actions built (2026-10-26), no game run; Build-mode and Sim-inventory synthetic CC added the same day (§6). Part of docs/191 (memory work is stress testing only since 2026-10-26, Rodney: the long CC soaks are dropped). Goal: saturate the game with CC to find growth that survives removal; live mode was covered (cc-use-setup, 8b924b13), Build/Buy and world editing were not.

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

## 4. Synthetic CC gap (tools/cc-gen.ts): closed 2026-10-26, see §6

cc-gen clones OBJD objects (and their OBJK, VPXY, meshes, footprints, textures, thumbnails) and CASP parts. Build CC it does not make:
- **Wall / floor patterns**: catalogue resources of their own (wall and floor pattern entries with a preset and texture / material) [inferred: resource types not confirmed in this repo]; cc-gen would need those types in its container set, a source pick from the base-game pattern families and an STBL name. ~1 h + a load check. Not built: first see whether `bbp-*` repaint cycles with EA patterns grow at all.
- **Doors / windows**: OBJDs with the wall-object flag; cc-gen can already clone one with `--source objd:<instance>` [inferred]; `bb_cc_cycle` skips wall objects (`Placeable`), placing them needs a wall run first (tool 0) and a wall-face click. Not built.
- **Terrain paints, fences, stairs, columns**: other catalogue types; not needed before a first result.

Closed by §6 except columns (no catalogue type of their own looked at).

## 5. Built (ts3agent, 2026-10-26)

All STRESS (labelled, not a player flow: the counts and the loop are the agent's, each step is the player's path). Every loop marks `<prefix>-full` after the fill and `<prefix>-empty` after the removal, each followed by `gc-before` / 2 forced collections / `gc-after` (as `mem_gc`). The same tag every cycle, so `node tools/mem-report.ts report --log <ts3native.log>` "repeated marks" lists each against its previous cycle: growth in every cycle = leak lead, only in the first = cache fill; `gcDeltas` pairs the forced GCs.

- **`bb_cc_cycle`** (`MemStressHandlers.cs`) `{name: "CCGen", objects, cycles, skip, mode: buy|build, paint_presets, dwell_ticks, prefix: "bb"}`: per cycle enter Buy (or Build) mode on the home lot (`GameStates.TransitionToBuyMode` / `ToBuildMode`), camera over the lot centre; per object the catalogue click (`SelectBuyProduct`) and one click at a free spot (an out-of-world probe of the same product finds it with `FindGoodLocationNearby`, then is destroyed); placements counted from `OnObjectPlacedInLot`; mark; sell tool click on each placed object, missed ones destroyed and counted (`fallback_deletes`); exit to live; mark. Build mode: an optional 4x4 floor patch round the lot centre tile repainted with floor preset (c-1) mod k each cycle (same tiles, new pattern).
- **`et_lot_cycle`** `{cycles, bin, lot, dwell_ticks, prefix: "et", stay}`: enter Edit Town (`GameStates.TransitionToEditTown`), pick a lot-only game-library entry and an empty unowned plot of the same type it fits, then per cycle the place tool's model calls (§3), mark, `BulldozeLot`, mark; back to live mode.
- **`buy_object sim_inventory`** now tracks the objects it adds, so `remove_objects` removes them (inventory add / remove cycle).
- Repros (`tools/harness/repros.json`): `live-cc-cycle` (3 cycles: 400 objects over the town + up to 150 Sims dressed -> `live-full`, remove all + `restore_outfit all` -> `live-empty`; 100 inventory objects -> `inv-full`, remove -> `inv-empty`), `bb-cc-cycle` (5 Buy cycles x 40 objects `bb-*`, 3 Build cycles x 20 + repaint `bbp-*`), `et-lot-cycle` (5 lot cycles `et-*`).
- Queue `tools/harness/queues/cc-build-stress.json` (dry-run ok, not run): cc-2k set, asi `ts3native.asi.rctrim` (0.36.80 includes 0.36.79 memlite), `bp-cc-live-trimoff`, `bp-cc-live-trimon` (`[ResourceCache] TrimAfterCleanup=1 TrimEveryMin=1`: no trim-now op exists on the 0x87 channel; the per-minute trim is the cheap stand-in, a native op 6 "trim now" would let the repro trim right after each removal), `bp-cc-buildbuy`, `bp-cc-edittown`; 15 + 15 + 12 + 8 = 50 min of play, ~65-70 min with loads.

Risks [inferred, to check in the first run]: tasks keep running while Build/Buy/Edit Town pause the clock (catalog_loop and EditTownModel's own tasks rely on it); the native placement tool may want more than one move event before a click lands (then `click_misses` = objects); the save must have free ground round the home lot centre and a lot-only library entry that fits an empty plot (else the actions fail with that reason).

## 6. Build-mode CC and Sim-inventory CC (2026-10-26, built, not run)

**Formats** (base-game census of FullBuild0-2 + DeltaBuild0-2 + thumbnails, 2026-10-26; type names from the SimsWiki PackedFileTypes table, docs/24 §10):

| Kind | Root type | Count in base game | What cc-gen clones | Thumbnails (same instance) | Status |
|---|---|---|---|---|---|
| wall / floor pattern | 0x515CA4CD CWAL "Catalog Wall/Floor Pattern" | 241 (230 with a name) | CWAL + every IMG it names (own texture keys per item); complate XML 0x0333406C stays shared | 0x0589DC44-46, groups 0, 4-9 | [verified static] type, refs, name pair; wall vs floor = description text ("wall covering" / "floor tiles") |
| door / window | OBJD (0x319E4F1D) | doors, arches and windows by internal model name `door*` / `window*` (e.g. `doorSingleCountry`, `windowIntl`) | as any object: OBJK, VPXY, meshes, footprints, textures | 0x0580A2B4-B6 | [verified static] name rule on 12 picks; wall placement = the game's own `IsWallObject` (`WallPlacementFlags & kWFOnWall`), not read by cc-gen |
| fence | 0x0418FE2A CFEN | 148 | CFEN + its VPXY chain | 0x2653E3C8-CA | [verified static] |
| terrain paint | 0x04ED4BB2 CTPT | 92 | CTPT + its IMG | 0x05B1B524-26 | [verified static] |
| railing | 0x04C58103 CRAL | 16 | CRAL + VPXY chain | 0x2D4284F0-F2 | [verified static] |
| stairs | 0x049CA4CD CSTR | 16 | CSTR + VPXY chain; the railing / fence / pattern it names stay EA's | 0x5DE9DBA0-A2 | [verified static] |
| Sim-inventory object (`inv`) | OBJD whose OBJK `scriptClass` is a class that adds `ItemComponent.SimInventoryItem` (or SimAndMailbox) in its source, or derives from one; vehicles left out | 172 base-game OBJDs by that rule (16 picked: computers, stereo, paintings, gnomes, statue, teddy bear, plants, mirror) | as any object; manifest `inventoriable: true` | as objects | [verified static] rule from `Inventory.TryToAdd -> ValidForThisInventory` (decompiled); [inferred] that no picked class refuses in `CanAddToInventory`: `buy_object pool` fails clearly if one does |

Every build root carries the same adjacent name + description STBL key pair as an OBJD, so cc-gen gives each clone its own English STBL "CCGen <name> #i". cc-gen's read-back check got a fix: a bare old instance next to a key of another game type (window VPXY -> 0x0C244B35 at the RIG's instance, fence MODL -> a missing MLOD at the FTPT's instance) is a shared key, not a missed reference (92 false problems before, 0 after).

[inferred, the first job checks] the game lists a cloned CWAL / CFEN / CTPT / CRAL / CSTR from a Mods package like a downloaded one, and draws the CWAL's own cloned IMGs (its complate XML also names textures by text; if the game reads those instead, the clones share EA textures and only the catalogue / thumbnail memory is per item).

**Sets** (git-ignored, `game-copy/cc-synth/`):
- `cc-build-200`: `--kind wall:5,floor:5,door:3,window:3,fence,terrain,railing,stairs --seed 1`: 50 wall + 50 floor patterns (12 sources), 30 doors + 30 windows (12 sources), 10 each fences / terrain paints / railings / stairs; 8,219 unique keys, 0 problems, 121 MB on disk (0.30 GB unpacked).
- `cc-2k-v2` (2,200 items, 92,452 keys, 3.4 GB) / `cc-1k-v2` (1,200 items, 1.8 GB): a copy of cc-1k, for 2k-v2 continued with `--first 1000 --count 1000 --append --kind both` (cc-gen now carries the per-kind source counter across `--first`, so a split run equals one run: item roots and file names checked equal to the cc-2k / cc-1k manifests), then 200 `inv` items appended (`--first 2000|1000 --append --kind inv`: 200 distinct products from 16 sources, 0.96 MB/item, 0 problems). cc-2k and cc-1k stay as they were (queues use them).

**Agent** (`mods/ts3agent/src/plugin/Handlers/BuildCcHandlers.cs`), all STRESS (labelled):
- `build_cc_catalog {name, min_*}`: CC counts in the Build lists (wall / floor pattern presets, wall objects from the object product list + Buy catalogue, fence, stairs, railing, terrain paint product lists); fails below a min (load smoke).
- `build_cc_cycle {cycles, walls, floors, openings, room?, prefix: "bcc"}`: cycle 1 builds a 10 x 4 room round the home lot centre tile with the room tool (25) unless its far wall exists (`World.WallExistsBetween`); per cycle in Build mode, camera behind the near wall facing the far wall: distinct CC wall patterns one per far-wall segment (tool 1, click on the wall face: ground-homography pixel of the floor point at the wall, moved up until `World.PickWallAtWindowPoint` lands within 0.9 m), distinct CC floor patterns one per interior tile (tool 2), distinct CC doors / windows on segments 1, 4, 7 (tool 4, the same wall-face click; placement from `OnObjectPlacedInLot`), mark `bcc-full` + GC; sell tool on each opening (missed: destroyed, `fallback_deletes`), segments and tiles repainted with the first EA patterns, exit to live, mark `bcc-empty` + GC. Fences / stairs / railings / terrain paints are in the set (catalogue memory) but not placed.
- `inv_pool {add, clear}` + `buy_object {pool: true, sim_inventory: true, n, nth}`: n distinct pool products from #nth (catalogue order), one object each into the Sim's inventory; fails when the pool has fewer than nth + n products or the inventory refuses any. `live-cc-cycle` (cc-2k-v2: 4 x 25 = 100 distinct per cycle), `cc-use-setup` (cc-1k-v2) and `cc-use-setup-2k` (cc-2k-v2) use it; queues that run them moved to the v2 sets (cc-soak, mem-exp; cc-build-stress live jobs too, for a rerun).
- Repros `build-cc-catalog` (lead-in, catalogue check: >= 40 wall, 40 floor, 40 doors + windows; mark `bcc-loaded`) and `build-cc-cycle` (catalogue check, then 5 cycles x 10 walls + 24 floors + 3 openings).
- Queue `tools/harness/queues/cc-build-items.json` (dry-run ok, not run): `bp-ccb-catalog` (3 min window, ~8 min with load) + `bp-ccb-cycle` (15 min), asi `ts3native.asi.rctrim`, set cc-build-200.

Risks [inferred, first run]: room tool id 25 with the first wall product key and a corner-to-corner drag builds a closed room (tool_select's note says "25 wall drag (room)"; the room action was never driven before); `GetWorldPosition` of a lot location is the tile corner or centre (the action probes which); a single click with the floor tool paints one tile; door/window placement may need hover frames before the click (then `click_misses`); the home lot of Baseline-BP-Spring needs free ground for a 10 x 4 room (else pass `room: [lx0, lz0, w, d]`).
