# 320. Large worlds (4x area), memory headroom, fog-of-war streaming (2026-11-22)

Status: research only. Static reads of `game-copy/bin/TS3W.exe` (Steam 1.67) and three shipped `.world` files, plus
existing docs and run data. No build, no game run, no queue. Branch `docs/large-worlds-research-1122`.
Tags: [verified] = disassembly, file decode, decompiled code or our source, cited; [measured] = from a run, cited;
[inferred] = reasoning, to be confirmed; [community] = reported by others.

Rodney's questions (2026-11-22):
- A. Can we do performance work first that takes larger worlds into account (4x the area of today's 2048 m worlds,
  i.e. 4096 x 4096 m)? Reframed by Rodney: "it's not about whether the engine supports it but can we implement it".
- B. "Memory is not a problem because we offloaded almost everything we can out of Sims 3 to Apex": true?
- C. Fog-of-war world streaming: load parts of the world only as needed, throttle and cut off everything beyond the
  visible Sims. Good idea?

## 0. Short answers

- **A1: no hard 2048 m cap found in TS3W 1.67 at the sites read.** World bounds and cell counts come from the world
  file; every world grid checked (water grid G, footprint grid, lot hash grid, routing graph R, heightmap, blend
  layers) is sized from them at load [verified, §1]. The 256-2048 m limit is CAW's menu, not the exe [community].
  Unread sites that could still hold a cap: terrain paint/texture constants in `0xC36FA0..0xC40189`, the terrain
  render chunk/LOD vectors, camera clamp, map view, save format. So implementing 4096 m worlds is mainly a
  **world-generator** job (CAW cannot make one), plus a fix per site where the first load breaks. First proof: a
  terrain-only synthetic 4096 m world, one load on Apex + bridge (§1.4).
- **A2: biggest scaling risks for a 4x world:** failing world A* floods (multi-second freezes, ~linear in area,
  4 s BP / 7.4 s SV crowd today), GC cost and address space (heap grows with objects), routing clone memory, water
  grid build at load, then routing and unseen-Sim ms/s (§2).
- **B: partly true.** The bridge moved the renderer stack (~430-640 MB, the largest movable owner) out and Error 12
  has not shown up in normal play since the leak fixes, but ~1.5 GB of unmovable game memory stays in the 32-bit
  process and headroom is ~1.5-1.7 GB after 10 min on standard worlds. A 4x world would plausibly eat
  +0.5-1.35 GB of that [inferred], which brings Error 12 risk back (§4).
- **C: partly.** The "fog of war" for the simulation already exists and is the right shape (`FarFromViewers`,
  unseen caps/skips/fakes, go-live); more gain there comes from designed items, best done by distance band. The
  "world streaming" part (unloading terrain, routing or lot data far away) is not worth it: little memory to gain,
  breaks routing and household Sims, and needs new engine lifecycle code in a closed 32-bit exe (§5).

## 1. A1: where world size lives and what implementing 4096 m takes

### 1.1 World size source

- `WorldManager_CreateLotsFromLayer 0xC65E00` reads, at `0xC65E92..0xC65F02`, four values from the world layer
  stream: float min x `WM+0xB4`, float min z `WM+0xB8`, int `WM+0xCC`, int `WM+0xD0` [verified]. Nothing else in
  `0xC5F000..0xC70000` writes them except `WorldManager_Init` zeroing `+0xCC/+0xD0` at `0xC672CC` [verified].
