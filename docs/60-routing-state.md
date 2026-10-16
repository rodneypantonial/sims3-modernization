# 60. Routing world state for async routing (H6, T-RT-a)

Written 2026-10-16. Static only: Ghidra headless on a copy of the ui4 project (`game-copy/ghidra-rta`, symbols CSV imported first), Steam 1.67 `TS3W.exe`. The game was not run. Builds on docs/18 (H6 plan, S0), docs/33 (physics), docs/38 (world, lots), docs/45 (object id hash) and `native/ts3native/routegate.cpp` (S2a).

Tags: **[verified]** = seen in disassembly or decompile (address given). **[inferred]** = reasoning still to confirm by a probe or a run.

Method: one scratch Ghidra script (not committed, kept in the session scratchpad) that (1) lists every `Lock_Acquire 0x4E16F0` call with `0x918` in the 20 instructions before it, (2) gives each function a thread class by forward reach over direct calls (sim = every `IC_*` plus `MonoScriptHost_Simulate 0xD81840`; main = `WorldService_Update 0xC7E3C0`), (3) walks callers backwards from routing state functions and stops at call edges inside a `+0x918` window, (4) prints the shortest unprotected call path from an entry to a state function. A window is acquire to the **last** release in address order; this run uses that instead of S0's "next release", because early-exit releases otherwise make locked calls look unlocked. Limits: direct calls only (no vtables), address-order windows, no data-flow on `ecx`.

## 1. Routing world state

### 1.1 Structures

| Structure | Where | Writers (thread) | Lock today | Tag |
|---|---|---|---|---|
| Routing world (one object, `RoutingWorld_Get 0x8292D0`) | lock `+0x918` (recursive, constructed in `RoutingWorld_ctor 0x82DE60`); hash maps `+0x87C/+0x880` (lot handle to lot data), `+0x89C/+0x8A0`, `+0x8BC/+0x8C0` (count `+0x8C4`); aux object `+0x948`; lot planner P `+0x95C`; water planner `+0x960`; current lot `+0x964`; flags `+0x974` (enabled), `+0x976..+0x97F`, `+0x981`, `+0x983` | world init and teardown, save, footprint ICs, build/buy exit | `+0x918` for the bulk; flag bytes and the `+0x8BC` map also touched without it (1.3) | verified layout from `0x82D140`, `0x818EA0`, `0x835240`, `0x82B2B0`; field meanings inferred |
| World road and footpath graph ("Routing/RoutingDataCT/streets, footpaths, waypoints", "Routing/RTData/chunks") | `WorldRoutingData_ctor 0x810310`, `WorldRoutingData_LoadChunks 0x810720`, `WorldRoutingData_BuildFootprints 0x8125D0` | world init (main thread, sim waits, docs/38) and save / `IC_World_BuildRoutingDataImpl` (sim) | none on these paths (no `+0x918` edge found above them) | verified callers; read-only in live play inferred |
| Footprints: object, private, discourage, terrain, lot floor, lot wall | `RoutingWorld_UpdateObjectFootprintCore 0x8321F0`, `AddPrivateFootprint 0x831BA0`, `AddDiscourageFootprint 0x834370`, `RemoveDiscourageFootprint 0x834860`, `UpdateTerrainFootprints 0x831710`, `UpdateLotFloorFootprints 0x8336F0`, `UpdateLotWalls 0x830940` | sim: `IC_RouteManager_*Footprint`, object moves (`Locomotion_Notify 0x947590` from `Animation_UpdateActors`, object system `0x946160`/`0x947040`/`0x9470B0`), build tools `0xB57F20` | `+0x918`, taken inside each writer | verified |
| Obstacle / portal-check cache ("Routing/PortalCheckCache", "GetFootprintsWithinNode") | `RoutingWorld_ObstacleQuery 0x82EDB0`, `GoalFootprintGather 0x82F0B0`, `PortalCheckLocked 0x82F470` | sim (locomotion every tick, goal step, route follow) | `+0x918` | verified |
| Lot planner P and per-lot routing data (lot table, rooms, portals, per-lot quadtree "Routing/QuadTree" `0x62F8A0`, lot footprints) | P = `[world+0x95C]`; lot table hash `P+0x48..+0x50`, find-or-insert `LotTable_GetOrInsert 0x62EAB0`, lookup `LotTable_Contains 0x628A90` | sim: plans, goal step, portal ICs (`LotRouting_AddPortal 0x6379E0`, `RemovePortals 0x6399E0`), lot load/save, bulldoze, build/buy exit, `IC_World_GetConnectedRooms` | none of its own; `+0x918` only when the caller holds it | verified (docs/18 S0 and this pass) |
| A\* scratch Q, generation stamp `0x11580C4` | docs/18 S0 | sim (every search) | none | verified (S0) |
| Pending lot updates | flag `P+0x10E`, applied by `RoutingWorld_ApplyPendingUpdates 0x82C420` over the world manager lot list | plan start (inside `PlanLocked`), save (`RoutingSystem_SaveLot 0x8361B0`, no `+0x918`) | `+0x918` in the plan only | verified |
| World manager lot index `WM+0x1F4/+0x204` (dirty flag `+0x1CC`) | rebuild `WorldManager_RebuildLotIndex 0xC68680`, getter `WorldManager_GetLotList 0xC68960` | whoever reads first after a lot change (sim and main) | rebuild under `[WM+0x228]`; the dirty check and every reader take no lock | verified. **Corrects docs/38 §6**, which says `0xC68680` has no lock |
| Physics loose quadtree | docs/33 | sim, every object move | none | verified (docs/33) |
| Terrain cell collision shape `cell+0x38` | docs/38 | main, on terrain LOD change | none | verified (docs/38) |
| Object id hash | docs/45 | sim, object create/destroy | none | verified (docs/45) |

