# 84. The three async wait sites: discourage footprints, the locomotion obstacle query, `LotTable_Contains`

Written 2026-10-17. Static only, continues docs/60 §2, docs/80, docs/81, docs/82 and docs/83; the game was not run. Tools: Ghidra headless decompiles on a private copy of the docs/83 project (`game-copy/ghidra-w3`, copied from `ghidra-gf`, read-only runs) and capstone 5 on `game-copy/bin/TS3W.exe` (Steam 1.67): a raw `E8`/`E9` caller index checked against instruction starts, a 5-hop forward closure over direct calls (flags: `Lock_Acquire 0x4E16F0` with its `ecx` source, `lock` writes, absolute writes, `ObjectService_FindById`, `Object_GetComponent`, managed entries `0xD75FA0`/`0xEA1400` and the Mono block, `RemoteCall_Dispatch 0x7D98C0`, `World_FireEvent 0x78F2B0`), a register-indirect vtable-slot call scan, and a non-stack write scan. Scratch scripts stay in the session scratchpad. `native/` and `probe-out/` were read, not changed. Script side: `game-copy/decompiled` (grep).

Tags as in AGENTS.md: **[verified]** = read in the disassembly, decompile or log (address given); **[inferred]** = reasoning, to confirm with the §6 probes.

## 1. Summary

Input: probe P0 (0.11.4, `bp-p0-async`, queue on, seeded, 10 min, 10,996 jobs): the sim thread waited 44.4 s = **73.9 ms/s** during jobs [verified, `h6-m1-2026-10-17-bp-p0-async-native.json` `blockKey/N/Us`]. Each wait lasts 8-12 ms, longer than the 6.1 ms average job (`asyncUs` / jobs), so a waiter often sits through more than one queued job [inferred].

| Site (P0 key) | Waits | ms/s | Share | Verdict | Design |
|---|---|---|---|---|---|
| Discourage remove `0x834890` + add `0x8343B9` | 640 + 707 | 11.8 + 9.6 | 28.8% | **feasible with extra moves** (not on the worker) | §2.4: defer the two calls on the sim thread, apply them in order when no job runs |
| Locomotion obstacle query `0x85FE10` | 780 | 16.3 | 22.1% | **feasible with extra moves** | §3.4: read-only clone of the whole `Locomotion_ObstacleCheck 0x85FD10` (two point queries plus the docs/83 `EditPath` clone) under QL shared |
| Avoidance `0x846D21` / `0x85B50C` | 155 / 10 | 3.0 / 0.2 | 4.3% | not now | §3.5: needs a clone of `RouteFollow_A` (polygon tests with cache rebuild, refcounts) |
| Gate 12 `LotTable_Contains 0x628A90` (`0x100000C`) | 734 | 10.9 | 14.8% | **not feasible alone**; feasible per caller family | §4: a lock-free `Contains` only moves the wait to gate 0 (81 of 82 callers call `GetOrInsert` next); relief comes from read-only detours of the outer caller; probe P1 must name the caller first |

The three gains are upper bounds and do not add: every wait ends when the running job(s) end, so removing one waiter lets the sim reach the next routing touch of the same iteration, which may then wait [inferred]. Judge each step by total sim wait and iterations/s (docs/TESTING.md), not by the share it removes.

## 2. Discourage footprints

### 2.1 What runs under `+0x918`

`IC_RouteManager_RemoveDiscourageFootprint 0x754580` and `IC_RouteManager_AddDiscourageFootprint 0x75DB50` look the object up by its 64-bit id (`ObjectService_FindById`, sim-only map), take an atomic reference (`lock` add on `[obj+4]`), call the internal function on the routing world and drop the reference (atomic, delete at zero). The Add IC first converts the script float array to a vector of 16-byte points through script host slot `+0x78` and frees it after the call [verified decompiles]. The internal functions are `thiscall(world)`: `RoutingWorld_RemoveDiscourageFootprint 0x834860 (obj)`, `ret 4`; `RoutingWorld_AddDiscourageFootprint 0x834370 (obj, points, highImpassable, allowPlacementInWorld, placementFootprint)`, `ret 0x14` [verified]. Each has one caller, its IC (`0x7545CC`, `0x75DC82`) [verified, docs/60].

