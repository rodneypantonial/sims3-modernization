# 67. Crash triage: the 2026-10-14 Swarm wild call, the 2026-10-15 ModelBuilder teardown, the 2026-10-18 lighting room hash (§5), the 2026-10-19 lot-0 footprint remove (§6), the 2026-10-19 Frida handler call to NULL beside the int3 sampler (§7) the 2026-10-19 A\* node on a free list (§8), the 2026-10-19 shared empty hash bucket (§9) and the 2026-10-19 room list free and orphaned EA heap lock (§10)

Static only: Ghidra headless on a private copy of the UI4 project (`game-copy/ghidra-crash`, symbols CSV imported first), the two EA crash reports (`<Documents>/Electronic Arts/The Sims 3/xcpt <machine> 26-10-14 11.58.36.txt` and `... 26-10-15 15.38.26.txt`; no `.mdmp` exists for either, only for 2026-10-11), `crash-ledger.ts triage`, a byte scan of the installed ASI files, and a read of `native/ts3native/alloc.cpp` and the agent's `TravelHandlers.cs`. The game was not run. Times are UTC; the report file names keep the local clock.

Tags: **[verified]** = read in the disassembly, the crash report, the PE header or our source; **[inferred]** = reasoning, still to confirm.

## 1. Summary

| | Crash A (2026-10-14 03:58 UTC) | Crash B (2026-10-15 07:38 UTC) |
|---|---|---|
| Report | ACCESS_VIOLATION writing `0x00694690` (TS3W image, `PAGE_EXECUTE_READ`), EIP `0x080469DB` "unknown module" | ACCESS_VIOLATION reading `0x0000000C` at `0x005CEB9A` |
| Thread | main (frame loop `0x59ED59` -> `0x71E640` Swarm service) [verified stack] | main (`0x59ED59` -> `SimService_Update 0x5F0E50`) [verified stack] |
| Where | `Swarm_EntryOwner_Reset 0x930380` -> `Swarm_ReleaseEntryRange 0x91A440` -> virtual Release on a dead object -> wild call into heap | `SimService_ReleaseRequestRefs 0x5F0820` -> `RefCounted_AtomicRelease 0x692720` -> `ModelBuilder_DeletingDtor 0x5DE360` -> `ModelBuilder_Dtor 0x5DC450` -> `ModelBuilder_PartRecord_Dtor 0x5CEB60` |
| What is bad | the object at entry `+0x38` holds text (`<NoText></`), not vtable pointers: use after free | a part record's inline ref list holds `0x40A00000` (float 5.0) instead of a pointer; its "vtable" is 8 |
| Mod or our code patching the path | none [verified for ts3native source; byte scan for the others] | none [same] |
| Active change set | `5fa9c931fe86`, **ts3native `[Alloc]` on**, run right after a Frida `--taskstall` run | `365b9c27d8ba`, matrix-tested asi, `[Alloc]` off [inferred from PLAN; current ini `Enabled=0`] |
| Lead | `[Alloc]` per-thread cache: a double free becomes two live owners; same-thread back-to-back double free makes a self-looping bin [verified code read] | CAS model build released on main while its records were already torn or reused; shared refs from sim-thread ThumbnailManager/CAS internal calls [inferred] |

`0x694690` is **not** patched code and nobody hooks it. It is the address of a small device callback thunk (`mov ecx,[esp+4]; jmp 0x6945C0`) that `FrameDb_RegisterDeviceCallback 0x6946A0` stores in the graphics device's callback list [verified]. The value `0x694690` therefore lives in heap data; garbage code that took that dword as a pointer and wrote through it produced the "write to code page" [inferred]. The PLAN note ("check which mod patches that block") can be closed: no mod patches there.

## 2. Crash A: wild call from the Swarm entry release

### 2.1 Stack, decoded [verified: report + disassembly]

| Return address | Function | What it does at that point |
|---|---|---|
| `0x59ED59` | main loop | |
| `0x71E6D2` | `0x71E640` (Swarm service range `0x719000-0x722000`, docs/44 §7) | `call [[this+0x1C]]+0x48` = `0x9160B0` |
| `0x9162EB` | `0x9160B0` (Swarm engine, next to `Swarm_ApplyQuality 0x9164F0`) | |
| `0x91C3D1` | `0x91BAB0` | |
| `0x91A84B` | `0x91A7C0` | walks a pending list, calls slot +4 of the secondary base = `0x930380` |
| `0x930488` | `Swarm_EntryOwner_Reset 0x930380` | releases `+0x22C`/`+0x234`, calls virtual +4 on every 0x58-byte entry's `+0x38`, then `Swarm_ReleaseEntryRange(begin,end)` on the vector at `+0x21C` |
| `0x91A46E` | `Swarm_ReleaseEntryRange 0x91A440` | per entry: `EA_Free(+0x48)`, then `call [[+0x38]]+0x3C` |
| (stale `0x9158AD` at `esp-4`) | `RefCounted_ReleaseAt8 0x915890` | `--[obj+8]`; at 0: `call [[obj+4]]` slot 0 with arg 1 (deleting dtor) |
| EIP `0x080469DB` | anonymous | faulting write |

Registers at the fault: `esp = 0x1AFCE8`, `[esp] = 1`, `[esp+4] = 0x91A46E`, `[esp-4] = 0x9158AD`, `edx = 0x9158AD`, `ecx = 0x3AF674A0`, `esi`/`edi` = current entry and end of the entry vector (7 entries left) [verified]. The pattern fits `RefCounted_ReleaseAt8` reaching refcount 0, pushing 1 and calling the deleting destructor through `[obj+4]`, with the first garbage instruction popping its return address into `edx` [inferred, strong: it explains `[esp]=1`, the stale `0x9158AD` and `edx` together]. `ecx` = `obj+4`; its memory reads `bc 74 f6 3a  b8 2b fe 00 ... "t>\r\n  <NoText></"` [verified], i.e. the object's storage now belongs to an XML text buffer: the entry at `+0x38` points to freed and reused memory.

### 2.2 Where `0x080469DB` is

- Not a module: no image covers `0x08000000-0x08FFFFFF` in the module list [verified].
- Not a hook stub: the same 64 KB area holds ordinary game objects in the outer frames of the same stack (`0x08007860`, `0x08016200`, `0x08039920`, `0x08044710`, `0x0804BC80`) [verified stack data], so EIP sits inside early heap memory [inferred, strong].
- Heap is executable here: `TS3W.exe` has `DllCharacteristics = 0` (no `NX_COMPAT`) [verified PE header], so DEP is off for the process by default, and S3SS reports 393 MB of "Writeable Code" [verified report]. A bad vtable call therefore runs heap bytes instead of faulting at once, and the fault happens wherever the garbage first writes to a read-only page.
- No installed ASI holds `0x91A440`, `0x930380`, `0x915890`, `0x694690`, `0x6945C0`, `0x6946A0` or `0x693780` as a literal [verified byte scan of `Sims3Performance.asi`, `Sims3SettingsSetter.asi`, `MonoPatcher.asi`, `ts3native.asi`, `D3DShaderReplacer.asi`]. S3SS/S3PP can find sites by signature, so the scan does not exclude them alone; but no hook is on the stack and the call came through the game's own vtable dispatch [verified]. ts3native hooks `0x693780` only in the 0.10.7 `[Verify]` build (`vfFdbHolds`), which did not exist on 2026-10-14 [verified source].
- D3DShaderReplacer is not loaded in either report [verified module lists].

### 2.3 Root cause hypothesis

1. **`[Alloc]` cache aliasing (leading).** The run had `[Alloc]` on (PLAN; ledger: `ts3native.ini` changed just before). `EaFreeHook` decides "in use" from the next chunk's bit 0 and the chunk's own flags. A chunk it caches keeps exactly that state, so a **second `Free` of the same pointer passes the same test and is pushed again** [verified: `alloc.cpp` `EaFreeHook`]. On the same thread with no free in between, `*(p-4) = b->head` makes `p` link to itself: every later `Malloc` of that size class on that thread returns the same `p`, and `b->count` underflows because `AcPop` checks `head`, not `count` [verified]. Across threads, two threads each hand out `p` once. Either way two owners share one chunk: one writes text into a Swarm object, the next Release calls through text. The stock heap may tolerate or corrupt differently on a double free; the cache turns it into silent aliasing [inferred].
2. **Plain game use-after-free in Swarm.** A Swarm entry keeps a raw pointer at `+0x38` to a refcounted object that someone else already freed; the cache's LIFO same-size reuse makes the freed memory come back within frames instead of minutes [inferred]. Swarm is driven by `IC_Swarm_*` on the sim thread and updated on main (docs/44 §7), so a cross-thread stop/destroy is a candidate.
3. **Frida leftovers** from the previous `--taskstall` session: unlikely, different process, and no Frida script names any address on this stack [verified grep of `tools/`].

### 2.4 Fix or workaround

- Keep `[Alloc] Enabled=0` (default, current ini) until the cache is fixed [verified ini].
- **Built 2026-10-16 (ts3native 0.10.9, not run in game):** `[Alloc] Dedupe=1` walks the bin (at most `count` links) before a push and drops a Free of a chunk already there (counter `allocDupFrees`, v23; runtime switch `allocDedupe`); `AcPop` treats `count == 0` as empty; `AcEmpty` walks at most `count` links, so an old looped bin cannot hang a flush. Same-thread only; the cross-thread marker is left until `allocDupFrees` shows dups. Selftest covers both same-thread cases (dup at the head and behind another link). Repro `alloc-dupfree` (no VFX action yet).
- Cache fix (code change for a later task): in `EaFreeHook`, reject a pointer that is already cached: walk the bin (at most `PerBin` = 32 links) before pushing, count it in a new counter, and pass nothing to the game's Free (the first free still owns it); in `AcPop`, treat `count == 0` as empty. A cross-thread double free needs a marker in the chunk (for example a tag word in the unused header slot, cleared on pop) or a global set; measure the cost before choosing.

### 2.5 Repro and confirmation

- Selftest first (offline): free the same pointer twice into the hook and assert one push, then the same across two threads. Today's code fails the first assert [inferred from the code read].
- In game: `[Alloc] Enabled=1` plus a counter `allocDupFrees` (duplicate seen in the bin walk) on a Swarm-heavy repro (agent action that starts and stops many VFX: fireworks, fire, spellcasting; add a `repros.json` entry). A non-zero count confirms that the game double frees and that the cache would alias.
- Debug variant: poison cached chunks (fill user bytes with `0xDD` on push, check on pop, count mismatches). Any mismatch is a write after free into a cached chunk and names the size class.
- Ledger: triage lists this crash under `5fa9c931fe86`; a crash-free long `[Alloc]` run after the fix, with the counters above at 0 or handled, closes it.

## 3. Crash B: ModelBuilder teardown on the University enrolment path

### 3.1 Stack, decoded [verified: report stack data + disassembly]

| Return address | Function | What it does |
|---|---|---|
| `0x59ED59` -> `0x608666` | main loop, `TextureCompositorQueue_Update 0x608630` (stale frame) | |
| `0x5F0EE9` | `SimService_Update 0x5F0E50` (main-thread service slot, docs/42) | |
| `0x5F0AD3` | `SimService_ReleaseRequestRefs 0x5F0820` | clears `+0x20`, calls its Release (vtable +4) |
| `0x692745` | `RefCounted_AtomicRelease 0x692720` | `lock xadd [this+4],-1`; at 0 calls vtable +8 with 1 |
| `0x5DE368` | `ModelBuilder_DeletingDtor 0x5DE360` | |
| `0x5DC7D9` | `ModelBuilder_Dtor 0x5DC450` (vtable `0xFE3DC8`, ctor `0x5D7C20`) | last loop: `ModelBuilder_PartRecord_Dtor` on every 0x74-byte record in `[+0xC,+0x10)` |
| EIP `0x5CEB9A` | `ModelBuilder_PartRecord_Dtor 0x5CEB60` | second loop: for each pointer in the inline vector `[+0x28,+0x2C)`: `mov eax,[ecx]; mov edx,[eax+4]; call edx` |

At the fault: record `ebp = 0x33E7C4B8`, vector begin `edi = 0x33E7C4FC` (= record `+0x44`, its own inline buffer), end `ebx = record+0x4C` (two slots), first slot `ecx = 0x40A00000` (float 5.0), `[0x40A00000] = 8`, so `[8+4]` faults at `0x0000000C` [verified]. The record header (begin/end) is consistent but the slot holds a float, not an object pointer. The first loop over `[+0x4C,+0x50)` ran without a fault.

**What is "null":** nothing is null. The object pointer is a float that was written into the slot; the vtable read through it returned 8 [verified].

### 3.2 Mods and our code on the path

- No hook on the stack; ts3native has no address in the CAS range `0x5CB3B0-0x5F16F0` [verified grep of `native/ts3native`]; the installed ASI files hold none of `0x5CEB60`, `0x5DC450`, `0x5DE360`, `0x692720` as a literal [verified scan].
- The agent is managed code on the sim thread; the crash is on the main thread [verified stack]. The `dialog: true` path of `travel_university` calls the game's own `AcademicCareer.EnrollInAcademicCareer` (opens the enrolment dialog) and then `TravelUtil.TriggerTravelToUniversityWorld` [verified `TravelHandlers.cs`]. The agent only triggered the vanilla dialog path; it touches no CAS objects.
- ts3fixes: nothing in the CAS model builder [not checked line by line; no native code].

### 3.3 Root cause hypothesis [inferred]

The ModelBuilder is refcounted with an atomic release and is shared: `RefCounted_AtomicRelease` has callers in SimService (main), ThumbnailManager `0xD4D9F0` (UI thumbnails), `IC_CASUtils_SetModelInGameObjectDelayedImpl` (sim thread) and lot remote calls [verified callers]. The enrolment dialog shows Sim portraits, so thumbnail model builds for the household are in flight; closing it releases them while SimService finishes the build on main [inferred]. A record whose ref list holds a float means the record was torn down or reused before this final teardown: either a second teardown of the same records (a release path that ran the record dtors without clearing the vector), or the record memory reused by a writer of floats (vertex/morph data) after an earlier free. docs/43 already lists the ThumbnailManager internal calls running on the sim thread with no owner check (PLAN crash hardening item 4); this crash is a second symptom on that boundary.

### 3.4 Fix or workaround

- Workaround in place: `travel_university` now defaults to the no-dialog path (`DegreeManager.SetEnrollmentData`, the enrolment event, `TriggerTravelToUniversityWorld`) [verified source]; keep `dialog: true` out of queues until 3.5 is done.
- Native fix candidate (after the probe): in `ModelBuilder_PartRecord_Dtor`, skip and count slots that are not heap pointers (outside the EA heap ranges or misaligned) instead of calling through them. It hides the symptom only; the owner fix is to serialise ThumbnailManager CAS work with SimService (same thread or one lock).

### 3.5 Repro and confirmation

- Repro: `travel_university {dialog: true}` answered with cancel (and once with accept) N times on a household with two or more YAs, `[Alloc]` off. Add a `repros.json` entry; if it crashes again at `0x5CEB9A`, the dialog path is confirmed.
- Probe: count `ModelBuilder_Ctor 0x5D7C20` / `ModelBuilder_DeletingDtor 0x5DE360` per thread, and `RefCounted_AtomicRelease` calls reaching 0 by return address; a release to 0 on the sim thread or from `0xD4D9F0`, or two dtor runs on one object, confirms the race or the double teardown. The existing `[Verify]` thumbnail probes (thread of thumbnail create) give the first half.
- Ledger: triage lists this crash under `365b9c27d8ba` (no ts3native change just before) [verified triage run].

## 4. Open items

- No `.mdmp` for either crash, so the garbage bytes at `0x0804695B` and the exact Swarm object type stay unknown. Keep EA's minidump for the next crash (copy it out of `<Documents>` before the next run) [inferred: the game writes one only sometimes].
- Name the Swarm object types: the entry vector at `+0x21C` (0x58-byte entries) and the class with Release at vtable `+0x3C`.
- Confirm whether EA's `GeneralAllocator_Free 0x4E5920` detects a double free on its own (decides how bad the stock behaviour is without the cache).

