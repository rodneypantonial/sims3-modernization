# 372. Street cloud: progressive load of world-lot objects

2026-12-04, branch `feature/street-cloud-1204`. Step 1: static census, footprint and thread answers, design and
packages. SC0 built (section 10): census tool + in-game census diag, nothing run in game. Ledger §663. Same design family as lot clouding (docs/370, branch
`bugfix/clouded-born-mark-1204`); becomes layer 2b of Boundless Atlas docs/071 (layered tile page-out, branch
`docs/layered-tile-pageout-1204` there), which names off-lot world objects as the holder that clouding does not cover.

Scope: objects on the world lot (the global object layer, `WM+0xB0`, Atlas docs/020): trees, shrubs, rocks, benches,
lamps, signs, rails, spawners (gem, metal, insect, seed, fish), fishing spots, effects. Not in scope: Sims (far-Sim
layer), lots (docs/370).

## 1. Census (static, world files)

Method: the world-layer object lists of each `.world` in `game-copy/worlds` (resource `0x4D1A5589` whose instance has a
layer header `0x03D86EA4`; lot lists excluded), decoded with Boundless Atlas `tools/world-objects.ts` /
`tools/world-stitch.ts` (Atlas docs/063 §2 layout). Per record: component hashes (they match FNV-32 of the lower-case
component names: `transform`, `model`, `footprint`, `script`, `physics`, `tree`, `effect`, ...), the script class
(script component), the layer object name (`0x04A4D951`), placed / child / not placed (`-20000` transform). The census
script ran from the scratchpad (SC0 moves it into the repo). [verified: file decode, 3 worlds, 0 refused lists]

| World | Lots | Lot-list objects | Layers | World-layer records | Placed roots | Children | Not placed | Tree instances |
|---|---|---|---|---|---|---|---|---|
| Sunset Valley | 92 | 8,801 | 42 | 1,721 | 1,322 | 108 | 291 | 3,409 |
| Bridgeport | 82 | 8,669 | 15 | 1,051 | 973 | 0 | 78 | 1,430 |
| Isla Paradiso | 119 | 9,550 | 20 | 962 | 742 | 150 | 70 | 3,426 |
| Twinbrook | - | - | - | - | - | - | - | - |

Twinbrook: no `.world` copy in `game-copy/worlds` and no Sims 3 install on this machine's Steam libraries, so it is not
counted [open: copy `Twinbrook.world` into game-copy, or count it in the SC0 in-game job].

By kind (footprint = the record has a footprint component; model likewise):

| Kind | SV | BP | IP | Footprint | Model | Script | Notes |
|---|---|---|---|---|---|---|---|
| Static deco without script component (traffic signs, rails, fences, stone walls, rocks, road drains and sewers, panorama trees `treePano*`) | 657 | 319 | 174 | all | all | none in the record | class comes from the catalog entry [inferred] |
| Spawners: seed, insect, gem / metal / meteor, fish (incl. 102 SV / 150 IP model-less fish children) | 363 | 216 | 348 | 261 / 216 / 198 | same | yes (roots) | `ObjectSpawner`, `FishingSpot` families |
| Not placed (transform -20000: inventory / hidden) | 291 | 78 | 70 | yes | yes | mixed | keep loaded (role unknown) |
| Tree instance batches (`treeLayer` / `Trees`): one record holds many instance matrices | 131 (3,409 inst.) | 98 (1,429) | 150 (3,426) | **none** | **none** | none | render-only: no footprint, no physics in most |
| Street lights `LightOutdoorStreet` | 123 | 184 | 62 | all | all | yes | |
| Sim records in `GlobalLayer` | 96 | 73 | 60 | yes | yes | `Sims3.Gameplay.Actors.Sim` | out of scope (far-Sim layer) |
| FX / no-model records (ocean surf, splashes, VFX) | 47 | 42 | 58 | none | none | some | effect component |
| Other scripted (mimic sculptures, paper towel clutter, flag poles, fountain jets, stackable rocks, cemetery trees, houseboats, `PlumbBob`, `Null`) | 13 | 41 | 40 | all | all | yes | `IP` houseboats: pin |
| **Total** | 1,721 | 1,051 | 962 | | | | |

Answers:
- Trees and shrubs are **not terrain records**: they are world-layer object records whose tree component carries the
  instance matrices (Atlas docs/063 §2) [verified]. The big tree layers hold no footprint and no model component, so
  they never enter the routing world [verified per record; "Sims walk through them" is inferred]. Single trees with a
  model (`treePano*`, `TreeCemetery`) do carry a footprint.
