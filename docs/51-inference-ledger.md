# 51. Inference ledger (mapping waves, docs/32-50 and 52-62)

Every claim marked [inferred] in docs/32-50 (§3) and docs/52-62 (§3b), plus [verified] static claims that a runtime check should back before a fix depends on them, with how to test each one. Rows that group many alike claims say so. Tags as in AGENTS.md.

## 1. How the rows get a verdict

- **Run:** `node tools/harness/queue.ts tools/harness/queues/verify.json` (two jobs, BP and IP, one load each, ~8 min of play each; 0.10.8: repro `verify-v22`, `minCounters` 22, `ThreadedObjects` 0). Each job loads `game-copy/ts3native.asi.verify` with `[Verify] Enabled=1` and every sub-switch on (`Threads`, `Races`, `Costs`, `Memory`), samples the main thread (`mainstack: "main"`) and runs the `verify-sweep` repro (moodlets, bulk outfit change, CAS open/fill/close, thumbnails + save, camera pan). A job refuses before the game starts when the asi is missing, and after the load when `/native` reports counters older than v21 (`minCounters`). The dump after the load also zeroes the `[Verify]` maxima (`/native?vfresetmax=1`), so the run has a live window.
- **Fill:** `node tools/harness/verify-verdicts.ts --run verify-<date>-bp-verify --run verify-<date>-ip-verify [--write]` reads each job's full `/native` dump (`probe-out/queue/<run>-native.json`) and main-thread stacks (`probe-out/profile/<run>-mainstack.jsonl`), applies the rule column over the live window (counts and `*Us` = after - before, maxima since the reset at load; docs/15 [Verify]) and writes `confirmed` or `refuted` with the numbers into empty verdict cells. `review` rows (no rule, or a rule that cannot decide) stay empty for a human.
- **Static only:** the claim cannot be measured at run time (names, versions, roles of uncalled code, licence facts); it stays open until a decompile settles it. **sampler:** existing samplers in a normal profile run (`simstack`, `managed`); repro mode skips them, so these are not part of verify.json. **fix build:** the claim is the expected gain of a candidate, measured only by building it (A/B).

## 2. vf counter names (contract with the [Verify] module)

The rules match `/native` keys by a target and a suffix: `vf<Group><Target><Suffix>`. Target = the function or global address in hex without `0x` (`D5D910`), or a short token (`Device`, `R1`, `Scene`, `SpeedTree`). Thread-role suffix `Main`, `Sim`, `Other` (`Job*` and `Off` count as Other) for call counts by thread; race keys end in `Race` or `Overlap` (two threads inside the guarded pair or overlap group at once; a key that only contains the word, such as `vfRaceC2A840Calls`, is no race key); cost keys end in `Us`, `Calls`, `MaxUs`; memory keys are `vfMem<Target>Bytes`. Counters are cumulative from game start; the helper takes the live window (after - before) when the dump has both. If the module names keys differently, adjust `keysFor` in `verify-verdicts.ts`, not the ledger.

v22 groups (0.10.8): `vfMono` (Mono warm-up entries, arena, GC_free, managed entries), `vfRt` (docs/60 §2 routing sites), `vfEv` (pump passes, remote calls, script message drain, lot-add context); the thread-slot suffixes are the same.

Rules: `main:T` / `sim:T` (only that role hit T), `offmain:T` (Sim + Other > 0), `both:T` (Main and Sim both > 0), `race:T` (any race key > 0), `max:T<N` / `max:T>N` (largest MaxUs below / above N us; the `>` form since 2026-10-16), `seen:T` (any role key > 0; 0 = review), `none:T/D` (T's role keys 0 while D's > 0; T > 0 refutes), `mem:T<N` (below N MB), `stackmain:A[-B]` (main samples in function A or range A-B), `mainshare:A-B>P` (share of main samples in percent), `roles:T` / `cost:T` (print only). Full list in the script header.

## 3. Ledger