## 5. Crash C (2026-10-18 16:11:26 UTC): lighting room hash use after free, 9 s after a direct future-world arrival

Static only (2026-10-19): capstone on the Steam 1.67 exe copy, EA's report `<Documents>/Electronic Arts/The Sims 3/xcpt <machine> 26-10-19 00.11.26.txt` (no `.mdmp`), the job log `probe-out/queue/travel-all-2026-10-18-bp-travel-future-direct.log`, the ts3native and probe logs of the same job, `S3SS.toml`, the change ledger (`5c328696e19f`) and our source. The game was not run.

### 5.1 Facts

| | |
|---|---|
| Report | ACCESS_VIOLATION reading `0x44973010`, State `MEM_FREE`, EIP `0x006A81D6`, main thread (stack `0x1AF9C4`, the same range as crash A's main-thread stack) [verified] |
| Job | `bp-travel-future-direct` (queue `travel-all.json`): agent `travel_future {prepare, direct}`, left NewDowntownWorld 16:10:56, arrived in FutureWorld 16:11:17, autonomy back on 16:11:17, crash 16:11:26, process gone 16:11:31 [verified job log] |
| Change set | `5c328696e19f`: `ts3fixes.package` `dae594e7da39 -> 2b3834b912c1` (door adapter build, `doormirror` off), new `ts3agent.package`, ts3native pinned `tested` 0.10.1 (save compress, footprint index, decompress, flush only) [verified ledger + ts3native log] |
| Modules | S3SS 1.6.3 (`Mimalloc` on, `LotStreamingOptimizations` on), S3PP, MonoPatcher, ts3native, DXVK, the Frida agent of `ts3probe serve` (no opt-in watch started) [verified report, `S3SS.toml`, probe log] |
| Same EIP elsewhere | none: the other nine `xcpt` files, `probe-out` and docs/67 §1-4 have no fault at `0x6A81xx` or `0x6C5Cxx` [verified grep] |
| Script errors | one NRaas ErrorTrap report at 16:11:05 (during the load): "Destroyed Object Found" corrections only, no exception [verified] |

### 5.2 Where it faulted [verified: disassembly + report registers and stack]

EA's printed call stack (`0x1AFAA0`, `0x608BDD`, `0x608BEE`) is stale stack data. The real frame: `0x6A8190` pushes 0x20 bytes, and `[esp+0x20]` = `0x6C5CCD`, the return address after the only call to `0x6A8190` (at `0x6C5CC8`).

| Frame | Function | Role |
|---|---|---|
| `Renderer_PreRenderUpdate 0x6EBB70` | (docs/44 §1) | main-thread frame entry |
| `LightManager_FrameUpdate 0x6B0500` | (docs/44 §2) | calls `0x6C5E20` on the light update tree at `+0xD4` |
| `0x6C5E20` | LightUpdateTree update | two passes over the lots, then a tail jump to `0x6C5C20` |
| `0x6C5C20` | LightUpdateTree pick-next-room (tag `Lighting/LightUpdateTree/RankArray`) | only when no room is in progress (`+0x74` = 0); for each entry of the tree's lot hash `+0x58` (tag `Lighting/LightUpdateTree/mLots`, constructor at `0x6C5340`) and each level -4..7, takes the level's LightingSolver from the lot object (`+0x10 + (level+4)*0x1A4`) and calls `0x6A8190`; then sorts the pairs (`0x6C58B0`) and starts the best room above a threshold (`0x69E860`: room state 2 -> 3) |
| `0x6A8190` | LightingSolver collect-ranked-rooms | walks the solver's room hash at `+0x234` (buckets) / `+0x238` (bucket count) (tag `Lighting/LightingSolver/Rooms`, constructor `0x6A8489`); per node: room = node `+0x10`, rank = `0x69E770(room)` (non-zero only in state 2), push (room, rank); next node = node `+0x80` |
| EIP `0x6A81D6` | read of node `+0x10` | node `esi = 0x44973000` lies in released memory |

Registers: `esi = 0x44973000` (the node), `ebx = 0x77A3057C` (current bucket slot, holds `0x40A0FF90`), `ebp = 0x1AF9FC` (the caller's inline pair vector: begin `0x1AFA10`, end `0x1AFAA0`, so 18 rooms were already collected). The bucket slot's head is not `esi`, so `esi` came from the `+0x80` link of a node that is still mapped: a node was freed without being unlinked from its chain, or its predecessor is stale too [verified registers; reading inferred].

### 5.3 Whose code is on the path

- **ts3native 0.10.1:** no hook in `0x69E000-0x6CA000` or on `0x6B0500` / `0x6EBB70`; its hooks are the save compress commit `0x4A850F` and codec slot, the footprint index `0x666488` / `0x82C940` / `0xAAC320`, the decompress and the save flush [verified ts3native log + source grep]. The decompress reported 0 mismatches [verified log].
- **ts3fixes door adapter (`DoorMirror.cs`):** a managed postfix on `CommonDoor.ImportContent` that runs the game's body first, then only marks its own table invalid and sends `GetOption2` messages on a handle-0 route; the game answers false for handle 0 (docs/18) and 0.10.1 has no door channel. It touches no native lighting or room data [verified source]. `doormirror` was off, so no table was built.
- **Agent:** `FutureDirect` (our copy of `TimePortal.TravelToFuture`'s boarding plus `GameStates.TravelToVacationWorld`, docs/77 §4.2) ran 50 s before the crash, in the old world; after arrival the harness only turned autonomy back on [verified job log + `TravelHandlers.cs`]. The boarding calls match the game's interaction; the order differs only in `SetDepartureTimePortal` (ours before the switch call, the game's after it) and in skipping the walk and animations [verified source compare].
- **Frida probe:** only opt-in watches hook game code; none was started in this job [verified probe log + `agent.js`].
- **S3SS:** `Mimalloc` replaces the game heap; mimalloc returns a segment to the OS once its last block is freed, which is what turns a stale read into `MEM_FREE` [inferred: mimalloc design; the stock EA heap would usually keep the page mapped and the stale read would pass]. `LotStreamingOptimizations` (throttled lot LoD transitions, map view blocker in `WorldManager::Update 0xC6D570`) changes when lots and their lighting load right after arrival [inferred: not read].

### 5.4 Verdict

- Freed object: a node of one lot level's LightingSolver room hash (key = room id, LightSolverRoom pointer at `+0x10`), read by the main-thread light update [verified].
- Who freed it: not found statically. Candidates: a room erase that left the chain linked, or the solver of a lot unloaded or rebuilt right after arrival while the light update tree still lists it [inferred].
- Owner: **game (EA lighting); none of our code runs on the faulting path or writes its data** [verified for ts3native, ts3fixes and the probe; inferred for the agent as trigger]. The rule "our build crashed = our bug until proven" is not closed: the direct trip is our own sequence and the only difference from the portal run of the same queue (16:04 job: arrived 16:07:50, ran 20 s and saved). One run per mode is not enough.
- No fix written: nothing of ours is on the path. A guard (SEH around `0x6A8190`) would protect one reader only; the same hash is walked by `0x6A7CF0`, `0x6A7FF0`, `0x6A80E0`, `0x6A86F0` and `0x6A88B0` [verified `+0x234` readers], so it is not worth building before a repro.

### 5.5 Repro and next steps

- Queue `tools/harness/queues/future-lighting-uaf.json`: three direct trips, two portal trips, one direct trip with S3SS `LotStreamingOptimizations` off; same `tested` asi and ini as `bp-travel-future-direct`. Repro entry `future-direct-lighting-uaf` (`repros.json`) is the short manual version.
- Reading: a crash at `0x6A81D6` (or in another `+0x234` reader) in direct jobs only = our direct sequence leaves lighting state behind (fix in `FutureDirect`, start with the `SetDepartureTimePortal` order); in both modes = game bug, and the S3SS-off job says whether lot streaming triggers it; no crash in 6 runs = rare game race, log it and move on.
- If it repeats: a Frida watch on frees of room hash nodes (allocator tag `Lighting/LightingSolver/Rooms`) per solver names the eraser.
- Effort: 6 game runs of ~4-5 min (~30 min with restarts), then 1-2 hours of analysis if it repeats; a guard, if still wanted, ~2 hours.


**Repro 2026-10-19 13:23-13:43 PHT (`future-lighting-uaf.json`, pinned build, 6 jobs):** 3 direct trips, 2 portal trips, 1 direct trip with S3SS LotStreamingOptimizations off: **0 lighting crashes in 6**. Every job FAILed the same non-crash way: the trip home was not queued (time portal state Inactive, the known future travel_home failure). Verdict per the plan above: a rare game race, logged; no guard. If it shows up again, use the Frida free-watch on `Lighting/LightingSolver/Rooms` nodes.

## 6. Crash D (2026-10-19 00:21:02 UTC): lot-0 footprint remove runs past its range, `bp-snap-p4` on ts3native 0.31.2

Static only (2026-10-19): EA's report `<Documents>/Electronic Arts/The Sims 3/xcpt <machine> 26-10-19 08.21.02.txt` (no `.mdmp`), the job's ts3native log (`probe-out/queue/snap-p4-2026-10-19-bp-snap-p4-0016-ts3native.log`), capstone on the Steam 1.67 exe copy and a map file of an identical 0.31.2 rebuild. Full write-up: docs/94 §21.11; ledger docs/51 §104.

| | Crash D |
|---|---|
| Report | ACCESS_VIOLATION reading `0x00000007` at `0x0063576A` (`LotRouting_RemoveObjectFootprints 0x635700`), sim thread, 5.1 min into a 10-min shadow run |
| Change set | `617090506a92`: ts3native 0.31.2 (`a3260bd7…`) and its ini (`[RouteSnap] Enabled=1 Lots=replay Mode=1`, async routing, discourage deferral) [verified ledger] |
| Stack | managed `RemoveDiscourageFootprint` IC (`SnIc19`) → `DiscRemoveHook` → `0x834860` → `0x635700` (lot 0) [verified] |
| Where | the lot-0 walk over map M stepped twice over an FME whose remove was pending in `P+0x3C` and ran from the range end to the bucket sentinel (`esi = 0xFFFFFFFF`) [verified disassembly; reproduced on the game's code in `steerro-test` G2] |
| Whose code | the game's loop; our `0x635700` stub only counts (contract checked) [verified]. Why the remove was pending: inferred (deferral while the Q was iterated; a clone-run deferral into the live maps is one candidate) |
| Verdict | our build's run, so treated as ours: 0.31.4 flushes the id's pending removes before a lot-0 remove (`lrPendFlush`, `lrPendBusy`) and stops clone-run deferrals (`pcDeferStop`). Also fixed: 11 first-chance AVs per load in `SnCloneProbe` that hid later exceptions from the crash log |
| Next | `snap-p4` BP and IP on 0.31.4; two clean runs to call it fixed |
| Other builds (0.31.5) | the 0.31.4 guard sat in the `[RouteSnap]` stub only. The deferral that sets up the walk is the game's own, and no stock, shipped-ini, design-D or async path was shown to create it [inferred, docs/94 §21.12]. All the same, 0.31.5 adds `[LotRemoveGuard]` (default on): the same flush before every lot-0 `0x635700` on every build. Tested offline on D's own lot-0 call (`steerro-test` G2/D) |

## 7. Crash E (2026-10-19 01:04:33 UTC): a second Frida agent's exception handler calls NULL while the int3 sampler runs, `bp-rare-winter-pond`

Static only (2026-10-19): EA's report `<Documents>/Electronic Arts/The Sims 3/xcpt <machine> 26-10-19 09.04.33.txt` (no `.mdmp`), the job's logs (`probe-out/queue/rare-scenarios-2026-10-19-bp-rare-winter-pond*.log`, `-0102-ts3native.log`, `probe-out/profile/...-360.log`), capstone on the Steam 1.67 exe copy and on this machine's `SysWOW64\ntdll.dll` (same base `0x770B0000` as in the report). Ledger docs/51 §107.

| | Crash E |
|---|---|
| Report | ACCESS_VIOLATION reading `0x00000000` with EIP 0; stack top `0x4445958A` in the **second** `frida-agent.dll` (base `0x443F0000`, RVA `0x6958A`), then `0x7712289F` in ntdll [verified] |
| Build | `game-copy/ts3native.asi.snapprobe2` (`ed59c43e15c0`, the `[ProbeSnap]` pass-2 indirect-call sampler, `DelaySec=60`), not the tested 0.24.0 asi; same asi and ini as the PASS of 2026-10-18 16:59 UTC [verified queue rows] |
| Thread | sim thread 31192 (ts3native's route gate lines name it) [verified] |
| What was being handled | ESI points at an EXCEPTION_RECORD: code `0x80000003` (breakpoint) at `0x00634B4C`; EBX points at its CONTEXT (flags `0x1007F`) [verified report register memory]. `0x634B4C` is a `call edx` site in `vcallsites2.h`: the sampler's own int3 [verified] |
| Path | ntdll's vectored handler loop (decode, CFG check, `call eax` right before `0x7712289F`) called the second agent's handler, and that handler called a NULL pointer [verified disassembly of the local ntdll; the NULL inside Frida is not analysed] |
| Timing | the second agent is the stutter profiler (`frida_tools.repl`, spawned at the profile start 01:04:31); its log ends "hooks installed", then "Process terminated". Crash 2 s after the spawn, while the sampler was in its second window (window 1 logged 17,640 int3 hits) [verified logs] |
| Not the cause | `test_env` (same second, but its reply came back OK; the second `fetch failed` is the dead process); the ts3agent and harness merges (no code of theirs on the stack); agent.js (first agent, base `0x67FC0000`, not on the stack) [verified] |
| Verdict | ours (our harness combination): a Frida agent attaching while our int3 sampler raises thousands of breakpoints a minute on the sim thread can run its exception handler before it is ready [inferred: race inside Frida's agent start; one crash in about 40 ProbeSnap profile jobs with the same attach] |
| Fix | `queue.ts` passes `--no-prof` to `profile-world.ts` for every job with `ProbeSnap.Enabled=1`: no stutter profiler session (no second agent attach or unload) beside the sampler. ProbeSnap jobs only need the native log; they lose the `<tag>-<secs>-*` hitch files |
| Verify | rerun `rare-scenarios.json --only bp-rare-winter-pond` 2x (and the rest of the queue as usual): no crash, the job log shows no stutter profiler files. A crash with no second agent loaded = refuted |
| Effort | ~1 h analysis + 10 min fix; live: 2 runs of ~8 min |

## 8. Crash F (2026-10-19 01:07:10 UTC): an A\* graph node on a pool free list while the sim thread's search holds it, `bp-snap-p4` on ts3native 0.31.4

Static only (2026-10-19): EA's report `xcpt <machine> 26-10-19 09.07.10.txt`, `probe-out/queue/snap-p4-2026-10-19-bp-snap-p4-0105-ts3native.log` and `-0105-shadow.jsonl`, capstone on the Steam 1.67 exe copy. Ledger docs/51 §107.

| | Crash F |
|---|---|
| Report | ACCESS_VIOLATION reading `0x00000000` with EIP 0; return address `0x0061E6E0`, then `0x633599`, `0x640759` (stack refs also `0x664B50`, `0x632DFF`, `0x64E926`, `0x6265FE`, `0x4E3F84`) [verified] |
| Thread | sim thread 24572 (main 29240, worker 28288 per the route gate lines) [verified] |
| Where | in-room A\* `0x61E500` (called from `0x633594`): the node it takes from the open list (`esi = 0x49193A08`) gets flag `0x200000` at `+0x30`, then a virtual call through slot `+0x10`. The node's first dword is `0x9C5C3F18`, a heap address, and `[0x9C5C3F18+0x10] = 0`: call to NULL [verified disassembly + registers] |
| What the node is | `+4` reference count word 2, `+8..+0x10` an empty vector whose allocator name at `+0x14` is `0xFEA058` = "Routing/cAStarGraphNode/mNeighborNodes"; the constructor `0x61B380` writes exactly that layout with vtable `0xFEA080`. `0x9C5C3F18` holds the same layout. A node whose vtable word points at another node of its kind is a node on a pool free list (the deleting destructors `0x61B520` / `0x61AD00` push with node `+0` = old free head) [verified] |
| Our code on the path | the A\* family pools (`0x11CEF50`, `0x11CEF68`, `0x11CEF90`, `0x11CF448`) have their pop and push sites redirected by `pools.cpp` in this build (`plReady 7`); P4 clone runs ran on the worker during the 12 s before the crash (89 shadow records, copies filled) [verified log, counters at start] |
| Cause | the node was pushed to a free list while the sim thread's search still held it: an unlocked free list written by two threads [inferred]. In 0.31.4 two pushes do that by design and are only counted: a P4 clone run (worker, no `+0x918`) freeing a game node pushes it into the game's pool (`rpLivePool`), and a thread that owns no clone work freeing a private A\* node pushes it into the private pool the clone run pops (`plForeign`). The counters at the crash are lost (no end dump), so which one fired is not known |
| Verdict | ours (0.31.4 RouteSnap P4 + private pools; crash D of §6 was the same job on 0.31.2 at a different site) |
| Fix (0.31.5, counters v57 unchanged) | those two pushes go to a sink pool object nobody pops: the node leaks instead of entering a free list another thread uses; the first 8 are logged (`private pools: pool N node ... leaked to the sink`), the counters still count them. Tree pools keep their old foreign path. Selftest updated (`TestPools`), `selftest ok` |
| Verify | build 0.31.5, copy to `game-copy/ts3native.asi.snap0315` (the queue points there), run `snap-p4.json` (BP then IP) 2x each. Pass = no crash; read `rpLivePool` / `plForeign` and any sink lines. Sink lines + no crash = cause confirmed. No sink line and a crash at the same place = refuted: next suspect is a non-clone worker job and a sim-thread search on the game's A\* pools at once (check the `+0x918` hold on the `0x633594` path) |
| Effort | ~1.5 h analysis + 30 min fix; live: 4 runs of ~13 min |
| Second cause (2026-10-19, ts3native 0.32.0) | I-94-220: before 0.32.0 a P4 clone run's planner took P from the live W (`[W+8]` = live P), so the worker ran `LotPlan_Inner` -> `InRoomPlan` -> the in-room A\* `0x61E500` on the live P's `cAStarSearch` (`P+0xBC`) without `+0x918`: crash F's own frames (`0x65F0EA` -> `0x65F11C` -> `0x6410FF` -> `0x640754` -> `0x633594` [verified]). Two threads on one open list fit "a node on a free list while a search holds it" better than the pool pushes [inferred]. 0.32.0 gives the copy its own planner W' (docs/94 §21.13); ledger I-67-11 (docs/51 §108). Verify: `snap-p4` BP and IP on 0.32.0, 2x each |

## 9. Crash G (2026-10-19 02:10:03 UTC): a W' cache node in the game's shared empty bucket array, `bp-snap-p4` on ts3native 0.32.0

Static only (2026-10-19): EA's report `xcpt <machine> 26-10-19 10.10.03.txt` (no `.mdmp`), `probe-out/queue/snap-p4-2026-10-19-bp-snap-p4-0208-ts3native.log` and `-0208-shadow.jsonl`, `chain43.log`, capstone on the Steam 1.67 exe copy, and a map file of a 0.32.0 rebuild (`.text` byte-equal to `game-copy/ts3native.asi.snap0320`, sha256 `874706ad…`). Write-up: docs/94 §21.13 (crash G note); ledger docs/51 §110.

| | Crash G |
|---|---|
| Report | ACCESS_VIOLATION reading `0xBF5D9B01` at `0x009A32C0`, main thread 38212, 2 min after load (`ebp = 0x0114C900`, `ebx = 1`) [verified] |
| Before it | the second P4 clone run (plan 3, the first one that was not start == goal) faulted on the worker 40660 writing `0x64B413C8` at `0x004E5220`, inside EA's heap free; `P4 FAULT` turned P4 off. Both faults are in the same log second [verified] |
| Where (main) | `0x5E5E20`, a hash find: bucket array `[ecx+4]` = `0x114C900`, count 1, i.e. an **empty** EASTL hash on the game's shared empty bucket array. It found a non-zero bucket 0 and followed it into a node that was no longer one [verified disassembly + registers] |
| Where (worker) | `0x650B70` (planner on W, `this` = W') ends by freeing its local hash's nodes (`0x643580` → `0xD2BC10` → `0x4E3F70`). That hash was empty too, so it walked the shared bucket 0 and freed a node with a bad chunk header [verified call chain; the node's origin inferred] |
| Cause | `PcWp` (0.32.0) made W' from the live W's bytes and reset the `+0xC0` / `+0xFC` caches to the shared empty array (count 1, size 0), but kept the live **next-resize** words `+0xD8` / `+0x114`. The insert `0x657800` rehashes only when the new size passes that word (`0x4E09B0`, `jbe` at `0x4E09C3`). With the live threshold it did not rehash and linked its node into `0x114C900` bucket 0. From then on every empty hash in the game held that node: lookups on the main thread read it, and the next empty hash destroyed on any thread freed it [mechanism verified on the game's code offline; the W' cache insert in this run inferred from the frames] |
| Sink lines (pools 2, 3, 5, thread 40660) | the worker after the fault: `PcRelease` (DISCARD) → `PcAstarDrop` ran the private A\* object's deleting dtor `0x61EB20` (the route gate line `Q reset (clear path) ... from 0x61EB28 thread 40660`) after the run had left the pool job, so each private node was a "foreign" push and leaked to the sink. Same on every WRAP. A leak, not the crash [verified code path + log line] |
| Consumer AVs (thread 36616) | the replay consumer (`RpThread` → `RpDrainBody` → `RpApply` → `RpQKey`, map file): the "Q the clone does not have" diagnostic read `+0x1C` of a freed Q. The records were the consumer's own replays (self-records, fixed in 0.32.1) on a clone Q freed by the second load-time build. Caught, but they used 8 of the 16 first-chance log slots [verified frames; Q origin inferred] |
| EIP 0 on the main thread | logged after the fatal fault, deeper on the same stack (`esp 0x1AECBC` < `0x1AFB0C`), game frames `0x4D7001`, `0x58D945`: inside the game's own exception handling, not startup and not ours [inferred] |
| Verdict | ours (0.32.0 W') |
| Fix (0.32.2, counters v57 unchanged; includes 0.32.1) | W' starts with `+0xD8` and `+0x114` at 0, as the W ctor `0x657C50` leaves them; `PcAstarDrop` runs the dtor as P4 pool job work (`g_p4PoolsEnterJob` / `LeaveJob`); `RpQKey` checks the Q is readable first |
| Tests (offline) | `steerro-test` K6: live W with grown caches (`+0xD8` / `+0x114` = 0x61), then the game's insert `0x657BC0` into W'+0xC0 after every acquire; on 0.32.0 code: `K6 FAIL (crash G): ... linked node ... into the shared empty bucket array 0x114C900`; on 0.32.2: 26 inserts per seed pair, array untouched, and W' dropped on another thread with its filled cache. selftest `PcCheckWp` (W' thresholds 0; failed on 0.32.0) and `TestPools` (the A\* teardown's private node goes back to the private pool; on 0.32.0 it went to the sink, `plForeign` +1). Seeds 1 and 2 x 3000 `steerro-test ok`, no K3/K6 WARNING; `hook-sites --check` 446 addresses, 0 missing |
| Verify | park 0.32.2 as `game-copy/ts3native.asi.snap0322`, `snap-p4.json` BP then IP, 2x each. Pass: no crash, no `P4 FAULT`, no sink lines, `snPcAcquired` > 0 with shadow records past plan 3 |
| Effort | ~2 h analysis (logs, map rebuild, disassembly), ~0.75 h fix and tests, ~0.5 h docs: ~3.25 h; live: 4 runs of ~13 min |

## 10. Crash H (2026-10-19, `bp-snap-p4` on ts3native 0.32.4): a clone run's room build frees our heap block through EA's free, then the game hangs on the EA heap lock

Static only (2026-10-19): `probe-out/queue/snap-p4-2026-10-19-bp-snap-p4-0252-ts3native.log`, the job log `snap-p4-2026-10-19-bp-snap-p4.log`, the probe log, capstone on the Steam 1.67 exe copy. No EA report and no `.mdmp` (the process did not crash). Write-up: docs/94 §21.13.2; ledger docs/51 §114.

| | Crash H |
|---|---|
| Run | BP, world loaded 10:53:53 PHT; the first real P4 compares (3 shadow records, all M0, job 21.0 ms vs game 20.9 ms) [verified logs] |
| Fault | `P4 FAULT` on the worker 37208, plan 5 kind 0: C0000005 reading `0xAE286F64` at `0x004E5200` [verified log] |
| Where | `0x4E5200` is in EA's chunk free `0x4E51B0`, called from the general free `0x4E5920` (frame `0x4E5945`) through `0x4E3F70` (`0x4E3F84`). `eax` = chunk `0xA2258B60`, so the freed pointer is `0xA2258B70` (`ebx`); `edx` = its size word at `ptr-0xC` = `0x8C02E400`, `esi` = size `0x0C02E400` (192 MB): not an EA chunk header. The large-chunk path reads the next chunk's header at chunk + size + 4 and faults [verified disassembly + registers] |
| Who freed it | `0x5D1E4A`: the end of a `vector<u16>` grow (`0x5D1D60`): new buffer from `0x4E3F90`, then the old `begin` to EA's free. Caller `0x63D516` in `RoomGraph_FirstUse 0x63D2F0`: the push of a portal index into the room record's `+0x24` list (room record = a 0x44-byte entry of lot graph `+0x90`). Up the stack `0x63F488` (`LotPortalSearch 0x63EC40`) and `0x63FB5B` (`LotPlan_Inner 0x63F6E0`) [verified disassembly; the deeper refs from `0xA8E1F0` on are stale stack] |
| Why it is not an EA block | `replay.cpp` `RpVecCopy` copied the clone's room lists into our private heap (`RpAlloc`: `HeapAlloc`, 16-byte aligned, size at `ptr-8`, raw pointer at `ptr-4`) with capacity = size, so the first push past the copied size grows and hands our block to EA's free. `ptr-0xC` is the NT heap entry header when the raw block is 8 mod 16 (this run: garbage size, fault), or our zeroed padding when it is 0 mod 16: size 0, EA's small-bin path then writes into our block and links it into its bin 0 without a fault [verified `RpAlloc` layout + `0x4E51D3..0x4E51F2`] |
| Why a clone run builds a room | `RoomGraph_FirstUse` builds a room whose built byte `+0` is 0: never built, or reset by `0x630F70` (a footprint change clears only that byte and the lot's `+0x8C`; the room's lists stay) [verified]. The cut (`PcPrepare`) builds only each lot's outside room, so other unbuilt rooms reach the clone run. The build empties `+0x24`, frees every `+0x34` element's buffer (`0x61EE20`), resizes `+0x34` (`0x622A30`) and pushes into both [verified] |
| Second defect on the same path | room `+0x34` is a vector of 16-byte vectors (8-byte entries), not flat data (I-94-133 refuted): the flat copy kept the inner buffers **live**, so on a room reset by `0x630F70` the clone run's `0x61EE20` EA-freed blocks the live room still holds (the sim's next rebuild of that room frees them again). In this run that free came before the fault if the room had been built before [mechanism verified; occurrence not known] |
| Why the game died | EA's alloc and free hold the heap's lock object `[[0x11CB864]+0x4E4]` (a `CRITICAL_SECTION`, depth word `+0x18`) around the call (`0x4E5924..0x4E594E`, `0x4E69D4..0x4E6A05`). `P4Guarded`'s `__except` unwound past `LeaveCriticalSection`, so the worker kept the lock and the next allocation on any other thread waited for ever. The log ends after the fault lines (the A\* drop on the worker, which owns the lock, still ran); the harness saw the heartbeat frozen for 60 s and stopped the job ("game died at 02:55:30 UTC"), no xcpt file [lock path verified; deadlock inferred from the frozen heartbeat] |
| Same in crash G | crash G's worker fault at `0x4E5220` was inside the same free and left the same lock held [verified site]; there the main thread's AV came first |
| Verdict | ours (0.29.0 room copy `RpVecCopy` for `+0x24` / `+0x34`; the P4 fault path since 0.29.0) |
| Fix (0.32.7, counters v57 unchanged) | `replay.cpp` `RpRoomListsCopy`: `+0x24`, `+0x34` and every `+0x34` element's buffer copied as EA blocks (`0x4E3F90` with the vector's own `+0xC` word, as the game's grow does), empty lists as NULL; `RpLotFree` frees them with EA's free. `p4.cpp` `P4EaHeapUnlock`: after a fault or lazy stop in a clone run, every hold of the EA heap lock the worker still owns is released (logged `P4 FAULT: EA heap lock released`). A fault inside EA's free can still leave a half-done free; this one wrote nothing before its read |
| Tests (offline) | `steerro-test` K7: the game's `RoomGraph_FirstUse` on each clone lot's unbuilt room (built byte 0, one portal, empty `+0x24`, one `+0x34` list whose buffer sits on a `PAGE_NOACCESS` page during the call); the fake EA free refuses and counts a non-EA block. With the 0.32.6 copy: `K7 FAIL (crash H): ... touched a live room buffer`; 0.32.7: 10 rooms built per seed pair, no foreign free, live rooms untouched. Selftest: the fault variant takes a fake EA heap lock before faulting; after the run the lock is free. Seeds 1 and 2 x 3000 `steerro-test ok`, no K3/K6 WARNING; `hook-sites --check` 446 addresses, 0 missing |
| Verify | park 0.32.7, `snap-p4.json` BP then IP, 2x each. Pass: no `P4 FAULT`, no hang, shadow records past plan 5. A `P4 FAULT` line followed by `EA heap lock released` and a game that keeps running = the fault path works; then triage the new fault |
| Effort | ~1.5 h analysis (logs, disassembly), ~1 h fix and tests, ~0.5 h docs: ~3 h; live: 4 runs of ~13 min |

## 11. Crash I (2026-10-22 01:11:05 UTC): a route-event handler with a NULL vtable in the follower's event list, `bp-destroypark-offfirst` on ts3native 0.36.14

Static only (2026-10-22): EA report `xcpt LAPTOP-M15 26-10-22 09.11.05.txt` (registers, stack scan), `probe-out/queue/clean-night-routing-extra-2026-10-22-bp-destroypark-offfirst{.log,-0102-ts3native.log}`, `probe-out/profile/...-offfirst-ab-native.jsonl`, capstone on the Steam exe copy. Ledger docs/51 §216.

### 11.1 Fault

| | Crash I |
|---|---|
| Run | BP, seed 12345, `[Discourage] DestroyPark=1`, `--ab destroypark` off-first (warm-up on 0-120 s, off 120-240, on 240-360, on 360-480, off 480-600); profile start 01:03:54 UTC [verified job log] |
| When | 01:11:05 UTC = 431 s into the profile, **71 s into slice 4 (`dpMode` 1, ON)**, not the last OFF slice [verified: job log `destroypark on` at 01:09:54, ab-native row 3 `dpMode` 1]. The OFF slice before had emptied the graveyard (`p5cFlushed` = `p5cParked` = 127 at 240 s): no ON-to-OFF leftover is involved [verified] |
| Fault | sim thread 25936: `ACCESS_VIOLATION` reading `0x10` at `0x84EAC3` `mov eax, [edx+0x10]`; `edx` = 0 = the vtable word of `ecx` = `0x3D90B098` [verified registers + disassembly] |
| Code | `0x84EA00` (follower `this` = `esi` `0x32548A20`): `0x50ABE0` splices the agent's buffer (`agent+0x68`, `ebx` `0x9786C818`) back into the follower's event list at `this+0x1C`, then walks it: node `edi` `0x97CE7490` -> element `eax` = `[node+8]` `0x3ACB1460` (refcount `+4`, plain dec, deleting destructor at vtable `+0`; byte `+0x24` one-shot; `[node+0xC]` type 3 / 9 / 10 feed the follower counters `+0x174` and level `+0x248` +-1) -> handler `ecx` = `[element+0x1C]` -> `call [[handler]+0x10](element)` (still valid?). The handler's first dword is 0: a freed (or never constructed) block. The element holds the handler raw: no reference is taken here or in `0x849570` / `0x853500`, the two other walkers of the same list [verified disassembly] |
| Path | `Locomotion_Update` `0x83CF52` -> `Locomotion_UpdateAgent 0x957210` (`0x957292`) -> agent step `0x956850` (`0x956C67`) -> `0x9564A0` (`0x95669A`) -> `0x84EA00` [verified EA call stack + call sites]. The previous loop iteration removed an element (return address `0x84EC8E` of its node free still on the stack at `0x43CEFC68`), so the bad element is the second one walked this tick [verified stack scan] |
| Swap window | The agent step first moves the follower's list out (`0x84E900` at `0x956968`: follower `+0x1C` -> `agent+0x68`), runs the follow step `0x84D7E0` (`0x95667F`, many unresolved vcalls), then `0x84EA00` moves it back. In between, the follower's own list is empty [verified disassembly] |

### 11.2 What DestroyPark changes

With the switch on, a destroy during a running job parks one reference (`P5cPark`) and `DestroyById` runs at once (events 5/6, owner callback `0x68EC50` -> `+0x3C`, update-list removal `0x938CA0`, flag `obj+0x28 |= 0x400000`, hash erase, its releases); the deleting destructor (`Object_Destruct`, component destructors) waits for `P5cFlush` [verified code]. In 0.36.14 `P5cFlush` ran at the START / READY / CANCEL polls (`GetOptionHook`, yielding script tasks only: a non-yielding caller plans inline), at save / closing / teardown, **and at every `DestroyById` entry with no job running**. `DestroyById` has 18 callers, several native and mid-update: the locomotion effect list `0x84CE30` (called by `0x84EA00` itself at `0x84EE51` and by the follow family `0x84F2B0` / `0x8504D0` / `0x850E20` / `0x851280`), `Animation_DrainDeferred`, lot unload [verified docs/88 §2 + call sites]. So in 0.36.14 any parked object's destructor could run inside a native caller of `DestroyById`, a place where vanilla never frees a foreign object (vanilla frees an object at its own destroy, or where its last holder releases it). docs/88 §5.1 already banned flush points that can sit inside a native caller mid-update (gate entries); the destroy entry was let through on the argument that an extra holder delaying the free is a vanilla state, which covers *when* the free happens but not *where* [design flaw, verified against the doc].

Counters of the crashed run: 279 parks, all flushed by 360 s, `p5cCountLow` 0 (no double release), `vfRtDestroyOffSim` 0; `p5cAgeMaxUs` 170,093 us in slice 3 (T-G3's 100 ms exceeded: one object parked across more than one job) [verified ab-native]. The on-first twin (`bp-destroypark-onfirst`, same build, 509 parks, ages <= 90 ms) **passed**: no crash [verified jsonl row].

### 11.3 Cause (inferred; two candidates)

| # | Mechanism | For | Against / open | Tag |
|---|---|---|---|---|
| B | **Nested flush**: a parked object's destructor runs at a `DestroyById` entry inside a native caller (the follow step inside the swap window, or a later native destroy), frees the handler (or what owns it), and the element, out of the follower's list at that moment, escapes whatever cleanup the destructor does | the flush is the only new free site; the swap window is exactly where an owner-side cleanup would miss an element | no direct-call chain from `0x84D7E0` to `0x939420` within 8 hops (only through its unresolved vcalls); the handler's class and its cleanup path are not identified | **inferred** |
| A | **Zombie window**: between the destroy body and the deferred destructor (up to 170 ms, several sim ticks) the object is out of the hash and its owner already notified, but its components live and tick; a new element pointing at it is created then, and the destructor (relying on the owner-side cleanup that already ran) does not remove it | the window is new (vanilla's extra holders release within one call); 170 ms age seen in this run | needs a subsystem that registers references to an object after its owner callback; not shown | **inferred** |
| V | vanilla bug unrelated to the park | - | first `0x84EAC3` among the crash reports kept; crash rule: ours until proven | not supported |

What tells them apart: whether the faulting handler is (inside) an object our flush released, and from which flush site. 0.36.19 logs that (below); B is also removed by the fix, so a recurrence with a ring hit at a poll site = A.

### 11.4 Fix and probe (0.36.19, counters unchanged)

- `rtsites.cpp`: the `RT_DESTROY` entry releases parked references **only while the world closes** (`rtClosing`: `ObjectService_DestroyAll` and the shutdown destroys after `RT_CLOSING`). Remaining release points: START / READY / CANCEL polls (yielding script tasks, the IC points from which vanilla's script `Destroy()` frees), `RT_SAVE`, `RT_CLOSING`, `RT_TEARDOWN`. Removes candidate B; the graveyard still empties at the READY poll of the job it parked under (a full graveyard keeps the wait, as before). Applies to P5c's FreeLock windows too (same graveyard).
- `p5c.cpp`: ring of the last 64 releases (object, vtable, count before, flush caller, time); `XcptLog` matches an access violation's registers against it (nearest released object within 0x400 bytes) and logs `P5c: fault register ... released N releases ago by the flush from ...`. A hit with the fix in = candidate A (or a cause B did not cover); no hit = the faulting block was not one our flush released directly (a separately allocated component, or a vanilla free).
- Not done: naming the handler class (`[element+0x1C]` vtable) statically; a live probe of the element's constructor would name it.

| | |
|---|---|
| Tests (offline) | selftest `TestDestroyPark` §2 rewritten: after a job, a native-caller destroy entry releases nothing (3 parked objects stay, canaries intact), the next poll releases them oldest first, the ring names object C for a fault register at C+0x18 and nothing for a stack address; a destroy entry while closing still releases. `selftest ok`; `hook-sites --check` 527 addresses (no new site; 4 pre-existing not in docs/68) |
| Build | `game-copy/ts3native.asi.destroypark-fix`, ts3native 0.36.19 (this branch's 0.36.18 + fix), sha256 `6b1a0cdd37519be7f71fbddfaa26969acc254b7b211c239ee0747a1a755be516` |
| Verify | `tools/harness/queues/destroypark-fix-verify.json` (off-first + on-first as in clean-night-routing-extra.json, clean night). Fixed = 2 clean runs of the queue. Pass also `p5cAgeMaxUs` < 100 ms, `p5cFlushed` within 512 of `p5cParked`, `p5cCountLow` 0 |
| Effort | ~1.5 h analysis, ~20 min fix and tests, ~20 min docs; live 2 x ~25 min |

## 12. Crash J (2026-10-22 ~15:12 PHT): TS3W.exe gone ~10 s into every `[RouteJobPhases]` job (`asi.phases`, `asi.0324`)

- **Symptom**: all 6 jobs with `[RouteJobPhases] Enabled=1` (`route-phases-2026-10-22-*`, `cellmemo-probe-2026-10-22-*`, `routealloc-2026-10-22-*`) lost the process ~10 s after profiling began: no crash report, no xcpt file, `ts3native.log` ends in normal route gate lines. The same `asi.0324` with the switch off (tailunlock, dedupe) passed.
- **Cause [verified]**: `RjpPop` (routephases.cpp) matched the leave thunk's `at` against frame slots top-down with `slot < at` = unwound. 12 of the 15 timed entries end in `ret N`, so `at` = slot + N and the function's own frame looked unwound: the parent's frame was popped and its return address used, so the thunk returned into the parent's caller with the callee's esp. The first nested ret-N return in a worker job hit it; whatever ran next on the corrupted stack ended the process before our filter could report (exact last instruction not captured live [inferred]: wrong esp into the caller, /GS or SEH-chain failure). Offline repro: steerro-test `STEERRO_PHASES=1` on the old code faults at `0x625420` in K8's first plans; the selftest's ret-N pair fails its drop count.
- **Fix**: `RjpPop` searches from the outermost frame for the first `slot <= at` (loadprof's `LpLeave` rule; an outer frame's slot is above the callee's arguments). Branch-into scan of all 15 stolen prologues: none (I-150-2 closed). docs/150 §7 fix note, ledger §250.

| | |
|---|---|
| Tests (offline) | selftest `TestRouteJobPhases` with a `ret 4` site inside a `ret 8` site (old: assert); steerro-test `STEERRO_PHASES=1` seeds 1-3 x 3000 ok (11 of 15 sites, 2560 jobs per seed, `rjpDropped` 0; old: AV); `hook-sites --check`, `check-docs-code` ok |
| Build | `game-copy/ts3native.asi.0326` = master 53bdb56d + fix, sha256 `C13367080FED1473EB925AA7F7B85A8FEBD77B62279E6031A73A51BB4566B63C` |
| Verify | `route-phases.json`, `cellmemo-probe.json`, `routealloc.json` on 0326 (day, 5 min). Fixed = 2 clean runs with the switch on |

## 13. Crash K (2026-10-23 15:30:43 UTC): the sim thread's in-room A\* inside `IC_World_FindPlacesOnShoreline` without `+0x918` while a route job runs, `ip-boat-exit-plandrain-ab` on ts3native 0.36.36 (`asi.0342`)

Static only (2026-10-23): EA's report `xcpt <machine> 26-10-23 23.30.43.txt`, `probe-out/queue/overnight-1023-2026-10-23-ip-boat-exit-plandrain-ab-1454-ts3native.log`, capstone on the Steam 1.67 exe copy, `routegate.cpp`. The PLAN notes of 2026-10-23 call it "crash-F frames without P4" (§8 has the same frames). Ledger docs/51 §309.

| | Crash K |
|---|---|
| Report | ACCESS_VIOLATION reading `0x00000000` with EIP 0; call stack `0x0061E6E0`, `0x00633599`, `0x006343B0` (then two non-code words) [verified report] |
| Run | repro `ip-boat-exit-plandrain-loop` (IP, houseboat exits, placement batches, 3 foreign `ReplanFromPosition` plans), `[Discourage] PlanDrain` A/B; `route snapshot P4 off`, so worker jobs plan on the live P/Q and the live A\* pools `0x11CEF50` / `0x11CEF68` / `0x11CEF90` / `0x11CF448`; last job logged: `long job 236 ms, A10 foreign START, IC kind 3` [verified log] |
| Where | `0x61E6D9 mov eax,[edx+0x10]; call eax` in the in-room A\* `0x61E500` on the open list's front node (`Q+0x18`): the node's vtable slot is 0 [verified disassembly]; node reset or freed under the search by a second thread [inferred, as §8] |
| Caller chain | `IC_World_FindPlacesOnShoreline 0x78C440` (call at `0x78C54A`) -> `0xC75920` (call `0xC7630A`) -> `LotSearch_Entry 0x640E00` -> `0x633FA0` -> `InRoomPlan 0x632E40` -> in-room A\* `0x61E500` on `Q = [P+0xBC]` (`0x633579`), the game's only `cAStarSearch` [verified: E8 scan of every `0x640E00` caller (3 inside `Route_PlanLocked`, plus `0xC7630A`), `0xC75920`'s only caller `0x78C54A`, IC table reference; docs/62 `ic-safety.csv` row 1441: PROXY, sync, UNSAFE]. The boat exit reaching FindPlacesOnShoreline fits the repro [inferred: the upper frames are lost] |
| Why unlocked | no `[RouteGate]` site covered `0x78C440` / `0xC75920` / `0x640E00`. Only the leaves `0x63D2F0` (site 2) and `0x628A90` (site 12) lock or block job starts, each for its own call; between leaves and during `0x61E500` the sim held nothing and the worker could START a job on live P/Q [verified routegate.cpp `RgEnter` / `RgLeave`] |
| Our code on the path | none patches the faulting path; the race needs our async route jobs (any owner) on live P/Q [verified] |
| Verdict | ours: `[RouteAsync]` jobs and a sync IC on the same live planner, not PlanDrain [inferred] |
| v0.1.4 exposure | shipped config (`Kinds=0`, `Enforce=1`, P4 off): own-Sim `Route.Plan` jobs run on live P/Q and can overlap a shoreline IC, so v0.1.4 can crash here too, rarely; 2 of 706 logged runs ever show these frames. v0.1.5 candidates (`ForeignKinds=4`, `FallbackAsync`, `M1Retry`) put more and longer plans on the worker [inferred] |
| Fix (ts3native 0.36.37, counters v108) | gate site 16 (`kRgSites` index 15) at `0x78C440` (prologue `55 8B EC 83 E4 F0`, 6 bytes [verified]), coarse like `IC_World_GetConnectedRoomsImpl 0x7929F0`: an outermost non-worker entry during a job waits for `+0x918` through `LockAcquireHook` (which serves the job's host calls, docs/159) and holds it for the IC; with no job its frame keeps job starts out (`g_rgOffSimOpen`) until the IC returns. On with `[RouteGate] Enabled=1` like the other 15 sites (all or nothing), no new switch. Counters `rgUnlocked3` (+0x45C4) and `rgJob3` (+0x45C8). P4 D2 (rebuild writer window) stays on sites 13 and 14 only |
| Cost | the IC was seen in 76 of 629 logged runs (first-seen lines, count per run unknown); worst case one sim wait up to a job's length (`FbJobCapMs` 300) [inferred] |
| Deadlock check | same model as the existing coarse gates: the wait is `LockAcquireHook`, which pumps the job's host calls; the IC body never waits on the worker [inferred] |
| Tests (offline, not built yet) | selftest `TestRouteSites` (site 16 counts in v108, `rgJob3` during a job), `TestRouteEnforce` (site 16 waits for the job's hold and holds `+0x918`; no job = off-sim frame), the stub loop in `TestRouteGate`; `hook-sites --check` |
| Verify | build (`build.cmd out-crashh`), selftest ok, then repro `ip-boat-exit-defer-loop` 2 clean runs on the new build with release defaults; pass = no crash and `rgUnlocked_findPlacesOnShoreline` > 0 (the site is reached; `rgJob_findPlacesOnShoreline` > 0 also shows a wait happened), and `rgGateWaitMaxUs` not above the job cap. Fixed = 2 clean runs (crash-cause-before-fix rule) |
| Effort | ~1 h analysis + ~45 min fix; live: build ~10 min, 2 runs of ~13 min |

## 14. Crash L (2026-10-24 18:35-19:26 PHT, 5 crashes in 6 loads): main-thread draw pass with Apex Radiance 2.15.3, camera pan over streaming lots

Full triage in docs/186. Job: Apex runner file-list-cache camera pan over 8 lots on a copy of an SV save; four crashes on ts3native 0.36.8 + P5 ini, one on 0.36.37 + release ini (`probe-out/apex/triage-B-noprof-ts3native.log`).

| | Crash L |
|---|---|
| Faults | `0x68EEF0` read `0xE0` (`this = 0x20` in the model part draw `0x6F6250`); `0x6C93D0` read `0x44` (NULL resource of member `+0x210` in object draw `0x6FA0B0`); `0x71D56E` write `0x2AC` twice (Swarm effect list draw `0x71D440`, entry instance `+4` = 0); `0x68FDB4` read `0xF` (`0x68FD80`, shader binding table `+0x50` = `0xFFFFFFFF`) [verified disassembly + reports] |
| Path | frame loop -> `Renderer_DrawMainRenderSets 0x6F0DB0` -> draw list `0x6EE5E0` (virtual call `0x6EE872`) or the effect list `0x71D440` [verified] |
| Apex frame | `asi+0x292BE4` = `RigTracker::ModelDrawHook` (pass-through detour of `0x6F6250`), live in 2 of 5, stack residue in 3 [verified] |
| Our code on the path | none: no enabled 0.36.37 hook in the renderer, scene graph, effects or materials; none frees or parks objects (`DestroyPark=0`) [verified log + `hook-sites.ts`] |
| Verdict | Apex side or a game race exposed by Apex's camera-motion features (`SceneNodeBudget`, `LotLightingMotion`), not ours [inferred]; the running "Apex alone" job and one-switch runs (docs/186 §5) decide |
| Fix | none from us; draft issue for Apex in docs/186 §6 (not sent) |

## 15. Crash M (2026-10-25 02:08 UTC): a transform parent our P5c flush had freed 33 s before, plus the audio-thread erase crash, `ip-p6fix-ab` on ts3native 0.36.57 (`asi.p6fix`)

Static only (2026-10-25): `probe-out/queue/p6fix-verify-2026-10-25-ip-p6fix-ab{.log,-0204-ts3native.log}`, chain log `evening-1024b.out`, capstone on the Steam exe copy. No EA xcpt report, no `[CrashReport]` (off). The harness's `TypeError: fetch failed` is the probe losing the process (probe log: `detached: process-terminated`).

| | Crash M |
|---|---|
| Run | IP, in-load ABBA P6 off/on, arm **off #1** (`routesnapplan` 0) during the Go Here crowd + build/live replan repro; `[RouteSnap] FreeLock=1` (P5c window parks), `RecsUnlocked=1` [verified log] |
| Fault 1 | audio-style thread 20296: `C000001D` (illegal instruction) at heap `0x1909C554`; stack refs `0x5EE241 0x8B901E 0x8BFD0A 0x868E87 0x866BDB 0x8B2B3A 0x8B2A00` = the docs/157 §11.1 audio crash path: `0x5EE23A` calls vtable slot 1 of a hash node's `+0x10` object whose vtable now points into the heap [verified stack + disassembly] |
| Fault 2 | sim thread 5032 (routing lock owner): access violation reading `0x14` at `0x958944` `mov edx,[eax+0x14]`, `eax` = vtable 0 of the object `0x952560` returned from the slot list (`+0x48`) of the parent object `[this+0x30]` in `0x958560` (transform world matrix, recursive through `0x958EE0`) [verified disassembly] |
| Ours | `P5c: fault register ecx 4323C800 is +0xC0 into object 4323C740 (vt 01042CA8, count 1 before) released 6 releases ago by the flush from ts3native+0x1EFB9` = the START / READY poll in `GetOptionHook` [verified disassembly of `out-p6fix`; sha differs from `asi.p6fix`, so inferred for the deployed file]; the logged age was a format bug (`%lld` of a LONG), real value 0x01F9DF75 = 33.1 s [verified] |
| Correlate | ErrorTrap `ScriptError ... 10-07-49` (02:07:49 UTC): "Destroyed Object Found: PlateServing" [verified file; link to the object inferred] |
| Cause | docs/67 §11.3 **A (zombie window)** comes back with the 0.36.19 fix in: a child still parented (raw `+0x30`) to an object our flush freed, the free being ours (count 1) [inferred]. Not P6 (off in that arm) |
| Release exposure | none: v0.1.5 / v0.1.6 inis ship `[Discourage] DestroyPark=0` and `[RouteSnap] FreeLock=0` (code default 0), so `P5cPark` never parks and `P5cFlush` has nothing to free [verified ini + code] |

### 15.1 Logging (0.36.65)

- `p5c.cpp`: with `[CrashForensics] Enabled=1`, `P5c park:` and `P5c final release:` lines (first 4096 each) with object, id, vtable, count, flags (destroyed bit), resource key, park age, job state; the released ring keeps id, key type and park age; `P5cRelDump` writes the whole ring once on a fault in TS3W code or any illegal instruction; the fault line prints the age correctly.
- `crashev.h` (OurEvents=1): tags `p5c-park`, `p5c-rel`, `xform-bad`.
- `crashfx.cpp` (Guards=1): check-only entry guard at `0x958560` (9-byte prologue, no branch into it [verified capstone]): parent `[this+0x30]` not vt_Object / building base or unreadable (freed), refcount < 1, or destroyed bit; `crash forensics: XFORM BAD` line (first 16 per kind) with transform, key, parent words, caller, our-events and P5c ring lookups, before the game reads. The dump line adds the three counts. The audio path is the existing `0x5EE1E0` erase guard (Guards=1).
- `ts3native.cpp` `XcptLog`: every logged exception also logs all registers.
- Rerun: `tools/harness/queues/p6fix-ab-rerun.json` (`ip-p6fix-ab` only, same settings, `[CrashForensics] Enabled=1 Guards=1 OurEvents=1`). Fixed = 2 clean runs; a guard hit names the object before the fault.

## 16. Crash N (2026-10-25 04:49:26 UTC): the sim thread's package probe reads a released DBPF database index, and the audio thread walks a broken list node in the same heap area, `ip-p6int-p6-ab` on ts3native 0.36.65 (`asi.p6int`)

Static only (2026-10-25): `probe-out/queue/p6-integration-2026-10-25-ip-p6int-p6-ab-0427-ts3native.log` (fault lines near line 2428), capstone on the Steam exe copy. `[CrashForensics]` off (timing rung), so no P5 heap ring and no guards. No EA xcpt report read.

| | Crash N |
|---|---|
| Run | IP, p6-integration ladder rung 1, in-load ABBA, arm **off #29** (P6 off) during the build/live replan step after the crowd "go home" step; `[RouteSnap] FreeLock=1`, `RecsUnlocked=1`, `ReleaseLock=1`, `[HitchAttr] Holders=1` [verified log + queue] |
| Fault 1 | sim thread 4176: access violation reading `0` at `0x72DBDA` `mov esi,[edx+eax*4]` in `DatabaseIndex_Contains 0x72DBD0` (thiscall, `ecx` = index `0x3D1F2110`; `[ecx+4]` bucket array = 0 and `[ecx+8]` bucket count = 0, so the end-bucket read hits NULL) [verified disassembly + registers] |
| Fault 2 | thread 37440 (audio system thread, start `0x8B2A00`): access violation reading `0x2F6` at `0x8B315E` `mov eax,[ecx]`: the loop at `0x8B3140` walks the intrusive list at audio system `+0x259F0` (next `+0`, object `+8`) and node `esi` `0x3D21C440` holds `0x2F6` as its object [verified disassembly]. Same thread and outer stack as Crash M fault 1 (`0x868E87 0x866BDB 0x8B2B3A 0x8B2A00`), different leaf |
| Heap | the faulting index `0x3D1F2110` and the audio node `0x3D21C440` are 0x2A330 bytes (~170 KB) apart [verified registers] |
| Ours on the path | no ts3native hook in `0x72C000`-`0x736000`, at `0x4AFFC0` (`[Verify] pkgSource` is not on in this ini) or at `0x8B3140`. Shared code only: the `Lock_Acquire` / `Lock_Release` detours (the database lock `D+0x40` ends in `g_lockOrig`: `LockAcquirePlain`, `HoAcquire` and `P5bLock` change only `+0x918` [verified source]) and the decompress hook (`0x4EC065`, every run since 0.36.x) [verified log + `node tools/hook-sites.ts --check`] |
| P5c | no `ecx` / `esi` / `edi` / `ebp` in the released ring dump (64 of 783, newest 16.3 s ago) [verified log]; the P5 heap ring was off |
| Release exposure | none known: `FreeLock` and `RecsUnlocked` are 0 in `ts3native.ini` (code default 0) [verified ini]; v0.1.5 / v0.1.6 ship `FreeLock=0` (§15) |

### 16.1 The code [verified disassembly, Steam 1.67]

- **Stack** (fault 1, scanned code words): `0x7D8126` (a caller of ResourceMan slot `0x44`) -> `0x4AFDB1` (ResourceMan slot `0x40` thunk) -> `GetPackageSource 0x4AFFC0` (`0x4B0011` = return of its probe call). For each registered database it **releases** the ResourceMan lock `+0x48`, calls the database's slot `0x34` with `(key, 0, 1, 6, 1, 0)` and takes the lock back. The database pointer is not AddRef'd across the probe.
- **Slot `0x34` = `0x7345D0`** (DBPF database `D`, vtable `0xFFE078`; outer object `O = D - 8`, vtable `0xFFE0D0`; `esi` `0x0F4E41A8` at the fault = `D`): fast path when args 2 and 6 are 0: `0x72C6C0(1)` = `Lock_Acquire(D+0x40)`, read `[D+0xB0]` (the index), `Contains(key)`, `Lock_Release`. No AddRef of the index: the D lock is what keeps it alive here.
- **DatabaseIndex** (alloc name `ResourceSystem/DatabaseIndex` `0xFFD980`, 0x24 bytes; ctor `0x72DB40`: buckets = `0x114C900` (the shared empty bucket array), count 1, refcount `+0x20` = 0): `AddRef 0x72D890`, `Release 0x72DB80` (`lock xadd [+0x20],-1`; at 0 it frees the nodes `0x6258F0`, the bucket array when count > 1, and the object through `EA_Free 0x4E3F70`). A live index never has bucket count 0 or a NULL array, so `0x3D1F2110` was freed or overwritten when the sim thread read it.
- **Writers of `D+0xB0` (`O+0xB8`)**: create `0x734450` (O slot `0x14`, under the D lock); the open path `0x734710` (D slot `0x50`: the first opener re-opens the file and drops the index **under** the D lock); `0x7351E0` (hands out an AddRef'd index under the lock) and `0x735380`. **Drops without the D lock**: `0x734520` (D slot 8, after `0x72C6A0` closes the file) and `0x7343C0` (O slot `0xC`, when the package file's size or time changed). Handed-out references are released at `0x735099` / `0x7350FB` / `0x735129`.

### 16.2 Suspects (ranked)

| # | Mechanism | For | Against / open | Tag |
|---|---|---|---|---|
| 1 | **Heap reuse or corruption in that area**: something freed or overwrote memory the game still owned, so two unrelated EA objects ~170 KB apart broke at once on two threads | two faults on two threads in the same instant, both "object contents are garbage", both in `0x3D1Fxxxx`-`0x3D21xxxx`; the audio thread also faulted in Crash M (`FreeLock=1`, `RecsUnlocked=1` both times); our P5c flush and the RecsUnlocked consumer (`InsFreeInPlace` footprint copy frees, replay frees through `EA_Free`) are the new free sites of these runs | no P5 heap ring in this run (CrashForensics off); the P5c released ring has no register match; heap corruption by the game itself not excluded | inferred |
| 2 | **EA race: index dropped without the database lock** (`0x734520` close or `0x7343C0` file changed) on another thread while the sim thread's probe holds the D lock and reads it | the two lock-less drop sites are real [verified]; the probe holds only the D lock and no index reference | needs a close or refresh of a mounted package during play (who calls D slot 8 / O slot `0xC` in live mode is not mapped); explains fault 1 only, not the audio node | inferred |
| 3 | `GetPackageSource` probes a database that is being destroyed (no AddRef across the unlocked probe) | the ResourceMan lock is released around each probe [verified] | `D` at `0x0F4E41A8` is an early (load-time) allocation, and its lock and `+0xB0` were usable at the fault | inferred, weak |
| 4 | vanilla, unrelated to our build | - | crash rule: ours until proven | not supported |

Compared with Crash M: same run family (P5c `FreeLock=1` + `RecsUnlocked=1`) and the same audio thread on the second fault. Crash M's sim fault was a P5c-freed transform parent with a ring hit; here the sim fault is in resource code with no P5c ring hit, so candidate A (zombie window, §11.3) does not explain fault 1 directly. If suspect 1 holds, M and N may share one cause: a free of ours that the game still references, landing on whatever reuses the block.

### 16.3 Logging round (0.36.67)

- `crashfx.cpp` `[CrashForensics] DbIndexLog=1` (default off, no counters): a record-only detour at `Release 0x72DB80` (7-byte prologue, no branch into it [verified capstone]) puts every index release in a 1024-entry ring (index, refcount before, database from the caller's `esi`, whether this thread holds the D lock, thread, caller). A check-only detour at `Contains 0x72DBD0` (9-byte prologue, one caller `0x7345FD`) logs `crash forensics: DB INDEX BAD` (bucket array 0, count 0 or refcount < 1; first 16) with the index's ring history and its P5 heap / P5c ring entries, before the game reads. Hook overlap: none known; no S3SS, S3PP or Apex site in `0x72Dxxx`, Apex's resource lookup caches sit above the database and can only skip `Contains` calls [inferred] (docs/68 row `[CrashForensics]` DB index log). The fault dump adds the release and free counts (frees without the D lock separately), every fault register found in the index ring and the newest 8 frees.
- With `Enabled=1` (`HeapCheck` default 1) the existing P5 heap ring and double-free check cover suspect 1: a ring hit on `ecx` / `esi` / the fault address names our free. `Guards=1` keeps the `0x958560` parent guard and the `0x5EE1E0` audio erase guard of §15; `OurEvents=1` the P5c park / release tags.
- Rerun: `tools/harness/queues/crashn-rerun.json` (`ip-p6int-p6-ab-crashn` only, same settings, `asi.crashn` = `out-crashn`, `[CrashForensics] Enabled=1 Guards=1 OurEvents=1 DbIndexLog=1`). Read: a `DB INDEX BAD` line or an index free with "D lock NOT held" = suspect 2 (the caller names `0x734537` close or `0x73440E` refresh); a P5 heap ring hit on the fault registers = suspect 1, ours; neither, with a crash = widen to an EA heap walk around the fault address. Fixed = 2 clean runs.

## 17. Crash O (2026-10-25 11:15:06 UTC): a main-thread wild call into the heap and the sim thread's scene-graph lot lookup on a node with a garbage vtable, `ip-p6int-hold2-ab` on ts3native 0.36.67 (`asi.p6meas`)

Static only (2026-10-25): `probe-out/queue/p6-integration-2026-10-25-ip-p6int-hold2-ab{.log,-1108-ts3native.log}` (fault lines 992-1060), chain log `evening-1024b.out`, capstone on the Steam 1.67 exe copy and on `out-p6meas/ts3native.asi` (sha256 `83816d93...` = the deployed `asi.p6meas` [verified]; loaded at `0x70F00000`). EA's `xcpt ... 26-10-25 19.15.06.txt` is 0 bytes (the process died while writing it). `[CrashForensics]` off (timing rung): no P5 heap ring, no guards.

| | Crash O |
|---|---|
| Run | IP, p6-integration ladder rung 3 (first run where `holdkeyed=2` really took effect), in-load ABBA, arm **on #7**: `native_set` reply `holdkeyed 2`, `p6warm 2` at 11:15:04; crash 3 s after the `crowd_go` step (30+ Go Here plans in one tick) [verified log]. Arm 1 is the only arm with gate-11 waits (`p6 waits arm 1 gates: 0 1320 10 753 11 123 12 5894`) [verified log]. `[RouteSnap] FreeLock=1`, `RecsUnlocked=1`, `InsFreeInPlace=1`, `ReleaseLock=1`, `[Discourage] DeferFootprint=1`, `DestroyPark=0`; no Apex (`compat: Apex Radiance not loaded`), S3SS + S3PP + DXVK [verified log + queue] |
| Fault 1 | main thread 27964: `C000001D` (illegal instruction) at heap `0x9A6FA8F6`, `eax` `0x9A6FA8F0` = eip - 6, `ecx` `0x38A9B0A0`, `ebx` `0x38A9B080`, `edx` = `edi` `0x3D26F240`, `esi` `0x42EEBAC0` [verified log]. Stack word `0x50ED8E` = return of `call eax` at `0x50ED8C` after `mov edx,[ecx]; mov eax,[edx+10h]` in `0x50EB20` (which also stores `ecx` at `[esi+54h]`): a virtual call (slot 4) on an object whose vtable slot points into the heap; caller `0x50B2ED` (ret `0x50B2F2`), further words `0xEC9F93` (a `call edx` = vtable `+0x30` in `Frame_RenderAndPresent 0xEC9F00`), `0xECBD71` [verified disassembly]: the main thread's render frame. Object kind not named [open] |
| Fault 2 | sim thread 15948 (`sim 15948` in the route gate lines; routing lock owner): access violation reading `0xB07B3BD3` at `0x00C5FA93` `mov eax,[edx+40h]` in `SceneNode_FindRecursive 0xC5FA60`, `esi` = node `0x3F9F1C00`, `edx` = its vtable word `0xB07B3B93` (not a pointer into `.rdata`), `ebp` `0x08F30053` [verified log + disassembly] |
| Sim chain | `ts3native+0x68B77` (design U `UsfHook` pass branch: `lock inc` `usfPass`, then the original through the trampoline pointer with `ecx` = world; matches `discourage.cpp` lines 421-424 [inferred: no map file, shape match]) -> `RoutingWorld_UpdateSimFootprint 0x833560` (call `0x82CBF0` at `0x8335EA`) -> `0x82CBF0` (call `0x82C120`, ret `0x82CC20`) -> `0x82C120` (call `WorldManager_FindLotByIdTyped 0xC62D40`, ret `0x82C1AE`) -> `WorldManager_FindLotById 0xC60D30` (loop over `WM+0x9C`, ret `0xC62D55`) -> `SceneNode_FindRecursive 0xC5FA60` root (ret `0xC60D76`) -> the same on a child of a type-2 node (ret `0xC5FACD`) -> fault [verified disassembly of every return site]. So the bad node is a child in the world manager's scene list, not a routing object |
| Ours on the path | sim: only the `UsfHook` pass-through (the game's own footprint update, run as today) [inferred above]; no ts3native hook on `0x82CBF0`, `0x82C120`, `0xC62D40`, `0xC60D30` or `0xC5FA60` [verified source grep; Apex's `ObjectLookupIndex` reads these but Apex was not loaded]. Main: `0xEC9F93` is inside `Frame_RenderAndPresent 0xEC9F00` (render frame, vtable `+0x30` call at `0xEC9F91`); our only byte there is the `[FgRender]` SleepEx nop at `0xEC9FD1`, after the call; no ts3native site at `0x50EB20` / `0x50B2xx` [verified source grep] |
| HoldKeyed=2 sites | none on either stack: sites 1, 2, 10, 11, 15 are the goal-step lot planner, `RoomGraph_FirstUse 0x63D2F0`, goal step `0x75C2D0` / `0x760BFF`, `IC_World_GetConnectedRoomsImpl 0x7929F0`, `IC_World_FindPlacesOnShoreline 0x78C440` (docs/189 §9); no return address in `0x63xxxx` / `0x75Cxxx`-`0x760xxx` / `0x78Cxxx` / `0x792xxx` on the scanned 8 words of either thread [verified log]. An admitted gate holds the real `+0x918` while a lent window runs; the faulting call took the `rgOwnerTid == me` or drain pass of `UsfHook`, which fits the sim owning `+0x918` at the time but does not tell which frame [inferred] |
| P5c | no register of either fault within any of the last 64 released objects (nearest `0x19BAD0` below `esi`); the newest release was 1.2 s before, 122 releases in the session, 58 not listed [verified log] |
| Release exposure | none known: `FreeLock` and `RecsUnlocked` are 0 in `ts3native.ini` and the v0.1.5 / v0.1.6 inis (§15, §16) [verified ini] |

### 17.1 Verdict

Same signature as Crash M (§15) and Crash N (§16): **two threads hit two unrelated EA objects with garbage contents in the same instant** (M: audio wild call into the heap + a P5c-freed transform parent; N: DBPF index + audio list node ~170 KB apart; O: main-thread wild call through a heap vtable slot + a scene node with a non-`.rdata` vtable). All three runs had `FreeLock=1` + `RecsUnlocked=1` + `InsFreeInPlace=1`; M and N crashed in arms with `holdkeyed` 0, O in a `holdkeyed` 2 arm [verified logs]. So:

1. **HoldKeyed=2 is not the cause on its own** [inferred, strong]: the family crashes without it, and no re-keyed site's code is on either stack. It may raise exposure by timing (more sim work under the real `+0x918` inside lent windows, more overlap with the worker's clone and replay frees) [inferred, not measured]. Rung 2 (`hold1`) passed, one run.
2. **Leading suspect stays §16.2 #1: heap reuse from a free of ours** (P5c flush or the RecsUnlocked / InsFreeInPlace replay frees) that the game still references [inferred]. No direct evidence in this run (no heap ring, no P5c register hit). Suspect §11.3 A (P5c zombie window) fits O's sim fault only if the scene node was a P5c-freed object still linked under a lot (the transform-parent pattern of M); the ring says no for the last 64 releases.
3. Not a game bug until proven (crash rule).

No fix is clear: a logging round.

### 17.2 Logging round (0.36.71, no counters)

- `crashfx.cpp` `[CrashForensics] SceneTreeGuard=1` (default off): check-only detour at `SceneNode_FindRecursive 0xC5FA60` (7-byte prologue `53 55 56 8B 74 24 10`, callers `0xC60D71` and `0xC5FAC8` only, no branch into the prologue [verified E8/E9/Jcc scan]; `InstallDetour` skips a patched prologue, e.g. Apex). A node whose vtable is outside TS3W.exe `.rdata` or unreadable logs `crash forensics: SCENE NODE BAD` (node, parent = the caller's `esi`, searched id, caller, thread, P5 heap ring, our-events ring, P5c ring; first 16) before the game reads it. ~5 ns per visited node.
- `CfOnFault` and `XcptLog` (`ts3native.cpp`) now also take `EXCEPTION_ILLEGAL_INSTRUCTION` (a wild call anywhere, eip in the heap): the dump uses eip as the fault address (P5 heap ring lookup on it), logs `[esp]` (the call site) and `ecx` with its vtable word, and `P5cRelMatch` runs on its registers. Before, Crash O's main-thread fault produced no forensics dump at all (AV only, TS3W `.text` only).
- Selftest: `TestCrashForensics` adds a fake wild call in a freed ring block (dump + 2 ring hits) and the node check on dummies (`.rdata` vtable passes, garbage and unreadable count, NULL skipped).
- Rerun: `tools/harness/queues/crasho-rerun.json` (`ip-p6int-hold2-ab-crasho` only, same settings as rung 3, `asi.crasho` = `out-crasho`, `[CrashForensics] Enabled=1 Guards=1 OurEvents=1 DbIndexLog=1 SceneTreeGuard=1`, `noiseCheck` false, `minCounters` 131). Read: `SCENE NODE BAD` names the node and its parent; a P5 heap ring or P5c hit on the node, `ecx` or eip = ours (that free's tag names P5c flush vs replay); a crash with neither = an EA heap walk around the fault addresses next. Fixed = 2 clean runs. If the rerun is clean, an isolating pair (`RecsUnlocked=0` + `InsFreeInPlace=0` vs `FreeLock=0`) on the same rung splits the two free families (not queued).

| Build | `game-copy/ts3native.asi.crasho` = `native/ts3native/out-crasho` (0.36.71), sha256 `5A77EAEDB18AEC48A925BE5B4F6AB58EF325AEA9A90C47C66FF17831CEFEDFCC`; selftest ok, `selftest-all` 112 PASS; docs/68 row + `apex-sites.csv` C2 for `0xC5FA60` |
| Effort | ~1 h analysis, ~20 min logging code, ~15 min build; live: 2 runs of ~25 min |

## 18. Light forensics in every run (0.36.72, Rodney 2026-10-25)

Crashes M, N and O all came in timing runs with `[CrashForensics]` off, and every logging rerun (§15.1, §16.3, §17.2) was clean, so no run had forensics at the first crash. Rule: timing runs keep the light parts on; the guards stay opt-in.

| Part | Where it runs | Per call [inferred] | Calls/s [inferred from counters/logs] | Class |
|---|---|---|---|---|
| P5 heap ring (`CfRec`: every EA new/free of the P5 clone code, `g_rpUse` acquire/release) | our own code, route worker + the cut | ~30-60 ns (one `InterlockedIncrement`, one QPC, 8 stores) | thousands/s at most (InsFreeInPlace 4351 copy frees in 300 s, docs/157 §11.7); 0 with `[RouteSnap]` off | light |
| Heap check (`HeapCheck=1`): chunk header + next chunk bit before each of **our** frees | our frees only, no walk | 2 reads | same as the frees | light |
| P5c released ring (64) + `P5c park:` / `final release:` lines (first 4096 each) | our P5c flush | ring ~50 ns; a log line ~5-20 us | 122 releases in Crash O's session; 0 with `FreeLock=0` | light |
| Our-events ring (`OurEvents`, crashev.h, 8192) | our destroy gate, deferrals, refcount holds, save steps, route jobs | ~30-60 ns | a few hundred/s | light |
| Fault dump (`CfOnFault`: AV in TS3W `.text`, any illegal instruction; first 4) | exception time only | - | 0 in a clean run (the 3 start-up AVs in other modules are skipped) | light |
| `Guards=1`: `0x5EE1E0` map erase, `0x7B0A00` array clear, `0x958560` transform parent | detours on shared game code, every thread | ~5-10 ns | erase not measured (~1 ms/s at 100k/s); transform parent per world-matrix update, thousands/s while Sims move | heavy |
| `DbIndexLog=1`: release ring `0x72DB80` + Contains check `0x72DBD0` | detour on every package probe of a resource lookup | ~20 ns | tens of thousands/s while streaming (~0.2-1 ms/s) | heavy |
| `SceneTreeGuard=1`: `0xC5FA60` node check | detour per visited scene node of every lot lookup | ~5 ns | not measured (~0.1-1 ms/s sim) | heavy |
| `DrawGuards` / `EffectLog` / `ObjResLog` (docs/186) | main-thread draw / Swarm / SceneModel paths | 1-80 ns | up to 50k per frame | heavy |

- `crashfx.cpp` `[CrashForensics] Light=1` (ini default 0, so the release ini is unchanged): `g_cfOn` + heap check + `g_ceOn` (our-events ring) + the dump, **no** detour; `cfReady` bit 16 (and `cdReady` bit 16, our-events on); start line `crash forensics: light (docs/67 §18): ...`. `Enabled=1` installs everything as before (the light parts included).
- Harness: `queue.ts` `lightIni()` adds `CrashForensics.Light=1` to every job's ini (timing jobs too; not worldimage captures, not release tests: a job on a release asi `game-copy/ts3native.asi.rel*` or with `"releaseDefaults": true`, which `release-check.ts` now writes, runs the shipped ini as is); a job sets `CrashForensics.Light: 0` to drop it. Builds before 0.36.72 ignore the key. `hitch-ab.ts toolsOn` prints `CrashForensics.Light` (light, timing yes, taken off as 0 until measured) and `CrashForensics.<switch>` for each guard switch under `Enabled=1` (all heavy in `docs/data/tool-costs.json`: a timing verdict with any of them is invalid).
- Estimate: light set < 0.2 ms/s in all, sim thread < 0.05 ms/s [inferred, not measured]. Cost proof: `tools/harness/queues/forensics-light-cost.json` (BP, two-load ABBA off-1, on-1, on-2, off-2, 10 min each, lean profiler, release defaults; Light is start-time only). Pass: it/s and sim wait within the noise band, no hitch-count increase at 100 / 300 / 1000 ms. Also the pair `bp-tc-cflight-*` in the parked `tool-cost.json` (docs/168 §9).
- What a first crash now shows without a rerun: the dump (fault + registers against the P5 heap ring, P5 state, ring tail), the P5c released ring and park lines, our-events ring hits, any `HEAP` double-free line. Not shown: a guard line before the fault (needs `Enabled=1`).
- Build: `native/ts3native/out-flight` (0.36.72, master de052b30 + this branch: p6meas counters v131, MemDiag, SceneTreeGuard) -> `game-copy/ts3native.asi.flight`, sha256 `4F13C458A50BEEEE28C31A48EBE9ABBFE57C1637543599272187551AE0DFF03B`; native selftest ok, `selftest-all` 113 PASS (2026-10-25 12:08 UTC, queue held). P6 ladder rungs ask + kinds run on it.

## 19. Crash P (2026-10-26 02:01:23 and 02:02:34 UTC): Mono `InitializeArray` on a NULL field handle from a synthetic scripted-CC clone, `bp-ccs-load` / `bp-ccs-cycle` on ts3native 0.36.84 (`asi.allocsites2`)

| | |
|---|---|
| Report | ACCESS_VIOLATION reading `0x00000010` at `0x00E7A349`, stack `0xE591D4` <- `0xE5A48E` <- `0xE5A668` (EA `xcpt LAPTOP-M15 26-10-26 10.01.23.txt`, same for `10.02.34`) [verified] |
| When | ~18 s after launch, before the main menu, both jobs with the set `game-copy/cc-synth/cc-script-100` (100 S3SA clones); the no-CC job before them passed [verified: chain log, queue result] |
| Code | `0xE7A330` = the `RuntimeHelpers.InitializeArray` IC (IC tables: name `0x10B546C`, function `0x10B5E04`); `0xE7A349 mov eax,[edx+0x10]` reads `field->data` of the second argument, which is NULL. The caller is the mint interpreter's native call path (`0xE591CF call 0xD70AC0`) under `interp_runtime_invoke 0xE5A600` [verified disassembly] |
| Cause | Clone IL `ldtoken field [Sims3GameplayObjects]'<PrivateImplementationDetails>{B044CCB2-...}'::'$$method0x...'`. The installed simler90 core mod replaces Sims3GameplayObjects / Systems with its own builds, whose `<PrivateImplementationDetails>` GUIDs differ, so the field ref resolves to NULL and the clone's array initializer (a `.cctor` run at script start) faults [verified: GUIDs in simler90's extracted DLLs; inferred: which of the 17 clones ran first]. Our native code is not involved (the fault is in EA's Mono IC on EA's call path; `[MemDiag] AllocSites` hooks no Mono code) [inferred from the stack] |
| Owner / fix | Ours, the generator `tools/cc-gen-script.ts`: each clone now carries its own copy of the referenced fields and data (`pidSubset`). New set `cc-script-100b`, all 68 blobs verified byte-equal after an ildasm round trip; queue `cc-script.json` points at it (docs/200 §8.1) |
| Note | A real script mod that refers to EA's compiler-generated names breaks the same way under a core mod. The game gives no ScriptError for it, only this crash |
| Effort | ~40 min analysis, ~20 min fix and regeneration; live: the rerun of `cc-script.json` (~35 min) |

## 20. Crash Q (2026-10-26 02:43:46 UTC): not a crash; the sim thread blocked over 60 s in EA's synchronous Library lot placement, `bp-cc-lots` on ts3native 0.36.84 (`asi.allocsites2`)

| | |
|---|---|
| Report | `FAIL: game died at 02:43:46 (agent not answering for 60 s (heartbeat frozen))`; the harness killed the game at 02:44:47. No EA xcpt file, no WER dump and no `ts3native.log` crash section after 02:37 [verified] |
| Hang, not crash | TS3W.exe stayed alive until the kill: `memory.csv` samples run to 10:44:40 PHT, the main thread drew 200-380 frames per 10 s up to 02:44:47 (`*-1920-frames.csv`). The sim thread stopped: the last `*-1920-seconds.csv` row before the kill ends ~02:43:40 after a 2.9 s task iteration, then nothing for ~67 s, and the ts3agent mailbox heartbeat (one increment per sim tick, `Mailbox.Poll`) froze [verified] |
| Where | `et_lot_cycle` started 02:43:33 (`library: true`, `bin: "cclot 01"`, Breezy source, 209 of 222 objects swapped to CC); `cycles_done` 0, so cycle 1, place phase. After the Edit Town summary lines `ts3native.log` shows `RoutingSystem_RebuildLotRouting` from `0xA48E2F` and lot-table entries on the sim thread, then a decompress block where the sim thread had decompressed 555 MB more (5,341 calls) than in the block before it [verified]. Decompress blocks print at most once per 60 s, so that work ran during the frozen minute [inferred]. While the sim was stuck the main thread spent 17-42% of each 10 s in `CAS/TextureCompositor` [verified]. Which EA call held the sim thread (the import `DownloadContent.ImportLotContentsFromExportBin` inside `BeginPlaceLotContents`, or `DownloadContent.ImportLotContents` inside `PlaceLotContents`) is not known: no stack was taken [open] |
| Cause | EA design: the game's own `EditTownPlaceTool.PlaceLotTask` makes the same two blocking native calls (it shows a "Processing" dialog while `ImportLotContents` runs) [verified, decompiled script]. A 10 MB Library lot with ~5,700 swapped texture keys and 209 new CC objects takes over 60 s, and the harness counts any sim stall over 60 s as dead (`game-alive.ts` `LIMIT_MS`) [inferred: progress continued (decompress, compositor), no fault, no loop seen]. Rewritten lot data is not implicated: the import went on to placement and texture work, and cc-lot-gen's read-back found 0 problems. Not `[MemDiag] AllocSites`: no fault and no hook line; at 1 in 64 sampling it can make the import slower, it cannot stop it [inferred] |
| Harness gap | The `game-alive.ts` header says a frozen heartbeat is captured before the FAIL line, but `watchGame` never calls `captureHang`: no `probe-out/queue/cc-lots-*-hang` directory, so no sim stack exists for this stall [verified] |
| Fix | ts3agent `et_lot_cycle` writes `<prefix>-ph-import`, `-ph-place`, `-ph-placed`, `-ph-bulldoze` marks into `ts3native.log` before each blocking call. These are written inline, with no sim tick needed, so the last mark names the call that stalls. Each cycle also records `import_ms` and `place_ms`. Harness, not done here: excuse the heartbeat while a declared long step runs (say up to 5 min after an `-ph-` mark), and call `captureHang` in `watchGame` before the FAIL line. Until then, `cc-lots.json` fails the same way whenever one placement takes more than 60 s |
| Effort | ~45 min triage; live: one rerun after the harness change (~45 min) |

## 21. Crash R (2026-10-26 04:23:57 UTC): the stutter profiler's Frida agent writes its hook into a read-only code page, `bp-cc-steady-same` on ts3native 0.36.85 (`asi.allocsites3`); with it the `bp-cc-steady-fresh` load hang and the `bp-cc-edittown` empty game bin

Static only (2026-10-26, a queue was running: no game run, no bisect). Sources: the job logs `probe-out/queue/steady-state-2026-10-26-bp-cc-steady-{same,fresh}*` and `cc-build-stress-2026-10-26-bp-cc-edittown.log`, EA's report `<Documents>/Electronic Arts/The Sims 3/xcpt <machine> 26-10-26 12.23.57.txt`, the probe event logs `probe-out/20261026-121804` and `-122417`, `dumpbin /disasm` on `game-copy/ts3native.asi.allocsites3`, the decompiled `BinCommon` / `Bin` / `EditTownModel`, and the Application event log (no TS3W.exe entry 12:15-12:30 PHT: EA's handler wrote the report, WER did not run). Ledger docs/51 §365.

### 21.1 `bp-cc-steady-same`: a crash 10 s into the profile, not after 24 min

| | |
|---|---|
| Timeline | game start 04:18:02, world loaded 04:22:59, ready 04:23:41, change set `5e455c65e6c1` 04:23:54, `profile-world.ts` (`--minutes 24 --repro live-cc-steady-same --no-samplers`) 04:23:55, repro step 1 `time` (45 s lead-in) answered 04:23:56, crash 04:23:57, harness `game died` 04:24:05 [verified job log]. "24 min" is the planned profile length. The repro never got past its lead-in, so zero `lss-*` marks is expected |
| Report | `ACCESS_VIOLATION writing to address 0x00593590; ... Type: MEM_IMAGE; Protection: PAGE_EXECUTE_READ` at `0xA1032240` in `frida-agent.dll` (`+0x71240`, temp copy `frida-e061b3a3...`). The call stack has only `frida-agent.dll` frames. Stack data holds `0x00593590`, the page `0x00593000` and `0x1000` [verified xcpt file] |
| Whose write | `0x593590` = `SimRender_TripleBufferSync`, the `publish` stage of `tools/frida/stutter-profile.js` (line 46; `0x593600` `PUBLISH_FRAME` is on the same page). `profile-world.ts` spawns that profiler as a **second** Frida session (`frida_tools.repl -l stutter-profile.js`, line 267) unless `--no-prof`; `--no-samplers` does not stop it. So the stutter profiler was installing its Interceptor hook at `0x593590` 2 s after its spawn, and the page was still read-only when Gum wrote [verified: address, script, spawn path] |
| Our native code at `0x593590` | none: `[Verify]` (the only ts3native probe there, `fdbSync`) logged `verify disabled (Enabled=0)`; no other ts3native hook and no S3SS / S3PP / Apex row at that address (docs/68, `hook-sites.ts`) [verified log + source grep] |
| AllocSites | **not on the faulting stack**, but not cleared. Gum allocates its trampolines near the target through `NtAllocateVirtualMemory`, which AllocSites hooks, and the 0.36.85 frame scan still raises first-chance AVs (§21.2). docs/201 §11 already showed an AV inside these hooks on a Frida thread breaking an agent's start. Whether that happened on the profiler's thread at 04:23:56-57 is unknown: all 16 first-chance slots were used at start-up [inferred] |
| How often | stutter profiler + allocsites3 attached cleanly in 6 other jobs that day (`bp-cc-allocsites`, `bp-bb-allocsites`, `bp-travel-allocsites`, `bp-ccs-nocc` x2, `bp-cc-edittown` 04:28) [verified queue rows]: a race, 1 in 7, the same class as Crash E (§7: a second agent attaching beside our exception-raising code) |
| Change set | `5e455c65e6c1` added the cc-2k-v2 set and a rebuilt `ts3fixes.package` (`f4233b9651a1 -> f74b292874db`, dirty tree) [verified change ledger]. Neither is on the stack, and the fault came 1 s after the repro started, before any CC step |
| Verdict | our harness combination: the stutter profiler's second Frida agent faulted while patching `0x593590`. The open contributor is our AllocSites hooks raising first-chance AVs on any thread [inferred]. Not EA code, not a mod |

### 21.2 The AllocSites hooks still fault in 0.36.85 [verified]

Both steady-state `ts3native.log` files fill all 16 first-chance slots at start-up on the main thread with `C0000005 at ts3native+0x11855`, reads of `0x70B9FFFB` (and `0x5100004C`); registers `ecx = esi = 0x70BA0000`, `edi = 0x70B80000`, `eax = 0x70B81008`. `+0x11855` is `mov dl,[ecx-5]` in `AsCallBefore`, called from `AsCodeRetSafe` (`+0x1199D`). The docs/201 §11 fix (0.36.84) only reads a stack word that lies in a cached module's executable range. The cache row for the module at `0x70B80000` covered `0x70BA0000`, but that memory no longer belonged to it: `g_asMods` rows are never dropped after `FreeLibrary`, so once a DLL unloads and its range is free (or holds another image), the scan reads unmapped bytes. The `__except` catches each one, but each is first dispatched through any Frida exceptor (docs/201 §11).

Fix (branch `fix/allocsites-stale-module` `e9bf7460`, worktree `../s3m-fix-allocsites-stale`, not merged; ts3native 0.36.87 = 0.36.86 v4 + this; asi `game-copy/ts3native.asi.allocsites5`): `AsCodeRetSafe` checks with `VirtualQuery` that the pages holding the 6 bytes before the word are committed image pages whose `AllocationBase` is the cached module; otherwise it drops the row (`hi = 0`) and skips the word. Host selftest: `msimg32.dll` cached, unloaded, then the stale address checked directly and as a stack word under a reservation: 0 access violations, row dropped; full `selftest ok`; `tools/selftest-all.ts` 118 PASS. Not shown: that the old code fails the new case (no separate negative build; it is the same read the log shows). Cost: one or two `VirtualQuery` calls per candidate return address, in the reserve / view hooks only (the heap hooks scan exe frames only).

### 21.3 `bp-cc-steady-fresh`: a load hang, not fallout of §21.1

`cycle.ts --save` started the game 04:24:17, agent up 04:25:15, "Mod Scripts Found" accepted 04:25:45, then `load_save: no reply ... (game paused, loading or blocked?)`; the harness detached and killed the game at 04:27:58 [verified]. The machine log shows TS3W.exe CPU 14 % -> 7.6 % -> 0.2 % from ~04:26:30 with the GPU idle: the process sat waiting, not loading [verified numbers; deadlock inferred]. `ts3native.log` ends after the start-up header with no `world load` line and the same 16 start-up AVs as §21.2. No crash report and no WER entry. Nothing from §21.1 carries over: the crashed job saved nothing and caches are cleared before every job; this is the only `no reply to 'load_save'` in the day's queue logs [verified grep]. Suspect: the AllocSites ntdll hooks taking their locks on a thread that holds the loader or heap lock, or a first-chance AV under the loader lock (docs/201 §11 saw a hang before the menu the same way) [inferred; no stack: the harness took no hang capture, see the §20 harness gap].

### 21.4 Queue bug: the steady-state marks could never match [verified]

`tools/harness/queues/steady-state.json` `logRequire` keys read `^diag: mem #d+ mark ev=lss-full ` (the JSON lost the backslash, so `#d+` matches a literal `d`). Even a clean 24 min run would have reported `0 lines (want >= 6)` for all 12 mark checks. Fixed on the branch (`#\\d+`, every key tested against a sample line); no other queue has the pattern.

### 21.5 `bp-cc-edittown`: the town game bin has no lot-only entry [verified]

Both runs (01:48 on allocsites2, 04:34 on allocsites3) ended within 10 s with `cycles_done 0`. The 04:34 result (after plot fix `c0a14d32`, which added the counts) says `no lot-only game bin entry fits an empty unowned plot (0 entries, 82 plots ...)`. So the plot search was not the problem; the entry list was empty. `EditTownModel.GetGameBinInfoList` -> `BinCommon.GetGameBinInfoList` lists `Bin.Singleton.Lots`, and `Bin.AddLot` (a player packing a lot into the town bin, `StoreLotContents`) is its only adder; `Baseline-BP-Spring` has none, so no `ExportBinType.Lot` entry with `HouseholdId == ulong.MaxValue` exists. The repro's game-bin default cannot work on this save. Fix on the branch: repro `et-lot-cycle` uses `library: true, bin: "breezy"` (the installed Breezy Getaway Library lot, 25 x 30, no CC; docs/200 §10). Risk: §20 showed a 10 MB CC Library lot blocking the sim past the 60 s heartbeat; the plain Breezy package is ~2 MB [inferred: well under 60 s, unmeasured].

### 21.6 Reruns

| Job | Needs | Pass |
|---|---|---|
| `steady-state.json`, both jobs | branch merged (regex, allocsites5) | 6 x each `lss-*` / `lsf-*` mark; no first-chance AV at `ts3native+` in the start-up section |
| `bp-cc-steady-same` crash | the same rerun, twice | no `frida-agent.dll` fault. A repeat with allocsites5 and 0 AllocSites AVs = Frida-side race: then pass `--no-prof` for AllocSites jobs, as §7 did for ProbeSnap |
| `bp-cc-steady-fresh` hang | the same rerun; on a repeat, a hang capture (sim + main stacks) before the kill | world loads; a repeat names the lock |
| `cc-build-stress --only bp-cc-edittown` | branch merged (repro args, allocsites5) | 5 x `et-empty` |

Effort: ~1.5 h triage + fix; live: ~2 x 60 min (steady-state) + ~15 min (edittown).

### 21.7 Root cause of §21.1: two Frida sessions patching page `0x593000` at once [verified static + job file times]

Frida 17.23.3 (installed) patches code through `gum_memory_patch_code_pages_via_mprotect` (frida-gum `gum/gummemory.c`, tag 17.23.3): per transaction it reads each target page's protection, sets it RWX, writes the jumps, then sets it back to RX. Each Frida session injects its own `frida-agent.dll` with its own Interceptor lock, so two sessions do not exclude each other. `profile-world.ts` started the stutter profiler and, about 1 s later without waiting, the `frame-times.js` session, which hooks `readpair 0x593440` and `drain 0x5937B0` on the same page as the profiler's `publish 0x593590`. If one session's "back to RX" lands between the other's VirtualProtect and its write, that write faults on PAGE_EXECUTE_READ (the report's stack holds the page `0x593000` and `0x1000`, the VirtualProtect arguments). The crashed job's files show both installing within 3 ms: the profiler's `-seconds.csv` / `-hitches.jsonl` at 12:23:57.633 PHT, its log ending inside `installStages` (after the task attribution line, before `hooks installed`), and `-frames.csv` created at 12:23:57.636 with the `[frames] hooked ... readpair drain` line. AllocSites is not needed for this (it hooks no `NtProtectVirtualMemory`); it is not excluded as a timing factor, nor is any other per-load cause, but none is required.

Fix (`profile-world.ts`): the side sessions (frames, inroom, livereads2, f4b) start only after the profiler prints `[ts3prof] hooks installed` or `NOT PROFILING`, exits, or 30 s pass. Load order stays profiler first, unload order unchanged. `tests-be.ts` already serialized its two sessions (frames ready, then the profiler). Verify: rerun `steady-state.json` (§21.6); each job's log has the `[frames] hooked` line after `[ts3prof] hooks installed` (file times of `-frames.csv` later than `-seconds.csv` by the profiler's install time), and no `frida-agent.dll` fault. Not covered: side sessions among themselves still start back to back (only frames is on by default).

## 22. Crash S (2026-10-26 07:59:29 UTC): mint `callvirt` on a receiver whose class has no vtable (freed managed object), `sv-ufb-farcrowd-loop` on ts3native 0.36.91 (`asi.unseenfb-all`)

Static only (2026-10-26: no game run, no bisect). Sources: `probe-out/queue/unseen-fallback-2026-10-26-sv-ufb-farcrowd-loop{.log,-0753-ts3native.log}`, EA `xcpt <machine> 26-10-26 15.59.29.txt`, `probe-out/profile/unseen-fallback-2026-10-26-sv-ufb-farcrowd-loop-*`, disassembly of `TS3W.exe` (capstone) and of the asi (map from a rebuild of `b311841e`: code identical, 6 header bytes differ). No minidump (the job is `releaseDefaults`, so no `[CrashForensics] Light`), no WER dump.

| | |
|---|---|
| Timeline | phase A forced ABBA on `unseenfb-far-crowd-loop` (SV, 30 spawned Sims, ultra speed): off #1 07:57:20, on #2 07:58:08, on #3 07:58:56, its `crowd_go` (send the crowd away) 07:59:05, fault 07:59:29 on the sim thread (8520), harness `game died` 07:59:33 [verified job log] |
| Report | ACCESS_VIOLATION reading `0x00000030` at `0x00E5201F`; EA stack `0xE5201F` <- `0xE5A48E` (`interp_runtime_invoke` calling `0xE53EB0`) <- `0xD7F06D` <- `0x4DE50A27` <- `Sims3Performance.asi` x2 <- `0x4DE51A27` <- `0xD7DCFB` <- `0x76B4C6` <- `0x4E2EDE`: an ordinary script task run (S3PP hooks the runner) [verified xcpt]. A second AV at garbage eip `0xDDE4C671` on the same thread follows inside the exception dispatch (EA's handler chain), a consequence |
| Where | `0xE51FC0` = the interpreter's `callvirt` cache-miss lookup (docs/130 §1, D16). `0xE51FDC`: `eax = obj->vtable`; `edi = vtable->klass`; `0xE52019 mov ecx,[edi+0xBC]` = `klass->vtable` (method array) = **NULL**; `0xE5201F mov eax,[ecx+eax*4]` with slot `eax = 0xC` faults at `0x30` [verified disassembly + registers: `ecx 0`, `eax 0xC`, `esi 0x493A1AD0` = callee `MonoMethod`, `edx 0x49622FE8` = its class] |
| What it means | Every live object's class has its vtable set up before the object exists. Here `vtable->klass` = `edi 0x81F17C58`, a GC-heap address, where loader classes live at `0x49xxxxxx`. That is the shape of a **Boehm free-list object**: word 0 links to the next free object, whose word 0 links to the next, and freed memory is cleared (`+0xBC` = 0). So the receiver was **collected while still referenced** (managed use-after-free) [inferred: register shape; the receiver address itself is in `[ebp-0x28]`, not in the report] |
| Our arm | On (`unseenfb` 1, ts3fixes `unseenfbplan` on, `unseenfbteleport` per arm). But **no cut and no teleport ran**: the last minute line before the fault reads `marks 704, sync 52 cut 0, jobs 307 cut 0, cut answers 0` [verified log]. So the cut path, `UfTeleport`, `UfPre`/`UfLeave` placement and the no-retry answers never ran. What did run in on windows: deadline sessions that ended uncut (one `sync plan 402 ms succeeded, 102 ms past its deadline`), the `0x83` MARK / CUT? / camera / colour queries (`UfMsg`, `UfCamMsg`, `UfColourAt`: native reads under `__try`, no managed object touched), and ts3fixes `UfWhy` per plan (`IsObjectOnScreen`, lot lookups, a per-tick `Dictionary<ulong,bool>`). None of it holds a managed reference outside the managed heap, and nothing in ts3native stores a `MonoObject*` (grep: only autshadow/monothread, both off). The native stack refs past the frame (`P5bLock+0x5A`, `LockAcquireAsync+0x4B9`, `0x7324F7` resource-cache find) are stale words in the interpreter's 0x4C74-byte frame [verified map + disassembly, inferred stale] |
| GC handles | The only weak references in our mods are the `[MemDiag]` "alive" ring (`MemSuspects.cs`, 512 reused `WeakReference`s). Mono's handle code in this exe re-registers disappearing links on growth (`0xE78913`-`0xE789F2`) and on `Target` set (`0xE78B19`-`0xE78B4B`) [verified disassembly], and the ring is read only at the 5-min memory samples, not at 07:59:29. Not implicated |
| Verdict | **Not attributed.** Fault in EA's interpreter on a freed managed receiver; our new unseenfb paths that act (cut, teleport) did not run; no mechanism found in ours that can free a referenced managed object. The off arm ran 48 s and on ran ~1.6 windows, so one crash does not separate the arms. Ours stays the default suspect until a rerun names the managed site |
| Fix (0.36.92) | Evidence, not a behaviour change: the first-chance logger (`[Crash] Log`, on in every build, also with `releaseDefaults`) now adds one line for an AV inside the interpreter (`0xE51000`-`0xE5A5FF`): `mono fault: in <caller method> (rm ...), callvirt of <callee method>, receiver <obj> vtable <word 0> klass <word 0 of that>; script stack: <16 frames>` (`MonoFaultText`, reads guarded; caller from `[ebp-0x10]`, receiver `[ebp-0x28]`, callee `esi`). Selftest (in `TestFallback`, after the LogFallbackStack case) builds a fake interpreter frame with a free-list receiver and checks every part, an unreadable frame, and an eip outside the range |
| Rerun | `unseen-fallback.json` `sv-ufb-farcrowd-loop` on `asi.unseenfb-all2` (same ABBA). Pass = no crash; a repeat now logs the `mono fault:` line: a receiver of a ts3fixes type, or a script stack through `UfPlan`/`UfWhy`, puts it on us (fix there); an EA/NRaas/GoHere-only stack with the arm on and no cut = EA GC, report as known-unfixed and keep the switch. A second crash in an **off** window clears the arm |
| Effort | ~1.5 h triage; live: the one job (~15 min) |

### 22.1 Repeat (2026-10-26 08:29:49 UTC) on 0.36.92 (`asi.unseenfb-all2`)

Static only (no game run, no bisect). Sources: `probe-out/queue/unseen-fallback-2026-10-26-sv-ufb-farcrowd-loop{.log,-0823-ts3native.log}`, EA `xcpt <machine> 26-10-26 16.29.49.txt`, `probe-out/profile/unseen-fallback-2026-10-26-sv-ufb-farcrowd-loop-{repro,activity}.jsonl` (the profile files hold the second run only).

| | |
|---|---|
| Fault | Same instruction `0xE5201F`, same shape: `ecx 0` (`klass->vtable` NULL), `eax 0xC` (the same vtable slot as the first crash), sim thread (28768 = `sim` in this run's route gate line) [verified log]. New line: `mono fault: in Sims3.Gameplay.Interactions.Interaction`2.DoLoop (rm 455C1888), callvirt of InsideLoopFunction.Invoke, receiver 8542F488 vtable 8542F348 klass 8542F320; script stack: Interaction`2.DoLoop < Interaction`2.DoLoop < Sims3.Gameplay.Careers.WorkInRabbitHole.InRabbitHole < RabbitHoleInteraction`2.Run < InteractionInstance.RunInteractionWithoutCleanup < Sims3.Gameplay.ActorSystems.Inter...` [verified] |
| What | EA's career loop: a Sim at work (`WorkInRabbitHole.InRabbitHole`) runs `DoLoop` with an `InsideLoopFunction` delegate made by `InRabbitHole` and held only in that task's interpreter frame; each loop pass after a yield invokes it. The delegate object is freed: receiver, word 0 and its word 0 are all GC-heap addresses 0x140 and 0x28 apart (a free-list chain in one small size class), so I-67-22-1 holds [verified: the three words]. A freed delegate held in a live, yielded task frame = the frame was not scanned by the collection that freed it (task state or frame arena chunk not rooted at that moment, docs/57 §arena, docs/130 G-B8 open), or the frame slot was overwritten by a reused arena chunk [inferred; which one is open] |
| Which Sim | Not one of the 30 crowd Sims [inferred]: in every activity sample the crowd Sims run the agent's Go Here (three were on "Work out", none at work), while 24-36 non-crowd townies sit in "Work Until End of Shift" at the day-shift samples. Ultra speed runs a game day in ~120 s, so at 6.2 min the world is in its third day shift. The crowd's `crowd_go` (user-directed Go Here, `cancel` false) touches only the crowd, so the agent did not cancel or push into the faulting Sim |
| Ours in the stack | None: EA frames only (no `UfPlan`, `UfWhy`, `RouteBackoffHook`, `Ts3Fixes` frame). I-67-22-2's expected-if-true holds for the stack. No ts3fixes or ts3agent code references `DoLoop`, `InsideLoopFunction`, careers or rabbit-hole interactions (grep: only `[AutShadow]` name lists, off) [verified grep]. NRaas Careers is not installed (script assemblies line); EA's `WorkInRabbitHole` runs unmodified |
| Arm | Both crashes in the third window (on #3), 24 s (first) and 9 s (second) after its `crowd_go` to the far lot; the last minute lines read `marks 148, sync 83 cut 0, jobs 60 cut 0, cut answers 0` (second) and `marks 704 ... cut 0` (first): the cut and teleport paths never ran in either run [verified]. The ABBA schedule is fixed by the repro, so "on #3 both times" is the same wall/game time both times and does not separate arm from game time; the off #4 window was never reached. The two runs differ by 13 s from the first command to the fault (4:31 vs 4:18) |
| Mechanism check | Nothing of ours allocates from the GC heap off the sim thread on a known path, roots or unroots task states, or touches arena chunks (`0xD71900`/`0xD71A20`/`0xD71B70` are hooked only by `[MonoThread]`, off). The paths both arms share (`[RouteAsync]` mode 1 sim waits, host-call serving) are not arm-specific. `Sims3Performance.asi` sits in the task runner on the first crash's EA stack (docs/67 §22 Report) and is in both arms |
| Verdict | **Not ours on present evidence, not yet cleared.** Repeatable EA managed use-after-free of a career-loop delegate under this repro (30 extra Sims, ultra speed, about 25 Sims in rabbit holes per day shift); the unseenfb acting paths did not run. Our switch is in the on state at both faults, so the arm is not cleared until an off-only run passes the same time |
| Control (not run) | Copy `unseenfb-far-crowd-loop` to a repro `unseenfb-far-crowd-loop-offctl` with `"arms": ["off","off","off","off"]` (loop rules take no arms override) and a job `sv-ufb-farcrowd-loop-offctl` = the same job (asi `unseenfb-all2`, seed 12345, `Baseline-SV-Spring`, release defaults, same ini) plus `GcThreadCheck.Enabled: 1` (counts any GC allocation off the first allocating thread) and `CrashForensics.Light: 1` (minidump: the task state and arena chunk around `[ebp-0x28]`). Crash near 6.2 min with all arms off = EA/repro, keep the switch, report known-unfixed; passes 12 min = back on our on arm (then run the same with `["on","on","on","on"]`) |
| Logging gap | `Log` caps a line at 512 bytes, so the 16-frame script stack is cut after 6 frames (`ActorSystems.Inter`). Split the `mono fault:` text over several lines in the next native build; not built here (no behaviour change, no gain for this verdict) |
| Effort | ~1 h triage; live: the control job (~15 min) |

### 22.2 Control passed; static check of the on arm; `[ArenaGuard]` and narrowing jobs (ts3native 0.36.95, not run)

Static only (no game run). Sources: `probe-out/queue/ufb-crash-control-2026-10-26-sv-ufb-farcrowd-loop-offctl{.log,-0837-ts3native.log,-probe.log}`, the two crash runs' logs (§22, §22.1), the ScriptError files of all three runs, `UnseenFallback.cs`, `RouteBackoff.cs`, `Fixes.cs`, `unseenfb.cpp`, `unseen.cpp`, `GetOptionHook`, docs/57 §3.2, docs/120 §9.1, docs/130 §1.

| | |
|---|---|
| Control | `sv-ufb-farcrowd-loop-offctl` (2026-10-26 08:37-08:52 UTC, `asi.unseenfb-all2`, seed 12345, every arm off): **pass**, no crash in 14.5 min (12 firings, 3 cycles), past the 6.2 min both crashes hit [verified, run record]. Not a pure arm control: it also had `GcThreadCheck` (two detours on the GC slow paths) and `CrashForensics.Light`, and a loop rule `until events 1000` instead of `perArm 60` [verified, both job JSONs]. `GcThreadCheck` logged no `FOREIGN` line (off arms only) [verified log]. So "on arm implicated" rests on 2 crashes vs 1 pass with a timing confound [inferred] |
| Earlier GC use-after-free | None in docs/67 before §22 (Swarm §1 is an EA native refcount free, not the managed heap) [verified grep] |
| What only the on arm runs | ts3fixes: `UfWhy` per plan (game reads, `World.IsObjectOnScreen`, `LotManager.GetLotAtPoint`, `lot.Corners`, posture `Satisfies`, a per-tick `Dictionary<ulong,bool>`), `UfCamAsk` / `UfSend` (`GetOption2` with `0x83` bits), `UfLimiter`, `sOwProbe.Enter/Exit`, and a `try { plan } finally { CUT?; Exit }` frame around a plan that yields (own-task async). ts3native: `UfMsg`, `UfCamMsg` (camera + frustum reads under `__try`, 30 ms cache), deadline sessions and job deadlines on marked plans (cuts 0 in both crashes) [verified source] |
| Checked, not a way to lose a root | (1) **IC/GetOption2 during GC:** `GetOptionHook` answers `0x83` natively; `UfMsg`/`UfCamMsg`/`UfColourAt`/`UfcListMsg` allocate nothing from the GC heap and call no managed code; they run on the sim thread, the one thread Boehm registers and scans (docs/120 §9.5 #3) [verified source]. (2) **Managed refs in native memory:** the channel carries the route's native handle (`g_ufH`), `1`/`2` or float bits; nothing stores a `MonoObject*` outside autshadow/monothread (both off) [verified grep]. (3) **Statics:** every new static is on `Fixes`, which already holds reference statics, so its static area is GC-scanned [inferred, Mono 1.2 `mono_class_vtable`]; `UfLimiter`'s `object Result` was never written (cuts 0). (4) **Other threads:** the camera reads are sim-thread only; the worker side (`UfJobEnd`, `UfOverNote`) writes counters only [verified]. (5) **Stack bounds:** no hook in the on arm touches the GC thread table, `GC_push_other_roots` or the sim stack [verified]. (6) **Method swaps / patch host:** every `SwapMethod` runs at load, the same in both arms; the agent's `patches` only flips `ts3fixes.switches` [verified `PatchHandlers.cs`]; `MethodInfo.Invoke` (`UfStuckDefer`) belongs to `unseenfbstuck`, off in this repro. (7) **Yield inside our try:** allowed by the may-yield test `0xE53550` (it refuses only while a finally runs); our finally has no yield [verified docs/130 §1]; EA yields inside try/finally all the time |
| Script errors | One NRaas ErrorTrap file per run, all at load and identical in content (Out of World bicycle/broom correction log), none in play in any of the three runs [verified]: no task ended by a logged managed exception in an on window |
| The one mechanism that fits the shape | EA's frame-arena pool (docs/120 §9.1, verified in monohost): a task that ends by a managed exception with frames on its chain is released twice (`0xD71B70` never clears `+0x13C`), so its chunk sits in the pool twice; the second copy later goes to another state while a yielded task still uses the chunk. That state's frames overwrite the yielded frame's locals, the GC frees what only those slots held, and the yielded task reads a free-list object: exactly a delegate held only in `DoLoop`'s frame across yields (§22.1 What). The trigger is EA's, the timing decides which yielded frame is hit [inferred: no in-play exception logged, but EA tasks can end by exception without ErrorTrap seeing it]. The other open way is a task state not rooted at one collection (docs/130 G-B8) [open] |
| Verdict | **Not attributed by static analysis.** No on-arm path frees, hides or unroots a managed object. The on arm changes the game's timing (per-plan `UfWhy`, deadline sessions) and with it which yielded frame a latent EA arena duplicate hits [inferred]. Static analysis cannot split arm from timing: narrowing runs below |
| Fix (0.36.95, branch `bugfix/ufb-gc-uaf-arena-guard`) | `[ArenaGuard] Enabled` (default 0 until its run): docs/120 §9.2's arena fix without `[MonoThread]`: own 5-byte detours at `0xD71900` (drop pooled chunks that are in use before each grow; first 8 drops logged) and `0xD71B70` (clear `+0x13C` after release-all, count non-empty chains); skipped when `[MonoThread] GcLock=1` owns the sites. Minute line `arena guard: release-all on a non-empty chain N, pooled chunks in use dropped M` (`ts3native_mtprobe` +0x6C/+0x70). Selftest `TestArenaGuard` (`arenaguard-test.h`): a fake pool reproduces Crash S's pattern (task released twice, yielded task keeps a delegate, the next state's grow gets the same chunk and clears it = negative control), then shows both guard parts stop it. Asi `game-copy/ts3native.asi.unseenfb-all5`; queues on `unseenfb-all4` retargeted to it (no behaviour change with `[ArenaGuard]` off) |
| Narrowing (not run) | `tools/harness/queues/ufb-crash-narrow.json`, all on `unseenfb-all5` with the control's `GcThreadCheck` + `CrashForensics.Light`: (1) `sv-ufb-farcrowd-loop-ctl2` = the crashing ABBA with the control's tools: crash near 6.2 min = arm implicated without the confound (and a minidump); pass = the control pass was timing. (2) `sv-ufb-farcrowd-loop-guard` = the same + `[ArenaGuard]`: pass with `dropped >= 1` = arena duplicate confirmed and fixed (turn it on by default); `dropped 0` = not the arena path. (3) `sv-ufb-farcrowd-loop-planonly` (repro `unseenfb-far-crowd-loop-planonly`: native mode held at 0, only `unseenfbplan` flips, so marks are refused and only `UfWhy` + camera queries run), only if (1) crashed. Stop at the first decisive job |
| Effort | ~2 h static + build; live: up to 3 jobs (~15 min each) |