- Every record with a model also carries a footprint component (SV 1,440 / 1,440, BP 911 / 911, IP 603 / 603)
  [verified]. Whether a given footprint blocks routing (vs placement-only) is in the catalog footprint resource, not in
  the record [open: SC0 in-game census with `World_ObjectIsFootprintEnabled` / `World_ObjectGetFootprintExtents`].
- Cloudable share: placed, non-Sim records = SV 1,334, BP 900, IP 832, i.e. 11-15 % of all objects in the world file
  (lot lists hold 8.7-9.6 k) [verified arithmetic].
- Runtime extras the file does not show: spawned collectibles (gems, metals, insects, seeds) and objects Sims leave on
  the world lot; they are world-lot objects at runtime and in the save [inferred; Atlas docs/013 world-layer holders
  "spawners and the things they spawned" verified there].

## 2. Footprint first

**EA order for a normal lot** [verified, docs/105 §10.2 and a rel32 scan of `.text` this session]: `Lot_Load 0xACF520`
-> `Lot_FinishLoad 0xACF170` (one caller, `0xACF8D8`) -> at `0xACF22C` `0xAB4920` -> `RoutingWorld_LoadLotData 0x82CA10`
(one caller, `0xAB4995`), then at `0xACF293` `Lot_LoadObjectLayer 0xACE0D0` (one caller). So a lot's saved routing
(lot routing `0x046A7235`: levels, footprint membership, quadtrees) loads before its objects. The object's own
footprint reaches the routing world later, by the footprint component's dirty flush (`0x946E90` -> `0x946160` ->
`RoutingWorld_UpdateObjectLot 0x82D280` / `RoutingWorld_UpdateObjectFootprint 0x833680`, Atlas docs/023 table at line
592) and through `PathPlanner_AddFootprint 0x6376D0` / the hanging-footprint grid `0x636BF0` for footprints outside any
lot (docs/107 §10.2).

**The world lot has no such resource.** None of the three world files holds a `0x046A7235` whose instance is not a lot
(92 / 82 / 119 lot routing resources, all for lots) [verified]. World-lot footprints therefore exist only once their
object exists. The world leg of a plan reads only the waypoint grid R (`0x05CD4BB3`, I-91-1 verified static), which
has per-waypoint blocked bits baked by CAW; whether those bits include street objects is not checked [open].
`WM+0xB0` is written at `0xC6543C` and `0xC6729E` [verified writes]; the world-lot object loader itself was not traced
in this step [open, SC1 first task].

**Can a footprint exist without its object?** Only with a host object id:
- Managed, EA's own pattern [verified, `Sims3GameplaySystems/Sims3.Gameplay.Core/DynamicRegionBase.cs:153-179`]: create
  an out-of-world `DynamicSlot` object, hide its model, add it to the world, then
  `Route.AddDiscourageFootprint(handle, points, bHighImpassable, ...)` (`SimIFace/Sims3.SimIFace/Route.cs:645-650`);
  `AddPrivateFootprint` (`Route.cs:660`) is the other polygon entry. One footprint per handle [inferred from the
  remove-by-handle signature `Route.cs:655/665`].
- Native: `RoutingWorld_AddPrivateFootprint 0x831BA0` builds a 0x48-byte `vt_PrivateFootprint` (docs/109, docs/157);
  the remove looks the object up by id (docs/152) [verified there]. A placeholder still needs a live id.
- Polygon source: not in the world record. Managed reads give only extents, contains-point and name hashes
  (`World_ObjectGetFootprintExtents`, `World_ObjectFootprintContainsPoint(s)`, `World_ObjectGetFootprintNameHashes`)
  [verified: extern list of ScriptCore]. A polygon needs the catalog footprint resource (offline decode, community
  format) or a native dump of live footprints (footprint bounds slot `+0x2C`, docs/107) [inferred].

**Verdict: placeholder footprints are feasible but not worth it for v1.** Each placeholder costs a proxy object plus
polygon data we do not have yet, and the box from extents is conservative (it can close narrow gaps between a rail and
a sign). v1 uses the **split** fallback, with one refinement over "load all footprints before any routing": a
**route gate per cell** (§4.3) pages a cell's footprint objects in synchronously before any plan whose corridor
touches the cell. Routes stay exact for every Sim, and footprint objects still defer. Placeholders come back only for
Atlas re-clouding of far street cells (SC7).

## 3. Off-thread split