### 1.2 The `+0x918` lock: every site

30 functions take `world+0x918` (same count as S0) [verified]. Thread class is from direct-call reach; "vt" = reached only through a vtable, thread not known statically.

| Function | Thread | Callers / role |
|---|---|---|
| `Route_PlanLocked 0x82C6E0` | sim | every plan |
| `RoutingWorld_ObstacleQuery 0x82EDB0` | sim | locomotion every tick, route follow, goal step, `IsOkToIdleAtCurrentLocation` |
| `RoutingWorld_GoalFootprintGather 0x82F0B0` | sim | goal step, `RouteFollow_EditPath` |
| `RoutingWorld_PortalCheckLocked 0x82F470` | sim | `0xB41120` (build tool) |
| `RoutingWorld_RouteToObjectCheck 0x831530` | sim | `IC_RouteManager_IsRouteToObjectUnobstructed` and two more |
| `RoutingWorld_UpdateSimFootprint 0x833560` | sim | `Locomotion_Notify` (from `Animation_UpdateActors`), `0x947040/0x947160/0x947360/0x948F30` (footprint component) |
| `RoutingWorld_ObjectFootprintFromTool 0x8334A0` | sim | `0xB57F20` (build/buy, lot load), `0x9470B0` |
| `RoutingWorld_UpdateObjectFootprintCore 0x8321F0` | sim | the footprint writers above |
| `RoutingWorld_UpdateObjectFootprint 0x833680`, `RoutingWorld_UpdateObjectLot 0x82D280` | vt (object system `0x946160`) | inferred sim |
| `RoutingWorld_AddPrivateFootprint 0x831BA0`, `RemoveFootprintLocked 0x82A0C0` | sim | `IC_RouteManager_Add/RemovePrivateFootprint` |
| `RoutingWorld_AddDiscourageFootprint 0x834370`, `RemoveDiscourageFootprint 0x834860` | sim | the discourage ICs |
| `RoutingWorld_UpdateTerrainFootprints 0x831710`, `UpdateLotFloorFootprints 0x8336F0`, `UpdateLotWalls 0x830940` | sim | lot rebuild, save, import, bulldoze |
| `RoutingWorld_UpdateLotLocked 0x82C120`, `LockedLotUpdate 0x82B450` | sim | footprint and lot updates |
| `RoutingWorld_RemoveLot 0x829D50` | sim | `0xAB1EB0` (lot unload) |
| `RoutingWorld_SaveLotData 0x82C820`, `LoadLotData 0x82CA10` | vt (`0xAB1E60` save, `0xAB4920` load) | inferred sim |
| `RoutingWorld_LockedSaveStep 0x829F10`, `LockedOp_Save 0x8293D0` | sim | `RoutingWorld_Save`, save, BuildRoutingData |
| `RoutingWorld_LockedOp_WorldInit 0x829410` | **main** (`World_LotStreaming 0xC622D0` = world init, sim waits) and sim (`0xAACF60`) | world load |
| `RoutingWorld_InitPathPlanner 0x829900` | vt (`0x8362F0`) | world load |
| `RoutingWorld_Clear 0x82D140`, `ReleaseAux 0x829370`, `DestroyPlanners 0x8299E0` | vt | world teardown (destroys P and the water planner) |
| `RoutingDebug_FrameUpdate 0x818EA0` | **main**, every frame, only when `[0x11D90B0]` and `0x814B50` are set | routing debug display; three short holds |

Not lock sites: `RoutingWorld_ctor 0x82DE60` (`0x4E1670`, lock construction) and `RoutingWorld_LoadTuning 0x82F910` (`0x4E17E0` on `+0x918`) [verified call targets; `0x4E17E0` meaning not read]. Lock order: no reversed order (S0, unchanged).