| id | doc § | claim | how to test | repro | expected if true | rule | verdict |
|---|---|---|---|---|---|---|---|
| I-32-1 | 32 §1 | EAText (font server, glyph cache) runs on the UI/render (main) thread | main sampler share in the EAText range | verify-moodlets | main samples in 0x44EECB-0x46218D > 0 | `stackmain:44E000-462200` | confirmed (verify-2026-10-15-bp-verify+verify-2026-10-15-ip-verify: 7 of 2991 main samples (0.23%)) |
| I-32-2 | 32 §1 | libpng is 1.0.5 (version argument at three call sites) | static only | - | - | - |  |
| I-32-3 | 32 §1 | Expat sits under EA's UTFXML / XmlStreamAdapter | static only | - | - | - |  |
| I-32-4 | 32 §1 | IGA Radial SDK 6.1.0.5 / 6.0.12.0 are SDK versions | static only | - | - | - |  |
| I-32-5 | 32 §1 | EAWebkit.dll is loaded only on demand (LoadLibrary when a web view opens) | repro + observation: module list before/after opening the in-game store | - | EAWebkit.dll absent until the store opens | - |  |
| I-32-6 | 32 §1 | TransGaming Cider hooks are inert on Windows | static only | - | - | - |  |
| I-32-7 | 32 §1 | Telemetry costs little (file append) | main sampler share in 0x892905-0x8935EE | verify-sweep | < 0.5% of main samples | `mainshare:892900-893600<0.5` | confirmed (verify-2026-10-15-bp-verify+verify-2026-10-15-ip-verify: 0 of 2991 main samples (0.00%)) |
| I-32-8 | 32 x64 | Mono 1.2.3 and SpeedTreeRT 4.x block a 64-bit rebuild even with source for the rest | static only | - | - | - |  |
| I-32-9 | 32 §4 | libjpeg-turbo would give faster decode but no sim-thread gain; a modern memcpy saves a fraction of 2.2% | fix build | - | - | - |  |
| I-33-1 | 33 §2, §10 | Roles of 0x6795D0 (PhysShape_RayLocal), hull helpers 0x67CC90 / 0x67D290 / 0x67D480-0x67D920 | static only | - | - | - |  |
| I-33-2 | 33 §2 | The physics service has no per-frame step (nothing moves shapes but their owners) | static only | - | - | - |  |
| I-33-3 | 33 §4 | Camera and UI picking callers of the physics queries run on the main thread | vf threads: ray entry 0x6583E0 by thread (0.10.7 probe: slot 12) | verify-pan | Main > 0 from picking, Sim from routing | `roles:6583E0` |  |
| I-33-4 | 33 §5 | The route worker's ray path 0x6583E0 -> 0x686CC0 is not proxied; safe in worker mode 1 because the sim waits | vf threads + overlap on 0x686CC0 (0.10.7 probe: slot 13, self overlap `vfRace686CC0Overlap` = two threads inside at once); needs `[RouteWorker]` mode 1, which verify.json does not switch on, so Other stays 0 there | verify-pan | Other > 0, no overlap with a writer | `race:686CC0` |  |
| I-33-5 | 33 §6 | Physics costs ~32 ms/s pooled, ~38 ms/s on IP (5 Hz method) | sampler (simstack) | - | - | - |  |
| I-33-6 | 33 §7 | P3: reusing the RangeShapeResult vector is a small gain | fix build | - | - | - |  |
| I-34-1 | 34 §1 | SpeedTreeRT is 4.x, rebuilt by EA from source | static only | - | - | - |  |
| I-34-2 | 34 §2.1 | SpeedTreeRenderer_ctor 0x7140D0 runs on the main thread (CRT static init) | vf threads 0x7140D0 (0.10.7 probe: slot 14; CRT static init may run before the hook is in: no calls = no data) | verify-sweep | Main only | `main:7140D0` |  |
| I-34-3 | 34 §2.1 | SpeedTreeRenderer_RenderFrame 0x7135B0 runs on the main/render thread | vf threads 0x7135B0 + main sampler (0.10.7 probe: slot 15) | verify-pan | Main only | `main:7135B0` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThr7135B0Main=120925, vfThr7135B0Sim=0, vfThr7135B0Other=0, vfThr7135B0OffDevice=0, vfThr7135B0Us=4173608, vfThr7135B0MaxUs=2207) |
| I-34-4 | 34 §2.2 | LOD fetch/set mapping (0x7B8880, 0x7B9570) and SetTime 0x7BA0C0 roles | static only | - | - | - |  |
| I-34-5 | 34 §3, 48 §5 | g_SpeedTreeAllocBytes [0x11D8628] (non-atomic ADD/SUB) is only written from one thread at a time | skipped: the writers are 110 inline ADD/SUB sites in 56 RT functions, no entry to hook; a race on a counter that is not a live total (I-34-6) also tells nothing | verify-pan | no overlap | - |  |
| I-34-6 | 34 §5 | SpeedTree RT heap is a few MB (~80 KB engine block per model, few species) | vf memory: read [0x11D8628]. 0.10.7: readout dropped, [0x11D8628] is a net of unpaired adds and subtracts (one free subtracts 0x13800 where the alloc adds 0x13810; read -10 MB, flat) [verified asm + measured]; needs an allocator-side count | verify-pan | < 16 MB | `mem:SpeedTree<16` |  |
| I-34-7 | 34 §6 | SpeedTree costs only on the main thread (wind 0x712F00, render 0x7135B0); nothing measured yet | vf costs 0x712F00 per call (0.10.7 probe: slot 16) + main sampler | verify-pan | a few ms per s on main | `cost:712F00` |  |
| I-34-8 | 34 §6 | SpeedTreeClusters_Rebuild 0x712480 runs on main, not the sim thread, during lot streaming | vf threads 0x712480 (0.10.7 probe: slot 43 on the tree rebuild probe) | verify-pan | Main only | `main:712480` |  |
| I-35-1 | 35 §0, §4 | Moving the rest of audio off the sim thread gains 1-2 ms/s (0.1-0.2%) | sampler (simstack) | - | - | - |  |
| I-35-2 | 35 §1 | The RwAudioCore watchdog thread checks for a lost or changed device | static only | - | - | - |  |
| I-35-3 | 35 §1.1 | Audio commands arrive at most one sim frame plus one audio period late | static only | - | - | - |  |
| I-35-4 | 35 §2.1 | Audio_StartObjectSoundImpl returns a value from the object's audio component | static only | - | - | - |  |
| I-35-5 | 35 §2.1 | Sound-finished callbacks run later on the sim thread when Update drains the results | vf threads on the callback dispatch in audio Update 0x863DC0 (0.10.7 probe: slot 17) | verify-sweep | Sim only | `roles:863DC0` |  |
| I-35-6 | 35 §3 | docs/20's Mono runtime range 0xE20000-0xEF0000 overlaps RWAC from 0xEC0000 | static only | - | - | - |  |
| I-35-7 | 35 §4 | Command building ~1 ms/s; an emitter position snapshot costs about what it saves | sampler (simstack) | - | - | - |  |
| I-36-1 | 36 §1, §3.2 | ThreadedObjects deadline 5000 is µs (5 ms at speed 1); tasks overrun it (~20 ms per call) | vf costs 0xD7F8B0 per call (0.10.7 probe: slot 18, MaxUs over the live window) | verify-sweep | MaxUs well above 5000 | `max:D7F8B0>5000` | confirmed by hand 2026-10-16: max 885 ms, far above 5 ms (the rule was `max:D7F8B0<5000`, inverted; fixed with the `>` form). 0.10.8: the probe needs `[Verify] ThreadedObjects=1` (S3PP's stage profiler owns 0xD7F8B0, docs/68 §4 #1); verify.json keeps it 0 |
| I-36-2 | 36 §3.3 | Service 0x868EE0 belongs to the audio range | static only | - | - | - |  |
| I-36-3 | 36 §4, 43 §4 | UI ICs are called only from the sim thread | vf threads on a window IC: `LoadLayout` 0x782BC0 as the marker (0.10.7 probe: slot 19; GetMainWindow 0x779540 and the small window ICs start with `push esi; push edi; call rel32`, not hookable at the entry) | verify-moodlets | Sim only | `sim:782BC0` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThr782BC0Main=0, vfThr782BC0Sim=2241, vfThr782BC0Other=0, vfThr782BC0OffDevice=2241, vfThr782BC0Us=5517337, vfThr782BC0MaxUs=15686) |
| I-36-4 | 36 §4 | One RenderWare file system worker per device (0x401BE0) | vf threads: calls of the worker start 0x401BE0 = threads started (0.10.7 probe: slot 20) | verify-sweep | 1 per device | `roles:401BE0` |  |
| I-36-5 | 36 §4 | CallbackProcessor runs timer callbacks; network threads are third-party online code | static only | - | - | - |  |
| I-36-6 | 36 §4 | Thread pool link WorkerProc -> JobRunner_Loop and fields (min 3, max 16, idle 500 ms) | vf threads: calls of WorkerProc 0x4E1DF0 = workers started (0.10.7 probe: slot 21) | verify-sweep | 3 workers idle, up to 16 | `roles:4E1DF0` |  |
| I-36-7 | 36 §5 | AsyncLoader 0x7297E0 posts with record mask 2 | static only | - | - | - |  |
| I-36-8 | 36 §5 | Script host lists +0xBD8 / +0xC04 are sim-thread only | static only | - | - | - |  |
| I-36-9 | 36 §5 | SimThreadCameraMessage 0x96C0D0 is drained on the sim thread | skipped: 0x96C0D0 starts with `push edi; call rel32` (relative operand in the first 6 bytes); needs a hook in its caller | verify-pan | Sim only | - |  |
| I-36-10 | 36 §6 | The JobManager lock (call sites pass timeout pointer 0xFD9744) is hot only if jobs are tiny | vf costs: Lock_Acquire waits with timeout pointer 0xFD9744 by thread (0.10.7 probe: slot 44; 0xFD9744 is a static -1 passed as the timeout, the lock is ecx [verified asm]) | verify-sweep | small waits per s | `cost:FD9744` |  |
| I-36-11 | 36 §8 | C2: "any" jobs are thread-agnostic; C3: more workers help loads/CAS, not the sim | fix build | - | - | - |  |
| I-37-1 | 37 §2 | Wrapper +0xF54 holds the adapter VendorId | repro + observation: probe read of wrapper +0xF54 vs the DXVK id | - | 0x10DE under DXVK | - |  |
| I-37-2 | 37 §5 #2 | A TDR never recovers (TestCooperativeLevel internal error treated as wait) | static only (no safe way to cause a TDR) | - | - | - |  |
| I-37-3 | 37 §5 #3, 40 S1 | Without D3DCREATE_MULTITHREADED, texture create 0x619770 / 0x618570 is reached off the main thread by IC paths | vf threads on the device wrapper creates (0.10.7 probe: 0x619770, slot 22) | verify-thumbs-save | Sim > 0 | `offmain:619770` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThr619770Main=1246, vfThr619770Sim=1276, vfThr619770Other=0, vfThr619770OffDevice=1276, vfThr619770Us=899, vfThr619770MaxUs=21) |
| I-37-4 | 37 §5 #4, C6 | No FPU_PRESERVE: main-thread x87 runs at 24-bit precision (also under DXVK); the sim thread does not | repro + observation: x87 control word read on main and sim | - | main PC = single, sim = double | - |  |
| I-37-5 | 37 C4 | DxDiag provider init is slow at start-up | vf costs over start-up (DxDiag init) | - | seconds at start | - |  |
| I-37-6 | 37 §11 | Services/Canvas +0x15C4 (null device) is a headless option | static only | - | - | - |  |
| I-38-1 | 38 §3 | Lot +0x298..+0x2E8 are per-lot managers | static only | - | - | - |  |
| I-38-2 | 38 §5 | The front-end world load path through 0xC6D970 runs on main; the IC load on sim | vf threads 0xC6D970 (0.10.7 probe: slot 23) | verify-sweep | Main only | `main:C6D970` |  |
| I-38-3 | 38 §1, §6 [verified-static] | Terrain LOD changes swap the cell collision shape (cell+0x38, 0xC2A840) on main with no lock | vf threads 0xC2A840 (0.10.7 probe: slot 42 on the swap probe) | verify-pan | Main only | `main:C2A840` |  |
| I-38-4 | 38 §6, C1 [verified-static] | The swap races sim-thread readers through 0xC2A570 (use-after-free lead) | vf races 0xC2A840 vs 0xC2A570 | verify-pan | overlap > 0 | `race:C2A840` |  |
| I-38-5 | 38 §6 | Cell render kd-trees are safe while the shape holds its reference | static only | - | - | - |  |
| I-38-6 | 38 §6 | The lazy lot grid rebuild 0xC688A0 races main vs sim (rare, right after a lot change) | vf threads 0xC688A0 (0.10.7 probe: slot 24) | verify-pan | Main and Sim both > 0 | `both:C688A0` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThrC688A0Main=38, vfThrC688A0Sim=42326223, vfThrC688A0Other=0, vfThrC688A0OffDevice=42326223, vfThrC688A0Us=1076184, vfThrC688A0MaxUs=3644) |
| I-38-7 | 38 §6 | Synchronous remote calls (0x7D98C0) are a hitch for live lot removals | vf costs: sim wait in 0x7D98C0 (0.10.7 probe: slot 25; skipped when `[LotStream] SyncWait=1` owns the address) | verify-pan | waits of a frame or more | `cost:7D98C0` |  |
| I-38-8 | 38 C2, C3 | Sin/cos cache ~4-8 ms/s; id -> lot hash ~3-5 ms/s | sampler (simstack), then fix build | - | - | - |  |
| I-39-1 | 39 §0 #6, R2 [verified-static] | GetKeyList 0x4B1AE0 walks the database array without a lock while RegisterDatabase changes it | vf races 0x4B1AE0 vs 0x4B2D00 | verify-cas | overlap > 0 (race path real) | `race:4B1AE0` |  |
| I-39-2 | 39 §1 | Names of ResourceMan / DBPF / AsyncLoader / RWFS functions (0x4B2EC0, 0x4B0960, 0x4B18A0, 0x4A7DE0, 0x729E10, 0x729CD0, 0x401D10) | static only | - | - | - |  |
| I-39-3 | 39 §1.4, §2.2 | AsyncLoader_Complete 0x7294F0 runs on the thread that services the loader | vf threads 0x7294F0 | verify-pan | one role (main pump) | `roles:7294F0` |  |
| I-39-4 | 39 §6, R8 | Async reads keep an extra MemoryStream copy (transient MB per streamed resource) | vf memory: transient bytes in the async path | verify-pan | MB per burst | `cost:7294F0` |  |
| I-39-5 | 39 R1, R3-R6 | Gains of the resource candidates (key map, decode threads, MemoryUsageLimit, parallel index, prefetch) | fix build | - | - | - |  |
| I-40-1 | 40 §3 | Texture requests (factory 0x722E00) come from sim (sync script loads), the resource JobThread or main | vf threads 0x722E00 (0.10.7 probe: slot 26) | verify-cas | more than one role | `roles:722E00` |  |
| I-40-2 | 40 §3 | Sampler binds and managed uploads happen on the render/main thread | main sampler in the device wrapper 0x60E000-0x61B000 | verify-sweep | > 0 main samples | `stackmain:60E000-61B000` | confirmed (verify-2026-10-15-bp-verify+verify-2026-10-15-ip-verify: 446 of 2991 main samples (14.91%)) |
| I-40-3 | 40 §4 | DXVK keeps a CPU copy of MANAGED buffers | static only (DXVK source) | - | - | - |  |
| I-40-4 | 40 §5 | Under DXVK the DxDiag VRAM value still wraps at 4 GB | repro + observation: probe read of the engine's VRAM value | - | 0 MB on an 8 GB card | - |  |
| I-40-5 | 40 §6 | Mapped memory above DXVK's 100 MB texture cap comes from other DXVK mappings | /memory mappedMB (queue row memory before/after) against DXVK's texture cap; not a vf key, read by hand | verify-pan | mappedMB > 100 with textures capped | - |  |
| I-40-6 | 40 E5, S2-S4 | Gains of textureMemory below 100 MB, MULTITHREADED flag cost, upload budget, mip drop | fix build | - | - | - |  |
| I-40-7 | 40 S3 | New-texture uploads at first use make main-thread bursts (lot load, CAS) | main sampler share in the wrapper during CAS and pan | verify-sweep | > 2% of main samples | `mainshare:60E000-61B000>2` | confirmed (verify-2026-10-15-bp-verify+verify-2026-10-15-ip-verify: 446 of 2991 main samples (14.91%)) |
| I-41-1 | 41 §1 | GPU waits hide in Device_Present 0x611680 (vsync, DXVK queue) | main sampler share in Present | verify-sweep | > 5% of main samples | `mainshare:611680-611800>5` | refuted (verify-2026-10-15-bp-verify+verify-2026-10-15-ip-verify: 6 of 2991 main samples (0.20%)) |
| I-41-2 | 41 §2.1 | The 3D scene is drawn by the UI scene window; 0x7EB6D0 calls Begin/EndFrame | main sampler | verify-sweep | > 0 main samples in 0x7EB6D0 | `stackmain:7EB6D0` | confirmed (verify-2026-10-15-bp-verify+verify-2026-10-15-ip-verify: 80 of 2991 main samples (2.67%)) |
| I-41-3 | 41 §4 | Main waits, longest first: Present, EndFrame job waits, sync jobs, Sleep(10) | main sampler top frames | verify-sweep | that order | - |  |
| I-41-4 | 41 §5 | At 480 TPS and 60 FPS the ring keeps 2 of ~8 sim frames; the main thread drains every message | vf costs: frames published (`vfCostFrameDbPublished`, 0x593600 on sim) vs consumed (`vfCostFrameDbConsumed` = 0x693780 calls) (0.10.7 probe: v21) | verify-sweep | ~8 published per consumed | `cost:FrameDb` |  |
| I-42-1 | 42 §1, §3 [verified-static] | Outfit builds (BuildModelMsg 0x5AD8F0, BuildStep 0x5E2050) run on main, not the sim thread | vf threads 0x5AD8F0 (0.10.7 probe: slot 27) | verify-outfits | Main only | `main:5AD8F0` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThr5AD8F0Main=139, vfThr5AD8F0Sim=0, vfThr5AD8F0Other=0, vfThr5AD8F0OffDevice=0, vfThr5AD8F0Us=2345429, vfThr5AD8F0MaxUs=32972) |
| I-42-2 | 42 §3 | BuildStep 0x5E2050 (skin job inline) runs on main | vf threads 0x5E2050 (0.10.7 probe: slot 28) | verify-outfits | Main only | `main:5E2050` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThr5E2050Main=16714, vfThr5E2050Sim=0, vfThr5E2050Other=0, vfThr5E2050OffDevice=0, vfThr5E2050Us=19374951, vfThr5E2050MaxUs=160007) |
| I-42-3 | 42 §5 | SimService request list (call sites pass timeout pointer 0xFE4DC4) is posted to from the sim thread | vf threads: Lock_Acquire with timeout pointer 0xFE4DC4 by thread (0.10.7 probe: slot 45; posters 0x5EDA20 from IC_CASUtils_SimOutfitFreeImpl, swap 0x5F0DF0/0x5F0E50 on main, so Main > 0 too) | verify-outfits | Sim > 0 | `offmain:FE4DC4` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThrFE4DC4Main=31657, vfThrFE4DC4Sim=562, vfThrFE4DC4Other=0, vfThrFE4DC4OffDevice=562, vfThrFE4DC4Us=2084, vfThrFE4DC4MaxUs=46) |
| I-42-4 | 42 §5 | CAS-internal locks are taken mostly on main (compositor 0x5FED00-0x600800) | main sampler in the compositor range | verify-cas | > 0 main samples | `stackmain:5FED00-600800` | confirmed (verify-2026-10-15-bp-verify+verify-2026-10-15-ip-verify: 2 of 2991 main samples (0.07%)) |
| I-42-5 | 42 §1, CAS2 [verified-static] | SimService_Update has no deadline unless [SimService+0x139]; many builds make main hitches | vf costs: SimService_Update max per frame | verify-outfits | MaxUs > 16000 with 6 builds | `cost:SimService` |  |
| I-42-6 | 42 CAS1 | Cached presets save ~0.5-1% sim | sampler (simstack), then fix build | - | - | - |  |
| I-43-1 | 43 §3 (65 rows) | Small window ICs (layout, tree, properties, focus, modal, events, effects, map tags) are a handle lookup plus one virtual call | static only | - | - | - |  |
| I-43-2 | 43 §4, 47 §4, 49 §3 | Window ICs and layout loads on the sim thread race the main thread's UI draw (M-UI5) | vf overlap: WindowManager_Draw 0x50B270 (main) vs the LoadLayout IC 0x782BC0 (sim), key `vfRace50AB70Overlap` (0.10.7 probe: slots 40/19) | verify-moodlets | overlap > 0 | `race:50AB70` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfRace50AB70Overlap=479) |
| I-43-3 | 43 §1, §4 [verified-static] | ThumbnailManager ICs reach CreateThumbnailTexture 0xD5D910 -> CreateTexture/LockRect from the sim thread | vf threads 0xD5D910 | verify-thumbs-save | Sim > 0 | `offmain:D5D910` | confirmed (verify-2026-10-15-bp-verify+verify-2026-10-15-ip-verify: vfThrD5D910Main=1710, vfThrD5D910Sim=38, vfThrD5D910Other=0, vfThrD5D910OffDevice=38, vfThrD5D910Us=545344, vfThrD5D910MaxUs=97228) |
| I-43-4 | 43 §4, §5 | SetResolution's message receiver; the UI service owns cursor and main window | static only | - | - | - |  |
| I-43-5 | 43 §8 #4 | A C# cache would remove most GetLocalizedStringByString lookups (0.32%) | sampler (managed) | - | - | - |  |
| I-44-1 | 44 §2 | LotLightingManager 0xADD2C0 runs on main | vf threads 0xADD2C0 (0.10.7 probe: slot 29) | verify-sweep | Main only | `main:ADD2C0` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThrADD2C0Main=4, vfThrADD2C0Sim=0, vfThrADD2C0Other=0, vfThrADD2C0OffDevice=0, vfThrADD2C0Us=1, vfThrADD2C0MaxUs=1) |
| I-44-2 | 44 §4 | Precomputed AO (0x6883A0-0x68C000) runs at lot build or load | vf threads + costs 0x6883A0 (0.10.7 probe: slot 30) | verify-pan | hits only around lot loads | `roles:6883A0` |  |
| I-44-3 | 44 §6 [verified-static] | LotImposterJob_Step 0xADAE50 runs on the main thread only (needs the device) | vf threads 0xADAE50 (0.10.7 probe: slot 31) | verify-thumbs-save | Main only | `main:ADAE50` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThrADAE50Main=201, vfThrADAE50Sim=0, vfThrADAE50Other=0, vfThrADAE50OffDevice=0, vfThrADAE50Us=142520, vfThrADAE50MaxUs=3113) |
| I-44-4 | 44 §6 | Each lot's save wait is a few main frames | vf costs: imposter job step 0xADAE50 per call at save (0.10.7 probe: slot 31) | verify-thumbs-save | ~15 waits of a few frames | `cost:ADAE50` |  |
| I-44-5 | 44 §7-§9 | Swarm structure, config knob effects, "any frame" imposter hits are script lot-lighting queries | static only | - | - | - |  |
| I-44-6 | 44 L1-L6 | Gains of the imposter and lighting candidates | fix build | - | - | - |  |
| I-45-1 | 45 §1 [verified-static] | All object id hash inserts (0x939170) run on the sim thread | vf threads 0x939170 (0.10.7 probe: slot 32) | verify-pan | Sim only | `sim:939170` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThr939170Main=0, vfThr939170Sim=22903, vfThr939170Other=0, vfThr939170OffDevice=22903, vfThr939170Us=3606, vfThr939170MaxUs=58) |
| I-45-2 | 45 §1 | Off-thread lookups 0x939100 (e.g. Portal_LockStat) are a race | vf threads 0x939100 | verify-pan | Other or Main > 0 | `roles:939100` |  |
| I-45-3 | 45 §3 | Component bit values follow the registration order | repro + observation: probe read of the 15 globals | - | doubling in order | - |  |
| I-45-4 | 45 §8 | Objects reach the renderer through Lot_UpdateObjectSceneNode 0xABFAC0 | static only | - | - | - |  |
| I-46-1 | 46 §3 | The sim thread does not write render scene objects (SceneObjMgr_HandleMessage 0x703CB0 on main) | vf threads 0x703CB0 (0.10.7 probe: slot 33) | verify-pan | Main only | `main:703CB0` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThr703CB0Main=9836185, vfThr703CB0Sim=0, vfThr703CB0Other=0, vfThr703CB0OffDevice=0, vfThr703CB0Us=16056715, vfThr703CB0MaxUs=15333) |
| I-46-2 | 46 §1, §5 | Render jobs reach no D3D call through indirect calls; the sim pump rarely runs a render job | vf threads: device wrapper calls from job threads; render job bodies on Sim | verify-sweep | 0 Other on Device; Sim job runs rare | `roles:Device` |  |
| I-47-1 | 47 §2 | Window manager deferred slots (+0x6B0), +0x14 synchronous send | static only | - | - | - |  |
| I-47-2 | 47 §2 | WindowManager_AdoptVisualsLocked 0x50B300 runs on main | vf threads 0x50B300 (0.10.7 probe: slot 34) | verify-moodlets | Main only | `main:50B300` |  |
| I-47-3 | 47 §3 | UIInput_ToWindowMessage 0x5989C0 (input pump) runs on main | vf threads 0x5989C0 (0.10.7 probe: slot 35) | verify-cas | Main only | `main:5989C0` |  |
| I-47-4 | 47 §3 | Tooltips are managed (TooltipManager.Simulate) through per-tick ICs | sampler (managed) | - | - | - |  |
| I-47-5 | 47 §4 R1 | Effect objects (window+0x20C) are written by the sim without the lock while main draws | vf overlap: UTFWinEffect_Update 0x5172E0 vs WindowManager_Draw 0x50B270, key `vfRaceR1Overlap` (0.10.7 probe: slots 41/40) | verify-moodlets | overlap > 0 | `race:R1` | confirmed (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfRaceR1Overlap=500589) |
| I-47-6 | 47 §4 | Display-list renderables are safe (built into the RC's own pools) | static only | - | - | - |  |
| I-47-7 | 47 §4 | 0x598F90's callers (camera/input) run on main: a direct main-thread window call | vf threads 0x598F90 (0.10.7 probe: slot 36) | verify-pan | Main > 0 (then a race with sim ICs) | `roles:598F90` |  |
| I-47-8 | 47 §4 S-UI [verified-static] | The sim waits on the UI lock (WindowManager +0x38 / +0x678; the 10 call sites pass timeout pointer 0xFBA5CC), which main holds through the whole UI and 3D draw | vf costs: sim wait us of Lock_Acquire with timeout pointer 0xFBA5CC (0.10.7 filter; 0.10.6 compared ecx, the lock, with it and counted nothing) | verify-moodlets | waits up to a frame | `cost:FBA5CC` |  |
| I-47-9 | 47 §5 | Roles of 0xD7F8B0 in sends and of the 0xF908F0 CRT frame | static only | - | - | - |  |
| I-48-1 | 48 §3 | Static quadtree build 0x6E4770 runs on main at the end of the load | vf threads 0x6E4770 (0.10.7 probe: slot 37) | verify-sweep | Main only | `main:6E4770` |  |
| I-48-2 | 48 §1, §4 [verified-static] | Culling is main-thread work (SceneManager_CullAndBuildRenderSets 0x6F1B00) or render jobs | main sampler | verify-pan | > 0 main samples | `stackmain:6F1B00` | confirmed (verify-2026-10-15-bp-verify+verify-2026-10-15-ip-verify: 3 of 2991 main samples (0.10%)) |
| I-48-3 | 48 §5 | Cull jobs read the scene unlocked; safe only because message handlers run before job submit | vf overlap: SceneObjMgr_HandleMessage 0x703CB0 vs the cull job bodies 0x6F1B00 / 0x6EBE30 / 0x6EA260 / 0x6EBF50, key `vfRaceSceneOverlap` (0.10.7 probe: slot 33, probes 5-8) | verify-pan | no overlap | `race:Scene` |  |
| I-48-4 | 48 §6 | The 86 samples at 0x6DF2C0 <- 0x5C89E0 are a copy helper or stale return addresses | static only | - | - | - |  |
| I-48-5 | 48 S2 | Several trees of one cluster post rebuilds in one burst (lot load) | vf costs: 0x712480 calls per frame | verify-pan | > 1 per cluster per frame | `cost:712480` |  |
| I-49-1 | 49 §2, §3, §7 | Hot reload on auto-update/DDF, wide XML reader, post-load init slot, key build arguments | static only | - | - | - |  |
| I-50-1 | 50 §1, §4 | Script Init (Assembly.CreateInstance over every assembly) is the expensive per-object step | sampler (managed) in a pan run | - | - | - |  |
| I-50-2 | 50 §1 [verified-static] | The native scene add of a lot activation (0xABFAC0) is cheap | vf costs 0xABFAC0 (0.10.7 probe: slot 38; skipped when `[LotStream] ObjScene=1` owns the address) | verify-pan | MaxUs < 1 ms | `max:ABFAC0<1000` | refuted (verify-2026-10-16-bp-verify+verify-2026-10-16-ip-verify: vfThrABFAC0MaxUs=4534) |
| I-50-3 | 50 §4 #4 | Script messages 0x4C55E8C / 0x4C55EFA around lot add decide its cost | vf costs on ScriptMessageScope 0x7D2DB0 (0.10.7 probe: slot 39; 0x7D2DF0 not hooked) | verify-pan | most of the lot add time | `cost:7D2DB0` |  |
| I-50-4 | 50 §2, §3, §4 #3 | DestroyAll is O(objects x buckets); FindById pointers stay valid only while referenced; Model/Footprint loads queue resource work | static only | - | - | - |  |

## 3b. Ledger, docs/52-62 (added 2026-10-16, probes 0.10.8 / counters v22)

Same columns. `emu` in "how to test" = better settled by the offline emulator harness (docs/63, `tools/emu/`: run the exe's own bytes on chosen inputs with block coverage), the second way to confirm a claim under the PLAN.md rule of 2026-10-16. Repro `verify-v22` = `verify-sweep` plus build/buy enter and exit, 10 objects placed and removed, and a dwell pan (tools/harness/repros.json).

| id | doc § | claim | how to test | repro | expected if true | rule | verdict |
|---|---|---|---|---|---|---|---|
| I-52-1 | 52 §1, §4 H | The sim-thread record path (RC slots `+0x1C`, `+0x38`, `+0x58`, `0x508570`) only appends to pools; the other RC slots do the same | static only (slots `+0x20`-`+0x2C`, `+0x3C`-`+0x4C`, `+0x54`, `+0x5C` not decompiled); emu: run each slot on a fake RC and check it calls no device wrapper | - | - | - |  |
| I-52-2 | 52 §3, §4 A | Publish (sim) and adopt/draw (main) both hold `0xFBA5CC` | vf costs: `Lock_Acquire` with timeout pointer `0xFBA5CC` per role (`vfCostFBA5CC<Role>Calls`, v20) | verify-moodlets | Main and Sim acquires > 0 | `cost:FBA5CC` |  |
| I-52-3 | 52 §4 B, D | The unlocked depth read and window destroy while main draws are benign (old list stays drawable by its references) | static only; a crash-free `verify-moodlets` run is the only live signal | - | - | - |  |
| I-52-4 | 52 §1, §4 G | The UI glyph-cache page texture (`TextGlyphCache_CreateTexturePage 0x6916F0`) is created on the main (device) thread | vf threads 0x6916F0 (0.10.8 slot 69) | verify-v22 | Main only | `main:6916F0` |  |
| I-52-5 | 52 §1, §5 | `UIRenderer_FillVB 0x723F50` is the top UI leaf (0.47% of main) | main sampler share in 0x723F50-0x7243A0 | verify-sweep | > 0.2% of main samples | `mainshare:723F50-7243A0>0.2` |  |
| I-52-6 | 52 §5 | Main waits on `0xFBA5CC` are at most 0.2% of main | vf costs: `vfCostFBA5CCMainUs` per second of play | verify-moodlets | < 2 ms/s | `cost:FBA5CCMain` |  |
| I-52-7 | 52 §6 UI5-C1 | The 64-batch / 16-windata limits cause many small flushes on heavy screens | not built: needs per-frame `UIRenderer_Flush 0x7243B0` counts (UI5-C1 tooling) | - | - | - |  |
| I-53-1 | 53 §1, §3 | Shader creation is eager: all ~6,460 creates before the menu, none in play (ShaderSystem `+0x11` = 0) | vf: `vfCost799780Startup`/`vfCost799810Startup` (creates before the first world load 0xC6D970) and the live-window calls of 0x799780/0x799810 (0.10.8 slots 73/74) | verify-v22 | startup about 3,250 VS + 3,213 PS, play 0 | `cost:Startup` |  |
| I-53-2 | 53 §1, §3 | Vertex shaders are created on the main thread only | vf threads 0x799780 | verify-v22 | Main only | `main:799780` |  |
| I-53-3 | 53 §1, §3 | Pixel shaders are created on the main thread only | vf threads 0x799810 | verify-v22 | Main only | `main:799810` |  |
| I-53-4 | 53 §1 | The `LINK` mask filter keeps ~3,250 VS + 3,213 PS on SM3 with shadow mode 1 | emu: `ShaderDB_ReadLinkTable 0x79A930` over the `.precomp` entries; live cross-check with the startup counts of I-53-1 | - | - | - |  |
| I-53-5 | 53 §2, §5 | `ShaderParam_Pack 0x79D620` packs a changed value into the 16-byte register scratch; `Shader_SetFloatConstants` merges adjacent register runs | emu: both functions on fake parameter records (near-pure) | - | - | - |  |
| I-53-6 | 53 §7 | The shader block is ~1.6-1.7% of main samples in world | main sampler share in 0x799780-0x7A1000 | verify-sweep | > 1% | `mainshare:799780-7A1000>1` |  |
| I-53-7 | 53 §2, §10 | `ShaderWatcher_Poll 0x7A0D40` (dev hot reload) runs in release play | not built: low value (MS5, one `stat` per 3 s); a count-only probe would settle it | - | - | - |  |
| I-53-8 | 53 §6 | D3DShaderReplacer compiles replacements at create time | static only (not installed) | - | - | - |  |
| I-54-1 | 54 §1, §3.1 | A localized-string lookup probes the tables in list order and a miss costs one probe per table | emu: `LocStrSvc_GetString_A 0x59C5B0` / `STBL_Find 0x59AF50` on fake tables (live probes on `0x59C5B0` are off: S3PP's LocalizedStringCache owns it, docs/68 §4 #3) | - | - | - |  |
| I-54-2 | 54 §3.1 | `STBL_Find` buckets on the low dword mod 7,919 | emu: `0x59AF50` on chosen keys | - | - | - |  |
| I-54-3 | 54 §1, §6 | `GetLocalizedStringByString` costs 0.32% managed, half from Sim name getters | sampler (managed) | - | - | - |  |
| I-54-4 | 54 §3.3 | The glyph caches hold at most 4 pages each (3 instances) | vf threads `EAText_GlyphCache_AddPage 0x452D30` calls (0.10.8 slot 68) | verify-v22 | at most 12 calls per load | `cost:452D30` |  |
| I-54-5 | 54 §4, §7 #5 | `AddPage` runs on the main thread (if on sim, its texture create is a device call off the owner thread) | vf threads 0x452D30 (+ OffDevice) | verify-v22 | open: which role | `roles:452D30` |  |
| I-54-6 | 54 §7 #4 | Glyph page eviction (`ClearPage 0x452630`) is rare in English text | vf threads 0x452630 calls (0.10.8 slot 70) | verify-v22 | ~0 per minute | `cost:452630` |  |
| I-54-7 | 54 §4, §8 | The string table list rebuild `0x59BDE0` runs on one known thread (travel, content change) | vf threads 0x59BDE0 (0.10.8 slot 71) | verify-v22 | one role, at load | `roles:59BDE0` |  |
| I-54-8 | 54 §1, §4 | Text layout (typesetter, Uniscribe) runs on the sim thread | static only (thread from docs/47; the UI IC thread is I-36-3) | - | - | - |  |
| I-54-9 | 54 §1, §3.3 | The UI atlas is 512x512 pages at 1 byte per pixel (format 3 = A8/L8) | static only | - | - | - |  |
| I-54-10 | 54 §6 | Native EAText cost is small (0.02% sim top frames) | sampler (simstack) | - | - | - |  |
| I-55-1 | 55 §1 | XInput pads are polled on the main thread | vf threads `InputMan_PollPad 0x49C5F0` (0.10.8 slot 72) | verify-v22 | Main only | `main:49C5F0` |  |
| I-55-2 | 55 §1, §7 IN-X1 | A poll of an empty port is cheap here (community: can stall for ms); about 4 per second with no pad | vf costs: MaxUs and calls of 0x49C5F0 | verify-v22 | max < 1 ms | `max:49C5F0<1000` |  |
| I-55-3 | 55 §3 | Click-to-visual latency is about 1 frame + 1 sim tick + 1 frame | not built: needs IN-L1 timestamps (post at `0x5989C0`, dequeue in `0x50D700`) | - | - | - |  |
| I-55-4 | 55 §5 R-CUR | Two threads can be inside `CursorManager_Apply 0x505620` at once (sim cursor ICs vs main camera) | vf overlap, self group on 0x505620 (`vfRace505620Overlap`, 0.10.8 slot 76) | verify-pan | overlap > 0 | `race:505620` |  |
| I-55-5 | 55 §5 R-LOAD | In play, the load pump callback `App_LoadPumpCallback 0xECA350` runs only on the sim thread | vf threads 0xECA350 (0.10.8 slot 75; lot loads during the pans) | verify-v22 | Sim only | `sim:ECA350` |  |
| I-55-6 | 55 §3 | Mouse moves are not coalesced (one UTFWin message per OS move) | static only | - | - | - |  |
| I-55-7 | 55 §2 | `Canvas_OnMouseWheel` calls `SystemParametersInfoA` on every wheel event | static only | - | - | - |  |
| I-56-1 | 56 §2 | `[0x11F2D84]` is an IC nesting counter: small and never negative | vf readout: `vfMonoIcNestMax`, `vfMonoIcNestNegCalls` (1 s poll, needs Costs or Memory) | verify-sweep | max < 16, negative reads 0 | `cost:IcNest` |  |
| I-56-2 | 56 §2 | The interpreter core writes only `[0x11F4170]` and `[0x11F416C]` | emu: run `0xE53EB0` on a fake method and diff the globals | - | - | - |  |
| I-56-3 | 56 §1 | The six Mono TLS slots are per thread already | static only | - | - | - |  |
| I-56-4 | 56 §3 | `mono_stats` counters have no game reader | static only | - | - | - |  |
| I-56-5 | 56 §2, 29 | Only the sim thread enters managed code (all four native-to-managed entries: 0xE59FD0, 0xE5A600, 0xD8A8E0, 0xD75FA0) | vf: count of those entries by thread (0.10.8 slot 79, `vfMonoInvoke*`) | verify-sweep | Sim only | `sim:MonoInvoke` |  |
| I-57-1 | 57 §3.2 | The interpreter frame arena grow `0xD71900` runs on the first method entry of (nearly) every invoke | vf count 0xD71900 (slot 77) against the managed entries (slot 79) | verify-sweep | grows about = invokes | `cost:D71900` |  |
| I-57-2 | 57 §1, §3.1 | `GC_free 0xE4BEB0` is reached only from the sim thread today | vf count 0xE4BEB0 by thread (slot 78) | verify-sweep | Sim only | `sim:E4BEB0` |  |
| I-57-3 | 57 §2 | `GC_allocate_ml` is never entered; Boehm takes no allocation lock | static only | - | - | - |  |
| I-57-4 | 57 §1 | Every GC fast path calls `0xE4C1E0` (clear the mark bit, store `GC_gc_no`) | emu: run `0xE4BE30` on a fake free list and block header | - | - | - |  |
| I-57-5 | 57 §4 | `interp_runtime_invoke 0xE5A600` keeps the context on the stack and clears the TLS slot on exit | emu: run `0xE5A600` with a stub method and check TLS and allocations | - | - | - |  |
| I-57-6 | 57 §6 | Stop-the-world suspends only registered threads | static only | - | - | - |  |
| I-58-1 | 58 §4 | In today's game only the sim thread takes the Mono loader lock `0xE85020` (worker baseline) | vf threads 0xE85020 (slot 46; skipped when `[IcLockCheck]` owns it) | verify-sweep | Sim only | `sim:E85020` |  |
| I-58-2 | 58 §1, §4 | Only the sim thread creates runtime vtables (`0xEA1E30`) | vf threads 0xEA1E30 (slot 47) | verify-sweep | Sim only | `sim:EA1E30` |  |
| I-58-3 | 58 §1, §4 | Only the sim thread passes the cctor fast exit (`0xEA3382`, after `jne` at `0xEA337C`) | vf count, mid-function probe (slot 48) | verify-sweep | Sim only | `sim:EA3382` |  |
| I-58-4 | 58 §1, §3 #2 | Only the sim thread creates native-call thunks (`tramp_create_thunk 0xE51400`) | vf threads 0xE51400 (slot 49) | verify-sweep | Sim only | `sim:E51400` |  |
| I-58-5 | 58 §1, §3 #1 | Only the sim thread allocates GC handles (`0xE78780`) | vf threads 0xE78780 (slot 50) | verify-sweep | Sim only | `sim:E78780` |  |
| I-58-6 | 58 §1 | Only the sim thread looks up interpreter runtime methods (`0xE53070`) | vf threads 0xE53070 (slot 51) | verify-sweep | Sim only | `sim:E53070` |  |
| I-58-7 | 58 §1, §4 | Warm-up works: after the load the slow paths (vtable create, cctor slow path, thunk create) are rare | vf calls per second of the six Mono slots in the live window | verify-sweep | a few per second at most | `cost:vfMono` |  |
| I-58-8 | 58 §1, §3 | The GCHandle table, the thunk hash and the reflection hash take no lock | static only | - | - | - |  |
| I-59-1 | 59 §1.1 | At most one autonomy search starts per tick, world-wide | static only (managed; a ts3fixes counter on `AutonomyManager.Simulate` would test it) | - | - | - |  |
| I-59-2 | 59 §1.1 | `AutonomyManager.AddReaction` has no caller | static only | - | - | - |  |
| I-59-3 | 59 §1.3 | The local search never yields; meta scoring yields after 1 ms per 5 objects | sampler (managed) | - | - | - |  |
| I-59-4 | 59 §1.4 | The per-pair IC hot set is `Slots_GetParentIdImpl`, `Objects_GetPosition`, `World_IsPositionOutsideImpl` | sampler (managed) | - | - | - |  |
| I-59-5 | 59 §1.6 | A worker could run only C2-C11 on a snapshot | static only | - | - | - |  |
| I-60-1 | 60 §1.3, §2.2 #3 | `LotTable_Contains 0x628A90` (gate site 13) has no off-sim callers | vf threads 0x628A90 (slot 52, `vfRt628A90*`) | verify-v22 | Sim only | `sim:628A90` |  |
| I-60-2 | 60 §2.2 #7 | `RoutingSystem_OnExitBuildBuy 0x835240` (gate 14) runs on the sim thread | vf threads 0x835240 (slot 53) | verify-v22 | Sim only | `sim:835240` |  |
| I-60-3 | 60 §2.2 #7 | `RoutingSystem_RebuildLotRouting 0x835110` (gate 15) runs on the sim thread | vf threads 0x835110 (slot 54) | verify-v22 | Sim only | `sim:835110` |  |
| I-60-4 | 60 §2.1, §2.2 #4 | `ObjectService_DestroyById 0x939420` runs on the sim thread only (not from the main root) | vf threads 0x939420 (slot 55) | verify-v22 | Sim only | `sim:939420` |  |
| I-60-5 | 60 §2.2 #4 | Destroy frequency (each destroy during an async job would end its window) | vf calls and us of 0x939420 per second | verify-v22 | measure | `cost:939420` |  |
| I-60-6 | 60 §2.1, §2.2 #2 | The swap's `PhysShape_Release 0x682760` (return to `0xC2A896`) runs on the main thread only | vf count, filtered on the return address (slot 56) | verify-pan | Main only | `main:682760` |  |
| I-60-7 | 60 §2.2 #2 | About 64 swap releases per 7 min in BP (graveyard ring of 64) | vf count of slot 56 per run | verify-pan | tens per run | `cost:682760` |  |
| I-60-8 | 60 §2.1 | The physics readers `0x686CC0` / `0x83B3A0` write no absolute address | emu: run both on a fake quadtree and diff memory | - | - | - |  |
| I-60-9 | 60 §2.1 | `ObjectIdHash_Insert 0x939170` stores `next` before the bucket head | static only (asm, x86 store order); emu can show the order | - | - | - |  |
| I-60-10 | 60 §2.1 | The async job writes none of the world flag bytes `+0x976..+0x97F` | static only (direct-call reach) | - | - | - |  |
| I-60-11 | 60 §2.1 | A proxied call in async mode waits up to a sim tick | fix build (S2b, `[RouteAsync]` on; verify.json leaves it off) | - | - | - |  |
| I-60-12 | 60 §2.2 #10 | World init `0x829410` and teardown `0x82D140`/`0x8299E0` never run while a job is live | fix build (S2b count-only hooks with a job flag; nothing to test without async jobs) | - | - | - |  |
| I-60-13 | 60 §2.5 | On travel and quit, `IC_GameUtils_TransitionToLoadWorldImpl 0xEC1180` / `TransitionToNotInWorldImpl 0xEC11B0` (sim) run before `WorldManager_Shutdown 0xC6B780`, which runs before routing teardown `0x8299E0`/`0x82D140` | vf threads + global sequence on the six addresses | new travel and quit-to-menu repros | IC, then 0xC6B780, then 0x8299E0/0x82D140 | - |  |
| I-60-14 | 60 §2.5 | `WorldManager_Shutdown 0xC6B780` reached via `0xEC6F70` (quit path) runs on the main thread | vf threads 0xC6B780 | new quit-to-menu repro | Main (if sim, drain could move to 0xC6B780) | - |  |
| I-61-1 | 61 §1, §2.1 | A remote call from the target thread runs inline (`0x7D98E2` test) | vf: inline count at `RemoteCall_Dispatch 0x7D98C0` by role (slot 60, shares the remoteSync stub) | verify-v22 | > 0 | `seen:RcInline` |  |
| I-61-2 | 61 §1, §2.2 | A job readied during a `RunJobs 0x59A430` pass runs in the same pass | vf: `ReadyJob 0x599FC0` inside a pass records the job, `ExecuteJob 0x599720` of it in that pass counts (slots 58/59; `Job_Submit` and `RunJobsLocked` are not hookable at the entry) | verify-v22 | > 0 | `seen:PumpSamePass` |  |
| I-61-3 | 61 §1 | A thread waiting on a synchronous remote call runs its own queued jobs meanwhile | vf: `ExecuteJob` while this thread is inside a sync `0x7D98C0` (slot 62) | verify-v22 | > 0 | `seen:JobInSyncWait` |  |
| I-61-4 | 61 §1 | Queued lot adds can run nested inside a sim-to-main synchronous call | vf: lot add while inside a sync `0x7D98C0` (slot 63) | verify-v22 | > 0 (rare: lot load, removal) | `seen:LotAddInSyncWait` |  |
| I-61-5 | 61 §1, §3; 50 §1 | No managed code runs inside a lot add (so docs/50's "script `Init` causes the lot-add spike" is doubtful) | vf: native-to-managed entries while inside a lot add (`0xABD3C0` with fn `0xAC1130`, slot 66) against lot adds (slot 65) | verify-v22 | 0 managed entries, lot adds > 0 | `none:LotAddManaged/AC1130` |  |
| I-61-6 | 61 §3; lotstream 2026-10-16 | A native lot add costs ~4 µs (18,549 µs / 4,617 adds, S3SS on), max well below 1 ms | vf threads and us of lot adds (slot 65; skipped when `[LotStream]` owns `0xABD3C0`) | verify-v22 | max < 1 ms | `max:AC1130<1000` |  |
| I-61-7 | 61 §3 #4; lotstream 2026-10-16 | S3SS lot streaming re-adds lots often (4,617 adds with S3SS on vs 2 with it off, BP, same pan) | vf lot add calls per run (S3SS on in the verify jobs) | verify-v22 | thousands per run | `cost:AC1130` |  |
| I-61-8 | 61 §3 #4 | S3SS's throttle re-posts with `PostRemoteMethodCall` from inside the add, which runs inline | vf: inline remote calls while inside a lot add (slot 61) | verify-v22 | > 0 with S3SS on | `seen:RcInLotAdd` |  |
| I-61-9 | 61 §2.1, §2.2 | The script message server queue (`0x76B1A0`) is drained on the sim thread | vf threads 0x76B1A0 (slot 64) | verify-sweep | Sim only | `sim:76B1A0` |  |
| I-61-10 | 61 §2.2 | With option 4 off, a message posted during `ProcessQueue` waits for the next call | emu: `0x44D170` on a fake server | - | - | - |  |
| I-61-11 | 61 §1, §5.2 | The lot-add scope ids `0x4C55E8C`/`0x4C55EFA` have no handler | static only (byte scan); I-61-5 tests the managed side live | - | - | - |  |
| I-61-12 | 61 §5 | `EventTracker` takes no lock and is only used on the sim thread | static only (managed source) | - | - | - |  |
| I-61-13 | 61 §2.2 | Main-thread remote calls are parked behind in-flight rendering jobs (not FIFO) | static only | - | - | - |  |
| I-61-14 | 28 §5.2, 38, 65 | Lot scoring `0xC6C290` runs on the main thread | vf threads 0xC6C290 (slot 67; skipped when `[LotStream]` owns it) | verify-v22 | Main only | `main:C6C290` |  |
| I-61-15 | lotstream 2026-10-16, 65 | Lot scoring on main reaches 30-54 ms per call (BP `lotScoreMaxUs` 30,144 S3SS on / 53,780 off; IP 116,364). docs/65 [measured] puts these calls in the world load, not in play | vf MaxUs of 0xC6C290 over the live window (maxima reset after the load) | verify-v22 | max > 10 ms in play | `max:C6C290>10000` |  |
| I-62-1 | 62 §2 | The 159 SAFE ICs touch no sim-mutated native state | emu: run each SAFE IC body against a memory snapshot and diff (most are stubs) | - | - | - |  |
| I-62-2 | 62 §3 | A sync proxy costs up to a sim iteration | covered by I-38-7 (`0x7D98C0` sim wait, max 20.9 ms measured) | - | - | - |  |
| I-62-3 | 62 §5 | 216 lock columns name per-module timeout constants, not locks | static only | - | - | - |  |
| I-62-4 | 62 §1.2 | About 29 ICs (SACS) have no row | static only | - | - | - |  |
| I-62-5 | 62 §2 #3 | No SAFE IC body or the IC transition writes `[0x11F2D84]` | emu: run the transition and the SAFE bodies and watch the address; live I-56-1 is a readout only | - | - | - |  |

## 4. Corrections after the first run (0.10.7, 2026-10-15)

- I-38-4 and I-39-1 were written `confirmed` from `vfRace*Calls` keys: the race rule matched any key containing `Race`. Both had 0 overlaps (docs/data/results/2026-10-15-verify-findings.md "Not seen"); the cells are empty again and the rule now needs a key ending in `Race` or `Overlap`.
- I-34-6 was written `confirmed` from a negative readout (-10 MB). The readout is dropped (row text); negative memory values are no data now.
- 0xFBA5CC, 0xFD9744 and 0xFE4DC4 are not locks but the static `-1` timeout each module passes to `Lock_Acquire` (`[esp+4]`); the lock is `ecx` [verified asm]. Rows I-36-10, I-42-3, I-47-8 say so; the keys keep those addresses as targets.
- Probes added for 37 rows (31 new probes, 4 slots on existing probes, 4 overlap groups; list in docs/15 [Verify]). Skipped: I-34-5 (no hook entry), I-36-9 (relative call at the entry), I-40-5 (no vf key). I-36-3 moved its marker from 0x779540 (relative call at the entry) to the LoadLayout IC 0x782BC0.

## 5. Size

113 rows in §3: 56 with a rule in verify.json (vf counters or the main-thread sampler; 36 mechanical, 20 `roles`/`cost` for review; 0.10.7 left 3 rows without a probe, §4), 6 repro + observation without a queue step yet, 8 sampler-only (normal profile runs), 6 fix-build gains, 33 static only. Row I-43-1 alone stands for 65 IC rows of docs/43 §3.

§3b (2026-10-16): see §6.

## 6. Additions 2026-10-16 (docs/52-62, probes 0.10.8)

- PLAN.md rule of 2026-10-16: every runtime-checkable claim of docs/52-62 has a row in §3b with a probe, or says why not. 88 rows: 45 live with a rule (32 mechanical: 14 `sim`, 6 `main`, 5 `seen`, 3 `max`, 2 `mainshare`, 1 `race`, 1 `none`; 13 `cost`/`roles` for review; 41 of them on v22 keys, 4 on v20 keys or the main sampler), 12 `emu`, 21 static only, 4 sampler, 3 not built, 2 fix build (S2b, `[RouteAsync]`), 1 covered by I-38-7. Duplicates of earlier rows are not repeated (docs/52 R1 = I-47-5, docs/55 input pump = I-47-3, camera callers = I-47-7).
- Probes (docs/15 `[Verify]` 0.10.8, counters v22, thread slots 46-79): the six Mono warm-up entries of docs/58 §4 (`0xE85020`, `0xEA1E30`, the cctor slow path `0xEA3382` mid-function, `0xE51400`, `0xE78780`, `0xE53070`), the docs/60 §2 sites (`0x628A90`, `0x835240`, `0x835110`, `0x939420`, `0x682760` filtered on the swap's return `0xC2A896`), pump same pass (`0x59A430` + `0x599FC0` + the existing `0x599720` stub), inline and synchronous remote calls (inside the existing `0x7D98C0` stub), script message drain `0x76B1A0`, lot add (`0xABD3C0` with fn `0xAC1130`) with managed entries inside it (`0xE59FD0`, `0xE5A600`, `0xD8A8E0`, `0xD75FA0`), lot scoring `0xC6C290`, glyph `AddPage`/page texture/`ClearPage`, string table rebuild `0x59BDE0`, XInput poll `0x49C5F0`, shader creates per phase (`0x799780`/`0x799810`, startup = before the first `0xC6D970`), load pump `0xECA350`, cursor manager overlap `0x505620`, arena grow `0xD71900`, `GC_free 0xE4BEB0`, and the readout of `[0x11F2D84]`.
- Not hookable at the entry, so tested another way: `Job_Submit 0x59A350` (a `je` in its first 4 bytes) and `RunJobsLocked 0x599E60` (`0x599ED8` jumps to `0x599E65`): the same-pass test uses `ReadyJob` inside a `RunJobs 0x59A430` pass instead.
- Left out on purpose (docs/68): `0x59C5B0` (S3PP LocalizedStringCache), `0xE4D9F0` (S3PP pattern), anything in `0xD81FC3`-`0xD81FE0` (S3SS limiter pattern), no new probe on `0xABFAC0`/`0x7D2DB0`, and `0xAC1130` itself (S3SS detours it; the lot add is timed at its caller `0xABD3C0`). The existing `0xD7F8B0` probe is now behind `ThreadedObjects` (default 0).
- Not built (row says so): UI flush counters (I-52-7), input latency timestamps (I-55-3), `ShaderWatcher_Poll` count (I-53-7), the S2b job-window counters of docs/60 (I-60-11, I-60-12: need `[RouteAsync]`), first-bind time per shader (docs/53 MS1 second half).
- docs/50 I-50-1 ("script `Init` is the expensive per-object step of a lot add") is now doubtful: docs/61 §3 finds no managed handler in a lot add and the 2026-10-16 lotstream queue measured ~4 µs per native add. I-61-5 and I-61-6 test both live.