- `0xC62663..0xC626B1`: max x `WM+0xBC` = min x + `WM+0xCC` x `[[WM+0x54]+0x38]`; max z `WM+0xC0` likewise from
  `+0xD0` [verified]. `+0x38` is the 256 m terrain cell, so `+0xCC/+0xD0` are cell counts (8 for 2048 m)
  [inferred; matches the players' "X*256 by Z*256" rule, community].
- Heightmap resource `0x2AD195F2`: u32 width, u32 height (2049 x 2049 in Sunset Valley, Bridgeport, Isla Paradiso),
  two floats, a flag, then u16 samples, 8,396,822 bytes [verified, file decode]. Loader `0xC2A290` reading those
  dimensions [inferred].

### 1.2 Per site

| Site | Sized from | 4096 m cost | Patch needed |
|---|---|---|---|
| Water grid G (docs/100) | `(maxX-minX)/4+1` by `(maxZ-minZ)/4` [verified] | ~1M 2-byte cells + 15 byte maps, ~17 MB [inferred]; build 688 ms BP today [measured, docs/100, docs/112], ~2-3 s [inferred] | none found |
| Footprint grid `P+0xDC` (docs/107 §10) | `ceil(size/256)` per side [verified] | small | none found |
| Lot hash grid `0xC688A0` (docs/38) | origin `WM+0xB4` [verified] | small | none found |
| Point-in-world test `0xC6BAB0` | `WM` bounds [verified] | none | none |
| Routing graph R (docs/99) | chunk counts w x h from file [verified]; waypoint ref `chunk \| wp<<16` = 16-bit chunk index, max 65,536 chunks; 4096 m needs 128 x 128 = 16,384 [verified field width, inferred need] | ~3 MB vs 739 KB [inferred] | none; generator must write valid edges (no bounds check on chunk deltas) |
| Blend layers (docs/107 §11) | u32 width/height in header [verified] | up to 16 MB per raw paint layer [inferred] | none found; `tools/rtdata-decode.ts` handles only 16x16 records and needs a fix |
| Heightmap | dimensions in file [verified] | 33.6 MB vs 8.4 MB (u16) | none found |
| Houseboat strip `WM+0xC4` | 2048.0f at `0x10795A8`, loaded at `0xC675EA` when `0xC88DB0` is true [verified] | none | not a size cap (strip beyond max z, docs/100 §12) |
| 4096.0f at `0x810B48` / `0x811B52` | squared-distance 64 m test [verified] | none | not a size cap |
| 4096.0f / 0x1000 in `0xC36FA0..0xC40189` | unread; likely terrain paint/texture [inferred] | ? | **open: could be the one real cap** |
| Terrain render chunks / LOD (`WorldTerrain_Update 0xC845C0`, docs/38) | not read | 4x chunks (16x16 cells vs 8x8) [inferred] | open |
| Camera clamp, map view, save format | not read | ? | open |
| Managed code | grep of decompiled assemblies for 2048 / 4096: no world bounds [verified] | - | - |

### 1.3 Community

[community] CAW offers 256 to 2048 m per side. Players have swapped size resources with S3PE; no report found of a
working world over 2048 m. Big custom worlds are reported to crash on memory, not on a size check.
- https://forums.thesims.com/en_uS/discussion/963528/map-size
- https://forums.thesims.com/en_US/discussion/comment/12041122
- https://forums.thesims.com/en_us/discussion/519878/caw-crashing-cant-create-large-worlds

### 1.4 Implementation plan (wall-clock agent time; game runs listed separately)

CAW will not make a 4096 m world, so we generate one. `tools/dbpf.ts` already writes packages. The generator writes:
layer header `+0xCC/+0xD0` = 16, a 4097 x 4097 heightmap, blend layers at 4096, routing graph R with 128 x 128
chunks, lots inside the bounds, and if needed the world-builder layer `0x05DA8AF6` (without it the whole area may
count as routable, I-107-27, unverified).

| Phase | Work | Agent time | Game runs |
|---|---|---|---|
| 0 | Read the open sites: `0xC3xxxx` constants, `[WM+0x54]+0x38` value, terrain chunk/LOD vectors, camera clamp, map view, save format | ~1 h | - |
| 1 | Terrain-only generator: Sunset Valley copied into one 2048 m quadrant, rest flat, no lots, R padded with empty chunks; self-test (decode round trip) | ~1-2 h | - |
| 2 | **First proof:** load it on Apex + bridge; read back `WM+0xB4..+0xD0`, G size, terrain LOD behaviour at the far quadrant, largest free block | ~15 min prep | 1-2 live jobs |
| 3 | Fix what breaks: per site, cause first, then a ts3native hook or binary patch behind a default-off switch | ~30-60 min per site (count unknown) | 1 job per fix |
| 4 | Lots and routing at full size (copy/offset existing lots, R edges across quadrants), routing and story progression checks | ~2-4 h | 3-5 jobs |
| 5 | Save/reload matrix (docs save-change rules), memory and timing profile vs SV | ~1 h | save matrix + 3-4 timing jobs |

Blockers and risks:
- 32-bit address space (§4): data alone adds ~100-200 MB; with 4x lots and objects the total is +0.5-1.35 GB
  [inferred].
- Load time: G build grows ~4x; lot scoring passes go past the 128-lot stack buffer (docs/65) [inferred].
- Routing graph R has no bounds check on chunk deltas: a bad generator edge is a crash, not an error [verified, docs/99].
- No world content: a 4x world needs 4x the lots, roads and decoration; generating playable content is a separate,
  larger job than the limits.

Proposed ledger rows (not added; read-only task): `0xC65E00` reads bounds and cell counts from the world layer
[verified]; max = min + count x `[WM+0x54]+0x38` [verified]; `+0x38` = 256 [inferred].

## 2. A2: costs that scale with area, lots or population

Proxy data: BP 82 lots, IP 119 lots [measured, docs/66]. Hitch p99 BP 85 ms, IP 115 ms, SV < 50 ms; hitches
>= 100 ms per 10 min BP 182, IP 530, SV 87 [measured, docs/161]. No doc records SV's lot count, heap size by world,
or any world's dimensions in a run, so every 4x number below is [inferred] from BP vs IP.

| # | Cost | Scales with | Today | 4x world [inferred] | Our fix, state |
|---|---|---|---|---|---|
| 1 | Failing world A* (floods the whole reachable graph before "no path", no node/time cap, `0x676260`) | area x entry portals tried | SV ~27k waypoints / ~110k edges; worst plans 7,361 / 7,350 ms SV crowd, 4,060 ms BP [verified docs/142; measured] | ~4x per failed call: 15-30 s freezes | `[RouteEarlyOut]` (docs/142): acting mode built and run 2026-10-22 (docs/142 §10): exact (132 shadows, 0 diff) but ~0 saved, the failed plans' seconds are not in the world A\*; corrected 2026-11-22 (docs/142 §11) |
| 2 | GC per tick (Boehm full cycles only) | live heap | BP ~120 ms/s, ~1.0 s cycle every ~8.4 s, live 90-100 MB in 356 MB heap [measured, docs/281]; sample share BP 9.9%, SV 17% [measured, docs/28] | 1.5-2.5x GC ms/s; less address space | `[GC] IdleGate=1` (docs/281) no valid verdict; generational GC (docs/290) static; mark helpers (docs/287) need the gate |
| 3 | Routing clone / snapshot memory | lots, objects | BP 126.7k clone-map entries, IP 122.6k [measured, docs/66]; resync rebase 12.6 ms/s BP [measured, docs/94] | ~4x entries, +tens of MB | per-lot on-demand clone, docs/66 A4: planned, 8-12 h, ~25-35 MB |
| 4 | Water grid G build at load (sim thread) | area | 688 ms BP, 505 ms IP [verified live, docs/100, docs/112] | ~2-3 s per load | none |
| 5 | Routing per tick (planner, A*, height raycasts) | Sims x trip length | N3 14.5% of sim samples; IP route bucket ~79 ms/s [measured, docs/28] | 1.5-2x | `[RouteAsync]` own-task Kinds unseen-only (docs/288) built, not run; `ForeignKinds=4` off; out-of-process routing (docs/194) design, ~60-95 h |
| 6 | Unseen-Sim decisions | unseen population | autonomy S2 11.1% [measured, docs/28]; interaction-step ceiling BP 61 / IP 23 / SV 49 ms/s [inferred, docs/243]; `autunseen` +6.6 BP / +11.2 IP ms/s [measured, docs/222] | linear in townies | `autunseen`; D1 park at boundary (docs/243), 20-40 ms/s central [inferred] |
| 7 | World lot alarm pass (hitch) | lots x alarms | worst 956 ms [measured, docs/247 §4] | 1-4 s spikes | none, no owner doc |
| 8 | Lot scoring / streaming pass | lots | 30 / 54 / 116 ms single calls at load [measured, docs/65]; world code ~4% [measured, docs/38] | > 128 lots leaves the stack buffer; ~0.3-0.5 s calls | EA `Max Active Lots`, S3SS lot streaming; docs/278 "do not build" |
| 9 | Lot update + reaction broadcasters | lots with Sims | S3 10.2%, broadcasters 4.5% after F12 [measured, docs/28] | ~linear | `autoffbcast` (docs/208) off |
| 10 | Autonomy lot/object scans | objects in scored lots | ~150-lot table, 100-250 rows [design, docs/122] | ~4x table | `[AutShadow]` / offload (docs/129) |
| 11 | Boat replans on the sim thread | water area x boat trips | IP 87% of GetNextEvent (49.2 of 56.5 s) [measured, docs/247] | worse with more water | `[RouteAsync] ForeignKinds=4` (docs/176) off |
| 12 | Save size / time | Sims, objects, lots | BP save+reload 178 s; each in-process reload -56..-94 MB largest free [measured, docs/204] | longer, lower largest free | `[MemDiag]`, Apex MemoryGuard |
| 13 | Story progression, situations, services | Sims, lots | S11 ~2% (story 0.7%, situations 0.5%), services 0.8% [measured, docs/28] | ~2x, stays small | poor value (docs/129) |
| 14 | Load L1-L9 (packages, catalog, mods) | CC and mod count, not area | 284 s iteration on the many-mods tester [measured, docs/302] | L8 mod world scans grow with lots | Apex caches; docs/302 plan |

Rank for a 4x world: 1 (freezes), 2 and 3 (address space), 4 (load time), then 5 and 6 (steady ms/s). The rest stay small.

## 3. A3: work that pays off now and for larger worlds

| # | Item | Why it scales | Agent time | Game runs |
|---|---|---|---|---|
| 1 | ~~`[RouteEarlyOut]` apply mode (docs/142)~~ built and run 2026-10-22, ~0 gain (docs/142 §10, §11); the multi-second plans belong to docs/164's phase split and `PlanDeadlineMs` | failed-plan cost ~ area; biggest freeze today | ~30-60 min build | 2 jobs (BP + SV rare-route, crowd) |
| 2 | `[GC] IdleGate=1` clean verdict (docs/281) | GC ~ heap | none (fix SV DoorMemoX self-check first, ~15-30 min) | 3-4 jobs, longer ABBA BP + SV |
| 3 | Generational GC P0a (docs/290) | mark cost ~ heap; biggest structural GC win | several lanes, ~2-4 h each | ~4 jobs |
| 4 | Water grid G cache across loads or off the sim thread (docs/100; phase probe `[WaterGrid] Prof` built 2026-11-22, RUN FIRST queue, docs/100 §13) | ~ area, 0.5-0.7 s per load now, ~2-3 s at 4x | ~1-2 h design + build + offline exactness check | 1-2 load jobs |
| 5 | Per-lot on-demand routing clone (docs/66 A4, docs/194 S3) | memory ~ lots; ~25-35 MB now | ~8-12 h incl. per-lot usage readout | 2-3 jobs |
| 6 | Own-task `[RouteAsync]` unseen-only (docs/288) + `ForeignKinds=4` boats (docs/176) | routing ~ Sims x trip length | built | 2-4 jobs IP + BP |
| 7 | D1 park at boundary (docs/243) | ~ unseen population | ~1 h | 2 jobs |
| 8 | `kHoursMemo` (docs/276) | per-lot venue lookups ~ lots [inferred] | built | 2 clean jobs |
| 9 | Distance-band split in unseen probes (§5.4 step 1) | tells which distance band costs what before any big-world work | ~20-40 min | smoke + 3 x 10-min jobs |
| 10 | Bridge AllocSites memory rescan + one big-save run (§4 gap) | memory headroom for big worlds | none (queued idea) | 2 jobs |

Total for 1-8: about 18-24 live jobs, 1-2 clean nights.

## 4. B: memory headroom

### 4.1 What still lives in TS3W.exe (Bridgeport; mostly measured before the bridge)

| Owner | MB | Movable? | Ref |
|---|---|---|---|
| Boehm GC heap | 376-408, +16-35 per run, never returned | no | [measured] docs/215 #1, docs/198 |
| Module images | ~426 (NVIDIA 32-bit driver ~111 and DXVK 7.5 leave with the bridge) | no | [measured] docs/66 §3.1; [inferred] what leaves |
| ResourceCache in-use | ~360-400 | no (Apex's area) | [measured] docs/66 §3.3, docs/190 |
| EA heap: resource read buffers | 112-192 load peak | yes, next target | [measured] docs/215 #3a, §4 |
| EA heap: animation clips | 48-112, grows with Sims | no | [measured] docs/215 #3b |
| EA heap: unnamed (lot imposters, EASTL) | 80-112, grows with lots | unknown | [measured] docs/215 #3c |
| Mono native heap | ~100, +12-25 per run | no | [measured] docs/215 #5 |
| Thread stacks | ~100-140 reserved | size cap only | [measured] docs/215 #6 |
| S3SS mimalloc arenas | 64 (128 after 9th arena) | no | [measured] docs/215 #8 |
| Reservations without a game frame | 42-125 | unknown | [measured] docs/215 #7 |
| String tables | ~20 with S3PP (~90 stock, ~290 big setups) | yes | [measured]/[community] docs/215 #10 |
| Package indexes, catalog, CAS geometry | ~18.5 + ~8 + 26-50 | small | docs/66, docs/215 |
| Pagefile-backed view at save | 86.8 | unknown | [measured] docs/215 #9 |
| Terrain, routing grids, water, lot data | never measured by name (inside ~940-1,135 MB with no owner) | routing out of process parked | docs/66 §3.3 |

What moved out: the bridge runs DXVK and the NVIDIA Vulkan driver 64-bit; before it that stack was ~430-640 MB in
process [measured parts, inferred sum, docs/215 #2/#4]; Apex says ~600 MB more free [community, docs/254]; Dalexlol
measured 1,937 MB largest free on a bridge run (#316/#40) [measured]. A D3D9 front stays in process. Apex FastMemory
changes allocator behaviour only (spin count, worker release, 60 s trim, top-down) and MemoryGuard keeps a reserve
freed at save [verified source / community, docs/148 #9]; neither moves memory out. No AllocSites growth rescan on
the bridge yet, so "the untracked 16 MB driver blocks are gone" is still [inferred].

### 4.2 Largest free block

- Vanilla, no DXVK: 176 MB after load, then crash; DXVK: 1,853 MB [measured, docs/05].
- DXVK BP live: 1,533 at start, 1,340 after 7-30 min; 30-min soak 1,485 -> 1,229 [measured, docs/66].
- Apex + bridge v0.3.1 after 10 min (README): mods off 1,711 / 1,753 / 1,790, on 1,586 / 1,531 / 1,676 (BP / IP / SV);
  our mods cost 115-220 MB; IP ranged 1,359-1,704 between runs [measured].
- Bridge 11-21: 1,686 -> 1,586 in 6.5 min; 1,816 -> 1,549 in 5 min with mode switching [measured].
- Heavy CC (DXVK era): one-time jumps of 160-220 MB per session, not returned on CC removal; 6 CC cycles -276 /
  -343 MB [measured, docs/201 §13, docs/200].
- Big old save (Dalexlol's, before the bridge): 662-675 MB [measured, docs/539]. Compositor registry leak
  14-52 MB per hour [inferred, docs/539].
- Error 12: 80 h of play without it after the 11-13 leak fixes [player-reported, not a soak]; no bridge
  long-session or big-save memory run.

### 4.3 4x-world estimate (all [inferred])

| Owner | Today MB | 4x area | Why |
|---|---|---|---|
| Boehm heap | ~380 | +150-400 | more objects and lots; Sims ~0.15 MB each (docs/66 M11), more if population scales |
| EA unnamed cores (lot imposters) | 80-112 | +150-300 | grow with lots shown |
| Terrain, routing, water grids | unmeasured | +50-200 | heightmap 33.6 MB, G ~17 MB, R ~3 MB, blend layers up to 16 MB each (§1.2) |
| Save buffers | ~87 + 16 MB blocks | +80-250 | bigger world file |
| Animation clips | 48-112 | +30-100 | only if population scales |
| ResourceCache in use | ~400 | +0-100 | bounded by active lots and camera, not area |
| Mono native, stacks, mimalloc, images, STBL, indexes | ~800 | ~0 | fixed or CC-driven |
| **Total** | | **+460-1,350** | |

Against ~1,500-1,700 MB free after 10 min, a 4x world would start at ~400-1,100 MB free; with normal session loss
(100-250 MB), CC jumps and save-time blocks, long sessions land in the 662 MB old-save range or below, where Error 12
risk returns [inferred].

### 4.4 Verdict: partly true

1. True: the renderer stack (~430-640 MB) was the largest movable owner and the bridge took it out.
2. True in practice for today's worlds: 80 h without Error 12, ~1.5-1.7 GB free after 10 min.
3. Not true that "almost everything" moved: ~1.5 GB of unmovable owners remain (Boehm, ResourceCache, images, Mono,
   stacks, EA cores). FastMemory and MemoryGuard move nothing.
4. Still movable and not moved: resource read buffers (112-192 MB), string tables, the parked routing clone.
5. Unmeasured: bridge growth rescan, bridge long session, big save on the bridge, any large world. For 4x worlds,
   memory is a real constraint again.

## 5. C: fog-of-war world streaming

### 5.1 What already exists

- EA lot streaming only moves objects in and out of the scene; every lot's objects stay loaded from
  `Lot::Load 0xACF520` until world unload [verified, docs/28 §5.1, docs/38]. Scoring and `SetActive` on the main
  thread (`WorldManager_ScoreAndStreamLots 0xC6C290` -> `Lot_SetActive 0xAC20E0`); add/remove in the sim-thread pump
  with no budget [verified, docs/38]. docs/38 C7: "inactive lots only lose scene nodes" [verified].
- Terrain distance LOD: `WorldTerrain_Update 0xC845C0` picks LOD 1/3/4 per chunk by camera distance [verified,
  docs/38]. Open items are LOD churn and hysteresis (C5/C6), not unloading.
- Always resident: terrain heightmap; routing grid G for the whole world, built at load (`0x835390`, every lot's
  footprints rasterised in) [verified, docs/100 §1, §5]; all lots' object data, all Sims and households;
  ResourceCache (200 MB budget, 341-460 MB held in BP) [measured, docs/39].
- Camera streaming (async finalize `0x7297C0`, imposters, floors/walls-first `0xAEA680`): covered; docs/278 "do not
  build", ~0-3 ms [inferred].
- S3SS Lot Streaming Optimizations throttle `0xAC1130` [community docs/03; bytes verified docs/28 §5.4]. Our
  `[LotStream]` cost probe (`lotstream.json`) is built, never run [verified, docs/28 §5.5].
- Our sim-side fog of war is live: `FarFromViewers` (`mods/ts3fixes/src/Fixes.cs`) = outside camera reach (radius
  grows with zoom) and far from every active-household Sim [verified, code], which is exactly "only as far as our
  visible Sims"; native `[UnseenTable]` / `UnObjClass` per-tick class [verified, docs/227 §6]; unseen route caps,
  skips, fakes, relaxed routing, `autunseen` go-live [measured, docs/222, docs/243]; `unseenpark` -1.3 / +0.7 / -1.7%
  [measured, docs/243 §9-10]; `[UnseenRootMotion]` Mode 2 (docs/228), `[UnseenAnim]` Every=4 ship. Unseen Sims own
  89-99% of locomotion updates [measured, docs/143]; unseen ceiling ~240-500 ms/s per world, "a ceiling, not a gain"
  [inferred, docs/243 §3].

### 5.2 What is new and what it breaks

- **Unload terrain, routing, lot data far away:** little memory to gain (lot node 0x4C0 per lot, "noise",
  docs/38 C7 [verified]; the big owners are caches and the renderer, already evicting or out of process). Route plans
  need G and the per-lot quadtrees; `blockedNodeMap` and the high-cost maps depend on footprint insertion order
  [verified, docs/100 §3, §5], so rebuilding on wake risks stuck Sims [inferred]. No partial unload/reload path exists:
  `Lot::Load`, G and the quadtrees are built only at world load [verified docs; inferred absence of another path].
- **Suspend simulation of distant areas:** tick skipping is measured dead (five script throttles, whole-update
  decimation, RM Mode 2 came back ~0; the cost is per decision, not per tick) [measured, docs/243]. A separate thread
  for unseen work cannot be made safe (no locks, 58-88% non-SAFE IC leaves) [verified, docs/243 §3].
- **Household rule (CLAUDE.md):** household Sims are never unseen, even off screen, and their results must equal
  vanilla. A household Sim at work, at a rabbit hole or across town keeps that whole area live; freezing "their
  region" changes their routes, encounters and arrivals. This alone rules out area-level suspension.
- Story progression (EA and NRaas scenarios queue across lots): stalls or bursts on wake [inferred, docs/243 §5].
- Careers and rabbit holes: alarm pushes (`Career.RegularWorkDayGoToWorkHandle`) and per-lot alarms must keep
  running [verified, docs/243].
- Services (maid, mail, repo, `Services.Simulate`, `RoleManagerTask`) pick Sims across lots and must reach the
  household lot from fogged areas [verified, samples].
- Visitors and arrivals: come from fogged areas; GoHome and staged arrival already teleport only when
  `FarFromViewers` holds at the destination [verified, Fixes.cs]. A route across an unloaded region has no grid.
- Saves: region state cannot go in the .sims3 (no mod data in saves); every save, reset and travel would have to
  wake the whole world first [inferred, docs/243 §1 rule 7].
- Wake-up time skew: motives, positions, alarms must catch up; class flips happen 2.9/s in BP [measured, docs/243 §3].

### 5.3 Feasibility, risk, effort

- Data streaming part: new engine lifecycle code in a closed 32-bit exe, high risk (crashes, stuck Sims, save
  corruption), days of RE plus many builds, ~0 MB of memory that matters [inferred]. Not worth it.
- Sim part as fog by distance band on top of existing fallbacks: feasible, low-medium risk, every step with the
  household and selected-Sim exemption. Designed items first: `[UnseenThrottle] Rate=1` revival (~45 min + 1
  correctness + 1 timing job, docs/286 §0, ~10-20 ms/s inferred), `kHoursMemo` (docs/276 rank 1),
  `[UnseenAnim]` Every=8 (~15 min + 1 timing job).

### 5.4 Safe first step (measurement only, no new behaviour)

1. Distance-band split (inside reach / 80-200 m / 200 m+) in the existing `[UnseenProbe]` counters (`unAgentUs`,
   `unWaitUs`, `UnObjClass` classes); `FarCompute` already has the squared distance. ~20-40 min agent build; 1 smoke
   + 3 x 10-min jobs (BP / IP / SV).
2. Run the parked `[LotStream]` queue (`lotstream.json`, 3 jobs) for the per-lot add cost on camera pans.
3. A per-band memory line (`/rescache` style) to confirm distant lots hold little memory (docs/38 C6 open "measure").
4. Only if a band owns > ~5 ms/s: tighten the existing caps, skips and park thresholds for that band. No new mechanism.

Verdict: **partly**. Keep the sim fog of war (exists) and extend it by distance band after measuring; drop data
streaming / unloading.

## 6. Gaps

- A1: `0xC36FA0..0xC40189` 4096.0f / 0x1000 constants, `[WM+0x54]+0x38` value, terrain render/texture sizes,
  camera clamp, map view, save format: unread. No 4096 m world has been loaded.
- No run records world dimensions, SV's lot count, heap size or GC ms/s by world or population.
- (corrected 2026-11-22) RouteEarlyOut was run 2026-10-22 (docs/142 §10): the BP 4 s car-only plan spends 0 ms in world A\*; SV/IP slow plans 0-43% A\*, none provable; the split by phase is docs/164 `[RouteJobPhases] SyncPlans`;
  the SV 7.3 s crowd plans have no named cause.
- Water grid build time on SV: 0.97 s (docs/39 §10.1, `[LoadProf]`); its phase split is the RUN FIRST queue of docs/100 §13; scaling with water area not measured.
- World lot alarm pass (956 ms) has no owner doc.
- Save time vs object count not measured.
- Memory: no AllocSites rescan on the bridge, no bridge long session, no big save on the bridge; terrain/routing/lot
  memory has never been measured by name.
- docs/143, 176, 194 §7, 222, 228, 276, 288 read from their index lines only; D1 build state not checked.