**Remove `0x834860`** [verified disassembly `0x834860..0x8349B3`]. Returns 0 without the lock when world `+0x974` is 0 or obj is NULL (`0x834868..0x834878`). Then: `+0x918` (`0x83488B`); footprint component `C` = `Object_GetComponent(g_CompBit_Footprint 0x11E8FA8)`, return 0 if none; `Locomotion_Notify 0x947590 (C, 1, 0)`: writes bit 0 of `C+0x40` and, if it changed, calls `RoutingWorld_UpdateSimFootprint 0x833560` (`+0x918` again, recursive); transform component read; `0x947A90 (C, NULL)`: swaps the component's polygon pointer `C+0x2C` (AddRef/Release through its slots 0/+4) and rebuilds the array `C+0x48` from the list `0x9342D0` (resize `0xAEF830`). Then the lock-key map at world `+0x8B8` (buckets `+0x8BC`, count `+0x8C0`, size `+0x8C4`, keyed by the object id at `obj+8/+0xC`): on a hit it erases the node (`0x82CED0`, frees it); on a miss it calls `0x635700 (lot, id)` (`ecx` = planner P `[world+0x95C]`), which finds the object's footprints per quadtree level (`0x6649C0`), removes them (`0x635440`, `LotQuadTree` remove `0x6675B0`: deferred-flag or flush) and marks the lot (`0x62D9F0`), then clears world `+0x994`. Last, `P+0x10D` is set to 1 around `RoutingWorld_UpdateObjectFootprintCore 0x8321F0 (obj, 1, lot, 1, 0)` and restored (`0x624620`), `+0x918` released, return 1.

**Add `0x834370`** [verified decompile]. Returns 0 without the lock when `+0x974` is 0, obj is NULL or fewer than 3 points. Under `+0x918`: footprint and transform components (return 0 if no footprint component); the object's lot and level from its position (`0xB03750`: `World_LotLookup` or `0x789040`, level via `0xADD740`); active-lot test `0xC88FD0`; `0xC62D40` (`WorldManager_FindLotById` plus lot vtable `+0x40`); lot-membership component (`0x749660` = `Object_GetComponent(0x11ECF08)`) and **`0xC8ADD0`**, which, when the object's stored lot `comp+8/+0xC` differs from the lot just found, stores the new lot, calls `0xC89AB0` and fires **`World_FireEvent(0x11)`** through `0xC8A290` (object lot changed; a managed callback) [verified `0xC8A346`]; `Locomotion_Notify (C, 1, 0)`; the points are moved into object space with the inverse object transform (`0x958EE0`, `0x829600`); a polygon object `"Routing/DiscourageFootprint"` (`0x82A5C0`) is appended as a 0x40-byte record to the component's list (`0x9342D0`, grow `0x82F7F0`), set with `0x947A90`; then `UpdateObjectFootprintCore (obj, 1, lot, 1, flag)` under the same `P+0x10D` bracket; release.

**`UpdateObjectFootprintCore 0x8321F0`** (both paths, hop 1) [verified decompile]: takes `+0x918` (recursive); reads the lot, footprint, transform and steering components (`0x953690`), the level offsets (`0x948090`); per level allocates a `"Routing/ObjectFootprint"` (`0x80C780`) and inserts it (`LotRouting` insert `0x6376D0` -> `LotQuadTree_Insert 0x666C50`) or parks it in the lock-key map (`0x82DC70`); then for the component's polygon list builds a `"Routing/PrivateFootprint"` (class `0xFEBBC0`), removes the old one (`0x635700`), sets its polygons (`Footprint_SetLevelPolygons 0x80F6A0`) and inserts it.

**Locks, in order** [verified sites, 5 hops]: `+0x918` first; inside it `+0x918` again (`0x832253`, `0x83358E`, `RoutingWorld_UpdateLotLocked 0x82C157`, `RemoveFootprintLocked 0x82A0F1`), then leaves only: entry pool `0x11CEFA8` (`0x61ED8B`), `0x11D8F90` (`0x807455`), footprint registry `0x11D9068` (`0x80EDDC`), `wm+0x228` (`WorldManager_RebuildLotIndex`, hop 4), allocator. Nothing takes `+0x918` while holding a leaf. **Managed / remote / event:** Add reaches `World_FireEvent(0x11)` at hop 2 (above); Remove reaches none within 5 hops [verified, direct calls; footprint and component vtable calls not all resolved]. `0xD726F0` inside `LotQuadTree_Insert` is a plain chained-hash find that only lives in the Mono address range, not a managed call [verified decompile]. No `0x7D98C0`, `0xD75FA0`, `0xEA1400` [verified]. Closure size: Remove 298, Add 377 functions at 5 hops, still open at hop 5 (§2.6).

