# 94. Routing snapshot: change events, architecture and proof plan (I/O study part D)

Written 2026-10-18. Static only; the game was not run, no probe, no native code. Part D of the routing I/O study that PLAN "Routing off-thread" item 6 opened after the wait split (`ip-ar-ab-wait`: A10 moved 33 s of planning off the sim thread, and it came back as +49 ms/s of keyed waits on the game's shared routing data). Parts A-C (docs/91-93, written in parallel) map what the route search reads and writes; this doc covers how our own copy of that data stays in sync with the game, which shape the copy takes, and how we prove both.

Sources: docs/50, 59 §3, 60, 63, 66, 68, 76, 79, 80, 83, 84, 87-90 and `native/ts3native/steerro-test.cpp` (read). New static facts come from capstone 5 on `game-copy/bin/TS3W.exe` (Steam 1.67): a raw `E8` caller index of `.text`, direct-call closures of 5 hops that flag `Lock_Acquire 0x4E16F0` with `0x918` in the 20 instructions before it, `World_FireEvent 0x78F2B0` and `GlobalHandlerChain 0x936C90`, absolute-pointer scans, and a store-displacement scan; plus grep of `game-copy/decompiled`. Scratch scripts stay in the session scratchpad. Ghidra was not needed.

Tags as in AGENTS.md: **[verified]** = read in the disassembly, decompile, source or a run file; **[inferred]** = reasoning, with a ledger row (docs/51 §27, I-94-*). "Direct closure" claims cover direct calls only; vtable and register-indirect calls are not followed.

## 1. Summary

> **Changes 2026-10-18:** §8 added: per world-level input (R base, R type bits, R blocked bits, footprint grid `P+0xDC`, G and its marks, blend layer 0, tuning, door lock state) what the snapshot copies, on which change signal and which hook, and what docs/76 misses (sources: docs/100, 105 §9, 107 §9-§11, 108 §7, 109, 112). Rows E12, E13, E14, E16, E26 and E28 are amended there (§8.3). Phase plan and effort updated in §5: P1 and P3 grew; totals **~13-21 h hands-on (G)** and **~19-31 h (R)**, plus 2-3 clean nights.

- **Mirror the routing data, not the object world.** The search reads the game's routing structures (lot table, lot graphs, per-lot quadtrees, footprints, portals, lock-key map, world road graph; docs/60 §1.1, docs/83 §2). Those are written only by a small set of routing-world writer functions, and the game itself keeps them in step with objects through its own handlers (footprint component events `0x21`, `0x0E`, `9`, `0x0A`, docs/89 §2). So the sync point for our copy is **the routing-data writer layer**, not the object events of docs/76/79: whatever the game's routing data says, our copy says, bugs included (a carried grandchild whose routing footprint the game never updates is stale in both, which is what "same answer as the game" needs).
- **Every source is now placed (§2).** Footprint writes funnel into `RoutingWorld_UpdateObjectFootprintCore 0x8321F0` (7 call sites, 6 functions) plus the remove leaves `0x82A0C0`, `LotRouting_RemoveObjectFootprints 0x635700` and the lot rebuilds `0x834DC0`/`0x834DF0`/`0x834F00`/`0x8350C0` [verified callers]. The quadtree, lot table, lot graph and polygon writers are the W1-W6 leaves (docs/83 §6) that ts3native already stubs. World/lot lifecycle has `World_FireEvent` ids and the docs/60 §2.5 drain ICs.
- **Coverage gaps (§2.3):** (1) **portal and lock-key ICs** (`AddPortal`, `RemovePortals`, `Add*Portals`, `SetPortalCost`, `SetPortalAgeGenderFlags`, `SetPortalLockStatus`, `AddPortalLocationVariation`, `Footprint*LockKey`) take no `+0x918` and fire no event in their 5-hop direct closure [verified, direct calls]: they need IC binding-slot swaps (no code patch); (2) **door permission is per Sim and managed** (World event 59 callback inside the plan, docs/18): it cannot live in a world snapshot, it stays a per-request call to the sim thread; (3) **frozen ponds** (Seasons: `PathType.FrozenPondPath` exists in SimIFace) have no writer found: until traced, a temperature/season change bumps the epoch; (4) **lazy state**: pending lot updates (`P+0x10E`, applied inside `Route_PlanLocked`), deferred quadtree inserts (flushed at the next query) and first-touch lot graph builds happen inside a plan today; the snapshot must force them on the sim thread at the cut; (5) **houseboat lots** move with no event (docs/76 I-76-8): rebuilt on every cut while one sails; (6) **terrain cell shapes** are replaced on the main thread on LOD change (docs/38 §6), an existing race; heights are static outside build mode and the Meteor IC.
- **Recommended architecture (§3): H, sim-published immutable lot images plus a worker-owned working world.** The sim thread marks lots dirty from the writer-layer barrier, and at a route START (the existing `Route.Plan` handshake) copies only the dirty lots into new immutable images and publishes a version (array of lot-image pointers, refcounted). The worker turns images into its own mutable working copy, so lazy builds and A\* scratch never touch game memory. No job ever reads or locks the game's routing data, which is what removes the A10 failure mode. Memory cap 64 MB for images plus working copy [design], against a 1.34 GB largest free block after a BP session (docs/66).
- **The real fork is which search runs on the copy (§3.4):** G = the game's own search code over a layout-compatible clone (fast to build, but every global the search writes must become per-thread, from the write set of docs/91-93), or R = our own search over our own structures (no shared globals, 2-4x the effort). Decide at gate G2 from the measured global write set.
- **Proof (§4):** a cheap live read-set probe (Frida Stalker block coverage on the route worker only, plus sampled memory-operand callouts for image globals) checks the static maps; an incremental-equals-rebuild audit proves the sync live and offline; a shadow compare of our search against the game's on the same request proves answers; steerro-test-style offline sections run the game's own writers and search on mapped data.
- **Phases (§5):** P1 change counters (observe) ~1.5-2.5 h, P2 read-set probe ~1 h + runs, P3 snapshot plus sync audit ~3-5 h, P4 search shadow ~4-8 h (G), R adds ~6-10 h, P5 A/B ~2-3 h + 1 night, P6 widen and release ~2-3 h + 1-2 nights. Total **~13-21 h hands-on (G)** or **~19-31 h (R)** plus 2-3 clean nights (~2-4 working days calendar) of Claude-with-agents-and-Rodney time, with a go/no-go gate after each phase.

## 2. Change events that alter routing inputs

### 2.1 Principle: two layers

| Layer | What it sees | Use |
|---|---|---|
| **Writer layer (sync source)** | every write to the routing structures, whatever caused it | marks the lot (or the world) dirty; nothing else |
| Event layer (attribution) | object events (docs/76, docs/79), `World_FireEvent` ids, IC slots, drain ICs | epochs (world load, travel, build/buy exit), per-source rates, and the audit's "which change preceded a mismatch" |

Why the writer layer: every object-side path found in docs/76/79/89 ends in the same few routing writers, and some paths have no object event at all (the footprint enabled bit `0x947590`, docs/76 I-76-9; discourage footprints; build tools). Hooking the writers covers them all without a per-source list [inferred, I-94-1].

### 2.2 Source table

> **Changes 2026-10-18:** the table below is the lot-side source list as written. World-level inputs (R bits, footprint grid, G, blend layer 0, tuning) and the amendments to E12, E13, E14, E16, E26 and E28 are in §8; where they differ, §8 wins.

Thread is the sim thread unless stated: every routing writer found runs there (docs/84 §7.3 for `fp+0x20` and `LotGraph_Reset`; docs/60 §1.1; the footprint ICs and object event handlers are sim) [verified in those docs]. Rates are estimates until phase P1 counts them.

| # | Change | Native path to routing data | Hook (prefer existing lists; no new detour where a stub exists) | Rate | Snapshot applies it as |
|---|---|---|---|---|---|
| E1 | Object footprint re-sync (parent changed) | footprint component handler for object event `0x21` (`0x947630` -> `0x947040` -> `RoutingWorld_UpdateSimFootprint 0x833560` -> `0x8321F0`) [verified docs/89 §2] | writer layer: `0x8321F0` entry and the remove leaves (`0x82A0C0`, `0x635700`); attribution: our own node on event `0x21` (docs/76 §3.3 mechanism) | ~1-20/s (prop and carry attach, docs/79) | dirty lot(s) of the object, incremental |
| E2 | Object moved (transform published) | footprint handler for `0x0E` -> `0x9470B0` -> `RoutingWorld_ObjectFootprintFromTool 0x8334A0` -> `0x8321F0` [verified docs/89 §2] | as E1; attribution node on `0x0E` (high rate: count only, docs/79 §1) | non-Sim ~1-30/s; Sims skipped by the game's own test | dirty lot, incremental |
| E3 | Object lot change | footprint handlers for events `9`/`0x0A` -> `0x946160` -> `RoutingWorld_UpdateObjectLot 0x82D280`, `RoutingWorld_UpdateObjectFootprint 0x833680` [verified callers this pass] | writer layer | per lot crossing | both lots dirty |
| E4 | Footprint enabled bit (locomotion start/stop, hidden flags, build tools) | `Footprint_SetEnabled 0x947590` (no object event) -> `0x833560` [verified docs/76, docs/89] | writer layer only (the event layer has nothing) | ~2 per route (I-89-7), ~10-20/s [inferred] | dirty lot |
| E5 | Script footprint enable/reset | `IC_World_ObjectEnableFootprint 0x78D520` (`0x947160`), `IC_World_ObjectResetFootprintState 0x78D5B0`, `IC_World_ObjectSetHiddenFlags 0x78D360`: closure takes `+0x918` at `0x833560` [verified direct closure] | writer layer | script rate, <10/s | dirty lot |
| E6 | Discourage footprints | `IC_RouteManager_Add/RemoveDiscourageFootprint` -> `0x834370`/`0x834860` -> `0x8321F0` [verified callers]; design D already queues them (docs/84 §2.1) | writer layer; D's FIFO is a second attribution point | ~1-10/s [inferred] | dirty lot |
| E7 | Private footprints (social, dynamic Sim footprints) | `IC_RouteManager_AddPrivateFootprint 0x75DCF0` -> `RoutingWorld_AddPrivateFootprint 0x831BA0` (takes `+0x918`); remove `0x754610` -> `0x82A0C0` [verified] | writer layer: `0x831BA0` entry is a new leaf (not in W1-W6) | per social, <5/s | dirty lot |
| E8 | Footprint lock keys | `IC_RouteManager_FootprintAdd/Remove/Set/ClearLockKey(s)` -> `RouteManager_FootprintLockKeyById 0x82B3E0` and the map at `world+0x8B8`; **no `+0x918` in the direct closure** [verified, direct] | IC binding-slot swap (5 slots, docs/59 §3.4 mechanism), record (footprint id, op) | rare | lock-key table row, incremental (world-level table) |
| E9 | Portals added/removed | `IC_RouteManager_AddPortal 0x757E10` -> `LotRouting_AddPortal 0x6379E0`; `IC_RouteManager_RemovePortals 0x74D6B0` -> `LotRouting_RemovePortals 0x6399E0`; `AddStairPortals 0x74B440` -> `0x82F770`, `AddPlatform/PoolPortals 0x74B410` -> `0x82F750`, diving board `0x82F710`, water slide `0x82F730` (all -> `0x82D2E0` -> `0x6379E0`); `AddPortalLocationVariation 0x74D3F0` -> `0x637C30`. **None takes `+0x918`** in its direct closure [verified, direct]; they reach the lot table through the lookups our gate stubs cover [inferred] | IC slot swaps (8 ICs) or one leaf on `0x6379E0`/`0x6399E0`/`0x637C30` (internal callers: lot rebuild `0x832890`, `0x82D2E0`); prefer the slots (no code bytes) and add the leaves only if P1 finds portal writes the slots miss | elevator, velvet rope, trampoline, horse jump, stall, pool and stair changes: rare in live play, bursts in build/buy | dirty lot |
| E10 | Portal cost and age/gender flags | `IC_RouteManager_SetPortalCost 0x758110`, `SetPortalAgeGenderFlags 0x758220`: `LotRouting_PortalsForObject 0x62F760`, then in-place writes on the portal objects; no lock, no leaf function [verified callees] | IC slot swaps (only option: the write is inline) | `Door.SetPortalCost` (privacy situations, door settings), Gialt boulder: rare | dirty lot |
| E11 | Portal lock enable per lot | `IC_RouteManager_SetPortalLockStatus 0x74B490` -> `LotTable_GetIfPresent 0x62FB60`, then the lot entry byte `+0x8F` (store at `0x74B4BD`) [verified]; the planner's `Portal_LockState 0x64F2C0` also clears it (`0x64F4EE`) when the callback says "no listeners" | IC slot swap; the planner-side clear is a search output (docs/91-93) | once per lot load (`Lot.cs`) | lot image field |
| E12 | **Door permission per Sim** | not stored: `Portal_LockState 0x64F2C0` -> World event 59 -> managed `LotManager.PortalLockedCallback` -> `Sim.OnPortalPathPlan` (doors, poles, stalls, elevators, ladders) during the plan, answer cached per plan (docs/18) [verified there] | none possible in a world snapshot (managed state, depends on the Sim) | 2-30 calls per plan with lot legs (docs/18) | **per request**: the worker's existing `Proxy` round trip to the owner thread (`ts3native.cpp` `Proxy`), as A10 does today; option: pre-answer the start/goal lots' portals at START (§3.5) |
| E13 | Build/buy edits (walls, floors, roofs, stairs, pools, placed objects) | tools write through E1-E10 while the clock is paused; on exit `IC_RouteManager_OnExitBuildBuy 0x74B6B0` -> `RoutingSystem_OnExitBuildBuy 0x835240` -> `0x834F00` (walls and floors, `UpdateTerrainFootprints`) and `RoutingWorld_ApplyLotUpdate 0x82B590` [verified callers] | epoch: IC slot `RouteManager_OnExitBuildBuy` (`0x1160DA8`, docs/76 §2.2; `0x835240` itself is `[Verify]`'s, docs/68 rule 3) | ~0-10/h | **lot rebuild** of the edited lot at exit (all lots if the lot is unknown) |
| E14 | Lot load (world load, travel arrival) | `Lot_FinishLoad 0xACF170` -> `0x834DC0` (floor footprints); `RoutingWorld_LockedOp_WorldInit 0x829410` (from `0xAACF60`, `World_LotStreaming 0xC622D0`) [verified callers]; world events `5`, `7`, `0x10`, `0x46` (docs/76) | `World_FireEvent` stub (docs/76 §2.2, not built) plus the world-init leaf | per load | **world epoch**: drop all images, full build after world-load-finished (event `7`) |
| E15 | Lot remove, bulldoze, houseboat create/delete, lot library place | `IC_World_BulldozeLotImpl 0x7868E0` / `DeleteHouseboatLotImpl 0x788800` -> `0xA48CC0` -> `RoutingWorld_RemoveLot 0x829D50` (via `0xAB1EB0`) and `RoutingSystem_RebuildLotRouting 0x835110`; `CreateHouseboatLotImpl 0x792CA0` -> `0x835110`; lot-side create `0xACE4A0` -> `0xAC79E0` -> `0x8350C0`/`0x832890` [verified callers]; world events `0x0D`/`0x0E`/`0x0F`/`0x10` | `World_FireEvent` stub; `0x829D50` is a leaf for "lot gone" | Edit Town, rare | lot added: build; lot removed: drop image (the version keeps the old one alive for running jobs) |
| E16 | Pending lot updates | `P+0x10E` set by `LotGraph_Build 0x63CB90` (`0x63CC1E`) and `0x6236D0` (from `0x63C8E0`), cleared by `RoutingWorld_ApplyPendingUpdates 0x82C420` (callers `Route_PlanLocked`, `RoutingSystem_SaveLot`) [verified store scan and callers]; per-lot `LotTable_LotHasPendingUpdate 0x631A60` | read the flag at the cut | after lot changes | at the cut the sim runs `ApplyPendingUpdates` under `+0x918` (no job holds it any more) before copying, so images never carry pending state [design] |
| E17 | Deferred quadtree inserts | `LotQuadTree_Insert 0x666C50` queues; `LotQuadTree_FlushDeferred 0x666A40` applies at the next query (docs/83 §2) | W1/W2 leaves see the apply, not the queue | per footprint write | at the cut, flush every dirty lot's Q on the sim (the game's own `0x666A40`) before copying [design] |
| E18 | First-touch lot graph builds | `LotGraph_Build 0x63CB90` (W4) and lot-table inserts `0x62E680` (W5) on a miss, inside plans today (docs/80 §2) | W4/W5 leaves | once per lot per change | G: worker builds lazily in its working copy; R: build at image time from our own data |
| E19 | Save | `RoutingSystem_SaveLot 0x8361B0` and `RoutingWorld_Save 0x834FC0` -> `0x834DF0` (lot walls) and `ApplyPendingUpdates` [verified callers]; `IC_World_BuildRoutingDataImpl 0x78AE40` takes `+0x918` in `RoutingWorld_LockedOp_Save 0x8293D0` [verified direct closure] | writer layer (they go through the same leaves) plus `g_rtBusy` (docs/60 §2.4) | per save | dirty lots, or epoch for `BuildRoutingData` |
| E20 | Travel, quit, return home | `IC_GameUtils_TransitionToLoadWorldImpl 0xEC1180`, `...ToNotInWorldImpl 0xEC11B0`, `WorldManager_Shutdown 0xC6B780` (docs/60 §2.5) | the S5 drain ICs (planned there) | rare | close: refuse START, drop the version after the last job; then E14 |
| E21 | Terrain height | `IC_World_LotSetTerrainHeightImpl 0x7897D0` (Meteor only in live play): no `+0x918` in the direct closure, fires world event `0x0F` via `0xAB6D60` [verified]; terrain footprints rebuilt through `RoutingWorld_EnsureTerrainFootprints 0x8341D0` (from `RoutingWorld_SurfaceAtPoint 0x834B80`) and `0x831710` [verified callers] | `World_FireEvent` id `0x0F` | ~never | lot rebuild |
| E22 | Terrain cell collision shapes | main thread, `WorldTerrain_Update` on LOD change (docs/38 §6) | none needed if heights are copied at the world epoch; otherwise the live query stays as today (existing race, not ours) | 64 per 7 min (docs/38) | static per load [inferred, I-94-6] |
| E23 | World road and footpath graph | built at world init and `BuildRoutingData` (docs/60 §1.1) | E14/E19 epochs | per load | static per load [inferred there] |
| E24 | Water | `IC_RouteManager_SetOceanPortalOwner 0x74B470` -> `0x829520` (3-function closure, no lock) [verified]; pond levels read-only ICs | IC slot swap (rare) | rare | world-level row |
| E25 | Seasons: snow, weather | `IC_World_LotSnowUpdate 0x789560` posts to the message server only (8-function closure, no routing writer) [verified]; `IC_World_SetObjectSnowImpl` writes a visual component [verified callees] | none | weather rate | no routing effect [inferred, I-94-7] |
| E26 | Seasons: frozen ponds | `PathType.FrozenPondPath` (SimIFace) and `RoutingComponent` branches exist; **no writer of the frozen state found** | gap: until traced, world epoch on season and temperature change (managed `SeasonsManager` events, ts3fixes listener) | a few per season | world epoch [gap, I-94-8] |
| E27 | Lot streaming (camera, active lots) | `Lot_SetActive 0xAC20E0`: scene add/remove only, no world event (docs/76 I-76-4) | none; P1 confirms the writer layer stays quiet during a camera pan | camera | none [inferred] |
| E28 | Houseboat sailing | lot parented to the boat object; no per-move event (docs/76 I-76-8) | always rebuild a sailing houseboat lot at each cut | while sailing | lot rebuild per cut |
| E29 | Sims in motion | a walking Sim's footprint is inactive (I-89-7); steering avoidance is not a planner input | E4 covers start/stop | per route | dirty lot |
| E30 | Tomb rooms (World Adventures) | `TombRoomManager` room reveal; routing effect not mapped (docs/76 §2.1) | treat tomb lots as always rebuilt, like docs/76 | rare | lot rebuild per cut |

### 2.3 Gaps, ranked

| Gap | Risk if missed | Closure |
|---|---|---|
| Portal and lock-key ICs with no event and no lock (E8-E11, E24) | stale portals: a route through a removed velvet rope or an elevator that is gone, or a missing new one | 15 IC slot swaps (no code bytes, docs/59 §3.4 mechanism); P1 counts leaf writes with no recorded source (must be 0) |
| Door permission per Sim (E12) | wrong door answer if cached across plans | never snapshot it; per-request proxy (today's behaviour) |
| Frozen ponds (E26) | routes over or around ice differ from the game's | epoch on season/temperature change; trace the writer before P4 (ledger I-94-8) |
| Lazy state inside plans (E16-E18) | images with pending updates or unflushed inserts answer differently | force at the cut on the sim thread; the audit (§4.2) compares after the same forcing |
| Writes the leaves miss (cached-pointer writers, register-indirect calls not followed) | silent divergence | P1 "unattributed write" check plus the live audit; the docs/79 store scan method on the routing structures |
| Houseboats and tombs (E28, E30) | stale lot transforms or rooms | always rebuild while present |

## 3. Snapshot architecture

### 3.1 Options

| | A. Double-buffered immutable snapshot, published by the sim at IC points | B. Worker-owned copy updated from a change queue | **H. Per-lot immutable images + worker working copy (recommended)** |
|---|---|---|---|
| Who copies game data | sim, whole world or dirty lots | sim records changes; the worker must not read game memory, so the record has to carry the data (serialised footprint, portal) | sim, dirty lots only, at START |
| Consistency | one cut, consistent by construction | the queue order must replay the game's writer semantics on our copy exactly (a second implementation of every writer) | one cut per START; lots copied whole, so no replay semantics |
| Sim cost | full copy per publish: too much unless incremental | lowest (append records) | dirty lots only: ~20-60 writer calls/s touching 1-5 lots [inferred] |
| Worker writes (lazy builds, A\* scratch, refcounts) | impossible on an immutable shared copy | free | free (the working copy is the worker's) |
| Memory | 2x routing data | 1x + queue | images (shared between versions) + 1 working copy: ~2x, old images freed when no version holds them |
| Failure mode | stale between publishes | replay bug = permanent divergence until an epoch | a missed dirty mark = stale lot until its next change (the audit finds it) |

B's catch is decisive: a record must carry everything the writer read (the object's footprint polygons, its lot, its level, its flags) or the worker would read live objects, and applying it means reimplementing `UpdateObjectFootprintCore` and the portal writers on our copy. H copies the game's own result instead, after the game's writer has run, so there is no second writer to get wrong.

### 3.2 H in detail [design]

> **Changes 2026-10-18:** the cut (step 2) runs under `+0x918` and also refreshes the world-level images of §8.2 (R, footprint grid, G tiles) from their dirty flags; new leaves `0x82B590`, `0x82A190`, `0x636BF0`, `0x62D9F0` and the G-build call sites join step 1 (§8.2).

1. **Dirty marks (sim, at the writer layer).** The leaves of §2.2 record the lot key they touch into a small set (`dirtyLots`, ≤ 64 entries; overflow = all lots dirty). Existing stubs: W1-W6 (`steerro.cpp`, always installed while `[SteerRO]` or its writer set is on) already run on these leaves; they gain a sim-side branch that marks the lot. New leaves: `0x8321F0`, `0x831BA0`, `0x82A0C0`, `0x635700`, `0x829D50`, plus the 15 IC slots of E8-E11/E24. A world epoch counter is bumped by the `World_FireEvent` stub ids of docs/76 §2.2 and the drain ICs.
2. **Cut at START (sim).** In the `Route.Plan`/A10 handshake, before the job is posted: if the epoch changed, full build; else for each dirty lot: `ApplyPendingUpdates` if `P+0x10E` (E16), flush its Q (E17), copy the lot into a new **lot image** (flat arrays: footprint records with polygons per level, quadtree as a footprint index, portals with costs and flags, the lot transform and level data, lock-key rows) and swap it into a new **version** (pointer array over all lots + world-level tables). Unchanged lots share their image with the previous version. Versions are refcounted; the worker holds one per job.
3. **Working copy (worker).** G: the worker materialises each image into game-layout structures in its own heap (lot table node, lot graph, Q, footprint objects with the game's vtables), rebuilt only when the lot's image pointer changed since the last job; the game's search code then runs on it with `world`/`P` pointing at the worker's copy. R: our search reads the images directly.
4. **Per-request data** (route options, lock keys of the route, forbidden portals, ignore lists, valid rooms; docs/91-93 inputs) is copied at START, as A10 does with the start point and kind.
5. **Door permission** (E12): unchanged per-plan proxy to the owner thread; or pre-answers (§3.5).

The game's own planner keeps running untouched on the game's data for every sync plan, fallback and steering query; with H there is no gate, no QL and no `+0x918` wait between them and the worker, because the worker never reads game routing memory.

### 3.3 Memory and rebuild cost

| Item | Estimate | Basis |
|---|---|---|
| Routing data of one world | 10-40 MB [inferred] | "Routing/*" allocation tags (QuadTree, ObjectFootprint, RoutingDataCT, RTData/chunks; docs/60 §1.1); not measured. P1 reads it from the existing `/allocations` tag split |
| H total (images + working copy + one old version during a job) | ~2.2x routing data: 22-88 MB | design |
| Budget cap | 64 MB, refuse to enable above it and log | docs/66: BP largest free 1.53 GB at start, 1.34 GB after 30 min; 64 MB is under 5% of it. Error 12 is not close in these sessions |
| Full build (epoch) | 30-150 ms on the sim [inferred: a few thousand footprints x polygons] | only at world load, travel, build/buy exit, Edit Town: all are loading screens or paused clock |
| Incremental cut | 20-100 µs per dirty lot [inferred]; 1-5 dirty lots per START at ~6 STARTs/s (6,073 async starts in 18 min, PLAN item 6) | ~0.2-3 ms/s sim time; must stay under ~2 ms/s (offload rule, CLAUDE.md) |

A finer cut (per-footprint records instead of per-lot images) is the fallback if the incremental cost misses the 2 ms/s budget.

### 3.4 G or R: the search on the copy

| | G: game's search code on the worker's clone | R: our own search |
|---|---|---|
| Build effort | ~1-2 h build after P3 (materialiser + rebinding the world/planner pointers the search reads) | ~7-12 h (G build plus ~6-10 h writing and matching the A*: lot-level search, portal edges, world A\* over the road graph, path smoothing, result encoding) |
| Answer equality | by construction for the same data, if every global the search touches is private | must be proved case by case; tie-breaks differ (mismatch class M1) |
| Blockers | any global written by the search (A\* scratch `Q`, generation stamp `0x11580C4`, docs/18 S0) that the sim-thread planner also uses: needs per-thread redirection of every such global, i.e. patched code or a TLS swap around the job. **Not possible while the sim also plans** unless the write set is small and redirectable | none on game memory |
| Decision input | docs/91-93 global write set plus the P2 probe | |

**Rule (gate G2):** choose G if the search's written globals are ≤ ~5 addresses that can be redirected by swapping a pointer the code loads (no inline absolute writes), else R. If the worker and the sim both run the game's planner on the same globals, G is a no-go.

### 3.5 Door permission options

1. **Proxy (default):** today's `Proxy` hands each callback to the owner thread; cost is a round trip per (portal, rooms, direction) not yet in the per-plan cache. P2 counts them per job.
2. **Pre-answer at START:** world legs never ask (docs/18), so only the start and goal lots' portals matter [inferred]; the sim asks `Sim.OnPortalPathPlan` for each of those portals before posting the job and ships the answers in the request. Same managed work the vanilla plan does on the sim, but in one batch and without round trips. Build only if P2 shows round trips cost more than ~1 ms/s.

## 4. Proof plan

### 4.1 Live read-set probe (P-RS): confirm the static maps cheaply

Goal: the set of functions and image globals the route search touches in real jobs, compared with docs/91-93. Not a full data trace.

| Level | Mechanism | Cost | Output |
|---|---|---|---|
| L1 block coverage | Frida Stalker `follow` on the route worker thread only, from `RoutingJob_Execute 0x81B2A0` entry to its return, every job; `transform` callback records each new basic block once (compile event), nothing per execution | first execution of each block is slow (compile), then near native; the worker is off the sim thread, so it costs job latency only | set of functions entered (block -> function via `functions.csv`), per job kind; diff against the static closure: functions run but not in the map = map gaps |
| L2 globals | in the same transform, a callout on instructions with an absolute memory operand inside the image (`.data`/`.bss`), sampled 1 job in 20 | callout per such instruction in sampled jobs only | exact global addresses read and written, by function; diff against the docs/91-93 global lists (this is the G/R decision input) |
| L3 heap classes | sampled 1 job in 50: callout on memory operands with a base register, recording (function, operand offset, `VirtualQuery` allocation base bucket); no per-address log | bounded by sampling; ring buffer of 64k entries | per function, which structure offsets are read; cross-check with the read-set tables of docs/83 §2 style maps |
| L4 managed | the existing `InvokeHook`/`HostCallHook` counters per job, plus the MonoMethod pointer | free | managed calls per job (expect only event 59 callbacks) |

Safety (memory: probe safety): test the Stalker script first on a dummy process that runs a mapped `0x81B2A0`-free loop (the steerro-test child), detach cleanly at load end, JS exception handler opt-in. Runs with async on (jobs on the worker), 10 min BP and IP. Sim thread untouched, so the probe does not distort the sim-side numbers it is not measuring.

### 4.2 Sync proof: incremental equals rebuild

- **Invariant S:** at any cut, the image of every lot equals an image built from scratch from the game's live data at that cut.
- **Live audit (`[RouteSnap] Audit=1`):** at every Nth cut (N = 50) the sim rebuilds one lot (round-robin plus every lot dirty in the last cut) from scratch and compares it with the version's image by content hash, then field by field on a hash mismatch. Counters: `snapAudits`, `snapAuditMismatch`, `snapAuditUs`; on mismatch a JSONL record: lot key, differing table (footprints, portals, lock keys, transform), the last 32 dirty marks and their sources (event layer), epoch.
- **Unattributed writes:** every leaf write on the sim with no source recorded since the last cut increments `snapUnattributed` (P1, must be 0 or explained).
- **Mismatch classes:** S1 missed dirty mark (a lot differs and no mark since its last image) = coverage gap, fix the hook; S2 lazy state (pending or deferred insert differs) = cut order bug; S3 off-sim writer (a mark from the main thread or worker) = thread assumption broken; S4 epoch race (world changed during the cut) = drop the version.

### 4.3 Answer proof: shadow compare

At START, the worker runs our search on the version and the game's planner runs as today (sync plan on the sim, or the A10 job with `Kinds` shadow). Compare at collect:

| Class | Meaning | Rule |
|---|---|---|
| M0 | same result code, same node list (positions within 1e-3), same portal ids, same cost | pass |
| M1 | same result and cost, different node list (tie-break) | allowed under R only; logged |
| M2 | same result, cost or end point differs beyond epsilon | 0 under G; under R explain each class |
| M3 | result code differs (success vs fail, or a different fail) | must be 0 |
| M4 | ours refused (unsupported option, kind, lot, epoch mid-flight) | counted, falls back; target < 5% |
| M5 | version stale: a dirty mark for a lot on the path arrived between the cut and the game's plan | not a mismatch; counted to size the staleness window |

Logging: counters `snapShadow`, `snapM[6]`, `snapShadowUs`; a JSONL record per M2/M3 with the request (start, goals, options, Sim id, lots), version id and the dirty marks since the cut, so the case can be replayed offline from a version dump (`[RouteSnap] DumpOnMismatch=1`, capped at 20 per run). (2026-10-18) The per-compare record the G4 report reads is §13.

### 4.4 Offline harness (steerro-test style)

New section K in `native/ts3native/steerro-test.cpp` (mapped TS3W.exe, random lots, lot tables, quadtrees and footprints with the game's vtables, as sections A and E already build):

| Case | What runs | Pass |
|---|---|---|
| K1 sync | random sequences of the game's own writers on the mapped data (`0x8321F0`, `0x833560`, `0x831BA0`, `0x82A0C0`, `LotRouting_AddPortal 0x6379E0`, `RemovePortals 0x6399E0`, `LotGraph_Build`, `LotTable_Insert`, flush `0x666A40`) through the installed leaf stubs; cut after random steps | incremental version == fresh full build, every cut (invariant S); seeds 1-4 x 3000 |
| K2 cut order | a pending update and a deferred insert left open at the cut | images equal to a build after the game's own `ApplyPendingUpdates` and flush |
| K3 search (G) | the game's lot search and world A\* on the game's data vs the same code on the worker clone | M0 for every case |
| K3 search (R) | the game's search vs ours on the same data | M3 = 0, M2 classes listed |
| K4 concurrency | sim-thread writers running while the worker searches an older version | no read of game memory by the worker (guard page on the mapped game heap during the worker's run); answers equal to the version, not the live data |
| K5 lifetime | versions released while a job holds one; lot removed mid-job | no use after free (debug heap), refcounts back to 0 |

`tools/emu` specs (docs/63) for the pure pieces: the image builder's footprint polygon copy and the hash.

### 4.5 Live jobs

All on `queues/clean-night*.json` (clean machine, CLAUDE.md), 10 min per profile job, 18 min ABBA for A/B, fail-fast waits.

| Job | Phase | World | Duration | Pass |
|---|---|---|---|---|
| `bp-snap-events`, `ip-snap-events` | P1 | BP, IP | 10 min | per-source rates logged; `snapUnattributed` 0 or every hit explained |
| `bp-snap-events-bb` | P1 | BP + repro `snap-buildbuy-edit` (enter build, add a wall and a door, place a stair, exit) | 10 min | E13 rebuild fires once per exit |
| `bp-snap-events-portal` | P1 | BP + repro `snap-portal-churn` (velvet rope place/remove, elevator ride, lock a door) | 5 min smoke | E8-E11 slot counts > 0 |
| `bp-snap-readset`, `ip-snap-readset` | P2 | BP, IP, async on | 10 min | P-RS outputs; map gaps listed |
| `bp-snap-audit`, `ip-snap-audit`, `sv-snap-audit` | P3 | BP, IP, Sunset Valley | 10 min | `snapAuditMismatch` 0 over ≥ 5,000 audits per world; cut cost ≤ 2 ms/s; memory within cap |
| `snap-travel-audit` | P3 | BP -> France -> BP (travel repro) | one round trip | epoch fires at each load, 0 mismatches after |
| `bp-snap-edittown` | P3 | repro `snap-bulldoze` (Edit Town bulldoze + place a lot) | 5 min | E15 handled, 0 mismatches |
| `bp-snap-shadow`, `ip-snap-shadow` | P4 | BP, IP | 10 min | ≥ 10,000 compares per world; M3 = 0; M2 = 0 (G) |
| `bp-snap-ab`, `ip-snap-ab` | P5 | BP, IP, `--ab routesnap` | 18 min ABBA | §5 gate G5 |
| `bp-snap-soak` + save matrix | P6 | BP 45 min, save BP/SV/IP | 45 min + matrix | 0 crashes, 0 stuck Sims above baseline (logged only), 0 audit mismatches |

Repros named here are new `repros.json` entries with agent actions (memory: repro actions), added in the phase that first runs them.

## 5. Phased build plan and gates

> **Changes 2026-10-18** (§8): P1 gains pass-through counters on the four new leaves and the G-build call sites (~+0.5 h); P3 gains the world-level images (R, footprint grid, G with mark tiles, blend layer 0 and tuning) and their audit (~+1-2 h); G3 checks them. P2, P4, P5 and P6 unchanged. The docs/105 door scheme (including the `CommonDoor.ImportContent` refresh) is costed in docs/105, not here.

Effort in wall-clock hours for Claude with agents and Rodney, from measured pace (build, game runs, fix rounds); clean nights run unattended and are listed separately.

Figures were converted 2026-10-18 from the older coarse "d" unit.

| Phase | Work | Effort | Gate to the next phase (go / no-go) |
|---|---|---|---|
| P0 | Static maps: docs/91-93 (inputs, outputs) and this doc | done | the read set of docs/91-93 names every structure §2 hooks |
| P1 | **Built 2026-10-18 as ts3native 0.25.0, `[RouteSnap] Count=1`, counters v46 (§10); not run yet.** Observe-only change counters: sim branch in the W1-W6 stubs, new leaf counters (`0x8321F0`, `0x831BA0`, `0x82A0C0`, `0x635700`, `0x829D50`), 15 IC slot counters, the docs/76 `World_FireEvent` stub (counts by id), object-event nodes for attribution; reserve a counter version (docs/registry.md); hook-sites rows (docs/68); (2026-10-18) pass-through counters with thread class on `0x82B590`, `0x82A190`, `0x636BF0`, `0x62D9F0` and the five G-build call sites, shared with `[ProbeValues]` where it owns the site (§8.2) | build ~30-60 min, game runs 2 jobs ~30 min, fix rounds ~30-60 min; total ~1.5-2.5 h | **G1:** `snapUnattributed` = 0 (or each source added); leaf write rate ≤ ~200/s and dirty lots per START ≤ 5 at p95; no off-sim writer except the known main-thread terrain shapes |
| P2 | Read-set probe P-RS (Frida, worker only) | mostly covered by probe pass 1/2 and Stalker U1 (docs/106, 109, 113); remaining ~1 h + runs | **G2:** executed functions ⊆ static closure + listed gaps; global write set known; G or R chosen by the §3.4 rule; managed calls per job = event 59 only |
| P3 | Snapshot H: cut, images, versions, audit; no search yet (`[RouteSnap] Enabled=0 Mode=0` audit-only); steerro-test K1, K2, K5; (2026-10-18) world-level images of §8.2: R, footprint grid table, G with high-cost tiles and `blockedNodeMap`, blend layer 0 and tuning | build ~1.5-2 h, runs 2-4 jobs ~30-60 min, fixes ~1-2 h; total ~3-5 h | **G3:** 0 audit mismatches on BP/IP/SV, travel and Edit Town, **including** the R image against live R (both docs/108 sums plus a bit-7 hash), the grid table and the G tiles; cut cost ≤ 2 ms/s BP; memory ≤ 64 MB; 0 crashes. A miss here stops the plan before any search work |
| P4 | Search on the copy, shadow only (`Mode=1`): G materialiser or R search; steerro-test K3, K4 | G: build ~1-2 h, shadow runs ~30-60 min, fix rounds ~2-4 h; total ~4-8 h. R adds ~6-10 h | **G4:** ≥ 10k shadow compares per world, M3 = 0, M2 = 0 (G) or explained (R), M4 < 5%, worker job time ≤ the game's plan time |
| P5 | Answers taken (`Mode=2`) for `ReplanFromPosition`, the A10 order; in-load A/B | build ~30-60 min, daytime check ~30 min + one clean-night A/B, fixes ~1 h; total ~2-3 h + 1 night | **G5 (no-regression gate, PLAN.md offload goal):** sim keyed waits not above off (the A10 failure mode: `wait-ab.ts` per site), it/s not down more than ~2% vs off on BP and IP, 0 crashes, 0 new sim-thread waits, 0 audit mismatches; else stop and keep the build off |
| P6 | Widen to `PlanFromPoint`, `Replan`, `Plan`; soak, save matrix, travel; release notes | build ~1 h, release checklist queue ~5-6 h unattended, fixes ~1-2 h; total ~2-3 h + 1-2 nights | **G6:** release checklist (`queues/async-release.json` pattern) passes with the snapshot on |

Totals: **option G ~13-21 h hands-on + 2-3 clean nights (~2-4 working days calendar)**, **option R ~19-31 h + nights**. The first stop points are cheap: G1 (~2 h in) shows whether the writer layer is closed, G3 (~6-10 h in) whether sync holds live, before any search is written.

What this plan does not cover: steering (`0x82EDB0`, `0x85FD10`) and the other sim-thread routing queries stay on the game's data and keep their own designs (S2, ObstructedRO, SH); with H the worker no longer contends with them, so their waits should fall to the vanilla level, which `bp-snap-ab` measures.

## 6. Symbols added (CSV, append only)

`RoutingSystem_LotLoadFloorUpdate 0x834DC0`, `RoutingSystem_SaveLotWalls 0x834DF0`, `RoutingSystem_ExitBuildBuyLotUpdate 0x834F00`, `RoutingSystem_RebuildLotWalls 0x8350C0`, `RoutingWorld_AddObjectPortals 0x82D2E0`, `RoutingWorld_AddLotObjectPortals 0x832890`, `LotRouting_AddPortalVariation 0x637C30`, `World_RemoveLotCommon 0xA48CC0`: callers verified by the raw `E8` index, roles inferred from them.

## 7. Status: P1+P2 probe built (narrowed to the indirect-target sampler, 0.23.0)

> **Changes 2026-10-18:** the root list below names "R blocked bits `0x82B590`/`0x832890`"; per docs/112 §3.2 the bit-7 writers are `0x82B590` and `0x82A190` (`0x832890` only reads bit 7). A later `snap-vcall-sites.py` pass should add `0x82A190` as a root; the shipped table is left as built.

**Scope (Rodney, 2026-10-18):** the live runs only have to find what static analysis cannot see: the runtime targets of indirect calls in the routing closure (vtable slots of EP and mod objects, the per-search callbacks of `QuadTreeCellAStar`, function pointers). The P1 change counters, the docs/93 return-code counts and the G/R checksums are **not built**; they stay in §5 for later.

**What is built [verified offline]:**

- `tools/snap-vcall-sites.py` (capstone 5, Python like `tools/emu`): direct-call closure (E8 and tail `E9`, 12 hops, stops at `Lock_Acquire 0x4E16F0`, `Lock_Release 0x4E17B0`, `EA_AllocTagged 0x4E3F90`, as docs/91 §4) from 51 roots: `Route_PlanLocked 0x82C6E0`, `Route_PlanCommon 0x7606E0`, the four route ICs, every writer leaf of §2.2 and docs/83 W1-W6, `ApplyPendingUpdates 0x82C420`, R blocked bits `0x82B590`/`0x832890`, G marks `0x670510`/`0x670750`, the portal ICs and leaves (E9) and the lock-key ICs and `0x82B3E0` (E8). Result: **1,723 functions, 1,182 sites** (1,122 `call r/m32`, 60 `jmp r/m32` incl. switch tables) written to `native/ts3native/vcallsites.h` (address, length, instruction bytes). Left out: absolute `[disp32]` forms (import thunks), 11 sites in the first 16 bytes of a function (detour prologues get relocated by us, S3SS and Frida), 4 sites within 16 bytes of an address docs/68, `tools/probe/agent.js` or `tools/frida/*.js` names. `0x80E610` (W6b) has no `functions.csv` entry and is walked up to the next entry.
- `native/ts3native/vcall.cpp`, `[ProbeSnap] Enabled=0` (off): int3 on the first byte of each site; a vectored handler (first in the chain, added only when arming) finds the site in the sorted table, computes the target from the CONTEXT (ModRM/SIB decode of the table bytes), records (site, target) with a count (8 targets per site, more counted as overflow) and emulates the instruction (call: push the return address; Eip = target), so it runs on every thread with no trampoline. Each site disarms itself after `PerWindow` hits (16); every `WindowSec` (30) all sites are re-armed, the first time `DelaySec` (90) after start-up so S3SS and the other start-up patchers see the original bytes. Before each arming the bytes are compared with the table; a site another hook rewrote is dropped for good. An unreadable or null target disarms the site for good and lets the original instruction run (the game's own fault, unchanged). Every window the log gets `vcall SITE -> TARGET n=N [jmp] [out=module]` for pairs whose count changed, and a `vcall window` summary line.
- Counters v43 at `0x15C4` (`vcReady`, `vcSites`, `vcSkipped`, `vcHits`, `vcPairs`, `vcOutside`, `vcOverflow`, `vcFaults`, `vcWindows`, `vcArmed`; docs/registry.md), read by `tools/probe/agent.js`.
- `tools/harness/snap-report.ts <ts3native.log> [...]`: merges logs, names site and target functions (symbols CSV, `game-copy/analysis/functions.csv` when present), flags **NEW** (a TS3W.exe target with no row in `tools/ghidra/symbols/ts3w-1.67.symbols.csv`) and **OUT** (outside TS3W.exe, with the module; `anon` = heap code), prints only those sites unless `--all`.
- Tests: selftest `TestProbeSnap` (decode of 6 forms, target from a CONTEXT, unreadable operand, then a live int3 round trip on our own code: `call [eax+4]`, `call ecx`, `jmp [eax*4+table]`, `call [esp+4]`, self-disarm after the budget, native run after it, kernel32 targets counted outside, 9th target overflow, log line count, a rewritten site dropped at re-arm); `steerro-test` seeds 1 and 2 x 3000 pass; `hook-sites --check` 0 missing; `check-docs-code` ok.

**Cost [inferred, I-94-15]:** each sampled hit is one exception dispatch (WoW64, about 5-15 µs). Budget per window = hit sites x 16. With ~600 hot sites that is ~10k dispatches per 30 s, ~0.1-0.2 s per window spread over every thread, about 0.3-0.6% of one core on average; the worst case is a burst at a window start when one sync plan meets many freshly armed sites (tens of ms, twice a minute). Outside the windows' first hits the sites run native. `vcHits` gives the real count. Frida's `enableExceptions()` (agent.js, opt-in) would put a JS callback in front of every hit: do not turn it on in these jobs.

**Limits:** counts are first-N samples per window, not frequencies; a target seen only after a site's budget is spent in every window is missed (more windows or a larger `PerWindow` widen it). Sites in code reached only through indirect calls are not in the table: a NEW target found in the run is a new root for the next `snap-vcall-sites.py` pass. Per-thread and in-plan splits are not recorded.

**Run (Rodney, clean night):** asi parked at `game-copy/ts3native.asi.snapprobe`; `node tools/harness/queue.ts tools/harness/queues/snap-probe.json` (jobs `bp-snap-probe`, `ip-snap-probe`, 10 min each, env-on settings, seed 12345, `ProbeSnap.Enabled=1`). Then `node tools/harness/snap-report.ts probe-out/queue/snap-probe-<date>-bp-snap-probe-<HHMM>-ts3native.log probe-out/queue/snap-probe-<date>-ip-snap-probe-<HHMM>-ts3native.log`. Pass: no crash, `vcReady` 1, `vcFaults` 0, `vcSkipped` = 0 at arm time (else the log names the rewritten sites), frame times within noise of `bp-env-on`/`ip-env-on`. The answer: the NEW and OUT targets per site, which become docs/91 §4 / docs/82 class rows or new closure roots.

## 8. World-level inputs: copy, change signal, hook (2026-10-18)

> **Changes 2026-10-18:** new section. It folds in docs/100 (G), docs/105 §9-§10 (door mirror; §10 and ledger §55 are on master, merged after this branch was cut), docs/107 §9-§11 (`O+0x58`, footprint grid `P+0xDC`, blend layer 0), docs/108 §7 (live values), docs/109 (dead stamp reader, option bits) and docs/112 (blocked-bit writers, type bits, G build thread). Static design only; no code, no game run. New inferred claims: docs/51 §58 (I-94-17 to I-94-23).

### 8.1 What the new findings change

- **R is static except two bit fields** [verified live, docs/108 §7 F-2 and §6.6; writers verified, docs/112 §3]: at load R equals the `.world` resource `0x05CD4BB3` byte for byte (BP and IP checksums equal `rtdata-decode.ts --checksum`). After that, only the flag byte `+1` of a waypoint changes: bit 7 (blocked) through `RoutingWorld_ApplyLotUpdate 0x82B590` and `RoutingWorld_RestoreLotBlockedBits 0x82A190`, and the type bits `0x1F` (`0x10`<->`0x13`, `0x02`<->`0x15`) through the shoreline step `0x66FD00` of every G build. Bit 7 fills in lazily as lots get their first plan (0 -> 284 in a BP 10-min window), not at load.
- **G is load-time state** [verified live, BP and IP]: built once per load on the **sim** thread (688 ms BP, 505 ms IP), no rebuild in 10 min of play; sea height fixed after load. Its footprint-driven parts (10 high-cost maps, `blockedNodeMap`) still change with every footprint insert and remove (docs/100 §5-§6).
- **Two inputs were missing from the docs/91 list**: P's footprint grid `P+0xDC` (world-level records of footprints that reach outside their lot or have none; read by world cost modes 1-4 for edge bytes 2 and 7, and by goal validation) and terrain blend layer 0 (`0xC6BAB0`, a static per-world mask) [verified, docs/107 §10-§11].
- **One "input" is an output**: `O+0x58` (the path's EditPath footprint skip list) is filled by the PlanCommon tail after the search; the snapshot does not hold it (docs/93 §4.4).
- **Tuning is the compiled default** (`0x673C70`; Sims3.ini does not replace it) [verified live]. **Dead code** the search need not mirror: the A\* stamp reader `0x61C9B0` and the context bit `0x20` path `0x669530` (docs/109 §2, docs/112 §4.1). Option bits seen live: `0x4`, `0x1/0x2/0x8/0x10`, and `0x200000` in IP only (docs/108 §7 U6); they are per-request inputs, copied at START with the route options (§3.2 step 4).

### 8.2 Per input: what the snapshot copies, when, and the hook

Thread notes: `0x82B590` runs on the async worker inside `Route_PlanLocked` when the game's async jobs are on (171 of 256 calls in BP), and `LotGraph_Build` (which reaches `0x82A190`, `0x636BF0` and `0x62D9F0`) runs inside jobs too; the stubs therefore set their dirty flags with interlocked operations, and the cut copies under `+0x918` so no writer runs during the copy [inferred, I-94-23].

| Input | Snapshot copies | Change signal | Hook (owner rule: docs/68 rule 3) | docs/76 covers it? |
|---|---|---|---|---|
| **R base** (records, offset table, components) | the whole record array (`world+0x54`: `+0xC`, size `+0x10`; 0.74-1.17 MB) into an immutable R image shared by versions; the R path may parse the `.world` resource offline instead, then apply the two bit fields | world epoch, taken **after the load's G build**, not at world event `7` alone (the build may come after it [inferred, I-94-18]) | the G-build stubs below give the "load G build done" point | no: event `7` gives the epoch, not the G-build order |
| **R type bits** (`0x1F` of flag byte `+1`) | whole-array recopy (as R base) | G-build epoch: any call of `WaterGrid_Build 0x6734A0` (load message `0x38E3C1E`, build/buy exit, message `0x6EF1610`, `BuildRoutingData`; docs/100 §3.1) | after-call stubs at the call sites `0x834A82` (-> `0x6734A0`), `0x82A098`, and `0x8352F1`, `0x835390`, `0x8358B5` (-> `0x82A030`); `[ProbeValues]` owns these rel32 sites today, so one stub serves both sections (or `[RouteSnap]` takes them and `[ProbeValues]` reads its counter) | no: only one trigger (build/buy exit slot) and no load-order guarantee |
| **R blocked bits** (bit 7) | whole-array recopy when the flag is set (1 MB copy, about 50-100 µs [inferred]; at ~0.4 writer calls/s in play that is far under the 2 ms/s budget). Per-lot recopy (the lot's edge waypoint list as `0x82B590` walks it, plus the R references in the lot's portal words as `0x82A190` decodes them) is the fallback if bursts at load cost too much | any call of `0x82B590` or `0x82A190` since the last cut ("R dirty" flag; lot id recorded for the audit) [inferred complete, I-94-17] | entry detours: `0x82B590` (`83 EC 2C 56 57`, owned by `[ProbeValues]` `PV_LAZY3`: share the stub) and `0x82A190` (`8B 44 24 04 85 C0 56`, 7 bytes, no relative operand, free) [verified bytes, docs/112 §3.4] | partly (docs/112 §3.4): build/buy exit, lot add/remove and lot load (event `0x10`) yes; lazy first use, `World.LotSetEntranceByTargetPoint`, lot and world saves, the `WaterPath_Plan2` rebuild no |
| **Lazy first use of a lot** (bits restored inside a plan) | the cut forces `LotGraph_Build` (through the game's own `RoomGraph_FirstUse 0x63D2F0`, on the sim, under `+0x918`) for the request's start and goal lots if unbuilt, then `ApplyPendingUpdates` (E16), then copies [design; need depends on I-94-21] | per START, only for unbuilt start/goal lots | none new (the leaves above see the writes) | no |
| **Footprint grid `P+0xDC`** | a world-level table in the version: records by cell, grouped by lot id (lot 0 = footprints with no lot), rebuilt for dirty lot ids from the live grid at the cut (docs/107 §10.3) | lot ids passed to `PathPlanner_AddHangingFootprint 0x636BF0` (lot argument; key from `lot+0x48/+0x4C`, null = 0) and `0x62D9F0(lotId, key)`; full rebuild on `PathPlanner_Reset 0x635B70` (world load, clear, destroy = world epoch) [inferred complete, I-94-19] | entry detours on `0x636BF0` and `0x62D9F0` (not in any docs/68 row; prologue bytes and relocation to check in P1 with `hook-sites.ts --check`) [design]. Upstream writer leaves (§3.2 step 1) alone are not enough: `LotGraph_Build` and `Lot_FinishLoad` reach the grid without them | partly: object events `0x21`/`0x0E`/`9`/`0x0A` cover object moves; not the enabled bit (I-76-9), lazy lot builds or the remove at `Lot_FinishLoad` |
| **G cells, passability maps, body table, shoreline trees** | whole copy (about 0.5 MB cells + 5 x 0.26 MB maps + small trees, docs/100 §10) | G-build epoch (as R type bits) | the G-build stubs | no |
| **G high-cost maps and `blockedNodeMap`** | copy-on-write tiles of the 10 maps (64 x 64 cells, 4 KB per map tile) + the whole `blockedNodeMap` hash (small) when dirty; never recompute (stale marks after a rebuild are real, docs/100 §12.1) | the same `0x636BF0` / `0x62D9F0` calls (they reach `0x6733C0`/`0x66FB40` and `0x670510`/`0x66F6D0`); dirty tiles from the footprint's bounds widened by one G cell (insert: after the call; remove: before) [inferred exact, I-94-20]; fallback: memcmp of the 10 maps against the last image when the flag is set | the grid detours above; `[ProbeValues]` keeps its own detours on the inner writers | no |
| **Blend layer 0** | the decoded mask (bitmask, 0.5 MB for 2,048 m) per world: from resource `0x05DA8AF6` offline (`rtdata-decode.ts --blend0`) or copied from `[WM+0x54]+0x0C`, vector `+0x2C` layer 0 after load | world epoch; also re-read at build/buy exit and Edit Town exit until a play-time writer is excluded (cheap, clock paused) [inferred: edit-tool brush/undo writers not traced, I-94-22] | none new (world epoch) | yes for the world epoch (events `5`/`7`); exits through the docs/76 build/buy slot |
| **Tuning** | W `+0x8C/+0x90` and the tuning block read by `0x673C70`, once per world load; compare with the compiled defaults and log a difference | world epoch | none new | yes (world epoch) |
| **Door lock state** (not a world snapshot input) | the docs/105 §4.1 **door mirror** (managed, sim side), shipped with the request by the plan prologue; replaces the per-request proxy of E12. **Built lazily** (docs/105 §10): events only mark a lot's door mirror invalid; the plan prologue at START rebuilds it for each named lot whose mirror is invalid | invalidate on: E9 portal add, docs/76 world load and lot added, build/buy exit; refresh on `World.DoorLockStateChanged` (IC slot swap of `0x788310`) and the ts3fixes patches of `CommonDoor.AddToOwnerList`, `RemoveFromOwnerList`, `HouseholdSimChanged`; plus **one ts3fixes postfix on `CommonDoor.ImportContent`** (covers every door subclass, including the closed `ElectronicGate` import). Lock changes with no lock event (docs/105 §9.4, §10): `ImportContent` (lock type only; SelectedActor/SelectedHousehold/Pets/OwnerList come back as Anybody), save load through `PersistReader` `FieldInfo.SetValue` (covered by the world-load invalidation, also travel), lot import (bin/library placement, Edit Town rotate: Lot/object `ImportContent` runs after the native `DownloadContent_ImportLotContentsImpl 0x997540`, so after the door's portals likely exist [inferred, I-105-14/16/17]); handler-list identity by `ReferenceEquals` on a ts3fixes static (docs/105 §9.2) | managed patches and one IC slot; no native detour | invalidation points only (world load, lot added, build/buy exit, destroy event `6`); docs/76 hooks see no managed field writes. Live proof: the I-105-8 shadow diff |
| **Water options per request** (boat class, frozen ponds) | nothing world-side: the route option word picks the passability map, and `EnablePondPlanning` the ice (docs/100 §1 items 4 and 6) | per request | none | n/a |

### 8.3 Amended rows of §2.2

| Row | Amendment |
|---|---|
| E12 door permission | the docs/105 scheme (door mirror, lot mirror, plan prologue, native evaluator) replaces the per-plan proxy as the target design; the mirror is rebuilt lazily per named lot at START after invalidation, plus a `CommonDoor.ImportContent` postfix (docs/105 §9.4, §10). The proxy stays the fallback |
| E13 build/buy exit | also a G-build trigger (when `world+0x983` is set) and an `ApplyLotUpdate` caller: both reach the snapshot through the §8.2 hooks, not only through the exit slot |
| E14 lot load | per lot, `Lot_Load 0xACF520` sends routing message `0xF252DC33`, whose handler runs `0x82B590` then `0x82A190` (docs/112 §3.2); the world image is built after the load's G build (§8.2) |
| E16 pending updates | lazy first use also writes R bit 7 directly through `LotRouting_FinishBuild 0x63CAF0` -> `0x82A190`, before any pending flag is applied; the cut forces first use for the start and goal lots (§8.2) |
| E26 frozen ponds | closed (docs/100 §1 item 6): a per-request option, no world epoch |
| E28 houseboat sailing | not needed (docs/100 §8): houseboat lots sit at fixed off-map slots; only create/delete (E15). The Sim-frame half of L7 is still open (docs/100 §12.2) |

### 8.4 What the docs/76 hooks miss

docs/76 gives a world epoch (`World_FireEvent`), the build/buy slots and the object event lists. For the routing inputs above it misses: (1) every G build except the one after build/buy exit, and the order of the load's G build against event `7`; (2) R bit-7 writes from lazy first use, `World.LotSetEntranceByTargetPoint`, lot and world saves and `WaterPath_Plan2`; (3) footprint grid and G mark writes from lazy lot builds and from the footprint enabled bit `0x947590` (I-76-9); (4) every managed door field write: `CommonDoor.ImportContent` (also the closed `ElectronicGate` import and lot import after `0x997540`) and save load through `PersistReader` `FieldInfo.SetValue` (docs/105 §10). The leaf hooks and managed patches of §8.2 cover all four, which is why §2.1 keeps the writer layer as the sync source and docs/76 as attribution only.

### 8.5 Cut order (replaces §3.2 step 2 for the world-level part)

On the sim thread at START, holding `+0x918`: (1) if the world epoch moved, full build (lots, then world-level images) once the load's G build has run; (2) force first use of unbuilt start/goal lots; (3) `ApplyPendingUpdates` if `P+0x10E`; (4) flush dirty lots' quadtrees; (5) if a G build ran since the last cut: new G image and new R image; else if "R dirty": new R image; (6) grid table rows of dirty lot ids; (7) G mark tiles and `blockedNodeMap` if dirty; (8) lot images of dirty lots; publish the version. Steps 5-7 share unchanged images with the previous version.

### 8.6 Open after this pass

- I-94-18: order of the load's G build against world event `7` (count both with a sequence number in P1).
- I-94-20: high-cost cells of a footprint inside its bounds plus one cell (the polygons come from shape slot `+0xDC`, the bounds from `+0x2C`); the P3 audit compares tiles, so a miss shows as a mismatch.
- I-94-21: whether a plan that first-builds its start or goal lot restores that lot's bits before the world A\* reads them (decides whether step 2 of §8.5 is needed).
- The `0x636BF0`/`0x62D9F0` prologues and their relocation (P1, `hook-sites.ts --check`).
- I-107-19 (grid cell and record counts per world) sizes the grid table; I-107-15 (`O+0x58` non-empty rate) does not affect the snapshot.

## 9. Answers to §8 open questions (2026-10-18)

> **Changes 2026-10-18:** new section. Static only (capstone on the Steam exe, raw `E8`/`E9`/`0F 8x` caller scans, one emulator spec); no game run, no native change. Ledger: docs/51 §59 (I-94-24 to I-94-31). The §8 tables are left as written; §9.7 lists the amendments.

### 9.1 I-94-18: the load's G build runs before world event `7` [verified static; event 7 timing inferred]

Order inside `WorldManager_LoadWorld 0xC6CF80` (sim, from `IC_LoadSaveManager_LoadGame_Impl`, docs/38 §5), with the event and message sites:

| Step | Site | Thread | Routing effect |
|---|---|---|---|
| 1. Old world shut down (if one) | `WorldManager_Shutdown 0xC6B780` at `0xC6CF92` | sim | message `0x38E3C6C` |
| 2. **World event `5`** (load started) | `World_FireEvent` at `0xC6CFD6` | sim | none |
| 3. Message `0x38E3C0E`, sync send through `ScriptMessageServer` slot `+0x18` | `0xC6D154` | sim | routing handler branch `0x8353D0` (docs/100 §3.1: `0x38E3C0E` sets `+0x983`); sent only on one branch |
| 4. World init `World_LotStreaming 0xC622D0`, `RemoteCall_PostSync(0, ...)` | `0xC6D176` | main, sim waits | terrain, R load (`0x66D110`, docs/91), blend maps (`0xC2ECA0` through `0xC2EFE0`/`0xC2F000` from `0xC622D0+0x2B8`/`+0x2BF`) |
| 5. Lots: `WorldManager_CreateLotsFromLayer 0xC65E00`, then `WorldManager_LoadLots 0xC678D0` (or `0xC64630`) | `0xC6D105`, `0xC6D264` | sim | per lot `Lot_Load 0xACF520`: event `0x10` (`0xACF78B`), message `0xF252DC33` (`0xACF984`) -> `0x82B590`, `0x82A190` (docs/112 §3.2) |
| 6. `World_PostLoadInit 0xC6AEB0`, `RemoteCall_PostSync(0, ...)` | `0xC6D311` | main, sim waits | sends `0x38E3C1E` to the main `MessageServer` (`0x44C470`, slot `+0x18`) at `0xC6B07B` |
| 7. **G build**: `0x38E3C1E` sync send through `ScriptMessageServer` slot `+0x18` | `0xC6D33A` | sim | `RoutingWorld_OnMessage 0x835300` -> `0x835390` -> `WaterGrid_BuildFromWorld 0x82A030` while `+0x983` is set, then clears it |
| 8. **World event `0x0A`** (save loaded, `[mgr+0x44]` set) or **`9`** (world file) | `0xC6D3E4` / `0xC6D402` | sim | none |
| 9. `RemoteCall_PostAsync(0xC60230)`, return to the managed caller | `0xC6D424` | sim | none |
| 10. **World event `7`** (load finished), then message `0x6EF1610` posted (slot `+0x1C`) | `ScriptHost_PostWorldReady 0x769950` at `0x769993`, `0x7699CF`; from `ScriptHost_ScriptTick 0xD80BC0` (`0xD81222`, `0xD81296`, `0xD814FC`) | sim | `0x6EF1610` reaches `0x8358B5` -> `0x82A030` only if `+0x983` was set again after step 7 |

The live log (docs/112 §5.4) saw the load build at `0x835390` on the sim thread, which is step 7 (step 6 runs on main) [verified live + static]. Event `7` comes later: `0x769950` fires it only when the script host's pending-task counter `+0xA2C` (raised by `ScriptHost_AddPendingTask 0x769930` from the task starters `0xD7EE21`, `0xD7F81C`, lowered in the tick) reaches 0 and `+0xA28` is 0, then latches the counter at -1 [verified]. The load runs inside a script task (the LoadGame IC), and steps 1-9 are one synchronous call on the sim thread, so no tick can fire event `7` between them [inferred: the load task is one of the counted tasks; not traced through the managed side]. Events `9`/`0x0A` come after the build in the same call [verified].

**Answer:** world event `7` (and `9`/`0x0A`) come after the load's G build. A world image built at event `7` holds the post-build R type bits and a full G. The G-build stubs stay for the later builds: the `0x6EF1610` post right after event `7`, build/buy exit, `RoutingWorld_BuildWorldRoutingData 0x8349C0` (world save, `IC_World_BuildRoutingDataImpl`, world-file save `0xC6CC40`, message `0x7FDA974`, sender not found statically).

### 9.2 I-94-20: high-cost cells vs footprint bounds [line extent verified by emulator; bounds rule refuted as stated]

**Line rasteriser.** `WaterGrid_MarkFootprintPolygon 0x6733C0` draws the closed outline of one polygon (8-byte x, z points; edge i -> i+1, last -> first) into each selected class map with `WaterGrid_MarkB 0x670750(x0, z0, x1, z1, 1, class, record)`. `0x670750` steps in 1 m units from the start point (step count `|floor(x1) - floor(x0)| + |floor(z1) - floor(z0)| + 1`) and writes cell `trunc(v) >> 2` (4 m cells; negative values fail the unsigned bounds check). `tools/emu/specs/watergrid_mark_line_extent.py` runs it on 2,000 random segments (30% with end points on or next to 4 m lines): **every written cell lies inside the box of the two end cells widened by one cell**, only the selected map is written, the start cell always is; 147 cases write a cell outside the strict end-cell box, so the one-cell margin is needed [verified, emulator, 2,000/2,000; ftol ran its x87 path, the live SSE2 path truncates the same way]. So the cells of one `0x6733C0` call lie inside the bounding box of its polygon's vertices plus one cell.

**Polygons vs bounds.** In `PathPlanner_AddHangingFootprint 0x636BF0` the bounds (slot `+0x2C(out, 0, 0.0)`) and the stamped polygons (slot `+0xDC(0, list)`) are widened differently [verified]:

- `w` (bounds widening): 0.75 when slot `+0x5C` is true, the agent mask is not all ones and `fp+0x1C & 0xE1C` is non-zero; 0.25 when slot `+0x5C` is false and the flag argument is 0; else 0. The bounds grow by `w` on each side; these widened bounds go to the grid records and to `WaterGrid_BlockedNodesAdd 0x66FB40`.
- `r` (polygon inflation): `w`, plus `slot +0x40() + 0.25` in the first case. When `r > 0` every polygon is offset outward by `r` with `Polygon_Offset 0x832FB0` (per vertex along the corner bisector with a corner factor: constants 0.95, 1.4 and 0.5 in the code, so a vertex can move more than `r` [exact factor inferred]).

So in the first case the stamped outline can reach `slot +0x40() + 0.25` (times the corner factor) past the widened bounds, and the rasteriser adds one more cell. "Bounds plus one cell" is not a safe dirty rule [verified for the widening; whether the un-inflated `+0xDC` polygons always lie inside the `+0x2C` bounds was not checked per shape class].

**Exact rule instead:** take the dirty tiles from the polygon argument at `0x6733C0` entry (vertex box of each polygon plus one 4 m cell). `0x6733C0` is the only insert-side writer of the high-cost maps after load (docs/100 §5), and `[ProbeValues]` already detours it (docs/68): one shared stub. For removes, `0x670510` clears only recorded cells of the record keyed (owner, footprint); the stub records the tiles per key at the `0x6733C0` call (args 1-4 are that key) and marks them again at `0x670510` entry (also a `[ProbeValues]` detour). After a G rebuild the remove finds no record and writes nothing (docs/100 §12.1), so the stale key entry only over-marks. `blockedNodeMap` (`0x66FB40`/`0x66F6D0`) uses the widened bounds and stays a whole-hash copy when dirty.

### 9.3 I-94-21: first use of the start and goal lots comes before the world A\* in the same plan [verified static]

`PathPlan_WithRetries` (from `RoutingJob_Execute+0xCD9`, inside `Route_PlanLocked`) calls `PathPlanner_PlanHierarchical 0x65E0D0`. Its order:

1. Start lot (`[esp+0x50]` non-null): `LotSearch_Entry 0x640E00` at `0x65EB8E`; failure returns 5 before any world search.
2. Goal lot (`[esp+0x58]`): `LotSearch_Entry` at `0x65ECDE`, then per goal candidate at `0x65EDE5`.
3. `LotEdgePortals_Gather`/`Choose`, `ClosestWaypoints_Find`, then **`WorldAStar_Search 0x676260`** at `0x65F809` (retries at `0x65FB99`, `0x65FDA5`).

`LotSearch_Entry`, once `LotTable_Contains` passes, calls `RoomGraph_FirstUse 0x63D2F0` on the lot's outside room (`entry+0x16C`, at `0x640E66`), which calls `LotGraph_Build 0x63CB90` when the entry's built byte `+0x8C` is 0 (`0x63D310`); `LotGraph_Build` reaches `LotRouting_FinishBuild 0x63CAF0` -> `RoutingWorld_RestoreLotBlockedBits 0x82A190` (docs/112 §3.2). No function under `WorldAStar_Search` reaches `LotGraph_Build` (its callers are `RoomGraph_FirstUse`, `LotGraph_RebuildRooms` and their lot-level callers only).

The goal lot is often built earlier on the sim by `Route_GoalStep 0x75C2D0` (`LotPlanner_GoalRooms` -> `RoomGraph_FirstUse`), which `Route_PlanCommon` runs at `0x760BFA`, before `Route_PlanLocked` at `0x760DE1`; the start lot has no such earlier step.

**Answer:** yes, a plan that first-builds its start or goal lot writes that lot's R bit 7 before the world A\* reads R. A version cut before such a plan would hold the old bits, so §8.5 step 2 (force first use of unbuilt start and goal lots under `+0x918` before the copy) is needed. Intermediate lots the world path crosses are never first-built inside the plan; their bits stay as the last builder left them, which the R image copies as is.

### 9.4 I-94-22: blend layer 0 has no play-time value writer; it is reloaded [verified for the blend-map code; values equal inferred]

Code that touches the world-builder layer vector `+0x2C` after load (every function in `0xC21000-0xC24400` that indexes it, plus the 42 callers of the `+0x0C` getter `0x89F6C0`, none of which indexes `+0x2C`/`+0x30` of the result):

| Function | Caller | What it does to `+0x2C` |
|---|---|---|
| `TerrainBlendMap_RemoveWorldBuilderLayer 0xC22D70(index)` | `TerrainRender_UpdateBlend 0xC825F0` at `0xC8265C` with index **1**, when terrain flags `+0x140 & 6` are 0 | frees layer 1, never layer 0 |
| `TerrainBlendMap_CompactLayers 0xC23580` via `0xC23820` | `0xC825F0` at `0xC82B73` | frees a raw 16 x 16 block only when every byte is 0 inside the rectangle and the block lies fully in it, storing the uniform value 0: weights unchanged; also lists the layers with data in the rectangle |
| `TerrainLayerMaps_CopyRegion 0xC220B0` via `0xC22390` | `0xC24720` <- `0xC24800` <- `0xC825F0` | reads layer blocks into a texture buffer |
| `0xC223C0`, `0xC22C30` | `TerrainData_SaveBlendMaps 0xC2C740` (world-file save `0xC6CC40`) | read: presence test, serialise to resource `0x05DA8AF6` |
| `0xC23370` (via the vtable thunk `0xC23430`) | blend map destruction | frees all layers |

`0xC825F0` runs from `WorldTerrain_Update` (render side). The terrain paint helpers (`0xC223E0`, `0xC22360`, `0xC22A70`, `0xC23270`) work on the paint layers `+0x1C`. So no in-place writer changes layer-0 weights.

**But the layer object is rebuilt during play:** `TerrainData_ReloadJob 0xC62AC0` (a rendering job posted by `WorldManager_PostTerrainReload 0xC63840` on the main record queue) reloads the height map, `TerrainData_LoadBlendMap 0xC29DB0` and `TerrainData_LoadWorldBuilderLayer0 0xC29CE0`. `0xC63840` is called by `IC_World_LoadHeightMapRelatedDataImpl`, `0xB04AF0` (`IC_World_BulldozeLotImpl`, `IC_World_DeleteHouseboatLotImpl`, Edit Town `0xD42640`) and `WorldManager_LotRebuildCaller 0xC6BCC0` (world save, `IC_World_BuildRoutingDataImpl`) [verified callers]. The reload reads resource `0x05DA8AF6` again; the only writer of that resource is the save serialiser above, which writes the in-memory layer, so the content round-trips unchanged [inferred]. The map object and its block pointers change, on main, outside `+0x918`.

**Answer for the design:** copy layer 0 as decoded values (offline decode per world, or a copy at the world epoch), never a pointer into the live map. Re-check at the reload points (bulldoze, houseboat delete, Edit Town lot change, world save, `BuildRoutingData`) only if I-94-28 fails; build/buy exit needs no check (no reload there).

### 9.5 I-94-23: writer threads [verified for the routing writers; two non-routing exceptions]

| Input | Writers | Thread and lock |
|---|---|---|
| R bit 7 | `0x82B590` from `ApplyPendingUpdates` (inside `Route_PlanLocked`), `RoutingWorld_RebuildLot`, `RoutingSystem_RebuildLotRouting`, `RoutingSystem_OnExitBuildBuy`, message `0xF252DC33` (`Lot_Load`); `0x82A190` from `LotRouting_FinishBuild` (lazy first use, `LotRouting_SetEntranceTransform`) and the same message | worker only inside `Route_PlanLocked` / `RoutingJob_Execute`, under the job's `+0x918` hold (docs/112 §5.2 measured); every other caller is an IC, a message from `Lot_Load` (sim at load and lot add) or a save (sim) |
| R type bits, G | `WaterGrid_Build 0x6734A0` from `0x82A030` (`0x835390`, `0x8358B5`, `0x8352F1` build/buy exit) and `0x8349C0` (`LotRebuildCaller`, `0xC6CC40`, message `0x7FDA974`) | sim (load: §9.1 step 7, live); none of the 24 `+0x918` acquire sites is in `0x82A030`, `0x8349C0`, `0x835300` or `0x835240`, but the cut runs on the sim, so a sim writer cannot overlap it |
| Footprint grid `P+0xDC`, high-cost maps, `blockedNodeMap` | `0x636BF0`, `0x62D9F0` and their inner writers | sim writer leaves, or inside `LotGraph_Build` on the worker under `+0x918` |
| Blend layer 0 | reload `0xC62AC0` (§9.4) | **main render job, no `+0x918`** (exception 1; values unchanged, so a value copy stays right) |
| World load | `World_LotStreaming 0xC622D0` (R base load, sets up the planners) and `World_PostLoadInit 0xC6AEB0` | **main with the sim waiting** in `RemoteCall_PostSync` (exception 2; before the world epoch, no plan runs) |

**Answer:** every routing-input writer of §8.2 runs on the sim thread or on the worker inside the job's `+0x918` hold, so a cut on the sim holding `+0x918` sees no concurrent routing write. The two exceptions are outside the cut's reach: the blend reload is copied by value (§9.4), and the world-load steps finish before the epoch. Sim-side writers (lazy first use from the goal step, G builds) take no `+0x918` in the vanilla game outside our `[RouteGate]` stubs; they can overlap a running job today, which the snapshot removes for the worker's reads.

### 9.6 Detour prologues of `0x636BF0`, `0x62D9F0`, `0x82A190` [verified]

| Function | First bytes | Stolen bytes | Relative operand | Branch into bytes 1-4 |
|---|---|---|---|---|
| `0x636BF0` | `55 8B EC 83 E4 F0` (push ebp; mov ebp, esp; and esp, -16) | 6 | none | none |
| `0x62D9F0` | `83 EC 4C 53 55` (sub esp, 0x4C; push ebx; push ebp) | 5 | none | none |
| `0x82A190` | `8B 44 24 04 85 C0` (mov eax, [esp+4]; test eax, eax) | 6 (docs/112's 7 with `56` also works) | none | none |

Checked: no `E8`/`E9`/`0F 8x` rel32 in `.text` and no jump inside each function targets entry+1..+4 (callers: 8, 3 and 2). `node tools/hook-sites.ts --check` passes today (347 addresses, 0 missing) because it scans only `native/ts3native` sources; it will need docs/68 §2 rows for `0x636BF0`, `0x62D9F0` and `0x82A190` in the commit that adds the `[RouteSnap]` stubs, and the `[ProbeValues]` row gains "shared with `[RouteSnap]`" for `0x82B590`, `0x6733C0` and `0x670510`. No third-party window in docs/68 §1 is near these addresses.

### 9.7 Changes to the snapshot design

- §8.2 R base / G rows: the world image may be built at world event `7` (the load's G build precedes it); keep the G-build stubs for the later builds (§9.1).
- §8.2 high-cost row: dirty tiles come from the polygon argument at `0x6733C0` (vertex box plus one 4 m cell) and from a per-key tile list replayed at `0x670510`, both on the existing `[ProbeValues]` detours; the footprint bounds are not used for these maps (§9.2). The `0x636BF0`/`0x62D9F0` detours stay for the grid table.
- §8.5 step 2 (force first use of unbuilt start and goal lots) is required (§9.3).
- §8.2 blend row: value copy only; no blend epoch needed while I-94-28 holds (§9.4).
- §8.2 thread note: confirmed for routing writers; the two exceptions in §9.5 need no lock.

## 10. Status: P1 change counters built (0.25.0, counters v46)

> **Changes 2026-10-18:** new section. Build only; the game was not run. Ledger: docs/51 §63 (I-94-32 to I-94-36).

**What is built [verified offline]:** `native/ts3native/routesnap.cpp`, `[RouteSnap] Count=0` (off by default; `Audit`, `Enabled` and `Mode` of §4.2/§5 stay for P3+). Every hook counts and runs the game's code unchanged.

| Layer | Sites | Counts |
|---|---|---|
| Writer leaves (19 rows) | W1-W6 (12 sites, §2.2 / docs/83 §6), W4 `0x63CB90`, `0x8321F0`, `0x831BA0`, `0x82A0C0`, `0x635700`, `0x829D50`, R bit 7 `0x82B590` and `0x82A190`, footprint grid `0x636BF0` and `0x62D9F0`, high-cost maps `0x6733C0` and `0x670510` (§9.2), the five G-build call sites (§8.2), blend layer 0 reload `0xC62AC0` (reload pass only, §9.4) | per row and thread class (sim / route worker / other); on the sim also per source (none, IC, world event, object event, `Footprint_SetEnabled`); G builds per call site with a sequence number against world event 7 (I-94-18 live check) |
| IC slots (39, no code bytes) | the 16 writers of E8-E11 and E24, plus `DestroyPortalHandle`, `MarkRoomForUpdate`, discourage and private footprint add/remove, `OnExitBuildBuy`, `LotClusterTrees`, `DoorLockStateChanged`, the four E5 footprint/hidden ICs, `BuildRoutingData`, bulldoze, houseboat create/delete, `LotSetTerrainHeight`, `LotSetEntranceByTargetPoint`, and the four route ICs | calls, and sim leaf hits inside each IC's frame; the route ICs are the START points |
| World events | `World_FireEvent 0x78F2B0` entry (id = argument 2, read at `0x78F2B3` [verified]) | calls by id (0-94, 95+), off-sim calls; id 7 registers the object nodes |
| Object events | head node (priority `INT_MAX`) and tail node (`INT_MIN`) for 4, 6, 9, 0x0A, 0x0B, 0x0E, 0x18, 0x21 through `ObjectEvents_Register` | calls by id and thread class; writes between head and tail count as object-event caused |
| E4 | `Footprint_SetEnabled 0x947590` entry | calls by class; a source frame |
| START windows | sim entries of the four route ICs | distinct known dirty lots since the previous START (0..5, 6-10, >10), writes per START, STARTs with writes whose lot is unknown, set overflow |

**One owner per address (docs/68 rule 3):** W1-W6 are counted inside the `[SteerRO]` W stubs when that section is on, `0x63CB90` inside `[RouteGate]` site 3, `0x82B590`, `0x82A190`, `0x6733C0`, `0x670510` and the G-build call sites inside the `[ProbeValues]` stubs when that section is on (and `0x62E680`/`0x63CB90`/`0x80E5B0` when it owns them); otherwise `[RouteSnap]` installs its own pass-through stub with the same bytes. The owner's stub calls `SnEnter` first, before any probe swaps the return address.

**Attribution rule:** a sim-thread leaf hit takes the innermost open source frame (IC slot shim, `World_FireEvent`, `Footprint_SetEnabled`; return-address frames as in `values.cpp`), else "object event" while a head node ran and its tail node did not, else it is **unattributed** and its caller (the leaf's return address) goes into a 16-key table. Worker and other-thread hits are counted by class only.

**Lot per leaf:** only leaves that carry their lot (`0x82B590`, `0x82A190` lot pointer argument 1; `0x636BF0` argument 2; `0x635700`, `0x829D50`, `0x62D9F0` lot id arguments 1-2) mark a lot [inferred for the last four, I-94-33]; the others count as "unknown lot" writes in the START window. Resolving a footprint to its lot is P3 work.

**G1 as the report applies it** (`tools/harness/snap-counters-report.ts`, numbers are after - before over the 10-minute window): (1) `snUnattributed` = 0, else OPEN with the caller list to explain or add as a source; (2) writer-row hits (rows 0-16, all threads) ≤ 200/s; (3) known dirty lots per START ≤ 5 at p95 (printed with the share of STARTs that also had unknown-lot writes); (4) no writer-row hit on an "other" thread (the route worker inside its job's `+0x918` hold and the blend reload on main are the known exceptions, §9.5); (5) probe complete (`snReady` bits 0-2, 0 skipped sites, 39 slots, no frame overflow). PASS only when all five pass; any FAIL stops before P2/P3.

**Checks:** selftest `TestRouteSnap` (layout, attribution per source, unwound frames, object nodes on a fake list with the game's priority rule including a stopped chain, START windows and overflow, blend phase filter, G sequence, live entry detour, call site and IC slot on dummies, sharing through the `[SteerRO]`, `[RouteGate]` and `[ProbeValues]` stubs, shared rows carry the owner's bytes); `steerro-test` seeds 1 and 2 x 3000 pass and check all 32 sites and 39 slots on the image; `hook-sites --check` 0 missing; `snap-counters-report.ts --self-check`; `check-docs-code` ok.

**Run (counts only, daytime OK):** asi parked at `game-copy/ts3native.asi.snapp1` (sha256 `cd21cb12330041eef8f9f5b2d1c4aae8d641284e87906db999cce30aebc08dfc`); `node tools/harness/queue.ts tools/harness/queues/snap-p1.json` (jobs `bp-snap-p1`, `ip-snap-p1`: env-on settings, Spring saves, seed 12345, 10 min, `RouteSnap.Count=1`), then `node tools/harness/snap-counters-report.ts probe-out/queue/snap-p1-<date>-bp-snap-p1-native.json` and the same for IP.

**Cost [inferred]:** one pushad stub per hit (~50-100 ns) at the docs/94 §3.3 estimate of 20-60 writer calls/s plus W6 cache rebuilds, the event rates of docs/76 (0x0E is the high one: two extra cdecl calls per transform publish), and ~6 STARTs/s; well under 1 ms/s of sim time. The build/buy and portal repros of §4.5 (`bp-snap-events-bb`, `bp-snap-events-portal`) are not in this queue: they need new agent actions (memory: repro actions) and add only the E8-E13 slot counts.

## 13. Shadow compare record (P4, 2026-10-18)

> **Changes 2026-10-18:** new section. Format and report only; no native side yet, the game was not run.

**Where:** the P4 build (`[RouteSnap] Mode=1`) writes one JSON line per shadow compare at collect, all classes (not only M2/M3 as §4.3 first planned: G4 needs the M0 count and the times), to `probe-out/.../<tag>-shadow.jsonl`, next to the §4.3 counters. A line is written for every START the shadow path saw, refused or stale ones included. Version field `v` = 1; a field change bumps it and the report together. No counter slots: this is a log, not a `Ts3nCounters` block (the §4.3 counters get their own docs/registry.md row when P4 is built).

| Field | Content | Source |
|---|---|---|
| `v` | record version, 1 | |
| `plan` | plan id (per-run sequence of STARTs) | our START hook |
| `ic` | `Plan`, `Replan`, `PlanFromPoint`, `ReplanFromPosition` | the route IC slot (§10 START windows) |
| `world` | world tag (`BP`, `IP`, `SV`, ...) | harness job |
| `search` | `G` (game's code on the clone) or `R` (our search), §3.4 | build |
| `epoch`, `ver` | live routing epoch at `Route_PlanLocked` entry, version id the copy ran on | §3.2 |
| `start`, `goal` | first start record xyz, the game's chosen goal record xyz | job `+0x28` records |
| `tie` | goal indices of the job's tie set by the docs/99 §4.1 rule (equal priority, every distance within 0.05 m² of the best); `[]` or absent = no tie | job, before its `rng(n)` draw |
| `refused` | null, or the refusal reason (`option`, `kind`, `lot`, `epoch`, ...) = M4; `copy` is then null | our START hook |
| `stale` | true when a dirty mark for a lot on the path arrived between the cut and the game's plan = M5 | §4.3 |
| `gameUs`, `jobUs` | the game's plan time (sim thread, sync or A10 job) and our worker job time, µs | |
| `game`, `copy` | an answer each (below) | |

Answer: `mType` (result `+0x00`, docs/93 §2.1), `status` (first path `+0x94`), `startIdx` and `goalIdx` (`*job+0x38`, `*job+0x3C`, docs/93 §4.3), `paths` in route order, each with `type` (`PathType` hash, path `+0xB0`), `obj` (path object id `+0xB8/+0xBC`, hex string), `len` (path `+0x8C`, which CopyNodes computes in 3D, docs/99 §12), `o58` (path options `+0x58` id list, docs/93 §4.4, hex strings) and `nodes`: per 48-byte route node `[x, y, z, +0x20 segment length, +0x2C flags, type]`, where type is the O2 search node `+0x1C` the node came from (-1 when not known). Route cost = the sum of `len` (route `+0xA4`).

<!-- docs-code: ok -->
```json
{"v":1,"plan":1234,"ic":"Replan","world":"BP","search":"G","epoch":77,"ver":76,"start":[310.2,-100,1490.5],"goal":[312.4,4.1,1496.7],"tie":[],"refused":null,"stale":false,"gameUs":812,"jobUs":640,
 "game":{"mType":1,"status":2,"startIdx":0,"goalIdx":0,"paths":[{"type":"0xC6600B67","obj":"0x0","len":7.1,"o58":[],"nodes":[[310.2,-100,1490.5,0,0,0],[312.4,-100,1496.7,6.6,8,0]]}]},
 "copy":{ "...": "same shape" }}
```

**Classes as the report applies §4.3** (`tools/harness/shadow-compare-report.ts`, first match wins; epsilon = 1e-3, relative above 1):

| Order | Class | Rule |
|---|---|---|
| 1 | M4 | `refused` set or no copy answer |
| 2 | M5 | `stale` |
| 3 | M3 | `mType` or path status differs |
| 4 | M0 | both failed with the same code (failures compare status only, docs/93 §8) |
| 5 | M1 goal-tie | goal index differs and both indices are in `tie` (docs/108 §7: ties occur, any member is valid); nothing else is compared |
| 6 | M2 | start index differs; goal index differs outside the tie set; route cost differs; subpath signature (count, type, object id, order) differs; a path's `o58` set differs; last node xz differs |
| 7 | M1 | same result, cost, ends and subpaths, but a path's `len`, node count, or a node's xz, y, `+0x20`, flags or type differs (y and `+0x20` per docs/99 §12.5) |
| 8 | M0 | everything equal within epsilon |

The docs/93 §9 letters map onto these: `S` -> M3, `G`/`T` -> M2, `G-tie` -> M1 goal-tie, `H`/`N` -> M1, `L` -> M2 (route) or M1 (one path only), `stale` -> M5. Under R the docs/93 §9 "equivalent" tolerances (length max(0.25 m, 1%), Hausdorff 0.5 m) are looser than this exact compare; the report does not apply them yet (G is the planned path).

**G4 verdict per world** (§5): compares = M0 + M1 + M2 + M3 (fresh, both answers). PASS when compares ≥ 10,000, M3 = 0, M2 = 0, M4 < 5% of all records, and the summed `jobUs` over the compares ≤ the summed `gameUs`. FAIL on any of those, except M2 under R, which is OPEN (explain each class). A non-tie M1 under G is OPEN too: the clone runs the game's own code, so §4.4 K3 (G) expects M0 every case. The report also prints a per-IC class table and the first mismatches (M3, then M2, then M1) with their diff lines; exit code 1 when a world FAILs.

**Run:** `node tools/harness/shadow-compare-report.ts <bp-shadow.jsonl> <ip-shadow.jsonl> [--first 10]`; `--self-check` covers every class, the tie set, the epsilon, each gate rule and the report layout on synthetic records.

## 14. P3 build status: snapshot H world images and audit (0.26.0, counters v47)

Built 2026-10-18, offline only; not run in the game. Code: `native/ts3native/snap.cpp`, switch `[RouteSnap] Enabled=1 Mode=0` (default off; the section is shared with P1's `Count=`, and `Enabled=1` installs P1's sites too). No search reads the images (that is P4). No detour of its own: the change signals come from P1's stubs (`SnEnter` calls `SpNote`; `SnIcEnter` calls `SpIcNote` and, at a route START, `SpStart`). Counters v47 at `+0x20C0..0x2197` (54 fields, docs/registry.md), after v46's real end.

**Scope change after the P1 live run (BP, §10 report, G1 FAIL):** footprint state is hot (writer rows ~1,600/s: W6 polygon caches 26k/min, footprint removes and grid removes 20k/min, `UpdateObjectFootprintCore` 14k/min driven by object event `0x0E`, W1-W3 4-6k/min each; dirty lots per START p95 6-10), while R bit 7 changes 20-30 times a minute and G and blend not at all in play. So the world-level images below are built as designed, and **the per-lot footprint / quadtree image is a pluggable strategy with no live implementation**: only its interface and the audit/compare scaffolding are built.

**World images** (immutable, refcounted, shared between versions):

| Input | Image | Dirty when | Not imaged (why) |
|---|---|---|---|
| R | `world+0x54`: w, h, size, chunk offset table, record area (type and blocked bits included) | `0x82B590`, `0x82A190`, any G build | component vectors (built once by the flood at load) |
| Gcore | G header `+0..+0x1C`, cells, body table `+0x39C..+0x79C`, sizes `+0x7A0..+0x7AF`, the passability maps | G build | shoreline trees (G-build only; P4 adds them if the G search reads them) |
| Gtiles | the 10 high-cost maps in 64 x 64-cell tiles, one image per tile with every map | `0x6733C0`: vertex box of the polygon argument (arg 5) plus one 4 m cell, recorded per (owner, footprint) key (args 1-4) and replayed at `0x670510`; an unknown key or a full key map: every tile; G build: every tile (§9.2) | |
| bnm | `blockedNodeMap`, sorted (cell, count) pairs (node key `+0`, byte `+4`, next `+8`, as `0xD38B00` reads them) | `0x636BF0`, `0x62D9F0` | |
| grid | `P+0xDC` records (bounds, key, owner, flag, mask, lot id) sorted by lot id; only dirty lot ids are re-read | `0x636BF0` (lot pointer arg 2), `0x62D9F0` (lot id args 1-2); world events `0x0D`-`0x10`: whole grid | polygon set pointer `+0x08` |
| blend | world-builder layer 0 as decoded bytes (layer = `[[WM+0x54]+0x0C]+0x2C`[0]: block array `+0`, count `+4`; map width `+8`, height `+0xC`, blocks per row `+0x10`; a block value up to `0xFF` is uniform, else it points at 256 bytes, as `0xC21AE0` reads it) | blend reload job pass 4 (`0xC62AC0`, main thread: value copy, §9.4) | |
| tune | `W+0x8C/+0x90`, `W+0x18+0x24..+0x63` | world epoch only | |

**Per-lot footprints and quadtrees: where the strategy plugs in.** `struct SpLotStrategy` in `snap.cpp` (the design agent's delta log or per-plan copy implements it; the result is documented in this section):

| Hook | When | Contract |
|---|---|---|
| `note(site, slot)` | every hit of a lot leaf (W1-W6, `0x8321F0`, `0x831BA0`, `0x82A0C0`, `0x635700`, `0x829D50`), any thread, under the snapshot's dirty lock, from `SpNote` | `site` = P1's `kSn` index, `slot` = the stub's return-address slot (`slot[-2]` = ecx, `slot[1..]` = arguments) |
| `begin(v, old, world, d, lots, n)` | at the cut (sim thread, `+0x918` held), from `SpBuildVersion` | give version `v` the images it carries for the lot set (`lots == NULL`: every lot; P4 passes the request's lots); `d` holds the cut's dirty flags (portal ICs and lot events set "every lot") |
| `image(v, key)` | from the audit | the carried image of one lot in the canonical `SpBuildLot` format, or NULL when not carried |

`v->lots` / `v->nLots` (sorted by key) hold what `begin` built; `SpVerRel` releases them. The audit compares every carried image with a fresh `SpBuildLot` of the live lot, and a carried lot that left the table counts as a mismatch. The canonical lot image: key, lot graph pointer, level base `+0x40`, built byte `+0x8C`, both transforms `+0xA0..+0x11F`, portal pointers `+0x44`, add/remove list sizes, and per level quadtree its pointer, `+0x44` and every leaf entry (leaf node, FootprintMapEntry, mask, footprint, footprint id) from the root `Q+0x24`. It leaves out lazy state and search outputs: room records, polygon caches, the Q pin counter `+0x48` and deferred flag `+0x4C`, and lock byte `+0x8F` (the planner clears it, §2.2 E11). Live default: `none` (no lot images, no lot audits). A reference strategy "copy the whole lot when marked" (`kSpLotCopyRef`) exists for the offline tests only. It exercises the interface, the marks (Q from W1/W2 ecx, lot graph from W4 arg 1, lot id from W3 and the remove leaves) and the audit. It is not a design candidate.

**Cut and versions.** At a route START (P1's IC entry, sim thread), at most every `CutMs` (250), never while an async job runs or is queued (`AsyncBusy`: P3 has no consumer, so it never adds a wait), holding `+0x918` through the game's `Lock_Acquire 0x4E16F0` / `Lock_Release 0x4E17B0` (so `[RouteGate]` and the async bookkeeping see the hold). World events `5`, `7`, `9`, `0x0A` or a new routing world move the epoch: full build (the load's G build precedes event 7, §9.1). Otherwise only the dirty images are rebuilt and the rest are shared. A fault while copying keeps the old image (`spFaults`). The new version replaces the current one; a job (P4) holds one with `SpVerRef` / `SpVerRel`. Above `CapMB` (64) the build switches itself off. P3 does not force anything at the cut: first use of the start/goal lots (§9.3), `ApplyPendingUpdates` (counted, `spPendingAtCut`) and deferred quadtree flushes (counted, `spDeferredAtCut`) are left to P4.

**Audit (Mode=0).** Every `AuditEvery` cuts (20; the queue uses 4), under the same hold, every image is rebuilt from live memory and compared with the version (invariant S): `spAudits[input]`, `spMis[input]`. The first `LogMismatch` (32) differences are logged as `snap audit MISMATCH <input> key ...: first difference at +0x.. (image XX, live YY), object <live address>`. A mismatch on an image that was not dirty at its cut is a missed change signal (S1). Report: `node tools/harness/snap-audit-report.ts <native.json> --log <ts3native.log>`. It gives G3 for one world: build on, every world input audited, at least 5,000 image audits, 0 mismatches, cut cost at most 2 ms/s, memory at most 64 MB. Lot audits count only once a strategy is plugged in. `--self-check` tests the report itself.

**Door mirror contract (native side; managed side docs/105 §10.5).** Channel: `Route.GetOption2` with RouteOption bits 63 and 58 set and a code in bits 48-55 (the native hook sees `optHi = 0x84000000 | code << 16`), a 32-bit value in the low half (`optLo`); the route handle is ignored (0 is fine); answer 1 = accepted, 0 = protocol error. Sim thread only. Codes:

| Code | Value |
|---|---|
| `1` / `2` | lot id low / high (high opens the lot and clears its records) |
| `3` / `4` | door object id (portal owner id) low / high (high starts a record) |
| `5` | `DoorRecord.Kind` bits (Door 1, IBarnDoor 2, GateDouble 4, IElectronicGate 8, CanLargeAnimalUse 16, DoorSingleGender 32) |
| `6` | lock type (`tLock` 0-6) |
| `7` / `8` | lock owner SimDescription id low / high |
| `9` / `10` | lock owner household id low / high |
| `11` | one-way room |
| `12` / `13` | room A / room B |
| `14` / `15` | one owner-list id low / high (appended to the record) |
| `16` | managed epoch (`GetLotDoors`' `out epoch`) |
| `17` | end; value = record count (a different count leaves the lot invalid) |
| `18` / `19` | invalidate one lot (low / high) |
| `20` | invalidate all |
| `21` / `22` | query (low / high): answer 1 when the native table of that lot is valid in the current native epoch |

Adapter for ts3fixes (not built; ~30-60 min on the managed side): at a route START, for each lot it mirrors, query `21`/`22`. On 0 it calls `DoorMirror.GetLotDoors(lot, out epoch)`; when the answer is not null it sends `1`, `2`, then per record `3`-`16`, then `17`. A null answer sends nothing, so the lot stays invalid. The native side invalidates at the world epoch and at the build/buy exit IC; ts3fixes keeps its own `Invalidate` for `ImportContent`. P4's native reader `SpDoorFind(lot, owner id)` answers only for a valid lot of the current epoch. An owner id with no record is unknown and takes the guard path, never Anybody (I-105-32).

**Checks [offline]:**

- `build.cmd` selftest `TestSnapImages`: K1 on 3 seeds x 300 writes with a C rasteriser (210 cuts; audit 0 mismatches and incremental == full rebuild at every cut; unsignalled writes are found), K2, K5, strategy `none` (no lot images, world audit only), the tile rule, world events, START gating and the door channel through the GetOption hook.
- `steerro-test` section SNAP, seeds 1 and 2 x 3000 writes, high-cost stamps and removes through the game's own `WaterGrid_MarkB 0x670750`: 714 and 718 cuts, 0 mismatches, incremental == full, unsignalled writes found, 9,281 and 9,564 tiles rebuilt. The other steerro-test sections pass.
- `node tools/hook-sites.ts --check`: 0 missing, no new site.
- `snap-audit-report.ts --self-check`, `queue.ts tools/harness/queues/snap-p3.json --dry-run`, `node tools/check-docs-code.ts`.

The fake world's writers are stand-ins with the game's layouts (only the rasteriser is game code); the live audit checks the game's footprint writers.

**Run (audit only, no timing claim, so daytime is fine):** asi parked at `game-copy/ts3native.asi.snapp3` (sha256 `6c8a8971f20174cb90f347a4ed663585d08d006ec82df0ec628b0de2355bc365`). Command: `node tools/harness/queue.ts tools/harness/queues/snap-p3.json` (jobs `bp-snap-p3`, `ip-snap-p3`: env-on settings, Spring saves, seed 12345, 10 min, `RouteSnap.Enabled=1 Mode=0 AuditEvery=4`). Then `node tools/harness/snap-audit-report.ts probe-out/queue/snap-p3-<date>-<job>-native.json --log <that job's ts3native.log>`.

**Cost [inferred, I-94-37]:**

- A cut that rebuilds nothing walks the lot table once (deferred-flush count) and copies pointers: tens of µs.
- Grid and bnm are rebuilt at most once per cut while footprints churn: grid removes run at ~330/s live, but one rebuild per cut, ~4 cuts/s.
- A full build (epoch) copies about 8-10 MB: R ~1 MB, G cells and maps ~4 MB, blend 4 MB at 2,048 m.
- An audit rebuilds every world image, several ms. At `AuditEvery=4` that is about one audit per second, so the audit run is not a performance run. The audit's fresh copies count in `spKBMax` while they live.

**Left for P4:**

- The per-lot strategy (design agent) plugged into `SpLotStrategy`.
- The cut moves into the async START handshake with the request's lot set, and the START forces first use, `ApplyPendingUpdates` and the deferred flushes.
- The shoreline trees, if the G search reads them.
- The ts3fixes door adapter above.
- The search on the copy, and K3/K4.

Effort: this build took about 3 h of session time. Left in P3: the two audit jobs (2 x 10 min) and their report.