### 1.3 Unlocked readers and writers of routing state

Exclusion rule the S2a gate relies on (docs/18 S0) [inferred]: a job starts only from a top-level `Route.Plan` on the sim thread, so a sim-thread sequence whose **first** routing touch is a `+0x918` acquire or a gate site waits for the running job, and no new job can start before the sequence returns to script. A site is therefore uncovered when (a) it runs on another thread, or (b) its first routing touch is neither `+0x918` nor one of the 12 gate sites, or (c) the state has no routing lock at all.

| Entry (thread) | Path (verified, direct calls) | First routing touch | Covered by S2a design? |
|---|---|---|---|
| Object moves (sim, every tick) | physics shape add/remove/move, docs/33 | physics quadtree, no lock | **No**: proxy only on `0x83B3A0`; the ray path `0x6583E0 -> PhysicsWorld_RayCastVertical 0x686CC0 -> 0x681820` is not proxied |
| Terrain LOD change (main) | `WorldTerrain_Update -> WorldCellGrid_SetCellShapes 0xC2A840`, docs/38 | cell shape, no lock | **No**: main thread never reaches a gate; the job's height ray `WorldCellGrid_Raycast 0xC2A570` reads the swapped shape |
| Object create/destroy (sim) | `ObjectService_*`, docs/45 | id hash, no lock | **No**: the job reads it via `Portal_LockState 0x64F2C0` and `Object_GetComponent` |
| `LotTable_Contains 0x628A90` callers (sim): portal ICs, footprint lock-key ICs, `IsSlotUnobstructed`, `MarkRoomForUpdate`, save, bulldoze, build/buy exit (97 named ancestors, 370 functions) | e.g. `IC_RouteManager_RemovePortals -> LotRouting_RemovePortals 0x6399E0 -> LotTable_Contains` | lot table read, ungated | **No**: it runs before `LotTable_GetOrInsert`, so a job inserting a lot (rehash on miss) can free the bucket array under it [inferred race; verified that it is ungated and runs first] |
| `RoutingWorld_ShouldUpdateObjectFootprint 0x82A720`, `ShouldUpdateSimFootprint 0x829A60` (sim: `Locomotion_Notify`, `IC_UserToolUtils_UserToolGenericImpl`) | `Animation_UpdateActors -> RigPose_Update -> Locomotion_Notify -> 0x829A60` | world flags `+0x976..+0x97F` read, `+0x97F` written | No, but benign if the job never writes those bytes [inferred]; the locked update `0x833560` that follows waits for the job |
| `IC_RouteManager_OnExitBuildBuy` (sim) | `-> RoutingSystem_OnExitBuildBuy 0x835240 -> RoutingWorld_FreeLockKeyMap 0x82C630` | world flags, then `0x834F00` (locked callees) | Partly: when the lot branch is skipped, the `+0x8BC` map is freed with no lock and no gate [verified order]. Rare (build/buy exit) |
| `IC_RouteManager_Footprint*LockKey` (sim) | `-> 0x82B3E0 -> RouteManager_FootprintLockKeyApply 0x82B2B0` | `ObjectService_FindById` (no lock), then `0x62F600 -> LotTable_GetOrInsert` (gate), then reads `+0x8BC` map | Yes for the lot table after the gate; the id lookup before it is the id-hash case above |
| `Lot_Save` (sim) | `-> 0xAB1E60 -> RoutingSystem_SaveLot 0x8361B0 -> RoutingWorld_ApplyPendingUpdates 0x82C420` | `0x82A810` (reaches `0x829F10`, locked) first | Yes by the first-touch rule [inferred]; ApplyPendingUpdates itself runs without `+0x918` |
| `IC_World_BuildRoutingDataImpl`, `World_Save` (sim) | `-> WorldManager_LotRebuildCaller 0xC6BCC0 -> RoutingWorld_RebuildLot 0x82B810`; also the road graph `0x810310/0x810720/0x8125D0` | rebuild: `LotTable_MarkDirty 0x631AA0 -> LotTable_Contains` before the gate; road graph: none | **No** for the road graph and the `LotTable_Contains` read. Save is rare, but it rewrites state the world A\* reads [inferred] |
| `IC_World_BulldozeLotImpl`, lot load (`Lot_FinishLoad`, `IC_World_SetActiveLotImpl`) (sim) | `-> 0xA48CC0 -> RoutingSystem_RebuildLotRouting 0x835110` (`LotTable_Contains`, lot footprint `0x630CF0`, portals `0x832890`); `Lot_FinishLoad -> 0xB57F20 -> 0xB57040` (allocates its own object, `0x82A5C0`) then `0x8334A0` (locked) | `LotTable_Contains` / own allocation | Partly: the `0x630CF0` lot footprint create and `0x832890` portal writes run after an ungated read. Lot activation runs in the sim pump while a job may be pending |
| Routing debug display (main, debug flags only) | `WorldService_Update -> RoutingDebug_FrameUpdate 0x818EA0 -> RoutingDebug_DisplayWorldData 0x816D50 -> 0x62FB60 -> LotTable_GetOrInsert` | gate site on the **main** thread | Counted by S2a, but the gate must not use the sim-thread pump there. Off in normal play [inferred from the flags] |
| World manager lot list (sim and main) | `WorldManager_GetLotList 0xC68960`, read by ApplyPendingUpdates in the plan | dirty check and vector read, no lock | **No**: a rebuild on the main thread swaps the vectors under `[WM+0x228]` while the worker iterates them |
| Readers of P/Q that skip the leaves (~21 load sites, S0) | docs/18 S0 | P/Q | No (S0 open item) |