| Step | Thread | Why |
|---|---|---|
| Read + RefPack-decompress the layer object lists `0x4D1A5589` of the world file, decode records, bin by 64 m cell | worker | pure file data; Atlas loader A decode-ahead worker pattern (docs/370 §3) [inferred safe: no game state] |
| Prefetch model / texture / footprint catalog resources of the next ring (warm the package cache, no object) | worker | docs/371 candidate 7; resource reads already happen off the sim thread for streaming [inferred] |
| Create the object, bind the script proxy (`0xD7EC50`, pending list `+0xBD8`, Atlas docs/023), `PostLoad` / `OnStartup` | sim | managed code and the script host |
| Scene add, renderer | sim posts to main (as `Lot_Load` posts `Lot_CreateRenderer` and waits, docs/38 §3) | renderer owns the scene |
| Footprint flush into the routing world | sim, under the docs/94 writer layer | routing writers are sim-side (docs/107 §10.2) |
| Effects start (`EffectsWorld_Update 0x91BAB0` reads them on main) | main | Atlas docs/022 UH-6 |

So the refinement holds: decode and prefetch go off-thread; creation stays on the sim thread, budget-sliced (shares
`CloudedBudgetMs`).

## 4. Design

### 4.1 Classes
- **S0, defer freely**: records with no footprint component (tree instance batches, FX, model-less fish children).
- **S1, route-gated**: records with a footprint and no script component (static deco).
- **S2, scripted**: lights, spawners, fishing spots, other scripted. Route-gated like S1 plus the script holders of §6.
- **Must-load (never clouded)**: not-placed records, Sim records, houseboats and anything a docs/370 rule 16 pin class
  names (`ObjectSpawner` is on that list today: S2 spawners stay must-load until SC4 lifts it with its holder proof),
  classes with a world-start fixup, unknown class.

### 4.2 Order
1. Loading screen: every cell within 250 m of a household or selected Sim, the camera target and the view frustum
   (docs/370 rules 8 and 9, rectangle distance) plus every must-load record. Unknown scope = household.
2. After event 7: view first (frustum cells, near to far), then rings around the camera target, nearest first, then
   rings around each household Sim. Each tick takes cells until `CloudedBudgetMs` is spent; decode runs one ring ahead.
3. Camera moves re-sort the queue (view first again).

### 4.3 Route gate
Prefix in the clouded `DoRoute` chain (docs/370 §3, ts3native owns the swap): before a plan, the start, goal and the
straight segment between them, widened by 8 m, are tested against pending S1 / S2 cells; each hit cell is paged in
synchronously, then the plan runs. A plan for a household or selected Sim can never hit a pending cell (rule 1 keeps
250 m around them loaded and the cells re-enter must-load as Sims move) [inferred]; the gate covers unseen Sims and
long routes. Counter `scGateSync` and its ms.

### 4.4 Saves
EA's save writes the world lot like any lot (Atlas docs/023 save table step 5e) [verified there], so a pending object
would be saved missing: the docs/370 §18 "saved empty" risk exists here too. v1: **drain before save**: the save gate
(clouded orders 35 and 10, docs/370 §4) pages in every pending street cell before the writer runs; nothing is saved
empty, no manifest needed. On a save load the world lot comes from the save stream, not the world file, so the page
source differs: v1 defers only S0 / S1 on save loads (their state is native only: transform, model); S2 on save loads
needs the deferred managed bind (Atlas pending-node state 4) and comes in SC4.

## 5. Load cost and expected gain

No docs/371 phase covers the world lot alone (`World_LotStreaming`, `CreateLotsFromLayer`, `LoadLots`, `PostLoadInit`;
the world lot is inside one of them) [verified: phase list]. Using 0.85 ms per object (docs/370 §1, a division of
measured totals):

| | SV | BP | IP |
|---|---|---|---|
| Cloudable records (placed, non-Sim) | 1,334 | 900 | 832 |
| Less must-load near household / camera (~5-10 % of a 2048 m world) | ~1,220 | ~820 | ~760 |
| Load time saved (all classes) | ~1.0 s | ~0.7 s | ~0.65 s |
| v1 (S0 + S1, new games and saves) | ~0.7 s | ~0.4 s | ~0.3 s |

That is 2-4 % of a 24 s Sunset Valley load [inferred]. Memory: scene models and physics of ~1,000 objects plus the
tree batches until their ring loads, a few MB in process (Apex renders out of process) [inferred]. Tick: spawners and
fishing spots arm alarms on the world lot's alarm manager (`ObjectSpawner.cs:515`, `FishingSpot.cs:172-177`; world lot
alarms run every tick, docs/04a §2) and stay must-load in v1, so the tick gain is ~0 until SC4 [inferred]. The real
payoff is Atlas: world-lot objects scale with area, and layer 2b needs this holder handling anyway.

## 6. Holder checklist (per kind)