### 2.2 What script gets back

Both C# wrappers return the native `bool` (`ScriptCore.RouteManager`, `Sims3.SimIFace.Route.AddDiscourageFootprint`/`RemoveDiscourageFootprint`) [verified]. Every gameplay caller ignores it: `DynamicSimFootprint.Enabled` (the Sim's own footprint, toggled through `SimRoutingComponent.Enable/Disable/ForceUpdateDynamicFootprint`, 122 call sites: postures, route interrupt actions, reset, dispose), `Sprinkler`, `LotManager`, `PlatformPortalComponent`, `PetSurfaceComponent`, `SittableComponent`, `PetGuardSitutation`, `DynamicRegionBase` [verified grep]. Only two debug interactions in `GameObject` (`DEBUG_*DiscourageRegion`) return it as their `Run()` result [verified]. The native side writes nothing back to script except the event `0x11` above. So a deferred call can return the value the original returns before its lock (0 for the early outs) and 1 otherwise; only the debug interactions could see a 1 where the original says 0 (no footprint component).

### 2.3 Running the calls on the routing worker (co-location): not as they are

The worker could hold `+0x918` and run queued calls between jobs, but the calls are not routing-only [verified §2.1]: (1) Add can fire the managed event `0x11` (the worker must not run managed code; a proxy brings it back to the sim and costs a tick per call, docs/60 §2.1); (2) both read the object model while the sim mutates it: object transform (a walking Sim moves every tick: torn matrix, footprint in the wrong place), components, the lot index; (3) both write the Sim's footprint component: `C+0x40` bit 0 is a plain byte read-modify-write that the sim also does every tick from `Animation_UpdateActors -> Locomotion_Notify` (docs/82 §8), and `0x947A90` reallocates `C+0x48`; (4) `Locomotion_Notify` reaches `UpdateSimFootprint`. Making the worker variant safe means splitting each call into a sim half (object model, component, event) and a routing half and re-implementing `UpdateObjectFootprintCore` on snapshots. **Not feasible at this size**; the deferred variant below gets the same wait removal.

### 2.4 Design D: defer on the sim thread, apply in order when no job runs

Detours **D1** `0x834370` and **D2** `0x834860`, sim thread only. **Defer** when all hold: a job runs (`g_async.state == A_RUNNING`); this thread does not own `+0x918` and is not serving the job (`tid == g_async.owner && g_inInvoke` means borrow: call the original); the queue has room. Else, if the queue is not empty, take `+0x918` (waits as today), drain, then call the original; if empty, call the original.

Defer steps: (1) the original's lock-free early outs, same result (`+0x974`, obj, Add: count < 3 returns 0); (2) record `{kind, object id = obj+8/+0xC, Add: copy of the n x 16-byte points and the three flags}` in a FIFO (cap 256); (3) return 1. No reference is kept: the id is resolved again when applied.

**Apply (drain)** on the sim thread, outermost owner of `+0x918` with no job running (uncontended acquire, never a wait). For each record in order: `ObjectService_FindById(id)` (sim-only map, sim thread); not found means the object was destroyed: drop the record (destroy removed its routing footprints [inferred], and an Add for a dead object must not create one). Else atomic AddRef as the IC does, call the original internal function with the world, the object and, for Add, a vector `{copy, copy + 16n, copy + 16n}` (it reads only begin and end [verified]), atomic Release. Records added while draining (an event handler calling the IC) go to the tail: the drain runs until empty, so order is kept.

**Drain points.** Add may fire a managed event, so Add records drain only where the sim is already inside a script IC: `GetOptionHook` (READY poll and START, `ts3native.cpp` ~1281; also the moment a new job is queued, so a plan asked after an Add is queued after it is applied, when no job is running), D1/D2 themselves, the destroy stub `0x939420`, and the coarse gates `0x835110`/`0x835240` (build/rebuild ICs). Remove records also drain at any outermost sim `+0x918` acquire when no job runs (`LockAcquireHook`, `RgEnter`). FIFO: a pending Add stops later records from draining at non-IC points.