Covered as designed: every `+0x918` site (1.2), the planner leaves and the goal step (S0), portal add/remove and build/buy exit after `LotTable_GetOrInsert`, managed callbacks (0.7.1 proxy), route handle table (own lock).

### 1.4 Uncovered sites ranked by risk

1. **Physics quadtree ray path** `0x686CC0 -> 0x681820` from the planner (`0x6583E0`), the goal step and `IsPointRoutable` [verified path]: written by every object move with no lock. Highest frequency. Fix: proxy `0x686CC0` like `0x83B3A0` (docs/33 §5).
2. **Terrain cell shape swap** on the main thread vs the worker's `0xC2A570` [verified both sides]: no lock on either thread, so no gate can cover it. Fix: docs/38 C1 (deferred release of the old shape), which also fixes today's sim-thread race.
3. **`LotTable_Contains 0x628A90`**: ungated lot-table read on 370 sim-thread functions, run before the gated insert [verified]. During a job that inserts a lot, a rehash frees the buckets [inferred]. Fix: add it as gate site 13 (prologue to read and check first).
4. **Object id hash** through `Portal_LockState` and `FootprintLockKeyById` [verified unlocked, docs/45]. The worker reads it while sim-thread creates and destroys objects. Fix: proxy `Portal_LockState 0x64F2C0` to the sim thread, or resolve ids before the job.
5. **World manager lot list** `0xC68960` (dirty check and reads with no lock; rebuild under `[WM+0x228]`) [verified]. Rare (only after a lot change), but main and sim both rebuild. Fix: worker takes `[WM+0x228]` around ApplyPendingUpdates, or the sim thread runs ApplyPendingUpdates before handing off the job.
6. **Save and BuildRoutingData** rewrite the road graph and lot data with no lock [verified paths]. Rare. Fix: drain jobs and refuse new ones while a save or `BuildRoutingData` runs (same hook as world unload, docs/18 hazard 6).
7. **Build/buy exit map free** (`0x82C630` unlocked branch) and **bulldoze / lot activation** footprint and portal writes after an ungated read [verified order]. Rare. Fix: coarse gates on `RoutingSystem_OnExitBuildBuy 0x835240` and `RoutingSystem_RebuildLotRouting 0x835110`.
8. **World flag bytes** `+0x976..+0x97F` read and `+0x97F` written outside the lock [verified]. Benign unless the job writes them [inferred]; check in S2 Verify.
9. **Main-thread debug display** reaching `LotTable_GetOrInsert`: debug-only [inferred].

### 1.5 What a full gate must include

- The 12 S0 sites, plus **`LotTable_Contains 0x628A90`** (13) and coarse gates on **`0x835240`** and **`0x835110`**.
- Worker proxies to the sim thread: `0x83B3A0` (as designed), **`0x686CC0`** (ray path), **`Portal_LockState 0x64F2C0`** (id hash).
- Not gateable, so fix at the source: terrain cell swap (docs/38 C1), world manager lot list (take `[WM+0x228]` on the worker or apply pending updates on the sim thread first).
- Lifecycle: drain jobs and refuse new ones during save (`Save_WritePackage 0xAAC110`), `IC_World_BuildRoutingDataImpl`, world load (`RoutingWorld_LockedOp_WorldInit 0x829410` runs on the main thread) and teardown (`RoutingWorld_Clear 0x82D140`, `DestroyPlanners 0x8299E0`).
- Gate stubs must tell sim from other threads: plain wait off the sim thread (main-thread debug path), pumping wait only on the sim thread.
- S2 Verify additions: per-thread counts at the three new sites, worker calls of `0x681820` that bypass the proxy, and writes to world `+0x97F` while a job runs.

Names: 52 new rows in `tools/ghidra/symbols/ts3w-1.67.symbols.csv` (tag `<docs/60>`), including the 27 `+0x918` functions that had no name; names inferred from tags are marked `[unverified]`.