| Holder | Kinds | Writer | Page-out / page-in | Self-check | Live proof line |
|---|---|---|---|---|---|
| Physics | S1, S2 (most S0 have none) | object create | created with the object; out = EA destroy | count of physics objects per cell = records with `physics` | `streetcloud: cell <id> in <n> obj phys <n>` |
| Scene model | S0, S1, S2 | `Lot_CreateRenderer`-like post to main | in = create; out = destroy (Atlas re-cloud only) | scene model count delta = model records | same line, `model <n>` |
| Route footprint | S1, S2 | footprint dirty flush `0x946160` | in = create + flush before the gated plan | after page-in, `World_ObjectIsFootprintEnabled` true for each | `streetcloud: gate <sim> cells <n> ms <x>` |
| Script fields / statics | S2 (`FishingSpot.sGlobalFishingData` static `FishingSpot.cs:17`; spawner `SpawnedObjectData` dict `ObjectSpawner.cs:204/255`) | `OnStartup` / `OnStartupSpawner` (`ObjectSpawner.cs:294-311`) | in = EA creation path runs them | class census per world equal to a vanilla load (SC0 job) | `streetcloud: census equal <n>` |
| Effects | FX, fishing spot VFX (`FishingSpot.cs:21`) | object start | in = start | effect count per cell | in the cell line |
| Broadcasters / events | spawners' disposed listener (`ObjectSpawner.cs:444`) | `OnStartupSpawner` | in = registered by EA | none extra | - |
| Alarms | spawners (`NeverPersisted`, re-armed on start) | `AddAlarm` | in = armed by start | alarm count delta | in the cell line |
| Autonomy / ad lists, world queries | S2 (global `GetObjects<T>` walks, docs/356: spawner world walks) | query time | pending S2 type + query = sync page-in of all cells of that type (managed choke point `Sims3.SimIFace.Queries`) | query answer count equal (verify mode) | `streetcloud: query <type> paged <n>` |
| World-lot tree / object list | all | object create | the world lot's object list grows as cells load | final count = vanilla count | `streetcloud: done <n> of <n>` |

## 7. Household rule

- A pending cell never lies within 250 m of a household or selected Sim, or in the view; cells re-enter must-load as
  Sims and camera move (checked every tick, page-in before the next plan). Unknown scope counts as household.
- No household plan crosses a pending cell; the route gate makes that exact for everyone else too.
- A household world query (map tags, "go fishing", collect) on a pending S2 type pages in first, so household answers
  equal vanilla.

## 8. Packages

All behind `[StreetCloud]` in ts3native.ini (keys default 0) and ts3fixes `streetcloud*` switches (default off).
Counters: ts3native v231 `sc*` (16 int32 at `0x6C58`), ts3fixes slots 1994-2005 (docs/registry.md). Estimates are
agent wall-clock; game runs listed apart.

| # | Package | Switch | Counters | Self-test | Repro / queue | Build | Game runs |
|---|---|---|---|---|---|---|---|
| SC0 | Census into the repo (`tools/street-census.ts`, own reader, regex cases) + in-game census job: world-lot objects by class, footprint enabled, extents, query types | none (tool) + ts3fixes `streetcensus` | fixes 1994-1995 | `--self-check` on a synthetic list | `street-census-1205`: SV, BP, IP new game | 2 h | 1 job (~15 min) |
| SC1 | Trace the world-lot object loader; native skip of S0 records on new games + ring page-in from the world file (view first), decode on the worker; drain-before-save gate | `[StreetCloud] Enabled`, `S0=1` | native `scSkipped`, `scPaged`, `scCells`, `scDrain`, `scBudgetMs` | census equal after drain (`streetcloud: done n of n`) | `street-s0-1205`: SV new game, pan, save, reload | 5 h | 2 jobs |
| SC2 | Route gate prefix in the clouded `DoRoute` chain | `Gate=1` | native `scGateSync`, `scGateMs` | gate unit test on synthetic cells | `street-gate-1205`: unseen Sim routed across a pending cell | 3 h | 1 job |
| SC3 | S1 static deco deferred (new games and save loads) | `S1=1` | native `scS1` | footprint-enabled check after page-in | `street-s1-1205`: SV / BP save, route stress | 2 h | 2 jobs |
| SC4 | S2 scripted (lights, spawners, fishing spots): query choke-point page-in, lift the `ObjectSpawner` pin with its holder proof, save-load deferred bind | ts3fixes `streetclouds2` | fixes 1996-2001 | query verify mode (answers equal) | `street-s2-1205`: collect, fish, night lights | 5 h | 2 jobs |
| SC5 | Worker prefetch of next-ring models (shares clouded loader A) | `Prefetch=1` | native `scPrefetch` | none beyond counters | folded into SC3 queue | 2 h | 0 |
| SC6 | Atlas layer 2b hand-off: `ts3native_clouded` API gains `PageStreetCells` | API version bump | - | API selftest | Atlas side | 1 h | 0 |
| SC7 | Atlas re-cloud of far street cells with placeholder footprints (polygon cache + proxy) | later | fixes 2002-2005 | polygon equal to live | Atlas queue | 6 h | 2 jobs |

