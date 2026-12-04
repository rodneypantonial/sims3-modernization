# 373. Progressive routing load: what routing costs at world load, and whether it splits

2026-12-04, branch `feature/progressive-routing-1204`. Static RE plus measured numbers from existing runs; nothing built, nothing run. Scope (Rodney, 2026-12-04): findings, cost, splittability and a go/no-go only. The design (household force-load, NPC fallback, off-thread split, packages) comes later, and only if the cost justifies it. Same pattern as lot cloud (docs/370, `feature/clouded-load-1204`) and street cloud (docs/372, `feature/street-cloud-1204`). Ledger §664.

Tags: [verified] = read in the disassembly (capstone on the Steam 1.67 exe in `game-copy/bin`) or in a cited doc's verified row; [measured] = from a game log; [inferred] = reasoned.

## 1. What routing builds at world load

| Structure | Built how | Where (Steam 1.67) | Thread | Source |
|---|---|---|---|---|
| World waypoint graph R (roads, sidewalks, lot hubs and lot edges) | **read precomputed** from the `.world` resource `0x05CD4BB3` (32 m chunks, records with packed neighbour refs); version-1 files converted to the in-memory form, surface byte computed from terrain | `RTData_Load 0x66D110` from `RoutingWorld_LockedOp_WorldInit 0x829410` (call `0xC626F8` in `World_LotStreaming 0xC622D0`) | main (sim waits) | docs/99 §1 [verified]; docs/39 §10.1 [verified] |
| Water grid G (4 m cells, 5 passability maps, 10 high-cost maps, water bodies, shoreline trees; rewrites R's waypoint types near water) | **computed at every load** from heightmap, sea level, lots, ponds, bridges and world objects; never read from a resource or save | `WaterGrid_BuildFromWorld 0x82A030` via message `0x38E3C1E` -> `RoutingWorld_OnMessage 0x835300` -> call `0x835390` | sim | docs/100 §1, §3 [verified] |
| Lot table, per-lot quadtrees, object footprints, polygon caches, lot routing updates | computed per lot as each lot loads, from its objects | `LotTable_Insert 0x62E680`, `LotRouting_QuadTreeBuild 0x62F8A0`, `RoutingWorld_UpdateObjectFootprintCore 0x8321F0`, `LotQuadTree_ApplyInsert 0x665C50`, `Footprint_Ensure*Polygons 0x80E5B0 / 0x80E610`, `RoutingWorld_ApplyLotUpdate 0x82B590` | sim | docs/39 §10.1 [verified] |
| Lot floor footprints (older lot files only) | recomputed in `Lot_FinishLoad 0xACF170` for lots whose file version (`lot+0x78`) is below `0x45` and that pass one of four version-band tests (`+0x2C8` vector non-empty below `0x39`; `+0x4B0` byte or the dive-lot pair (1, `0x50`) below `0x42`; `+0x4BC` byte below `0x44`; the dive-lot pair below `0x45`) | call `0xACF3CF` -> `RoutingSystem_LotLoadFloorUpdate 0x834DC0` -> `RoutingWorld_UpdateLotFloorFootprints 0x8336F0` | sim | gate `0xACF34B..0xACF3D9` [verified, this doc] |
| Lot graphs and room connectivity | **not at load**: built lazily at a lot's first route | `RoomGraph_FirstUse 0x63D2F0` -> `LotGraph_Build 0x63CB90` (or all at event 7 with `[RouteSnap] Prebuild=1`) | sim / route worker | docs/39 §10.1 [verified] |
| Portals, connectivity | R carries lot hubs and lot-edge waypoints (types 1, 2) and flood components (`RTData_BuildComponents 0x66CE10`); lot portals sit in the lot planner entries | with R and the lot table | as above | docs/99 §0, Atlas docs/022 UH-3 [verified] |

Short answer: the road and sidewalk graph is precomputed in the world file; everything else is computed at runtime from terrain and objects. The lot-level routing, which is the largest part of the graph, is already loaded progressively by EA itself (lazy per lot).

## 2. Cost

**Save load (the common case)** [measured, docs/39 §10.1 2026-10-19, `[LoadProf]` alone, BP / IP / SV, 2 loads each]: routing 0.99-1.13 s of a 15.8-17.5 s window (4.0-4.7 % of the 24-26 s harness load). The water grid is 85-99 % of it (0.92-1.07 s); R ~4 ms, lot quadtrees 11-14 ms, footprints 3 ms (IP 170 ms). With the phase probe (docs/100 §14.1, 2026-11-22): G 1.07-1.38 s per load (BP highest), half of it shorelines, 28-46 % the sample pass.

**Today's load-profile run** (`load-profile-1204`, build `0.36.312-lpf1204`, m1203n stack, Sunset Valley) [measured]:

| Load | Window | R | Lot floor update `0x834DC0` | Water grid |
|---|---|---|---|---|
| new game, cold (1221) | 21.0 s | 3.3 ms | **13 calls, 3,255 ms, max 894 ms** | not timed (site skipped, below) |
| new game, warm (1225) | 24.0 s | 3.6 ms | **13 calls, 3,382 ms, max 940 ms** | not timed |
| save + 2 reloads (1229) | 14.2-15.3 s | 3.7-5.1 ms | 0 calls | not timed |

- In the m1203n stack `[RouteSnap]` owns 14 of the 21 routing sites (the three G call sites, lot table, quadtrees, footprints, lot graphs), so `[LoadProf]` logs `SKIP` there and the routing total reads 3-5 ms on save loads. The G build sits inside timeline phase 11 (`World_PostLoadInit` leave -> `LoadWorld` leave): 1.08-1.29 s wall on the sim thread in all six loads, matching the earlier G numbers [inferred: the load message reaches `0x835390` from `LoadWorld` `0xC6D299..0xC6D3B9`, docs/100 §3.1].
- The lot floor update is new: 3.3 s on a new game from the world file, 0 on a save load [measured]. The gate is a lot-file version upgrade [verified]; that the save writes the lot at the current version is [inferred] from the 0 calls on every save load. New-game `Lot_Load` total 9.7 s vs 4.9 s on a reload, top lots 916 / 903 ms vs 227 ms, so the floor update is most of that gap [inferred: which 13 lots is not logged].

**Phase coverage:** routing is covered: `[LoadProfile] On=1` turns on every `[LoadProf]` routing site, and the G build falls in phase 11. Not covered: G and the lot sites by name while `[RouteSnap]` owns them, and the routing rows in `probe-out/load-profile/loads.jsonl` (`load-profile-collect.ts` parses only `loadphase` lines). Branch `feature/lpf-routing-phase-1204` (on `feature/load-profile-1204`, which holds `[LoadProfile]`; build `ts3native.asi.lpfrt1204`) adds the `loadroute` lines (docs/371 §7): one per floor update with the lot and its version, one per load with R, the water grid (or `skipped` under RouteSnap), the floor updates and the postload tail. No new sites. The combined world census queue (`world-census-1204.json`, `feature/street-cloud-1204`) requires them.

**4096 / 8192 m (Atlas)** [inferred, docs/100 §14.1: G linear in area]: G ~4-5 s per load at 4096 m, ~17 MB; R grows from 0.74 MB unpacked (SV) to ~3 / ~12 MB; R load stays in milliseconds.

## 3. Splittable?

| Structure | Splits by | How | Planner on an unloaded part |
|---|---|---|---|
| R | 32 m chunk | chunk offset table; neighbour refs reach at most 3 chunks (±96 m) with no bounds check, so a 512 m tile needs its seam edges kept or stashed (Atlas docs/046 LR-2 / LR-3 designed, not live) [verified layout docs/99 §1.3] | an empty chunk (count 0) has no waypoints: the A\* expands nothing there, so the plan detours or fails; it does not hang [inferred]. A seam ref into an unloaded chunk with a non-empty table entry would read a wrong record: refs must be cut, not left dangling |
| G | cell rows / columns | the sample pass already splits by column band (`[WaterGrid] Par`, docs/100 §14.4); a region rebuild keyed by world + region is the docs/100 §13.4 option | an unbuilt cell defaults to `0x0080` (unlabelled water), which is wrong; unbuilt rows must read as land or closed [inferred] |
| Lot routing (table, quadtrees, footprints, floor update, lot graphs) | lot | per lot by construction; lot graphs already lazy | a lot not in the table: docs/370 route-around (non-destination clouded lots unroutable for all Sims); destination lots load first |
| Off-lot footprints (street objects) | object | with street cloud (docs/372) | as street cloud decides |

Household exactness (not designed here): any part of R or G a household or selected Sim's plan can reach must be loaded before that plan, i.e. the planner entry is the force-load point (`DoRoute` chain, the same site docs/370 P4 uses). Off-thread: G's sample pass already has a worker design (docs/100 §14.4); writes into the routing world stay on the sim thread under `world+0x918`.

## 4. Go / no-go

- **Save loads on 2048 m worlds: NO-GO for progressive routing.** Routing is ~1.1-1.4 s per load and ~95 % of it is one global water grid build. Ring-ordering R (4 ms), lot quadtrees (~12 ms) or footprints (3-170 ms) saves well under 0.5 s; lot graphs are already lazy. The water grid has its own exact lanes, built and not run: `[WaterGrid] Par` (~0.2-0.55 s off each load) and the cache option (docs/100 §13-14). Run those queues first.
- **New games: the lot floor update (3.3 s on SV) is worth one more step**, but it is per-lot work, not a routing-ring problem: lots that clouded load (docs/370 P2) defers skip it at load anyway. Next: log the 13 lots (lot id, size, version) and the time per call, then decide between "cloud them", "make `0x8336F0` faster" and nothing (it runs once per world per new game).
- **Atlas and memory: the value is there, but as tile page-out, not load order** (§6). At 4096 m G alone is ~4-5 s per load and ~17 MB.

## 5. Measurement gaps

1. Built: the floor-update lots and a per-load routing line (`loadroute`, §2).
2. Not built: `load-profile-collect.ts` does not read `loadroute` / `loadprof routing` lines into `loads.jsonl` (TS only, with a fixture in its self-check).
3. Not built: an exact G time while `[RouteSnap]` owns `0x835390` (RouteSnap logs `routesnap G build #n at 0x835390` without ms; adding them there avoids a second owner of the site). Until then the postload tail stands in.

## 6. Atlas: which route holders could page per tile instead of shifting

Atlas slides shift every world-space routing holder (Atlas docs/022 rebase table, UH rows). Under the layered tile page-out (Atlas docs/071: Sims -> far-Sim, lots -> cloud, then the tile layer):

| Holder (Atlas docs/022) | Today in a slide | With page per tile |
|---|---|---|
| R chunk offset table `+0x08` + colour index `+0x18` | shifted by whole chunks under the routing lock | paged per 512 m tile (chunk ranges), seam links stashed (Atlas docs/046 LR-2/LR-3) |
| G cells and layers (`world+0x8C`, grid `+0x1C`, layers `+0x7A0`) | rotated by d/4 under the routing lock | region rebuild or replay per tile (docs/100 §13.4); shoreline rows with it |
| W+0xC0 per-chunk obstacle-ring cache, closed-list table `0x6735C0` | rebuilt / cleared | cleared for the paged chunks only [inferred] |
| UH-1 world-lot tree, UH-3 lot planner entries (matrices, room portals, chunk bits `+0x4C`), per-lot quadtrees, UH-8 loose footprints | shifted or rebuilt per lot | leave with the lot (layer 2, re-cloud); off-lot footprints leave with street cloud; nothing left for the tile layer [inferred] |
| UH-7 finished paths (`RoutePaths`, RouteManager list) | shifted per route, with the UH-7 gate | a paged tile has no Sims (layer 1), so no paths there; paths in live windows still shift if the origin moves |
| Our caches (RouteSnap snapshots, `Sim.IsPointSafelyRoutable` cache, `Route.AddDestinationLocationCallbacks`) | cleared / re-keyed by slide hooks | cleared per tile |

Reduction: holders of paged tiles stop needing a shift. A shift is still needed only for live content, and only while slides move the origin at all; on a 4096 m world that fits EA's caps (Atlas docs/006) a tile scheme with fixed coordinates would need no shift at all [inferred]. The route-graph item of docs/071 is then R + G per tile (the two rows above); the lot and Sim layers carry everything else.
