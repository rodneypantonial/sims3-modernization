# 123. Mono M3: how the offline host gets a game world

Written 2026-10-20. Design only: no build, no game run. It answers the open M3 decision of docs/119 (§4.3 risk 1, §11.4): how `native/monohost` gets a managed world to run sim code on, with autonomy meta scoring (docs/118 §1, docs/122) as the first user. Inputs: docs/118 (plan, M3 = live record/replay, gate G3), docs/119 §8-§11 (what the bare host already does), docs/120, docs/121, docs/122 (pilot, Mode R), docs/27 (RNG), docs/59, docs/62 + `docs/data/ic-safety.csv`, `docs/data/mono-host-ics.csv`, docs/09 (save contents), docs/26 (persist internals), docs/66 (address-space budget), and the decompiled `ScriptCore` persistence classes (read only, nothing copied here).

Tags as in AGENTS.md: **[verified]** = seen in the binary, the decompiled class library or a measurement, for this note or in the cited doc; **[inferred]** = reasoning still to confirm (ledger docs/51 §152, I-123-*); **[design]** = a choice made here. Effort in CLAUDE.md units: wall-clock hours for Claude with agents; game runs listed apart. Mono stays parked behind routing (memory "Mono parked"); this is the decision, not a start.

## Summary

- **The problem.** Scoring reads managed objects directly (motives, traits, relationships, lot and venue fields, tuning, statics; docs/59 §2.2), not only through ICs. A bare host has none of them (docs/119 §3.2, §9.4 row 6). Whatever gives the host a world must give it *those objects*, plus answers for the ~38 PROXY ICs of meta scoring (docs/121).
- **(A) Record/replay of IC answers alone does not give a world:** it replays the native boundary, but the managed reads inside scoring never cross it. Useful as a thin trace (first differing IC), not as the world source.
- **(B) Loading a save in the host** is cheap for the raw object graph (the `OBJS` stream is read by managed code over ~15 `StreamHost` read ICs [verified: decompiled `LoadSaveManager`, `StreamHost`]) but not for a scoring-ready world: binding to native proxies and the post-load fix-ups (56 load/startup handlers in GameplaySystems [verified: grep count]) need a loaded native world. The state is also the save's, not a live cut, so there is no Mode R reference to compare against.
- **(C) A synthetic world** built by script APIs reaches CAS, genetics and object-creation ICs by the hundred and has no game reference at all. Fine for unit fixtures, not for M3.
- **(D) Hybrid (B) + (A)** (load the save, replay the IC answers the game gave during its own load of the same save) can work but costs ~40-70 h, and one property breaks every fresh-heap replay: **hash codes are addresses in this build** (`Type.GetHashCode` is the `MonoType` pointer [verified, docs/26 §9.1]; object hashes are address-based [inferred: no sync word, docs/119 §8 step 6]), so hash-container iteration order differs between game and host.
- **New option (E), recommended: a world image.** At a docs/122 cut, a helper suspends the game, copies its private memory and TS3W's writable sections to a file, and `monohost` restores them **at the same addresses** in a fresh process. The managed heap, Mono's own structures, the RNG state, statics, mod patches to managed code and the address-based hashes are then the game's, bit for bit. A scoring run in the host is equal to a sim-thread run on the same cut **by construction**, which is exactly the docs/122 Mode R premise, offline. Native IC answers come from the game's own read-only IC bodies running on the frozen copy, or from the docs/122 snapshot shims (both, compared, is a free test of the shims).
- **What (E) unlocks:** offline Mode R for the pilot (iterate shim and driver bugs without game runs: each image is a regression fixture), docs/118 G3 per captured cut, M4 GC stress on a real 350 MB heap, G-A2 (two threads) on real data, and offline inspection of the managed heap behind a crash. Not unlocked: running the sim forward in time (the engine is not running; one image = one instant).
- **Cost:** **~13-22 h** build, **2 capture jobs** (BP, IP; not timing runs: each capture stalls the game a few seconds), no clean night. Image ~1.8-2.1 GB raw per capture [inferred from docs/66 private commit], ~0.4-0.8 GB compressed.
- **Main risks:** address collisions in the host process (mitigation: restore into a child created suspended, before its loader allocates); locks owned by suspended game threads (reset list + watchdog); TLS indices; native code patched by mods. Fallback if the image gate fails twice: no offline world; Mode R stays in game only (docs/122 as designed). Nothing on the pilot's critical path depends on (E).