Order: SC0 -> SC1 -> SC2 -> SC3 -> SC4; SC5 / SC6 any time after SC1. Total v1 (SC0-SC3) ~12 h build, 6 jobs.

## 9. Open questions
1. World-lot object loader (who reads the layer lists and creates `WM+0xB0`'s objects; writes at `0xC6543C`,
   `0xC6729E`) - SC1 first task.
2. Whether CAW bakes street objects into R's blocked bits.
3. Which footprint components block routing (SC0 job).
4. Twinbrook counts.

## 10. SC0 built (2026-12-04)

**Census tool** `tools/street-census.ts` (own DBPF + RefPack reader, no deps; `--self-check` runs synthetic fixtures and a
mutation proof: two deliberately wrong classifiers must fail). Output `docs/data/street-census.csv` (counts per world, group,
class, component flags; no EA content). Run on `Sunset Valley`, `Bridgeport`, `IslaParadiso` from `game-copy/worlds`
[verified: file decode]. Records per group (placed roots + children + not placed):

| World | static-deco | spawner | light | tree-batch | fx-nomodel | other-script | not-placed | sim | total |
|---|---|---|---|---|---|---|---|---|---|
| Sunset Valley | 657 | 261 | 123 | 131 | 149 | 13 | 291 | 96 | 1,721 |
| Bridgeport | 316 | 216 | 184 | 97 | 43 | 44 | 78 | 73 | 1,051 |
| Isla Paradiso | 154 | 197 | 62 | 150 | 208 | 61 | 70 | 60 | 962 |

Totals equal the section 1 table; the split differs only in where model-less fish children and effect records fall
(`fx-nomodel` here, `spawner` there). Twinbrook: no `.world` copy, still open.

**In-game census** `mods/ts3fixes/src/StreetCensus.cs`, switch `streetcensus` (default off, log only), counters fixes
1994 (world-lot objects seen) and 1995 (of them with an enabled footprint). One pass one sim-minute after each world load
over `LotManager.GetWorldLot().GetObjects<GameObject>()` (the global layer; Sim objects only counted). Per class
(`GetType().FullName`): objects, with footprint hashes, with an enabled footprint, with extents, and whether
`Route.IsPointRoutable` is true at the footprint extent centre (one route of a non-household, non-selected Sim, disposed
unplanned; none found = `noprobe`). Lines in ts3native.log: `streetcensus: world ... objects n sims s classes k footprint
f enabled e extents x centreRoutable r centreBlocked b noprobe p ms t` and `streetcensus: class <type> n ...` (80 largest).
Answers open question 3 partly: "enabled footprint" is what EA's footprint flush made live; EA's per-footprint obstacle
flag is not exposed to managed code, so "blocks routing" is read as centre not routable [inferred]. Open question 2 (CAW
bakes street objects into R): a blocked centre is the grid and any live footprint together; the grid alone needs a
footprint toggle, which the census never does [open, SC1 with a native read of R].
Household: reads only, no object, Sim or route state is changed; the probe route belongs to a Sim that is neither household
nor selected (unknown scope = household = no probe).

**Not done:** world-lot object loader trace (open question 1) and the routing-world build sites: not traced here; the
call-graph index was not used in this pass, so SC1 keeps that as its first task. In-game load time of the world-lot load:
the managed pass cannot time it; the `[LoadProfile]` phases of the combined census (below) cover `LoadLots` as a whole.

**Queue** `tools/harness/queues/world-census-1204.json` (combined with the load-phase profile, one load per world: Sunset
Valley and Bridgeport new game, 4 min, `loadProfile: true`, `profile.fixesOn: streetcensus`, read only), dry-run OK,
preflight 0 FAIL, not armed. Pinned to asi/ini `lpf1204` (load-profile base, merged into this branch) and ts3fixes
`sc0-1204` (builds.json `ts3fixes.package.streetcloud-1204`). TODO before arming: merge `feature/lpf-routing-phase-1204`
and `feature/lpf-phases2-1204` (neither had commits or a `dev` push when this was written), build one native + ts3fixes
set, re-pin and add their `loadphase` lines to `logRequire`.
