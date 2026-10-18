# 99. Routing I/O study F: world graph R, the world search, the search node, tie order

Written 2026-10-18. Static only: the game, the probe server and test queues were not run, no native code was written. Part F of the routing I/O study (docs/91 inputs, docs/92 portals and parameters, docs/93 outputs, docs/94 snapshot proof). Goal (Rodney): replace the game's route search with our own search off the sim thread, with no gaps in how the game's search works. This doc is the **reimplementation spec** for the world-level part: the waypoint graph R, the world A\*, the hierarchical planner's glue between world and lot legs, the 64-byte search node, and which start or goal wins on ties.

Tools: Ghidra headless decompiles on a private copy `game-copy/ghidra-io-f` (copied from `ghidra-usf`, read-only runs); capstone 5 on `game-copy/bin/TS3W.exe` (Steam 1.67) for call arguments and x87 tails the decompiler lost; constants read from the exe image; `Sunset Valley.world` copied to `game-copy/worlds/` and decoded with the new read-only tool `tools/rtdata-decode.ts` (§1.10).

Tags as in AGENTS.md: **[verified]** = read in the decompile, disassembly, exe data or the package (address or file given); **[inferred]** = reasoning, with the live check that settles it in §7. Pseudocode is ours; field names are ours.

## 0. Summary

- **R is a 2-level packed grid** [verified]: `w x h` chunks of 32 m (Sunset Valley 64 x 64), per chunk a u16 count and u16 record offsets, per waypoint a header, packed u16 neighbour references (10-bit waypoint index, chunk delta -3..+3 on each axis) and one edge byte per neighbour. **The shipped files are version 1** (4-byte record head, no surface byte); the loader converts them to the version-2 in-memory form (5-byte head) and computes the surface byte from terrain at load. Saves write version 2 (§1).
- **Sunset Valley R** [verified, `tools/rtdata-decode.ts`]: 39,265 waypoints, 159,662 directed edges, every edge has its reverse with the same edge byte, no blocked waypoint in the package, 77 flood components. Seven waypoint types and six edge bytes occur; their pairing pins down the roles: type 1 = one hub per lot, type 2 = lot-edge waypoints (first neighbour always the hub, edge byte 1), types `0x10`/`0x7`/`0xD` = walkable network, type `0xE` = a separate network (edge byte 6) that never touches the others (§1.5, §1.6).
- **The world A\*** `0x676260` [verified]: lazy-deletion A\* on a binary min-heap ordered by `f` only, closed bitset per chunk, no decrease-key, goal test on pop, single goal waypoint. Edge cost = segment length x a per-edge multiplier (10 per metre for plain walking; sidewalk, street, trespass, keep-type, lot-group and portal factors), heuristic = straight-line distance x 1, so the heuristic is admissible and weak (a factor of ~6-10 below real cost). A first pass is restricted to a circle around the start-goal midpoint (radius `0.5 d + 48` m, only when `< 600` m); if it fails the search reruns unrestricted (§2).
- **Tie order is the heap's**, exactly EASTL `push_heap`/`pop_heap` on `f` with strict `<`: equal-`f` entries are not ordered by age or `g`; our search must replay the same heap operations in the same push order (edge record order, then the water-link maps in key order) to give identical paths on ties (§2.5).
- **The 64-byte search node** [verified for the fields below]: `+0x00..+0x08` position (y = -100 means "height not set" for world-leg nodes), `+0x0C` level (s16), `+0x0E` flags (u16), `+0x10` portal word, `+0x14` -999 default, `+0x18` 1.0 default, `+0x1C` node type, `+0x20/+0x24` portal object id (u64), `+0x28` portal word, `+0x2C` kind hash (default `0xB828`), `+0x30..+0x34` three u16 zero by default, `+0x38` world waypoint type / leg class, `+0x3C` never initialised by the node constructor (§3).
- **Ties between starts and goals** [verified]: the job picks one goal point by highest priority, then smallest squared distance to the first start; if every goal has the same priority and all distances are within 0.05 m² of the running best, it picks **at random** from an RDTSC-seeded LCG (seed 1337 when a debug flag is set). The planner then orders goal records by `priority x 1e6 - distance²` with a **stable** insertion sort (for up to 28 records) and takes the **first goal in that order whose search succeeds**, not the cheapest. Lot exits and entries are sorted by a portal score with the same stable rule and tried best first. Only the **first** start record feeds the world leg (§4).
- **`W+0xC` and `W+0x14` are different objects** [verified, call at `0x829FC4..0x829FE3`]: `W+0xC` = `[world+0x964]` (an object with the world origin at `+0xB4/+0xB8`, the world manager layout [inferred]); `W+0x14` = the water/cell grid G at `world+0x8C`. This corrects docs/91 §5 q7 and ledger I-91-4 (§5).
- **docs/93 check**: the job's `+0x38` pointer receives the chosen **start** index and `+0x3C` the chosen **goal** index (pre-set by `RoutingJob_Execute`, rewritten by `0x650950`) [verified]; docs/93 §4.3 has them the other way round, its §2 table agrees with this doc.

## 1. The world waypoint graph R

### 1.1 Resource and header

- One resource per world: type `0x05CD4BB3`, group 0, instance 1 in `Sunset Valley.world`, RefPack-compressed (478,997 bytes on disk, 739,164 unpacked) [verified, package index].
- Little-endian u32 `version`, u32 `w`, u32 `h` (chunk counts), then `w*h` u32 chunk offsets relative to the start of the record area, then the record area to the end of the resource [verified: `RTData_Load 0x66D110` reads three u32 through the stream reader, then the offset table; the decoder reads Sunset Valley with these rules and finds every reference in range].
- Loader rule [verified, `0x66D110`]: version `< 2` = old record form, converted record by record (§1.3); version `>= 2` = records copied as they are. `RTData_Save 0x66CC30` writes version 2, `w`, `h`, the offset table and the in-memory record area.
- Chunk geometry: 32 m per chunk side (`0x1020C78` = 32.0), positions inside a chunk in steps of 0.125 m (`0xFE8278`), world position = world origin (`WM+0xB4/+0xB8`) + chunk corner + step offset [verified in `0x66D110`, `0x656550`, the cost functions].