**Ordering and visibility** [inferred unless marked]:
- Same object, add then remove (or `ForceUpdateDynamicFootprint`: remove then add): FIFO applies them in script order. No coalescing.
- A job already running when the call came: it planned without the change in today's code too (the call waited for it). A job started between defer and apply plans on the world one job earlier. Option **G** (`[Discourage] Gate=1`, for A/B): the worker does not start a job while records are pending; the sim drains at its next `GetOptionHook` poll. G keeps today's order exactly but idles the worker up to one poll interval per drain, so default off.
- Sim-thread reads during the gap (steering, `IsPointObstructedBySim`, the §3 read-only queries) see the world without the change, i.e. one tick older. Script cannot read the routing state of the footprint directly; its own flag (`DynamicSimFootprint.mbEnabled`) is managed state and changes at once [verified].
- The Sim's own replan right after a toggle (`ObstacleEncounteredRouteInterruptAction` enables, then `Replan`) [verified C#]: the planner excludes the planned Sim's own footprints by id [inferred, docs/83 §5 exclude path; tripwire T-D4].
- `Locomotion_Notify (C, 1, 0)` runs later than today: if the per-tick call from `Animation_UpdateActors` sets the bit first, the deferred call returns early; if it sets the opposite value first, the deferred call flips it and the next tick's call flips it back (it compares with the stored bit every tick [verified `0x947590`]). One-tick transient.
- Overflow, save, world teardown: wait, drain, then the original (no record may be applied after a later call).

**What the drain touches:** exactly the originals, on the thread that runs them today, holding `+0x918` with no job running, i.e. today's preconditions. The worker touches nothing new.

### 2.5 Hooks, counters, gain, risks

| Hook | Bytes (stolen length, read from the exe) | Convention |
|---|---|---|
| D1 `RoutingWorld_AddDiscourageFootprint 0x834370` | `55 8B EC 83 E4 F0` (6) | thiscall, `ret 0x14` |
| D2 `RoutingWorld_RemoveDiscourageFootprint 0x834860` | `83 EC 14 53 55` (5) | thiscall, `ret 4` |

Neither has a ts3native detour today and docs/68 does not list them [verified grep]; run `tools/hook-sites.ts --check` before building. Drain calls go into existing hooks (`GetOptionHook`, `LockAcquireHook`, `RgEnter`, the destroy and coarse gate stubs).

Counters: `vfDiscDeferred[add/remove]`, `vfDiscApplied`, `vfDiscDropped` (object gone), `vfDiscPendingMax`, `vfDiscAgeUs` (defer to apply, max and sum), `vfDiscJobsWhilePending` (jobs started with records pending), `vfDiscOverflowWait`, `vfDiscNested` (records added during a drain). Tripwires: **T-D1** `vfDiscDrainInJob` (a drain while a job runs or without `+0x918`) = 0; **T-D2** `vfDiscOrder` (per-object sequence numbers applied out of order) = 0; **T-D3** `vfDiscEv11` (event `0x11` fired during a drain at a non-IC point) = 0; **T-D4** `vfDiscSelfPlan` (a job started for an object with a pending record of its own) for the ordering note above. Shadow check: none possible for a deferral (the effect is the routing world later); verify instead with the routing debug dump or a probe that, after each drain, compares the object's quadtree footprints with a sync run of the same seed. Repro per AGENTS: an agent trigger that makes several Sims stand and walk (route interrupt actions, posture changes) during a burst of plans, plus a `repros.json` entry.

**Gain:** up to **21.4 ms/s** (28.8%) of sim wait [inferred upper bound]. **Risks:** a job planning one step earlier (G removes it); the Add event moved to a later IC point; records for objects whose id is reused (64-bit ids are not reused [inferred]); unresolved vtable calls in the originals (they run as today, so this adds no new risk).

### 2.6 Closure

The new code (precheck, record copy, id lookup, drain loop) is ours and calls only `ObjectService_FindById` and the originals. The originals do not close at 5 hops (Remove 298, Add 377 functions, frontier open at hop 5) [verified], but they run on the same thread, under the same lock and with no job running, exactly as today, so **no 6-hop pass is needed**. The one property that matters, managed reach, is found at hop 2 (event `0x11`) and handled by the drain points.

## 3. Steering: `RoutingWorld_ObstacleQuery 0x82EDB0`

### 3.1 What it does, and what it reads beyond `0x82F0B0`