## 1. What a world has to provide for scoring

| Need | Where it lives | Source |
|---|---|---|
| Managed objects scoring reads directly: `Sim`, `SimDescription` (traits, motives, skills), `Relationship`, `Household`, `Lot` and venue fields, `MetaAutonomyTuning`, `InteractionTuning`, managers and statics | Boehm heap (352-360 MB in BP live, docs/66 §3.3 [verified there]) and managed statics | docs/59 §2.2 read set, docs/121 §4 |
| Answers of the ~38 PROXY ICs (object rows, lot geometry, per-lot lists, world constants, session caches, tooltip text) | native engine state | docs/121 §2, §8; docs/122 §2.2 |
| The script RNG at the right position | Mersenne Twister at `MonoScriptHost+0xC30` (624 words + index) | docs/27 §1.1 [verified there] |
| Runtime state the interpreter and class code reach: transformed methods, vtables, interned strings, binder map `0x119448C` (EA native bodies), lazy caches | Mono heap (eglib on EA's allocator, docs/118 D1) and TS3W `.data`/`.bss` | docs/118 §4.3, docs/119 §9.4 |
| The request and a reference answer | ts3fixes rooted statics (`AutShadow.sReq`, `sRef`, docs/122 §1.2) | docs/122 |

Determinism needs for any replay into a different process (they decide the options below):

| # | Source of divergence | Status |
|---|---|---|
| N1 | Script RNG (MT stream position; `Random_NextDoubleImpl`) | seed alone is not enough (draw count before the window varies, docs/27 §1.2); needs the MT state or recorded draws |
| N2 | `new System.Random()` seeded from `Environment.TickCount` (21 live-play sites, none per tick, docs/27 §2) | record `TickCount` or avoid those paths |
| N3 | Task scheduling order (which task resumes per tick, sleep-map ties) | needs recorded native-to-managed calls (`ITask.Simulate` resumptions) |
| N4 | GC timing: finalizers drained in `Simulate` (docs/119 §9.3), weak references (3 files use `WeakReference` [verified: grep]) | the host's collections never match the game's (conservative stack, other allocation pattern) |
| N5 | **Address-based hashes:** `Type.GetHashCode` = `MonoType` pointer (interpreted, not an IC: cannot be replayed through the IC boundary) [verified, docs/26 §9.1]; `Object.InternalGetHashCode` [inferred address-based, I-123-3]. Iteration order of `Hashtable`/`Dictionary` keyed by objects or types follows | any fresh heap diverges here |
| N6 | EA native method bodies (1,085 binder entries; 78 in the closure, docs/122 §12.1): a bare host's binder misses and runs IL instead (docs/119 §9.4) | equal only if each IL body equals its native body |
| N7 | Native state read by ICs while other threads move it (animation, locomotion, streaming; docs/121 §1 item 3) | needs a consistent instant |

## 2. Options

### 2.1 (A) Record/replay of IC answers

**What.** ts3native records every EA IC call (index into the 1,775-name table, argument digest, return value, out-params) and every native-to-managed call (method handle, receiver, args: task resumptions, `BindLoadedObject`, callbacks) around chosen entry points in a live session; the host registers replay stubs (the docs/119 §9.1 thunk table already knows each IC by index) and answers in order.

**Format [design].** One stream per session, framed per cut: header (tick, MT index, world epoch, build id); records `varint seq delta | u16 IC index | u8 kind | u64 arg digest | return bytes by kind (4/8/x87 float/double/struct size) | out-param bytes`; managed references as stable ids (`ObjectGuid` when the object has a proxy, else "new object #n" in creation order); native-to-managed records `seq | method token (MVID + token) | receiver id | arg digest`. zstd per frame.

**Size [inferred, I-123-4, I-123-5].** One meta search: ~200-2,000 IC calls x ~12-20 B = **~4-40 KB**; the sampled pilot rate (2.5-7.5 searches/s, docs/122 §2.3) gives **~0.6-18 MB/min**. The whole boundary (every IC on the sim thread, all callbacks): rate unmeasured, estimated 50k-300k calls/s, **~60-360 MB/min** raw.

**Determinism.** N1 (record draws), N2 (record `TickCount`), N3 (record resumptions), N6 (IL vs native) are manageable; **N4 and N5 are not**: a fresh heap gets other addresses and other collection points. Worse, the replay only covers what crosses the boundary: managed fields that scoring reads (motives, relationships) were never answers of any IC, so a replay with no managed world has nothing to read.

| Unlocks | Cost | Game runs | Risks | Verdict |
|---|---|---|---|---|
| Replay of code that builds all its managed inputs itself (rare in sim code); as a **trace**, the "first differing IC" diagnostic of G3 and G-A4 | full boundary: 25-45 h (per-signature marshalling of 1,775 ICs, callbacks, task order); trace only, on top of docs/122's guard thunks: **2-4 h** | 2-4 | N4/N5 divergence; ref-returning ICs need an identity map | **no as the world source; yes as a trace** inside the recommendation |

### 2.2 (B) Restore the managed heap from a save

**What the game does [verified: decompiled `ScriptCore.LoadSaveManager`, `ScriptObjectGroup`, `PersistedClass`].** Native world load calls managed `LoadSaveManager.BeginLoadObjects(stream, nativeReader)` (a bound method handle, docs/119 §1.2 step 7), which reads the save's script-state resource (`.nhd` type `0x06B981ED` "OBJS", 5.5-8.5 MB and 170k-300k records in our saves, docs/09 §6 [verified there]; `tools/harness/save-sources.ts` already parses it) with the managed `PersistReader`/`PersistedClass` over `FastStreamReader`, whose bytes come from the `StreamHost_Read*` ICs. Native objects inside the stream come back as handles through `LoadSaveManager_LoadNativeObject`. Native then calls `BindLoadedObject(proxy, index)` for every scripted native object, `LoadObjectStack` for saved task stacks, and the managed side runs `IPersistPostLoad` and the gameplay load sequence (`GameStates`, world-load-finished and startup handlers, per-object `OnLoad`/`OnStartup`). 203 `PersistableStatic` uses in 107 files [verified: grep] persist some statics; the rest are rebuilt by those handlers. `LoadSaveManager_LoadGame_Impl` itself is UNSAFE (docs/62).

**In the host.** The reader part is easy: the `OBJS` bytes from the save via `tools/dbpf.ts`, ~15 `StreamHost` read ICs answered from a byte buffer, `LoadNativeObject` answered with opaque handles (I-123-6). That yields the persisted object graph, unbound. The hard part is the rest: proxies need the native object list (ids, classes) of the world file; the fix-ups reach world ICs (lots, terrain, positions, routing, catalog) that only a loaded world answers (I-123-7).

| Unlocks | Cost | Game runs | Risks | Verdict |
|---|---|---|---|---|
| Raw graph: offline queries over households, relationships, SimDescriptions (a save inspector); with fix-ups: a world at load time | reader: 3-5 h; full load path: 30-60 h, IC surface unknown (hundreds) | 0 for the reader; 2-4 to learn the load surface | the state is the save's, not a cut: no Mode R reference; fix-up surface; N4/N5 on the fresh heap | **no** for M3 (keep the reader idea for save tooling) |

### 2.3 (C) Synthetic world built by managed code in the host

**What.** Create Sims, households and lots through script APIs (`SimDescription`/genetics, `Sim` instantiation, lot setup) with stubbed engine answers, or build objects without constructors and set fields by reflection.

| Unlocks | Cost | Game runs | Risks | Verdict |
|---|---|---|---|---|
| Hand-made fixtures for unit tests of single scoring functions and shims; no game data needed | 20-40 h for a few scenarios (CAS, outfit, genetics and object-creation ICs; every scenario is new code) | 0 | no game reference, so no bit-equal check and no Mode R; fixtures drift from real worlds; uninitialised objects miss invariants the real load sets | **no** (docs/122 T1-T4 already cover shim tests with synthetic rows) |

### 2.4 (D) Hybrid: (A) for native answers, (B) for managed objects

**What.** Load save S in the host as in (B); replay the native answers and native-to-managed calls the game produced while loading S (a load-phase record, (A)), so the game's own fix-ups run in the host; then replay the IC answers of the first sampled meta searches after load and compare with the game's scores.

| Unlocks | Cost | Game runs | Risks | Verdict |
|---|---|---|---|---|
| A post-load world built by the game's own code; in principle replay forward in time (more records) | 40-70 h (full-boundary recorder incl. load, both directions, identity map for native-created managed objects) | 4-8 | load records are large (load is IC-heavy; unmeasured); N4/N5 make iteration order and finalizer effects diverge, so "first difference" hunts never end; only states right after a load | **no**; fallback only if a time-evolving offline sim is ever wanted |

### 2.5 (E) World image: restore the game's memory at the same addresses [design]

**Why it works.** The host already maps TS3W.exe at its fixed base `0x400000` and runs its Mono (docs/119 §8). Everything the managed world consists of is ordinary memory of that process: the Boehm heap sections, the Mono structures on EA's allocator (eglib thunks, docs/118 D1), TS3W `.data`/`.bss` (icall hash, `mono_defaults`, binder map, GC globals), and the MonoScriptHost object (RNG at `+0xC30`). Restored at the same virtual addresses, all pointers stay valid, hashes stay the same (N5 gone), the binder map runs the same native bodies (N6 gone), the RNG is at the same position (N1 gone), and native engine objects are frozen at one instant (N7 gone). N2-N4 do not apply to a one-shot run from a fresh restore. Private memory is ~1.84-2.04 GB in BP live (docs/66 §2 [verified there]); 32-bit, so it fits a Large-Address-Aware host.

**Capture (game side).** At a docs/122 cut (return of `MonoScriptHost_Simulate` `0xD81840`) with a capture request pending:
1. The sim thread posts "capture" to a helper process (new small C tool next to monohost) and waits.
2. The helper suspends every other game thread, writes the image, and records thread contexts and TEB TLS slots of the sim thread.
3. With the others still suspended, the sim thread runs the **reference**: the scoring driver (docs/122's `AutShadow.ScoreMeta`, or its first slice if M3 runs before the pilot) on the request; results go to a side file `<image>.ref` with the IC trace of (A). Watchdog 2 s: if the reference blocks on a lock a suspended thread owns, the helper resumes the others and the capture is marked `loose` (its reference may then see moved native state).
4. Resume. Stall per capture: dump write of ~2 GB, est. 2-6 s [inferred, I-123-11]. Capture jobs are not timing runs.

**Image contents [design].** All `MEM_PRIVATE` committed regions; TS3W's image regions (writable sections, plus the dumped `.text` as an option, see risks); the image regions of our modules and other ASIs only if the TS3W `.text` patches jump into them; no `MEM_MAPPED` and no other `MEM_IMAGE` (system DLLs, d3d9/DXVK, drivers). Header: region table (VA, size, protection, owner), module list with bases and timestamps, the sim thread's context, stack range and TLS slot values, the TLS index values stored in `[0x11959DC]` (domain) and `[0x11F4160]` (interpreter context) (docs/118 D9), the exe hash, ts3native/ts3fixes build ids. Own format (header + raw regions, zstd per region) rather than a minidump: the restore needs exact owners and no OS-only streams [design].

**Restore (host side, `monohost image <file>`).**
1. Launcher creates a child `monohost` **suspended** (only ntdll and the exe are mapped then), allocates every image region in the child at its VA with `VirtualAllocEx` and writes it, then resumes the child. The child's own heap and stack land in what is left, so collisions can only be with the few regions present at creation (I-123-2). Same pattern as M1.1's reserve-then-free of `0x400000`-`0x125A000` (docs/119 §8), moved one level up.
2. The child maps TS3W.exe at `0x400000` (clean `.text` from `game-copy/monohost`, or the dumped `.text`), resolves imports itself (M1.1 code), then overwrites the writable sections with the dumped bytes.
3. TLS: claim the game's TLS indices in the child (set the bits in the PEB TLS bitmap or `TlsAlloc` up to them) and write the sim thread's slot values for the indices TS3W uses (I-123-10).
4. Locks: reset the known locks that a suspended thread may have owned at the dump (Mono loader lock `0x11F43A8`, the GeneralAllocator / S3PP mimalloc locks, any `CRITICAL_SECTION` whose owner is not the sim thread) to free; kernel handles inside them are dead in the child but unused while uncontended (single thread) (I-123-9).
5. GC: the root hook pushes the calling thread's stack (docs/118 D4); the child pushes the restored sim-thread stack range as well, so the game's roots at the cut are the child's roots. Collections stay off for scoring runs (one-shot, no need); M4 turns them on (I-123-8).
6. ICs: every EA IC entry gets the docs/122 guard thunk: **real body** for the read-only allow-list (docs/62 SAFE plus docs/121 class a), **snapshot shim** when testing the pilot's shims, **fail loud** for the rest. Writes from real bodies (door lazy cache, handle refcount, docs/121 §8.4) land in the child's private copy and vanish with it.
7. Run the driver on the request read from the restored `AutShadow.sReq`; compare with `<image>.ref` bit for bit; on a difference, compare the child's IC trace with the recorded one and name the first differing IC.

| Unlocks | Cost | Game runs | Risks | Verdict |
|---|---|---|---|---|
| **Offline Mode R** (pilot shim and driver bugs fixed against fixtures, not jobs); docs/118 **G3** per cut; **M4** GC stress on a real heap; **G-A2** with real data; offline managed-heap inspection behind a crash (crash-time image), e.g. which Sim's queue or which lot list is broken; real-body vs shim answers on the same instant (tests docs/122 §2.2 rows) | **13-22 h** (§4) | **2 capture jobs** (BP, IP), 0 clean nights | collisions, locks, TLS, patched `.text`, image size (§5) | **yes, recommended** |

## 3. Recommendation

**(E) world image, with (A) only as the per-run IC trace.** It is the one option where equality with the game holds by construction instead of by an ever-growing list of replayed inputs, and it is the only one that gives the pilot an offline Mode R. It costs a third of (D) and does not touch the pilot's critical path: if the image gate fails, the pilot runs Mode R in game as docs/122 already plans.

What changes in docs/118: M3 becomes "world image + reference per cut" instead of "record/replay over a 10-minute load"; G3 is redefined in §4.2. M4 runs on images. The trace format of §2.1 is what the docs/122 guard thunks write in Mode R anyway (no second recorder).

## 4. M3 steps and gates

### 4.1 Steps

| Step | What | Static or game | Effort |
|---|---|---|---|
| M3.0 | Static checks: the region classes of a live process (owner of each private region; which are Boehm sections via the GC heap-section table); TLS indices TS3W and Mono use; lock list (Mono loader lock, allocator locks, EA `CRITICAL_SECTION` globals); `tools/hook-sites.ts` patch sites of S3SS, S3PP and ts3native intersected with the native bodies of the IC allow-list (decides clean vs dumped `.text`) | static | 1-2 h |
| M3.1 | Capture: ts3native `[WorldImage]` switch (off by default) with a harness trigger; the helper tool (suspend, region writer, thread context, zstd); `<image>.ref` writer and the (A) trace from the docs/122 guard thunks or, before the pilot, from a minimal ts3fixes driver that is the first slice of `AutShadow.ScoreMeta` | build | 3-5 h |
| M3.2 | Restore: launcher + child (`monohost image`), region writer, TS3W mapping and section overwrite, TLS, lock reset, GC root push of the restored stack | build, offline | 5-8 h |
| M3.3 | Run and compare: guard thunks with the three IC policies, driver invoke through `0xE5A600`, bit compare, first-differing-IC report | build, offline | 2-4 h |
| M3.4 | Selftest checks in the monohost style (`M3-restore`, `-statics`, `-ref-equal`, `-trace-equal`, `-shim-vs-real`) and docs | offline | 1-2 h |
| M3.5 | Capture jobs: `bp-worldimage`, `ip-worldimage` (5 min each, 5 captures per job at sampled cuts, `aut-meta-burst` repro so meta searches fire) | game: 2 jobs | 1 h of work + 2 jobs |
| **Total** | | | **~13-22 h**, 2 game jobs, 0 clean nights |

### 4.2 Gates

| Gate | After | Pass when | Fail means |
|---|---|---|---|
| G3-0 | M3.0 | every region class has an owner rule; lock and TLS lists complete for the code the driver reaches | extend the lists before building |
| G3-1 | M3.2 | a restored image runs managed code: three statics read in the child equal the values ts3native logged at capture (`SimClock` ticks, the number of lots in `LotManager`, the MT index at `+0xC30`) | collision, TLS or lock gap: the log names the region, index or lock; two failed tries = stop (E), pilot keeps in-game Mode R |
| G3-2 | M3.3 | one cut: every (meta object, ad) score bit-equal with `<image>.ref`, and the IC trace equal | the first differing IC names the missing input (real-body allow-list, lock, patched `.text`) |
| **G3** (replaces docs/118 G3) | M3.5 | 10 cuts per world (BP, IP), all `strict` (not `loose`): 0 mismatches, real-body and shim answers equal where both run | fix, then recapture; `loose` captures do not count |
| G4 (docs/118, now on images) | M4 | forced collection every N allocations during the replay on an image: 0 mismatches, 0 faults | a root is missed: fix before M5 in game |

## 5. Risks of (E)

| # | Risk | Effect | Mitigation |
|---|---|---|---|
| 1 | A region collides with something the child has at creation (ntdll, PEB, the exe, the initial stack) | restore fails | restore before the child's loader runs (suspended child); the launcher's own exe at a high fixed base; collision list in the log (I-123-2) |
| 2 | A suspended thread owned a lock at the dump | deadlock in the reference (game) or the child | game: 2 s watchdog, `loose` mark; child: reset list from M3.0 plus a watchdog that names the lock address (I-123-9) |
| 3 | TS3W `.text` was patched by S3SS/S3PP/ts3native; a clean `.text` runs vanilla native bodies, a dumped one jumps into mod code | answer differs from the game's, or a jump into unmapped memory | M3.0 intersection; if empty, clean `.text`; else restore the dumped `.text` and those modules' images with their imports rebound (M1.1 import code) |
| 4 | Image size (~2 GB raw) and capture stall (2-6 s) | disk use, capture jobs perturbed | zstd; keep only the fixtures in use; captures only in capture jobs, never in timing runs (memory: clean night testing) |
| 5 | Native state of other threads mid-update at suspend | IC real bodies read a torn structure | suspend at the cut, where the sim thread owns the world; real bodies limited to the read-only allow-list; shim-vs-real compare flags it |
| 6 | Kernel objects (events, files, sockets) are dead in the child | a real IC body that waits or does I/O hangs or fails | such ICs are not on the real-body allow-list (docs/62 classes); fail loud |
| 7 | The game's roots at the cut include more than the sim-thread stack (other threads' stacks registered with the GC) | M4 frees a live object | push every restored thread stack the GC knows (I-120-1 says which threads are registered) |
| 8 | Images contain personal data (Sim and household names, Steam persona name) | leak if published | images and refs live in `game-copy/` (git-ignored); never committed (CLAUDE.md repository rule) |

## 6. Ledger and next step

Open claims: docs/51 §152, I-123-1 to I-123-12.

**Next (when Mono is unparked):** M3.0 static checks, then M3.1-M3.2 to G3-1. M3 needs no part of M5; the reference driver is the docs/122 driver's first slice, so M3.1 and the pilot's S-steps share code.