### 1.2 Chunk and record layout

<!-- docs-code: ok -->
```text
chunk c (offset table[c]):   u16 count, u16 recOff[count]   (recOff relative to the chunk start)
record (version >= 2 and in memory):
  +0 u8  n          neighbour count (the builder saturates at 255)
  +1 u8  flags      bits 0-4 type, 0x20 unused in shipped data, 0x40 edge bytes present, 0x80 blocked
  +2 u8  surface    computed at load for version 1 (rule below), stored for version 2
  +3 u8  bx, +4 u8 bz   offset in the chunk, metres = value * 0.125
  +5 u16 ref[n]     packed neighbour references
  +5+2n u8 edge[n]  only when flags & 0x40
record (version 1, the shipped .world files): the same without the surface byte: n, flags, bx, bz, refs, edges
```

Record size: `5 + 2n` (+n) in memory, `4 + 2n` (+n) in version 1 [verified, `0x66D110` copies `n*2` or `n*3` bytes after the head]. The 10-bit index allows 1,024 waypoints per chunk; Sunset Valley's largest chunk has 332 [verified].

- **Surface byte** [verified, `RTData_WaypointSurfaceClass 0x66CB90`]: type 1 gives `0x28`, type 7 gives `0x0A`, type `0xD` gives `0x1F`, any other type gives the terrain type at the waypoint (`0xC6C0C0(x, z, 4, 0)`); 0 if the world manager is null. Our snapshot must either store the version-2 bytes from a running game or sample the same terrain type map [inferred: no search code read it in this study; the cost modes do not].
- **Chunk coordinates quirk** [verified]: loader and builder take the chunk's x from `c mod w` and z from `c div h`; the search, the cost modes and the path converter use `c div w`. Same result for square worlds; Sunset Valley is 64 x 64; the other worlds' shapes were not checked (§7 F-6).

### 1.3 Neighbour references and the edge list

- Packing [verified, builder `0x810720`, A\* `0x676260`, flood `0x66CE10`]: bits 0-9 = waypoint index in the target chunk, bits 10-12 = `dx + 3`, bits 13-15 = `dz + 3`. Target chunk = `c + (dz)*w + dx` with **no bounds or wrap check** (a reference across the map edge would alias; Sunset Valley has none, all refs in range).
- Builder rule [verified, `0x810720`]: only source edges whose valid byte (`+4` of the 8-byte source edge) is non-zero are written; the edge byte comes from source `+5`; the flag byte gets `0x40` always, so a rebuilt R always has edge bytes. Version-1 files may lack `0x40`; Sunset Valley never does [verified].
- Graph shape in Sunset Valley [verified, decoder]: every directed edge has its reverse, and both directions carry the same edge byte, so R is an undirected graph with symmetric edge classes. The search does not rely on this (it reads only forward lists).

### 1.4 In-memory object (`world+0x54`)

| offset | field | writer |
|---|---|---|
| `+0x00` | w (chunks); the A\* reads it as a u16 for the neighbour decode | loader, builder |
| `+0x04` | h | loader, builder |
| `+0x08` | chunk offset table (u32 per chunk, "Routing/RTData/chunkOffset") | loader |
| `+0x0C` | record area ("Routing/RTData/rawData"); null = no R | loader |
| `+0x10` | record area size | loader |
| `+0x14` | components built (byte) | flood `0x66CE10` |
| `+0x18..+0x24` | vector: per chunk, first waypoint's index into the colour array ("Routing/chunkOffset") | flood |
| `+0x28..+0x34` | vector: one colour byte per waypoint ("Routing/colors") | flood |

[verified, `RTData_ctor 0x66CD30`, `RTData_Clear 0x66CD70`, `0x66D110`, `0x66CE10` with `this = R+0x14`.]

### 1.5 Waypoint types (Sunset Valley counts)