`thiscall(world)(point, radius, outVec, collectMode, optionWord)`, `ret 0x14` [verified]. Same shape as `0x82F0B0` (docs/83 §2): `+0x918`; release and empty `outVec`; `World_LotLookup` on the point (no lot: release, return 0); a stack context `ctx` with `ctx+0x54` = lot, `ctx+0x40` = pointer to an option record whose first word is `optionWord` and whose words 2-3 (an id) are 0, `ctx+0x50` = 0, a `"Routing/PortalCheckCache"` hash and a footprint set; then `LotRouting_FootprintsNearPoint 0x631F10` (`Contains` gate 13, `0x62FB10`, transform `0x62ED40`, then `QueryPoint 0x667480`: flush if `Q+0x48 < 1`, `Q+0x48` plain +1/-1, walk `0x663E20` with visitor `0x662DD0` (mode 1, class filter) or `0x662DB0` (mode 0, collect all), passing `ctx`); copy into `outVec` sorted, with the same refcount pattern as `0x82F0B0`; free; release [verified decompiles].

Differences from the `0x82F0B0` read set [verified unless marked]:
- **Point walk `0x663E20`** instead of the segment walk: its helpers (`0x669BE0`, `0x669C30`, `0x669C20`, `0x669CB0`, `QuadTreeCellPos_B 0x66A040`, circle-cell test `0x66A8E0`) read `Q+0x24/+0x38/+0x44` and cell data and write only the iterator array on the walk's stack.
- **Non-NULL context in the visitor** (`0x669CD0 -> 0x669230/0x669850/0x669B90`). The option-object branches read `[record+0x28]` (`0x8294E0`), which is the frame word that `0x82EDB0` sets to 0, so the routing-options tests (`RoutingOptions_Test 0x81C880`, the id list `0x81C970`) are skipped; `ctx+0x50 = 0` skips the type `0x13/0x18` and `0x1E` branches. What remains: slot `+0x60` with `optionWord` (true stub `0x9C1B00` in all 9 classes), slot `+0x84` -> `+0x7C` (`0x620CC0` -> `0x806FE0`: id `+0x14/+0x18`) compared with the record's zero id, and slot `+8` with the record: `0x80F840` (reads `+0x40/+0x44`, `+0x34`), `0x807090` (classes `0xFEBA98`, `0xFEBE38`, `0xFEB5F8`, `0xFEB720`, and via `0x807B70` `0xFEBD10`: if `[fp+0x20]` is set, the emptiness of two id vectors of that object, `0x946E70`/`0x946E90`, then byte `+0x34`), `0x80C300` (`+0x41` flags, `+0x34`), `0x8066C0` (id), `0x6119F0` (0).
- **New field `fp+0x20`**: a reference-counted lock-key object set through slot `+0x8C 0x807110`. Of the 61 register-indirect `+0x8C` call sites in the exe, the ones in routing code are `RouteManager_FootprintLockKeyApply 0x82B2B0` (from the lock-key ICs), locomotion code (`0x81F550` from `0x8469F0`, `0x849810`, `0x84AF20`, `0x852700`, `0x9566C0`) and `0x80C8C0` (no direct caller, a vtable slot itself); none in the planner (`0x64xxxx`-`0x65xxxx`) [verified scan; receiver class and thread inferred]. So the sim RO reader is on the writer's own thread.
- No polygon cache, no object id hash, no lock, no managed or event call in the query (docs/81 §3, docs/82 §4).

### 3.2 What the locomotion caller does with it (the reason to clone the whole caller)

`Locomotion_ObstacleCheck 0x85FD10` (`thiscall(agent)`, 5 args, `ret 0x14`, end `0x85FF29`) [verified]: for the first path node with flag `node+0x30`, it converts the node (`0x85AE60`) and calls `0x82EDB0` twice with identical arguments (`0x85FE0B`, return `0x85FE10`; `0x85FE7C`), mode 0 and option word `agent+0xB8`, into the same stack vector (the second call empties and refills it); then for every flagged node it calls `RouteFollow_EditPath 0x85F5A0` (`0x85FED7`) with that vector as `exclude`; then frees the vector (`0xAAC090`). `EditPath` uses `exclude` only by object id (docs/83 §5). P0 shows the wait at the first call only; the second call and `EditPath`'s `0x82F0B0` find the lock free because the first wait ran to the end of the job [inferred from P0: no `0x85FE81` or `0x85FEDC`/`0x85F6CB` key]. **A read-only first call alone would move the wait to the second call or to `EditPath`.** The design must cover all three.