| type | count | surface | edges seen | role | tag |
|---|---|---|---|---|---|
| `0x01` | 92 | `0x28` | byte 1 to its lot-edge waypoints only | lot hub, one per lot | counts verified; role inferred (92 hubs, every type-2 waypoint's first neighbour) |
| `0x02` | 6,648 | terrain | byte 1 to the hub (always neighbour 0), byte 2 to other lot-edge waypoints of the same lot, byte 7 to the walk network | lot-edge waypoint | verified pairing; role from `ApplyLotUpdate` (docs/91) |
| `0x07` | 275 | `0x0A` | byte 5 among themselves, byte 7 to `0x10`/`0x02`/`0x0D` | [inferred] paths with their own class (bridges or footpaths) | counts verified |
| `0x0D` | 924 | `0x1F` | byte 3 among themselves, byte 7 to others | street (car) waypoints: modes 2/3 use 1/street when either end is `0x0D`, and the path converter turns them into car nodes (node type 1, kind `0x3B83`, §3) | verified uses; name inferred |
| `0x0E` | 12,151 | terrain | byte 6 among themselves only | separate network, never connected to the others, coloured -1 by the flood | verified; role inferred (traffic lanes or street runs) |
| `0x10` | 19,167 | terrain | byte 7 | general walkable waypoints | counts verified |
| `0x11` | 8 | terrain | byte 7 | unknown | open |
| `0x13`, `0x15` | 0 in SV | terrain | water links through G's maps (§2.4) | water entry points (`0x15` = with the boat test) | verified code paths; no SV data |

Other types the code tests: 5, 6, 8, 9, `0xB` (node type mapping, §3) [verified constants; no SV data].

### 1.6 Edge bytes (Sunset Valley counts, directed)

| byte | count | between | cost treatment (§2.6) |
|---|---|---|---|
| 0 | 0 | — | wall in modes 1, 3, 4 (only reachable with records lacking `0x40`) |
| 1 | 13,296 | hub ↔ lot-edge | lot-connection branch (start/goal lot rules, 5e6, x30, trespass) |
| 2 | 13,296 | lot-edge ↔ lot-edge | trespass: x `trespass` x 10, x 1000 instead of x 10 if the two ends are in different lot-edge connectivity groups; segment obstacle test |
| 3 | 1,866 | `0x0D` ↔ `0x0D` | mode 1: x 10 / sidewalk; mode 2: x 1/street (or 1/riding if neither end is `0x0D`); mode 3: x 10 / street or 10 / riding |
| 4 | 0 | — | x 10 / sidewalk (modes 1, 3) |
| 5 | 536 | `0x07` ↔ `0x07` | x 10 / sidewalk (modes 1, 3) |
| 6 | 24,302 | `0x0E` ↔ `0x0E` | x 10, no class factor |
| 7 | 106,366 | walk network | x 10, segment obstacle test |
| 8 | (virtual) | waypoint ↔ water body | used by the A\* for water links only |

[Counts verified, decoder. Treatment verified per mode in the decompile; the "sidewalk/street/riding" names are the tuning keys the factors come from (`0x673C70`), the physical meaning of each byte is inferred.] Answers docs/91 §5 q6: the per-edge byte is an **edge class** that selects the cost factor, not a cost.

### 1.7 Blocked flag

- Never set in the package (0 of 39,265 in Sunset Valley) [verified]. Set and cleared in play only by `RoutingWorld_ApplyLotUpdate 0x82B590` and `0x832890` on lot-edge waypoints (docs/91 §3.1) [verified there].
- Effect in modes 1, 3 and 4 [verified]: an edge **into** a blocked waypoint is a wall unless both ends are lot-edge types (`0x02` or `0x15`) **and** both records' first neighbour reference is the same u16 (the same lot hub). So a blocked lot edge cannot be entered from the street, but movement between edge waypoints of the same lot stays possible. Mode 2 ignores the flag. The start waypoint's own flag is never tested.
- The gather of lot exits (`0x654CC0`) skips portals whose R waypoint is blocked (§4.4) [verified].

### 1.8 Components

[verified, `RTData_BuildComponents 0x66CE10`] Colours start at -2 ("unassigned"). Every type-`0xE` waypoint is coloured -1 and never seeds or joins a flood. Seeds are taken in chunk order, then waypoint order; each flood is a depth-first stack walk over the forward references, colour = flood number stored in a **signed byte**, starting at 0. The outer loop stops when all waypoints are coloured or the next colour would be -2 (after 254 floods; Sunset Valley needs 76 plus the -1 group). The planner rejects a goal portal whose colour differs from the start's unless water or boat flags are set (§2.7).

### 1.9 Builder input (for completeness)

`WorldRoutingData_LoadChunks 0x810720` [verified]: source chunks are 0x50-byte records in a vector at `+0x2C`, waypoints 0x20 bytes (`+0` x, `+4` z, `+8` flags low 5 bits = type, `+0x10/+0x14` edge vector), edges 8 bytes (`+0` u32: high 16 bits = target chunk index, low 10 bits = waypoint; `+4` valid byte; `+5` edge byte). Record area sized `n_edges*3 + 2*w*h + n_waypoints*7` before compaction. It runs only for `BuildRoutingData` / world save (docs/91).

### 1.10 Decoder

`node tools/rtdata-decode.ts <file.world> [--chunk N]` prints version, size, counts, type and edge-byte histograms, reference checks and the flood count for the `0x05CD4BB3` resource; `--self-check` builds synthetic version-1 and version-2 resources and checks the record parse, reference packing, blocked bit and flood. Read-only: it never writes the package. Sunset Valley output (abridged): `version 1, 64x64 chunks`, `waypoints 39265, directed edges 159662, blocked 0`, `refs out of range 0, one-way edges 0, components 77, in-memory size 762033 bytes`.

## 2. The world planner's search

### 2.1 Objects

- **W** = `[world+0x960]`, "PathPlannerWorld" (ctor `0x657C50`, init `0x654060`) [verified]: `+0x08` P (lot planner, ref-counted), `+0x0C` `[world+0x964]`, `+0x10` R, `+0x14` G, `+0x18` the A\* container (embedded), `+0x88` "R usable" byte (copied from `world+0x97D` each plan), `+0x94/+0x98` stroller tuning, `+0xA4` "LotEdgeConnectivityGroup" hash (waypoint ref → group id, read by `0x653200`), `+0x100` "GoalPtSet" hash, `+0x11C/+0x120` lot-exit option masks built per plan by `0x64FEA0` from `RoutingWorld+0x4A..+0x4F`, `+0x124` = `t*t + t` from `RoutingWorld+0x24`, `+0x128` and `+0x160` the two "BestLotEdgePortals" candidate sets (start lot, goal lot; layout §4.4).
- **A\* container** (`W+0x18`, ctor `0x673C70`) [verified]: `+0x00` R, `+0x08` closed-set byte size, `+0x0C` per-chunk bit-offset table (index 0 = virtual nodes, 256 bytes = 2,048 bits; chunk c at index `c+1`, `ceil(count/8)` bytes each; built by `0x673500`, "Routing/ClosedList"), `+0x10` closed bits, `+0x14..+0x20` node pool (blocks of 1,000 x 20 bytes, free list at `+0x20`, link at node `+0x0C`), `+0x24` "WR Long Distance Threshold", `+0x28..+0x48` SHORT cost set (9 floats), `+0x4C..+0x6C` LONG cost set.
- **Cost sets** [verified defaults in `0x673C70`, ini values from `game-copy/bin/Sims3.ini`]: order keep-type, trespassing, sidewalk, riding, street, water-lot, then 3 slots overwritten per search. Defaults: threshold 50; SHORT 1.3, 2, 2, 2, 2, 2; LONG 1.3, 2, 4, 10, 10, 10. Sims3.ini `[Routing: World Routing Tuning]` sets threshold 80, keep 1.3, trespass 1.3, LONG sidewalk 1.7, LONG street 6.0, SHORT sidewalk 1.5, SHORT street 3.0 [values verified in the ini; that the ini overrides the defaults is inferred from the registration calls, docs/03].

### 2.2 World search node (20 bytes)

| offset | field |
|---|---|
| `+0x00` | g (float, cost from start) |
| `+0x04` | f = g + h (heap key) |
| `+0x08` | u16 chunk (`0xFFFF` = virtual water node) |
| `+0x0A` | u16 waypoint index (virtual: water body id) |
| `+0x0C` | parent node (pool free-list link when free) |
| `+0x10` | reference count (children + open-list entries) |

A waypoint reference as a u32 is `chunk | wp << 16` throughout the planner [verified].

### 2.3 Search context ("opts", a stack struct in `0x65E0D0`, passed to every cost call)

| dword | offset | content | writer |
|---|---|---|---|
| 0 | `+0x00` | flags: `0x10` start in a lot, `0x20` goal in a lot, `0x40` retry (internal `0x800000`), `0x80` water planning (`0x9008000` mask), `0x100` internal `0x8000`, `0x200` internal `0x40` | planner |
| 1 | `+0x04` | start lot hub ref (`0x650D40`) | planner |
| 2-4 | `+0x08` | start point x, z, level | planner |
| 5-12 | `+0x14` | start lot "edge components" set | planner (`0x652BF0` init) |
| 13 | `+0x34` | goal lot hub ref | planner |
| 14-16 | `+0x38` | goal point x, z, level | planner |
| 17-24 | `+0x44` | goal lot edge components set | planner |
| 25-33 | `+0x64` | active cost set; slots 31-33 = 1/sidewalk, 1/riding, 1/street; slot 26 = FLT_MAX when flag `0x40` | A\* entry |
| 34 | `+0x88` | W | planner |
| 35 | `+0x8C` | job parameter block (polygon set for the segment test, route option word) | planner |
| 36-39 | `+0x90` | circle centre (midpoint start-goal) | `0x673600` |
| 40 | `+0xA0` | circle radius² (0 = no circle) | `0x673600`, A\* |
| 41 | `+0xA4` | start waypoint ref | A\* |
| 42-44 | `+0xA8` | start x, z, level | planner |
| 45 | `+0xB4` | goal waypoint ref | A\* |
| 46-48 | `+0xB8` | goal x, z, level | planner |

[verified frame offsets against `local_1f0` in `0x65E0D0`; set roles inferred where named "edge components".]

### 2.4 Algorithm

<!-- docs-code: ok -->
```text
search(R, G, start, goal, mode, opts) -> path of refs, or none; best := start
  if opts.r2 == 0 and circle_ok(start, goal, opts):        # 0x673600
      opts.r2 = (0.5*d + 48)^2, centre = midpoint            # only when 0.5*d + 48 < 600
      p = search(...)                                        # same call, circle active
      if p: return p
      opts.r2 = 0
  opts.costs = LONG; h0 = cost(start, goal, heuristic)
  if h0 <= threshold: opts.costs = SHORT
  opts.inv = 1/sidewalk, 1/riding, 1/street ; if flags & 0x40: trespass = FLT_MAX
  clear closed bits
  push {g 0, f h0, ref start, parent none}
  while heap not empty:
      n = pop_min_f()                                         # EASTL pop_heap, §2.5
      if closed(n.ref): release(n); continue
      if n.ref == goal: return chain(n)                        # goal test after the closed test
      close(n.ref)
      for each neighbour m of n in push order (§2.5):
          if closed(m): continue
          c = cost(n.ref, m, edge = edge byte or 8, parent = n.parent)
          if c >= 1e8: continue                                # wall
          h = cost(m, goal, heuristic)
          push {g n.g + c, f n.g + c + h, m, parent n}
          if h < best_h: best_h = h; best = m                  # strict <: first wins on ties
      release(n)
  return none   (best kept for the blocker query, §2.7)
```

- Neighbours of a real waypoint: its records' references in record order, edge byte from the record (0 without `0x40`); then, for types `0x13` and `0x15` only, the entries of G's map at `G+0x30` keyed by the u32 `chunk<<16 | wp`, each giving a virtual node `{0xFFFF, body}` (entry `+0x14` byte), admitted when the entry's foot/boat slot (`+0x18` for foot, `+0x1C` when flag `0x100` is set) is not -1 and either the waypoint is type `0x15` or `0x66F890` accepts it. Edge byte 8 [verified].
- Neighbours of a virtual node: entries of `G+0x4C` keyed by the body byte; flag `0x200` admits only type-`0x15` targets; same slot tests; boat flag = option `0x100` and an AGS code in `{0xC00, 0xD00, 0xE00, 0xF00, 0x4100, 0x4200, 0x4300, 0x4500, 0x4600}` (`0x55DA60`). Edge byte 8 [verified].
- Path out: the goal node's parent chain reversed into a vector of u32 refs ("Routing/WorldPath", `0x676130`) [verified].

### 2.5 Open-list order and ties (exact)

[verified, `0x6761F0`, `0x673B60`, `0x5EB920`] The open list is a vector used as a binary min-heap on `f` (`+0x04`):

- **push**: append, then sift up while `parent.f > value.f` (strict); an entry equal to its parent stays below it.
- **pop**: take `[0]`, move the last entry into a temporary, then walk a hole from the root to a leaf, at each level taking the **left** child only if `left.f < right.f` (ties go **right**); if the hole ends with a single left child, take it; then sift the temporary up from the hole with the push rule.
- No `g` or age tie-break, no decrease-key; duplicates of a waypoint coexist and the first one popped closes it.
- **Push order** = record order of references, then G-map entries in key order (red-black tree in-order; equal keys in insertion order [inferred: EASTL multimap]).

A replacement that wants identical paths on equal-cost alternatives must use float32 arithmetic in the same order (g + c, then + h), the same heap procedure and the same push order. With any other order, paths differ only between equal-`f` alternatives (docs/94 mismatch class M1).

### 2.6 Cost functions

All four modes are `cost(R, G, from, to, isEdge, edgeByte, opts, parent)` returning float [verified]. `mode` comes from `RoutingJob_Execute`: 1 by default, 3 with `EnablePlanningAsCar`, `& ~1` with `DisablePlanningAsPedestrian` (1 → 0, 3 → 2), 4 with `IgnoreSidewalkAndLotRestrictions`; any other value uses `RouteCost_Default 0x6734E0` (1 as heuristic, wall as edge: no world leg) [verified, `0x81B2A0` and the switch in `0x676260`].

**Heuristic call** (`isEdge` = 0): positions of `from` and `to` (the goal's own point instead of its waypoint when `opts & 2`, the goal is a hub and equals the goal lot hub; the start's point likewise with `opts & 1`, each also multiplying by keep-type), circle test, then `distance x 1`. Type `0x02`/`0x15` targets must pass the world-manager point test `0xC6BAB0`, else wall [verified]. So `h` = straight-line metres.

**Edge call, mode 1 (pedestrian)** [verified, `0x674E40`]:

1. Walls: `opts & 0x200` and target type 2; target type `0x15` without `0x80`/`0x100`; target blocked (§1.7 rule); edge byte 0.
2. Factor `k` by edge byte: 1 → lot-hub rules (below); 2 → `trespass x 10`, or `trespass x 1000` when `0x653200` gives different lot-edge groups for the two ends; 3, 4, 5 → `10 / sidewalk`; anything else (6, 7, 8) → 10.
3. If the waypoint types differ: `k x keep-type`. If `k <= 0`: cost 0.
4. Circle test on the target (not for edge byte 3); for edge bytes 2 and 7 the segment is tested against the job's polygon set (`RouteCost_Dispatch 0x627780` with `this` = P); a hit is a wall.
5. Cost = `k x |from - to|` (2D).

Lot-hub rules (edge byte 1, both lot-edge ↔ hub directions) [verified branches and `ecx` = target at `0x674F5A`; meaning inferred]: an edge **into** the start lot hub (`opts+0x04`) with `opts & 0x10`, or into the goal lot hub (`opts+0x34`) with `opts & 0x20`, costs a fixed 5,000,000; into the goal lot hub without `0x20` → wall unless the source's lot-edge group is in the goal set, factor 30 unless `opts & 8` and a further ref test; into any other hub → factor 10 (x keep-type, since the types differ); out of a hub with a known parent → trespass factor (x 10, x 1000 across groups), where the **from position uses the parent's in-chunk offsets with the current chunk's corner** (a quirk to copy); out of a hub as the first expansion (no parent) → wall unless the target's group is in the start set, factor 30 unless `opts & 4` and a further ref test. So crossing a third lot through its hub costs about `10 x 1.3` in and `trespass x 10 x 1.3` out per metre.

Virtual (water) edges in mode 1 (only with `opts & 0x80`): same node and same body → 1; heuristic without G → 100; from a virtual node to the start or goal waypoint → 10 x distance; otherwise `10 x bodyValue` (`G+0x3A0 + 8*id`, `0x66D8D0`) with a minimum of 1, or the water-lot factor for type `0x15` ends [verified].

**Mode 2 (car only)** [verified, disassembly `0x6738C8..0x673B55`]: virtual ends → wall; edge byte must be 3, else wall; factor = 1/street if either end is type `0x0D`, else 1/riding (**no x 10**); circle test; cost = factor x distance. No blocked test. In Sunset Valley only the 1,866 `0x0D`-`0x0D` edges carry byte 3, so a car-only search moves on the street waypoints alone.

**Mode 3 (pedestrian + car)** [verified, `0x674250`]: as mode 1, except edge byte 3 → `10 x 1/street` (either end `0x0D`) or `10 x 1/riding`; edge bytes 4, 5 → `10 / sidewalk`; virtual edges additionally allow lot-bound water entry when the start or goal lot `+0x4B0` matches and the point is below sea level (`0xC61670`, minus 0.75 with the boat flag).

**Mode 4 (ignore sidewalk and lot restrictions)** [verified, `0x675800`]: as mode 1 without the sidewalk/street factors and **without the keep-type factor**; edge byte 2 → 10, or 1000 across lot-edge groups, or wall on the retry flag.

### 2.7 Termination, failure and the partial target

- Success: the goal waypoint is popped unclosed. Failure: the heap empties (every reachable node expanded; no node, time or cost budget, docs/11) [verified].
- `best` = the neighbour with the smallest heuristic seen, first one on ties; after a failed world leg with `param_10 & 0xF` the planner sends its position to the obstacle query `0x6593F0` (the blocker, docs/93) [verified call at `0x65FE58..`].
- Component pre-check (goal in a lot, no water/boat flags `0xC9008000`): if the start waypoint's colour differs from the chosen goal portal's colour, the planner **stops trying further goal portals** and returns failure [verified, `0x65F781..`].

### 2.8 How world legs connect to lot legs (`PathPlanner_PlanHierarchical 0x65E0D0`)

[verified flow; branch conditions as listed]

1. Start lot `Ls`, goal lot `Lg` from `World_LotLookup` on the first start and the goal point. Locked lot pairs (`+0x4BC`) on different lots → code 8.
2. No R (`[R+0xC]` null) or `W+0x88` clear → lot-only plan (`LotPlan`).
3. `Ls == Lg` (non-null) → in-lot plan; code 5 with "keep going" falls through to the world path.
4. Start-goal distance² `< 178.76` (13.37 m), no flags `0xC1000280`, `mode & 5` non-zero (every mode except car-only 2), and `0x6443A0` says the straight segment is clear → a 2-node path (start type 6, goal type 7) without any search.
5. Goal lookup order (§4.2); lot-exit option masks (`0x64FEA0`).
6. Start in a lot: `LotSearch_Entry` for the start point (flag `0x10`), gather the start lot's exits into `W+0x128` (`0x654CC0`), pick the best exit (`0x65BC20`), plan the lot leg from the start points to that exit's position (`LotPlan`, goal = exit, record "Routing/lotGoal"). Its failure ends the plan (no second exit is tried) [verified].
7. Goal in a lot: `LotSearch_Entry` for the goal (else for each goal record in lookup order), flag `0x20`, gather the goal lot's entries into `W+0x160`, then loop: pick the best entry, component check, world A\* from the start waypoint (the start exit, or the closest waypoint to the start), on failure erase that candidate and pick again. On success the goal lot leg runs from the entry to the goal points.
8. Goal on open ground: closest waypoint to the goal (`0x65BB90`, up to 3 widening tries of `0x6595B0`); with one goal record a single A\*; with several, per goal in lookup order: closest waypoint, skip if that waypoint was already tried (`W+0x100`), a 2-node direct path if it equals the start waypoint and the points are within 1 m, else A\*; first success wins.
9. Assembly into the 64-byte node vector (§3): start node or the start lot leg's nodes (its last node retyped 9), then one node per world waypoint (intermediate lots crossed by the world path get their own lot legs between the neighbouring world waypoints, first node retyped 8, last 9), water legs between waypoints whose G cell ids differ (`WaterPath_Plan 0x671930`, `0x656A70`), then the goal lot leg (first node retyped 8) or a goal node (type 7, `+0x38` = 16).
10. Post passes: `0x659BC0` (street runs), `0x64E380` (19 node passes: heights, stroller, boats, doors, smoothing) [verified call list; per-pass effect not read], start/goal indices (`0x650950`).

Return codes: 0 ok, 1 trivial, 4 no lot entry for the goal, 5 no route, 6 lot leg failed (retried once with `0x800000` by `PathPlan_WithRetries`), 7 post pass failed, 8 locked lots [verified values; meanings from the branches].

## 3. The 64-byte search node

Built by `0x6412F0` (defaults), appended by `0x62A300` / `0x629140` into the "Routing/Path" object (`0x64E5C0`, 0x18 bytes, nodes at `+0x08..+0x10`), split by `RoutingJob_SplitSubPaths 0x81A340`, copied into 48-byte path nodes by `RoutingPath_CopyNodes 0x819E10` [verified].

| off | size | default | world-leg writer | lot-leg writer | readers | meaning |
|---|---|---|---|---|---|---|
| `+0x00` | f32 | 0 | `0x65E0D0` from the world record (`0x656550`: chunk corner + offset + origin; lot-edge waypoints replaced by the lot's snapped edge position `0x653020`) | lot planners | builder (position), splitter, post passes | x [verified] |
| `+0x04` | f32 | -100 | -100 for waypoint nodes (record y is the constant -100), terrain height for start/goal nodes | lot planners | builder | y; -100 = height not set [verified value; resolved by a post pass, inferred] |
| `+0x08` | f32 | 0 | as x | lot planners | builder | z [verified] |
| `+0x0C` | s16 | 0 | level from `0xAB1F00` for type-`0x15` nodes on lots with `+0x408 == 1 && +0x40C == 0x50` | portal pairs copy it; read as level by `0x62FBE0` | `0x62FBE0` | level [verified read as signed short; name inferred] |
| `+0x0E` | u16 | 0 | 0 | `0x643210`, `0x64A950` (`& ~0x200 | 0x400`), `0x64C580` (`| 1`) | splitter (`0x40`, `0x80`, `0x100`, `0x200`, `0x800`, `0x1000`), builder (bit 0 → path flag `0x10`, bit 1 → `0x20`) | flags [verified bits; meanings open] |
| `+0x10` | u32 | 0 | 0 | portal exit node: portal `+0x2C`; entry: 0 | not read by splitter or builder | portal word [verified writes] |
| `+0x14` | u32 | -999 (`0xFECCFC`) | default | default | none found | unknown |
| `+0x18` | f32 | 1.0 | default | default (no write found) | none found | unknown |
| `+0x1C` | u32 | 0 | 6 start, 7 goal, 8 first node of a lot leg after the world, 9 last node of a lot leg before the world, 10 for waypoint types 6/7/9, 1 for types 5/8/`0xD` (with `+0x2C = 0x3B83`) and `0xB` (`0x347C`), else 0 (`0x64FD10`) | 2 portal entry, 3 portal exit (`0x62FBE0`), 10 (`0x644FD0`, `0x64DD40`), 0 (`0x641BF0`, `0x641DF0`) | splitter (values 0, 1, 2, 3, 6, 7, `0xB`), docs/93 | node type [verified] |
| `+0x20` | u64 | 0 | 0 | portal object id (portal `+0x08/+0x0C`) on both portal nodes | splitter copies it into the subpath's object id | portal object [verified] |
| `+0x28` | u32 | 0 | 0 | portal `+0x30` | not read by splitter/builder | portal word [verified write] |
| `+0x2C` | u32 | `0xB828` | `0x3B83` / `0x347C` for type-1 nodes, else default | portal kind (portal `+0x34`, e.g. `0xB828`, `0xB0C2`), `0xA582` (`0x64B430`), `0xB0C2` (`0x649890`) | splitter (`0x3B83`, `0x347C`, `0xA582`, `0xB828`, `0xB0C2`) | kind hash [verified values] |
| `+0x30` | u16 | 0 | default | default | none found | unknown |
| `+0x32` | u16 | 0 | default | default | none found | unknown |
| `+0x34` | u16 | 0 | default | default | none found | unknown |
| `+0x38` | u32 | 0 | world waypoint type (`0x14` = virtual water node); start 16 (`0x10`); 13 on the extra car-start node (type 1, `0x3B83`, internal flag `0x80` = `BeginAsCar` per docs/11; so `0x3B83` is the car kind and waypoint type `0x0D` maps to it); 20 (`0x14`) on lot-leg joints for the special lot kind | lot legs leave the default unless retyped | none found in splitter or builder | leg class [verified writes; no reader found] |
| `+0x3C` | u32 | not set | — | — | none found | padding or unused [inferred] |

Only `+0x00..+0x0E`, `+0x1C`, `+0x20/+0x24` and `+0x2C` reach the route (builder and splitter); a replacement that emits nodes must fill those exactly as above and may leave the rest at the defaults [inferred: no reader of `+0x10`, `+0x14`, `+0x18`, `+0x28`, `+0x30..+0x3C` was found among the splitter, the builder and the 19 post passes' node-type tests; the post passes were scanned for writes, not fully read].

Intermediate **world path record** (`0x656550`, 20 bytes, "Routing/WorldPath" list): u16 chunk, u16 waypoint, f32 x, f32 y (= -100), f32 z, u32 waypoint type (or `0x14` for a virtual node, whose position copies the previous record's; a leading virtual node copies the next one's) [verified].

## 4. Ties between starts and goals

### 4.1 Goal point chosen by the job (`RoutingJob_Execute 0x81B2A0`)

[verified] Over the job's destination records (64 bytes each, `job+0x28`): highest priority `+0x20` wins; on equal priority the smaller squared distance to the first start point wins (strict `<`: the earlier record stays on exact ties). If there is more than one record, all priorities equal the first and every distance is within 0.05 m² of the running best, the index is replaced by `rng(n)`: an LCG at `job+0xD0` (`s = s*0x41C64E6D + 0x3039`, result = high 32 bits of `(s64 >> 16) * n`), seeded from RDTSC (`0x4FA800(-1)`) and reseeded with 1337 when the byte `0x11CDBC5` is set. The chosen index is written through `job+0x3C` and its position becomes the planner's goal point (on the equal-priority branch the position is copied by the vector helper `0x61BA00` at `0x81BA7E` [inferred: into the same goal-point local]). **Non-deterministic**: a replacement cannot reproduce it bit for bit; the shadow comparison must allow any record of that tie set (docs/94 M1).

### 4.2 Goal lookup order (`0x65E0D0`)

[verified] Score per goal record (28 bytes: x, z, level, ..., `+0x18` priority): `priority x 1,000,000 - dist²(first start, goal)`. Indices are sorted by score, descending, with EASTL `sort`: introsort above 28 records (unstable), a straight insertion sort on the whole range for 28 or fewer, which keeps equal scores in record order. The planner then tries goals in that order (open ground) and stops at the first that succeeds; for a goal lot the goal lot leg receives all records and the lot planner chooses (out of scope here).

### 4.3 Which start

[verified] The world leg uses only the **first** start record (`(*starts)[0]`) for the lot lookup, the exit choice and the closest waypoint. The start lot leg gets the whole start vector and returns the start index it used (`LotPlan`, out of scope). `0x650950` writes the start index through `job+0x38` and the goal index through `job+0x3C`, keeping the planner's goal index if that record's x/z equals the reached goal within 2^-16 m, else the first record at that position, else 0.

### 4.4 Lot exits and entries

[verified, `0x654CC0`, `0x65BC20`, `0x6564D0`, `0x650FD0`] Candidates = the outside room's portals of the lot graph (`room[+0x16C].portals`) that are enabled (`+0x58` bit 1), not blocked in R (`+0x4C` bit 29 clear and R flag `0x80` clear), pass the sidewalk/street option rules and (with locomotion on) a physics range query at the edge point. Each 28-byte candidate: portal, distance to the own point, distance to the other point, world x/z (`+0x50/+0x54`), score, three flag bytes. Score = base distance (to the own point with flag `0x40`, else to the other end) + optional facing term `(1 - cos) x 100` + `2 x` the distance from the portal to the segment own point → other end, then x 2 when the water/height rules reject it, + 100,000 when the option masks reject its class. Sorted ascending by score with the same stable insertion rule (28 or fewer), the first is used; the portal's packed R reference (`+0x4C`: bits 0-13 chunk, 14-23 waypoint) is the world-leg start or goal waypoint. Ties: the earlier portal in the room's portal list.

### 4.5 Closest waypoint

[verified outline, `0x6595B0`; comparator not read] Up to 3 tries with growing parameters; candidates from a cached search area (`0x652D80`, 10 cached "FindClosestParams"), distances to both ends stored per candidate, sorted (`0x6543B0`), the first up to 6 re-scored by direction when more than one, then the first candidate that passes the routability test (`0x659390`) is taken; water bodies short-cut to a virtual node when flag `0x2000` is set and the point is in a water cell.

## 5. `W+0xC` and `W+0x14`

Not the same object [verified]. `PathPlannerWorld_Init 0x654060` stores its four stack arguments as `W+0xC` = `[world+0x964]`, `W+0x08` = P, `W+0x10` = R (`world+0x54`), `W+0x14` = G (`world+0x8C`) (pushes at `0x829FC4..0x829FE3`). `[world+0x964]` is written by `0x829500` from `0xB04BDA` and `0xD41AF3` and read with the world origin at `+0xB4/+0xB8` (`0x656550`, `WaterGrid_CellIndex 0x66D850` takes it as its first stack argument while `ecx` = G), the layout of the world manager `0x11ECBC4` [inferred identity]. Both are used together: the cell index comes from G's width and the manager's origin, the cell bytes from `[W+0x14]+0x1C`.

## 6. What a replacement needs (spec checklist)

1. Load R from `0x05CD4BB3` (version 1 or 2), keep the record order, and replay lot-edge blocked bits from our lot copy (docs/91).
2. Implement the four cost modes with float32 arithmetic in the game's order, the circle pre-pass, the SHORT/LONG choice against the threshold and the reciprocal slots.
3. Implement the heap exactly (§2.5) and the push order.
4. Port the planner glue of §2.8 or call it on the sim thread around our A\*; the lot legs, portal choice and post passes are lot-side work (docs/91 §3.6).
5. Emit 64-byte nodes with the §3 fields.
6. Treat the job's RNG goal choice as a tie set, not an exact answer.

## 7. Open questions and the live check for each

| id | unknown | live check |
|---|---|---|
| F-1 | Do the Sims3.ini tuning values replace the `0x673C70` defaults at runtime? | probe reads `W+0x18+0x24..+0x6C` after load: expect 80 / 1.3 / 1.3 / 1.5 / ... |
| F-2 | Is the version-1 → memory conversion exactly the decoder's (surface bytes aside)? | dump R's two arrays after load and compare with `tools/rtdata-decode.ts` output (ledger I-91-2) |
| F-3 | Meaning of node flags `+0x0E` and of `+0x38` | counters on the splitter per flag bit with the resulting `PathType` |
| F-4 | Which post pass (`0x64E380` chain) sets world-node heights (y = -100) | probe: node y before and after `0x64E380` |
| F-5 | Role of waypoint types `0x0E` and `0x11`, edge byte 6 | dump positions of type `0x0E` waypoints over the street map (`--chunk`) and compare with road meshes; offline |
| F-6 | Non-square worlds (div h vs div w quirk) | run the decoder on every installed world and print `w`, `h` |
| F-7 | Frequency of RNG goal ties (§4.1) | counter at `0x81BC65` per plan |
| F-8 | Lot-hub branch details of mode 1 (start/goal sets, factor 30) | disassemble `0x674F6B..0x675100` and confirm with a probe on edge-byte-1 costs |
| F-9 | `0x6543B0` comparator for closest waypoints | decompile `0x653B70`/`0x6502E0`; static |
| F-10 | `RouteCost_Dispatch` polygon set content (job block `+0x8C`) | dump the set for stroller and normal routes |

## 8. Names added

Appended to `tools/ghidra/symbols/ts3w-1.67.symbols.csv` (tag `<docs/99>`), no existing row changed: `WorldAStar_BuildPath 0x676130`, `WorldAStar_NewNode 0x6760D0`, `WorldAStar_CirclePrepass 0x673600`, `WorldAStar_HeapSiftUp 0x5EB920`, `WorldAStar_MakeHeap 0x673BF0`, `WorldAStar_ReleaseChain 0x6735D0`, `WaterLink_SlotFree 0x66F890`, `WorldAStar_ClosedListInit 0x673500`, `WorldAStarContainer_ctor 0x673C70`, `WorldPath_ToRecords 0x656550`, `PathNode_Init 0x6412F0`, `PathNodes_Append 0x62A300`, `PathNodes_Insert 0x629140`, `WorldRecord_NodeType 0x64FD10`, `Plan_ChooseStartGoalIndex 0x650950`, `GoalOrder_Sort 0x6542E0`, `GoalOrder_Greater 0x64FE80`, `PlannerWorld_LotExitMasks 0x64FEA0`, `WaypointRef_Equal 0x64FCE0`, `PlannerWorld_LotEdgeGroup 0x653200`, `WaterGrid_BodyValue 0x66D8D0`, `LotEdge_WaypointPosition 0x653020`, `LotEdgePortals_Gather 0x654CC0`, `LotEdgePortals_Choose 0x65BC20`, `LotEdgePortals_Sort 0x6564D0`, `LotEdgePortals_InsertionSort 0x650FD0`, `ClosestWaypoints_Try 0x6595B0`, `ClosestWaypoints_Find 0x65BB90`, `ClosestWaypoints_Params 0x652D80`, `LotTable_HubRef 0x631BB0`, `PlannerWorld_LotHubRef 0x650D40`, `RTData_Colour 0x650870`, `WaterLink_Body 0x66F540`, `Geom_PointSegmentDist2 0x7CD1A0`, `JobRng_Seed 0x4FA800`, `JobRng_Next 0x4FA840`, `RoutingWorld_SetWorldManager 0x829500`, `WaterLink_Find 0x66F8D0`, `LotPath_AddPortalNodes 0x62FBE0`.