### 3.3 Does the docs/83 writer set cover the point walk?

Yes for every structure the point query shares with the segment query (lot table W5, lot entry W4/W5, Q W2/W3, nodes and entries W1/W2, footprint lifetime through `FootprintMapEntry`). The extra reads of §3.1 are written at construction (`+0x40/+0x44`, `+0x41`, `+0x34`; `Footprint_BaseCtor 0x807A20` zeroes `+0x20`) or by sim-thread code (`fp+0x20` and its vectors) [verified stores; thread inferred], so no W7 is needed; tripwire T-S7 checks it. `Q+0x48/+0x4C` stay read-only (fallback rule). The job's own `0x82EDB0` calls (`0x655AF6`) write `Q+0x48` and refcounts, as in docs/83 §4: stale-only for our reads.

### 3.4 Design S: read-only `Locomotion_ObstacleCheck`

**Detour S2** `0x85FD10`, bytes `55 8B EC 83 E4 F0` (6, no relative operand), thiscall, `ret 0x14`. RO path when all hold (as docs/83 §6): sim thread, job running, not the `+0x918` owner, not serving the job, lot index clean (`[[world+0x964]+0x1CC] == 0`), `TryAcquireSRWLockShared(QL)`. Hold QL for the whole clone (µs), release it before returning. Any fallback condition releases QL and runs the trampoline (today's behaviour, waits).

Clone steps:
1. Find the first flagged node as the original; `0x85AE60` on it (already concurrent with jobs today).
2. **RO point query** (shared with §4): lot by `World_LotLookup`; `Contains` and find without the gates (docs/83 step 3: `0xC88FD0` reject, `LotTable_Find 0x627E00`, end-bucket and key check, entry = `node+0x10`); `Q = entry+0x74[level - entry+0x40]` bounds-checked; lot coordinates with the `0x62ED40` formula; fallback if `Q+0x4C != 0 && Q+0x48 < 1`; walk `0x663E20` (`ecx = Q`; args `ctx, x, y, radius, RoVisitPt, &list`) with our `RoVisitPt`: the §3.1 visitor for this context (record = `{optionWord, 0, 0, 0}`, record `+0x28 = 0`, `ctx+0x50 = 0`), modes 0 and 1, the leaf, masked and child branches of `0x669CD0` on the docs/83 node layout, calling the original slots `+0x60`, `+0x28`, `+8` (with the record), `+0xC`, `+0x84`; raw pointers into a fixed array (cap 512), no `+0x90/+0x94`, no set, no local-list refcounts.
3. `exclude` = ids (`+0x7C`) of the result. One query stands for both original calls (identical inputs).
4. For each flagged node: the docs/83 RO `EditPath` clone (its steps 1-9 without its own detour S1 and without QL handling) with the id `exclude` list, appending to the caller's ids vector (`0x572400`).
5. Release QL. Nothing to free (the original's vector never existed).

Worker side: docs/83 W1-W6 unchanged (12 detours plus the `0x63CB90` gate stub). S2 replaces docs/83's S1 for this caller (`EditPath`'s only other caller is the plan tail `0x85FF30`, which runs on the worker) [verified callers]; S1 is not needed.

Shadow mode (`[RoSteer] Shadow=1`, sim, no job): call the trampoline, then the clone under QL with a private ids vector; compare the appended id sequences; second level: call `0x82EDB0` and compare its element ids with the RO list. Counters: `vfRoLocoTaken`, `vfRoLocoFb[reason]` (try failed, dirty index, no lot, deferred flag, invalid cache, overflow), `vfRoLocoUs`, `vfRoLocoShadowMismatch` (= 0), `vfRoLocoShadowOrder`; docs/83 T1-T4 extended to `0x667480` and `0x82EDB0` (T1); **T-S7** worker entries to `0x807110` and to the lock-key ICs during a job = 0 (`0x807110` bytes `8B 41 20 8B 54 24 04`, 7, `ret 4`, for a counting stub only).

**Gain:** up to **16.3 ms/s** (22.1%) [inferred upper bound]. **Risks:** the docs/83 risks (worker writer coverage, cache validity, id order); the lot grid read race (existing); `fp+0x20` writer thread (T-S7); answers reflect the world in the middle of the job (as docs/81: only the job's own in-flight writes differ).

**Closure:** the point part closes at **hop 2** (35 functions: walk helpers, the 9 classes' slots `+8/+0xC/+0x28/+0x60/+0x7C/+0x84`, `0x946E70/0x946E90`, `0x8294E0`, `0x81C880`, `0x81C970`, `0x81CEF0 -> 0x81CCD0 -> 0x626AA0`, `0x627E00`, `0xC88FD0`); no lock, `lock` write, absolute write, managed, remote or event call; its only non-stack writes are the walk's stack iterators and `0x627E00`'s out parameter [verified scans; folded one-instruction stubs read by hand]. The `EditPath` part closes at hop 4 (docs/83 §8). **No 6-hop pass needed.**

### 3.5 `RouteFollow_A` and `RouteFollow_B` (4.3%)

`RouteFollow_A 0x846B70` calls `0x82EDB0` in mode 1 with the Sim's posture flags, then per footprint: plain `+1`, type, ignore list `0x85AAA0`, the route context's id lists (`0x81C970`/`0x81C930`), lot transform `0x62EF30` (gate 0), and point-in-polygon through slot `+0xB8` (may rebuild the level cache `0x80E5B0`), `-1`; after that a Sim scan through the object model [verified decompile]. A clone needs the docs/83 cache precheck and a copy of the Sim scan's inputs; worth it only if, after D and S, P0 shows `0x846D21` near the top. Note an existing race: after `0x82EDB0` releases the lock, these polygon tests already run unlocked, and in queue mode the next job can start in between [inferred].

## 4. `LotTable_Contains 0x628A90` (gate 13 in docs/60 numbering, `kRgSites[12]`)

### 4.1 Is a lock-free hit path safe?

`Contains` [verified `0x628A90..0x628AFF`]: rejects key 0, `-1` and the active lot (`0xC88FD0` -> `[[0x11ECBC4]+0xB0]+0x48/+0x4C`), runs `LotTable_Find 0x627E00` on `P+0x48`, compares with the end slot `[P+0x4C] + [P+0x50]*4` read separately, and checks the node key. It writes only its stack. The table's writers: `LotTable_Insert 0x62E680` (only caller `GetOrInsert 0x62EB16`) and `LotTable_Rehash 0x625940` (only caller `Insert 0x62E6FE`) [verified raw index], so **W5 on `0x62E680` covers the rehash** and the docs/83 QL exclusive hold excludes a reader during both. Node erase `0x62DDB0` (role inferred from its place after the find in `LotGraph_Reset`) has one caller, `LotGraph_Reset 0x62E420`, reached from `RoutingWorld_RemoveLot 0x829D50` (`+0x918`, from `0xAB1EB0`), `RoutingWorld_SaveLotData` and `LoadLotData` [verified callers]: sim-thread roots under `+0x918` [inferred thread], never concurrent with a sim reader. So `Contains` under QL shared (try) is safe; without QL it is safe against a plain insert (node published last) but not against a rehash, which frees the bucket array (docs/80 §6).

### 4.2 What the sim does with the answer

Of the 82 call sites (68 functions), **81 call `LotTable_GetOrInsert 0x62EAB0` (gate 0) next**, directly or through `0x62FB10`, `0x62FB60`, `0x62ED40`, `0x62EF30`, `0x62EC00` [verified per-caller scan; the exception is `0x63DBC0`]. After that they read the lot entry (transforms, lot graph fields, cell graph, level vector) and many go on to quadtree queries that write `Q+0x48` and may flush (`0x631FD0`, `0x631E20`, `0x631F10`, `0x631050`, `0x632060`, `0x634930`) or to mutations (portal and room ICs, `0x632460`, `0x635700`). P0 shows no gate-0 wait (key `0x1000000` absent): today the `Contains` wait lasts to the job's end, so the `GetOrInsert` that follows finds no job [verified absence; reason inferred].

**Verdict:** a fast path inside the gate-12 stub alone is **not feasible as a gain**: the sim would wait at gate 0 instead, and if gate 0 were lock-free too, the caller would run its quadtree query concurrently with the job (the docs/81 races, today only an occasional existing race, docs/83 §9 #4). Relief comes only from read-only detours of the **outer** caller that hold QL for the whole read and replace any query with the §3.4 RO point/segment query.

### 4.3 Which caller, and the design once known

P0 keyed gate waits by site only. First-seen sim-thread `Contains` callers in the P0 async log [verified log lines, frequency unknown]: `0x62FB74` (`LotTable_GetIfPresent`), `0x62FB24` (`GetCellGraph`), `0x631FF5` (`0x631FD0`), `0x631F40` (`0x631F10`, from `0x634F10` without the lock), `0x631E50` (`0x631E20`: `BlockerCheck2d 0x82E340`, `0x824850`), `0x62F782` (portals), `0x631AB4` (`MarkDirty`), `0x631743`, `0x631814`, `0x6318C4`, `0x631B04`, `0x630F84`, `0x6320F8`, `0x635F60`, `0x636079`, `0x637A14`, `0x639A10`, `0x63D89B`.

Most likely large family [inferred, docs/80 B1/B2]: **`RoutingWorld_SurfaceAtPoint 0x834B80`** (only caller `World_SurfaceTypeAtPoint 0xAB9B48`: footsteps and placement). Under no lock it calls `EnsureTerrainFootprints 0x8341D0` (`GetIfPresent`, then, only when the entry's terrain bit `+0x168` for the level is clear, `UpdateTerrainFootprints 0x831710` with `+0x918`), then `0x631FD0` (`Contains`, `0x62FB10`, `QueryPoint 0x667480` without `+0x918`), then reads each result's type (sub slot `+8` = `0x16`) and a field of it, else the lot graph `+0x164` [verified decompile]. Its RO clone (detour **S4** `0x834B80`, bytes `81 EC 80 00 00 00`, 6, thiscall, `ret 8`) is the §3.4 point query plus: fall back when the terrain bit is clear; read the type and field of each raw result under QL. Closure: the §3.4 point part plus two field reads (hop 2).

### 4.4 Counters and gain

Probe **P1** (observe only, extends P0): key each gate-12 wait by the gate's caller and that caller's caller (`VfRealRet` plus the next frame), top 32. Build S4 only if `0x834B80` (or another single family) carries most of the 10.9 ms/s. Counters for any family detour: `vfRoFam[f]Taken/Fb/ShadowMismatch` as §3.4. **Gain:** up to **10.9 ms/s** (14.8%) only for the families converted [inferred]. **Closure:** `Contains` plus find closes at hop 1 (`0x627E00`, `0xC88FD0`), no writes [verified].

## 5. Shared pieces and lock order

- One QL (docs/83): worker exclusive in W1-W6 only; sim shared and try-only in S2 (and S4), never across a wait, a managed call or a `+0x918` acquire. D adds no QL use. Lock order unchanged: `+0x918` -> QL on the worker; the sim never blocks on QL.
- The discourage drain runs with `+0x918` held and no job, so QL is uncontended then; the S2/S4 clones never run while the sim owns `+0x918` (no job runs then).
- `[Verify]` style rule: every new detour address goes into docs/68 and `tools/hook-sites.ts --check` before a build.

## 6. Order of work

1. **D** (largest share, smallest code, no QL): D1/D2, FIFO, drain points, counters; A/B `Defer` and `Gate` switches in one load (bundle rule). Repro and `repros.json` entry.
2. **P1** probe in the same build (gate-12 caller keys).
3. **S2** with docs/83 W1-W6 and QL; shadow run outside jobs first, then the tripwires during jobs.
4. S4 or another family from P1.
5. Re-run P0 after each step: the next waiters (`0x2000003` destroy 11.8%, `UpdateSimFootprint 0x833593` 4.8%, `0x846D21`, gate 10) will grow in share.

## 7. Open items and risks

1. Remove has no managed reach within 5 hops on direct calls, but its footprint and component vtable calls were not all resolved; drain points for Remove at plain `+0x918` acquires rely on that [verified direct only]. If in doubt, drain Remove at IC points too.
2. Destroy before apply: the drop rule assumes destroy removes the object's routing footprints (`RemoveFootprintLocked 0x82A0C0` path) [inferred]; `vfDiscDropped` plus a check that no footprint keeps a dead id.
3. Thread of the `fp+0x20` writers (T-S7) and of `LotGraph_Reset` callers [inferred sim].
4. `UpdateSimFootprint 0x833560` (4.8%) is also called from the animation path, not only from D's calls; out of scope here.
5. Gains do not add (§1); the P0 histogram after each step is the measure.
