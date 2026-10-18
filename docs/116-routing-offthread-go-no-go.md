# 116. Routing off-thread: go/no-go consolidation (draft)

Written 2026-10-18. Static consolidation only: no game run, no probe, no code. It pulls together the routing I/O study (docs/91-115) and the docs/51 ledger sections §24-§68 at commit `47c7603` (P3 world images built, P4 design and the §11 footprint design merged). The question is whether to keep building the off-thread route search of docs/94 (snapshot H, option G: the game's own search code on a worker-owned clone).

**Update 2026-10-18 (late):** synced with docs/94 §13-§19, the P1 and P3 live runs, the pass-2 main job and docs/111. Research phase is done; P1, P1b and P3 world images are built, P3-B (design B lot side) and P4 part A are building. Changes: P1 live G1 numbers fixed design B (§3); P3 live audit result with two fixes in progress (§3); pass-2 main job join (§3); non-routing reads D1-D6 and I-94-66 closed statically (docs/94 §17, §1.2, §4); door answers via the host-call proxy and the reduced mod guard (docs/94 §19) move the native evaluator out of P5 (§2 J, §4). Hours follow the CLAUDE.md rule (Claude with Rodney; clean nights listed apart).

Tags as in AGENTS.md: **[verified]** = disassembly, decompile, emulator/offline harness on the exe's own bytes, or a run file; **[inferred]** = reasoning, with its ledger row. "Live" means a seeded 10-min harness job on BP (Bridgeport) or IP (Isla Paradiso), env-on settings. Effort is in hours of Claude working with Rodney (CLAUDE.md); clean nights run unattended and are listed apart.

## 0. Verdict in short

| Question | Answer | Confidence |
|---|---|---|
| Q1. Do we know every input and output of the route search? | **Yes for the structure, nearly for completeness.** Fourteen input families, the output contract and every global the search writes are mapped, statically and in part live. Still open: proof that no change escapes the change signals (P3 audit, P1b attribution) and the live write set (U1). | **High** for the map, **medium-high** for completeness until G3 and U1 pass |
| Q2. Can option G give identical answers off the sim thread? | **Probably yes.** G runs the game's own bytes on a game-layout clone, so the answer is identical by construction when (a) the clone equals live routing data at the cut, (b) every per-search global is redirected, (c) door answers equal the live ones and (d) insertion order is kept. (b) is verified statically; (a), (c) for `Mode=2` and (d) are designed, not built, and no shadow compare has run. | **Medium** until gate G4 |
| Q3. Can it be built? | **Yes.** P1 and P3 world images are built and selftested. P4 is designed down to the patch bytes. The parts left are bounded: design B replay (~4-6 h), P4 (~7-11 h), P1b (~1-1.5 h), P5/P6 (~4-6 h plus the door-answer path). Whether it **pays** (gate G5) is the open part. | **Medium-high** to build to G4; **medium** that it passes G5 |

**Recommendation: GO to the next gates (P3 audit, P1b, design B, P4 shadow). No decision on P5 (answers taken) before G4 passes.** The first hard stop is G3 (P3 audit, running); the second is G4 (shadow compare). Neither has a result yet.

## 1. Verdicts with evidence

### 1.1 Q1: inputs and outputs of the search

**Boundary [verified, docs/93 §1]:** the search proper is `Route_PlanLocked 0x82C6E0` (takes `+0x918`, applies pending updates, runs `RoutingJob_Execute 0x81B2A0`). Goal building, start points and result mapping run before or after it on the IC side.

**Inputs [verified unless marked]:**

| Family | Where mapped | Live evidence |
|---|---|---|
| World waypoint graph R (`world+0x54`), its record layout, cost modes | docs/91 §2-§3.1, docs/99 §1-§3, §11 (F-3, F-4, F-13 run on the exe's bytes under `tools/emu`) | docs/108 §7 F-2: in-memory R checksums equal the `.world` decoder on BP and IP; only the blocked bit (bit 7) changes in play; type bits are rewritten once by the load's G build (docs/112 §1) |
| Water/cell grid G, high-cost maps, `blockedNodeMap`, passability maps | docs/100 §1-§3, §12 (emulator) | docs/108 §7 L1/L3/L10: G built once at load on the sim thread (688 / 505 ms), no rebuild in play, sea height fixed |
| Lot table, lot graphs, per-level quadtrees, footprints, portals, lock keys | docs/91 §2, docs/92, docs/98 (in-room A\* spec), docs/101 §2.3, §6 | docs/94 §11.1 (P1 counters): writer rates per leaf, sources per write |
| Footprint grid `P+0xDC` | docs/107 §10, docs/94 §8.2 | P1: grid add 5.8 / 13 per s; grid remove one per remove-all |
| Terrain blend layer 0 (`0xC6BAB0` routability) | docs/107 §11, docs/94 §9.4 | decoded offline for BP, IP, SV (docs/108 §7); live call shape pending (I-114-7) |
| Tuning | docs/99 §2.1 | docs/108 §7 F-1: the compiled defaults of `0x673C70`; Sims3.ini does not replace them [verified live] |
| Door permission (World event 59, per Sim, managed) | docs/92 §3-§5, docs/103, docs/105, docs/115 | docs/108 §7: 4.30 / 8.78 event-59 calls per plan, answers 1 and 2 (BP), 3 also seen (IP) |
| Route parameters (options object, AGS word, ignore/forbidden/preferred lists, destinations) | docs/92 §6, docs/107 §1, docs/109 §3, docs/112 §4.1 | docs/108 §7 U6/F-11: option bits as mapped; world A\* context bits 1/2/4/8 never set (0 of 16,325 / 3,292) |
| Room partitions, floor heights (non-routing reads) | docs/101 §7 | docs/108 §7 U8: 0 partition writes in play |

**Outputs [verified, docs/93 §2-§8, docs/99 §12]:** the 0x48-byte result struct (`RoutePlanResult`), the path list at `route+0xE0` with per-path status, nodes (xz, y = -100 inside, lengths `+0x20`/`+0x24`/`+0x8C`, flags `+0x2C`), blocker records, and the `O+0x58` id list (an output, docs/107 §9). Status codes produced: {1, 2, 3, 4, 10, 16, 18} (docs/101 §4.2, static store scan); the live histogram is pending (I-112-13, value probe 0.24.1). The contract a caller can notice is the status, chosen start and goal, and the subpath signature (docs/93 §8).

**Side effects and globals [verified static, docs/101 §2]:** 26 items, 59 `.data` addresses; only the A\* stamp `0x11580C4` and the clip scratch `0x1158580` are per-search scratch shared with the sim's planner, plus the routing-world root `0x11D9128`. A raw 4-byte scan of the whole image finds no other reference to those three addresses (I-94-60, docs/94 §12.2.2). Required side effects: pending-update apply and the event-59 callback (docs/93 §5).

**Indirect calls and managed exits:**

- Static: 1,819 indirect sites mapped (docs/102); no managed exit except the two script-host slots in `World_FireEvent` (`0x78F2FC`, `0x78F363`) [verified static].
- Live pass 1 (docs/106 §1, §3) [verified run files]: 145 resolved sites fired with 253 pairs, **0 contradict the static targets**; 82 truly new pairs at 60 partly resolved sites, all explained by five static mistakes (footprint interface subobject at `+4`, wrong family assignments, a heuristic object), none managed, none a new writer.
- Live pass-2 repro jobs (build, upstairs, door; `probe-out/queue/snap-probe2-2026-10-18-*`, joined with `tools/indirect-live-vs-static.ts`): 1,085 sites / 1,646 pairs; 319 match, 316 resolves, 282 family, 89 new, 635 no-row; **0 contradictions** [verified by the join lane; this doc did not re-run the join].
- Live pass-2 **main job** joined (same tool): 1,059 sites / 1,543 pairs; 313 match, 281 resolves, 279 family, 85 new, 580 no-row; **0 contradictions** [verified by the join lane]. The no-row pairs are mostly at pass-2 sites the docs/102 CSV does not carry, many in the Mono host closures [inferred from docs/109 §5.2]. The 85 new pairs still need the docs/106 §4 classification (gap register, group B).

**What keeps Q1 below "high" for completeness:**

1. The **change signals** are complete only on paper. P1 found 1.7% (BP) / 0.7% (IP) of sim writer rows unattributed; the callers are mapped statically (docs/94 §11.6: platform manager, user-tool drop, tree init, lazy terrain footprints, reader flushes, design D drain) and the P1b frames that would prove it are built (0.27.0) but the count run has not been read yet (I-94-54).
2. The **world-level** signals (R bit 7, G, grid, `blockedNodeMap`, blend, high-cost tiles) were audited live by P3 (I-94-38): every world input has 0 mismatches except `tune` (580 BP / 483 IP), fix in progress (§3).
3. The **live write set** inside `Route_PlanLocked` (register-computed addresses) is checked only by U1 (I-113-2, watch-stalk, queued).

### 1.2 Q2: identical answers under option G

**Why identity is reachable [verified for the mechanism]:**

- The worker calls the game's own `Route_PlanLocked` with `ecx` = the clone's routing world (docs/94 §12.4.2). Every heap structure the search writes hangs off that root (docs/101 §2.3), so a clone in game layout makes them private.
- The shared scratch is five instruction sites (stamp `0x61E360`, `0x61E030`, dead `0x61CC73`; scratch `0x66AC37`; root getter `0x836200`), bytes checked on Steam 1.67, flags dead at the patched instructions (I-94-60, I-94-61) [verified static].
- The only managed call inside `Route_PlanLocked` is `World_FirePortalLockedQuery 0x791C00` from `0x64F4D3`; in shadow (`Mode=1`) its answers are replayed from the live run (docs/94 §12.5; row I-94-68 open live).
- Inputs that matter for ties are known: goal ties exist live (0 in 21,063 BP plans, 2 in 8,257 IP plans, docs/108 §7 F-7); the in-room open list order is specified exactly (docs/98 §8.3, offline checked in docs/98 §15); neighbour order, root-border wrap and cell tests are verified offline against the exe (docs/98 §15.1: 0 of 323,133 list entries differ from the model).
- The compare rule is exact (bit-equal y and lengths, equal status, goal, signature), with ties allowed only inside the F-7 tie set (docs/94 §12.6, §13).

**What is not shown yet:**

| Condition | State | Row |
|---|---|---|
| Clone equals live at the cut (lot side) | design B (ordered leaf replay) designed, not built; K1 with randomised clone addresses not written | I-94-52, I-94-53, I-94-57 |
| Clone equals live at the cut (world side) | built in 0.26.0, offline K1/K2/K5 and steerro-test SNAP pass (0 mismatches over 714 and 718 cuts) [verified offline]; live audit running | I-94-38, I-94-39, I-94-40 |
| No other global written live | static census verified; live U1 queued | I-113-2, I-101-1, I-94-10 |
| Insertion order kept in the clone | design property (docs/94 §12.8 item 2); replay of the game's own apply leaves keeps it by construction [inferred] | I-94-53 |
| Node stamps behave across searches | assumed persistent; offline check planned | I-94-65 |
| Non-routing live reads without the lock are safe | designed (docs/94 §17.4 D1-D6): seven changing reads get the clone-window guard (`SnLive()` plus the `g_snNrIn` handshake at 8 sim-side sites), M5 class for stale answers; not built, shadow run decides | I-94-69, I-94-90 to I-94-98 |
| Door answers in `Mode=2` | decided (docs/94 §19.1): route (b), the host-call proxy keeps the sim round trip for door-asking plans; the native evaluator (a) is deferred, only needed if G5 demands it | I-105-7, I-105-12 (now "evaluator only") |
| Paths built on the clone hold no pointer into it | **closed statically** (docs/94 §17.5: blocker records are 40-byte values, nodes and subpath records hold scalars, sibling links stay in the private list) [verified, capstone on 1.67]; K5 stays as the closing test | I-94-66 |

Confidence is **medium**: there is no known reason G would differ, but nothing has compared a single answer yet.

### 1.3 Q3: can it be built

- **P1** built and run (ts3native 0.25.0, counters v46, docs/94 §10) [verified run files, docs/94 §11.1].
- **P1b** built (0.27.0, counters v48, docs/94 §15): six attribution frames, design B record rates, rebase copy timing; the count run (G1') is next.
- **P3 world side** built (0.26.0, counters v47, docs/94 §14, ~3 h of session time) with selftest `TestSnapImages`, steerro-test SNAP and `hook-sites --check` passing [verified offline]; live audit ran, see §3 (two fixes in progress). P3-B (design B lot side) is building.
- **P4 G redirect** designed to the byte level (docs/94 §12), shadow record format fixed (docs/94 §13), non-routing read guards added (docs/94 §17, D1-D6); P4 part A is building.
- **Door mirror** managed side built (ts3fixes `doormirror`, off, docs/105 §10.5); native channel built in 0.26.0 (docs/94 §14); `Mode=2` takes door answers through the host-call proxy (docs/94 §19.1); the native evaluator is deferred.
- **Mod guard** reduced to M2-1 to M2-3 for `Mode=2` (docs/94 §19.2); the full docs/104 guard stays with the deferred evaluator; the event-59 handler cache `invcache` designed and built separately (docs/115).

The engineering risk is not "can we write it" but the number of shared hook sites (docs/94 §12.10 #8) and the pass-through rule across seven stub modules (§12.4.3). Gain (G5) is the open question, because A10 already halves sim route time (113 to 55 ms/s BP, clean night 2026-10-17, PLAN.md) and gave none in the IP in-load A/B.

## 2. Gap register

Every docs/51 row from §24-§68 that is still open and bears on the replacement, grouped by what will close it. "P4" = blocks the shadow (P4 runs give no trustworthy answer without it); "P5" = must close before answers are taken. Rows in the same family are merged where they share a closer.

### A. P3 audit (`snap-p3.json`, `bp-snap-p3`, `ip-snap-p3`): ran; 0 mismatches except `tune` (580 / 483), IP cut cost 4.28 ms/s and a full key map (512); fixes in progress, rerun for G3

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-94-38, I-94-17, I-94-19, I-94-23 | World-level change signals complete: R only via `0x82B590`/`0x82A190` and G builds, grid only via `0x636BF0`/`0x62D9F0`, every writer on the sim or under `+0x918` | P3 | yes | yes |
| I-94-39, I-94-26, I-94-20 | High-cost dirty tiles = vertex box of `0x6733C0` arg 5 plus one 4 m cell | P3 | yes | yes |
| I-94-40 | World copies need no lock other than `+0x918` | P3 | yes | yes |
| I-94-37, I-94-5 | Cut cost (tens of µs empty; ≤ 2 ms/s BP) and memory ≤ 64 MB. **Live: IP cut cost 4.28 ms/s, over the budget; the key map filled at 512 entries (fix: cheaper cut, larger map)** | P3 | no | yes |
| (audit result) | `tune` image: 580 (BP) / 483 (IP) mismatches; every other world input 0 | P3 | yes | yes |
| I-94-41 | RouteOption bits 63 + 58 never set by the game (door channel cannot collide) | P3 | no | yes |
| I-94-6 | Terrain heights static in live mode | P3 | yes | yes |
| I-94-22, I-94-28 | Blend layer 0 changes only by reload (needs `snap-buildbuy-edit`, `snap-bulldoze`: repros not in the queue) | P3 + edit repros | no | yes |
| I-94-1 (world part) | Every write goes through the hooked leaves (S1 class) | P3 | yes | yes |

### B. Probe pass 2 main job (`snap-probe2.json`, `bp-snap-probe2`): ran, join done (0 contradictions, 85 new pairs left to classify)

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-94-12, I-94-14, I-102-3, I-102-4, I-102-5, I-102-6, I-107-25 | Indirect sites reach only mapped targets; per-search `QuadTreeCellAStar` callbacks small and known; family/lifetime sites as classified | P2 | no | yes |
| I-94-13 | No routing-closure site calls outside TS3W.exe (mods, EP DLLs, Mono code) | P2 | no | yes |
| I-94-15, I-94-16, I-109-7 | Sampler cost and arming after start-up hooks (pass 2: 1,534 sites) | P2 (tooling) | no | no |
| — (pass-2 joins) | The 89 + 85 new pairs of the repro and main-job joins: classify as docs/106 §4 (managed? writer?) | P2 | no | yes |

### C. Live job queued: watch-stalk U1 (`watch-stalk.json`, docs/113)

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-113-2, I-101-1, I-94-10 | Addresses written inside `Route_PlanLocked` = the docs/101 §2.2 items, nothing register-computed | P2 (G2) | **yes** (docs/94 §12.10 #1: run before P4 runs) | yes |
| I-113-3 | Clip scratch user `0x66AB70` runs in plans only through H13 | P2 | yes | yes |
| I-113-1 | `route+0x1F4` has no reader | P2 | no | no |

### D. Live job queued: F-4b (`f4b-inlot-route`, `f4b-street-route`, docs/99 §12.7)

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-99-33, I-99-39 | World route first segment and follow-time flatness (lengths from y = -100) | P4 (compare rule) | no (G copies whatever the game does) | no |
| I-99-37, I-99-41, I-99-42 | Follower prepends the agent position; terrain height IC shape | after search | no | no |

These matter for option R (our own search) and for the docs/93 "equivalent" metric; under G they are informational.

### E. Live job queued: live reads 2 (`live-reads2`, docs/114)

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-114-1, I-114-2, I-114-3, I-107-15, I-107-17 | `O+0x58` filled after `Route_PlanCommon`, holds start/goal footprints; `route+0x158+0x58` empty | P4 compare | no | yes (output contract) |
| I-114-4, I-107-19 | Footprint grid size formula and fill | P3 | no | no |
| I-114-5, I-107-20 | Grid writers on the sim thread only (async off; worker case needs `Mode=1`) | P3 | yes | yes |
| I-114-7, I-107-21, I-107-11, I-107-27 | `0xC6BAB0` call shape and layer meaning per world | P3 | no | no |
| I-114-8, I-107-24, I-107-22, I-107-12 | Follow slot `+0x38` caller, steering path reads (outside the search) | none (steering) | no | no |
| I-114-9, I-100-13 | Houseboat Sims plan in the lot slot frame | P4 (supported set) | no (refused as `unsupported`) | no |

### F. In-room live reads (docs/111): ran, results filled (BP + IP PASS: I-98-15 0 walkable wrap pairs, I-101-4 verified, U7 `X+0x4C` = 0; I-98-21 closed statically)

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-111-1/I-98-15, I-111-2/I-98-21, I-111-3/I-101-4, I-111-4, I-111-5 | Root-border wrap never yields in real trees; lot tree bounds; static `0x11CF02C` per world; in-room context bits; `X+0x4C` = 0 | P4 | no (G runs the same code) | no |

Under G these only confirm the docs/98 spec; they block option R, not G.

### G. Live job queued: value probe 0.24.1 (`value-probe.json`, counters v45)

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-112-13, I-108-14 | Live status histogram in {1, 2, 3, 4, 10, 16, 18} | P4 | no | yes |
| I-112-14, I-112-15, I-108-2, I-108-3, I-94-21 | R fixed after the post-G-build baseline; blocked-bit restore at lot first use | P3 | yes | yes |
| I-112-9, I-108-19, I-105-3 | Line-of-sight raises inside goal building only (goal building stays on the sim) | P5 | no | yes |
| I-112-11, I-112-4 | Polygon level builds are mostly the valid fast path; blocked 0 -> 284 is lazy first use | P3 | no | no |

Rows I-108-1 to I-108-20 are answered for 0.24.0 in docs/108 §7 except U5 (status), R writers and the blocked-bit hash; the ledger verdict column still says "open" (ledger lag, §2 J).

### H. P1b (built, 0.27.0; the daytime count run `snap-p1b.json` is the open step)

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-94-54 | Unattributed P1 hits come from the mapped families (G1' check 1) | P1b | **yes** (design B correctness) | yes |
| I-94-56 | Footprint map size per world; deep lot copy 0.25-1.5 ms (rebase cost, check 4) | P1b | yes | yes |
| I-94-50 | Transit lots get their lot legs only after the world A\* | P1b | no | yes |
| I-94-57 (records/s buckets) | Record rate per 1-s bucket (ring size, check 2) | P1b | yes | yes |
| I-94-33, I-94-34, I-94-36 | Lot argument positions; no object chain open at world event 7; START windows | P1/P1b | yes | yes |
| I-94-32, I-94-35 | IC slot swap takes effect; object-event chains rarely stopped (I-94-58 supports it for BP) | P1 | no | yes |

### I. P4 shadow (`bp-snap-shadow`, `ip-snap-shadow`) and offline K1/K3/K4

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-94-52, I-94-53, I-94-4 | Replaying the game's apply leaves in order on the clone equals live (history-dependent level trees) | P3 (design B) | **yes** | yes |
| I-94-55, I-94-1 (lot part) | W6 hits outside a writer frame are only cache fills; no write bypasses the recorded leaves | P3 audit (design B) | **yes** | yes |
| I-94-62, I-94-63, I-94-64, I-94-65, I-94-67 | Thread selector, per-worker scratch, cold statics, stamp persistence, private path list | P4 selftest/offline | **yes** | yes |
| I-94-68 | Only managed exit in `Route_PlanLocked` is `0x791C00` | P4 shadow | yes | yes |
| I-94-69 | Non-routing live reads without `+0x918` are not torn; design D1-D6 (docs/94 §17.4) in P4 part A, shadow + `snap-buildbuy-edit` decide | P4 shadow + `snap-buildbuy-edit` | yes | **yes** |
| I-94-66 | Clone-built paths hold no pointer into the working copy: **closed statically** (docs/94 §17.5); K5 offline stays as the closing test | P4 offline | no | no |
| I-93-10, I-93-3 | Equivalence metric; truncated multi-subpath plans reported as Succeeded | P4 | no (G compares exactly) | yes |
| I-92-5, I-92-8, I-101-7, I-101-8 | Event-59 answer inputs; search reads standing Sims through footprints only; doors asked twice per plan; portal-lock flag readers | P4 | no | yes |
| I-99-10, I-99-24, I-99-17, I-98-6, I-101-3, I-101-5, I-109-3 | Node fields that reach the route; y = -100; opts fields; root mirror; quadtree count; 5 patch sites; stamp reader | P4 | no (covered by the exact compare) | no |
| I-99-30 | Live subpath types follow the static table | P4 | no | no |
| I-94-9 | Event 59 asked only for start/goal lot portals | P4 | no | yes (door table scope) |

### J. Nothing scheduled

| Row(s) | Gap | Phase | P4 | P5 |
|---|---|---|---|---|
| I-105-7, I-105-12 | Native door evaluator equals `Lot.OnPortalPathPlan` | deferred (docs/94 §19: P5 uses the host-call proxy) | no | **only for the deferred native evaluator** (was "yes") |
| I-105-14, I-105-16, I-105-17, I-105-18, I-105-19, I-105-25, I-105-30, I-105-31, I-105-32, I-105-40 to I-105-43 | Door mirror order at import/load, lazy rebuild, `Patch()` header swap, `GetObjects<CommonDoor>`, unbound proxies (repro `bp-door-lock` exists, no job queued) | deferred | no | evaluator path only |
| I-104-2 to I-104-10 | Full mod guard (MVID check, handler chain walk, MonoPatcher prologue, GoHere) | deferred; P5 keeps only M2-1 to M2-3 (docs/94 §19.2), mod runs belong to G6 | no | **only for the deferred native evaluator** (was "yes") |
| I-103-3, I-103-4, I-103-6, I-103-7 | Managed dispatch facts behind the guard | P5/P6 | no | yes (release with mods) |
| I-94-110 to I-94-118 | P5 prerequisites (docs/94 §19, ledger docs/51 §74): proxy exemption, M2-1 to M2-3, mod runs | P5 / G6 | no | yes |
| I-115-3 to I-115-7 | `invcache` correctness and gain | separate fix | no | no |
| I-94-11 | With H the A10 wait growth disappears | P5 A/B | no | **yes** (the G5 question) |
| I-92-1, I-92-2, I-92-10 | Managed exits per plan; lock cache lifetime; `Route_OnRouteEvent` never entered from a plan | P4 | no | no |
| I-101-2, I-101-9, I-101-10 | One-time statics set before the first worker job; unlocked portal IC writes; partition writes sim-only | P4 | no | yes |
| I-107-3 to I-107-10, I-107-14, I-107-18, I-107-26 | End-turn list, `O+0x58` writer, MonoPatcher TypePatch, preferred portal cost, grid cell index, display level reset | P4/P6 | no | no |
| I-91-3, I-91-9, I-91-11, I-99-8 | R fixed except bit 7; lot routing size; heightmap reproduction; ini tuning (answered by docs/108 F-1) | — | no | no |
| I-106-6 | A\* free lists lock coverage | P4 offline | yes (clone frees onto the global lists) | yes |

**Ledger lag (rows a later doc already closed; the verdict column was not updated):** I-91-6 (answered in the row), I-94-8 (docs/100 §1 item 6: frozen ponds change no routing structure [verified static]), I-106-3 and I-106-4 (docs/109 §2-§3: stamp reader unreachable, bit `0x20` never set [verified static]), I-109-6 (docs/112 §1: premise wrong), I-92-7 (row says wrong), I-108-1 to I-108-20 (docs/108 §7, 0.24.0). A ledger pass should move these to their verdicts.

## 3. Live results so far

| Result | Numbers | Source |
|---|---|---|
| Probe pass 1, indirect targets | 145 resolved sites / 253 pairs: 0 contradictions; 60 sites / 82 pairs new, all static mistakes; 181 sites newly resolved; managed exits only the two `World_FireEvent` slots | docs/106 §1, §3, ledger §42 [verified run files] |
| Probe pass 2, repro jobs (build, upstairs, door) | 1,085 sites / 1,646 pairs: 319 match, 316 resolves, 282 family, 89 new, 635 no-row; **0 contradictions** | `snap-probe2-2026-10-18-*` run files, `tools/indirect-live-vs-static.ts` join [reported by the join lane; write-up into docs/106/109 pending] |
| Value probe 0.24.0 | tuning = defaults; R at load = `.world` (checksums match); only bit 7 moves (BP 0 -> 284 blocked, IP 98); G built once on the sim (688 / 505 ms); ties 0 / 21,063 and 2 / 8,257; world A\* bits 1/2/4/8 never set; origin 0,0; interest points always empty; H9 rewrites 8 of 21,063 plans; partition writes 0; event 68 never inside CanSee; event 59 4.30 / 8.78 per plan | docs/108 §7, ledger §44 [verified live]; U5 read was a probe bug (docs/112 §2) |
| Value probe follow-ups | R type-bit rewrite by the load G build; blocked bit has two writers (`0x82B590`, `0x82A190`); lazy-build counts are entries, not builds; G build thread = sim | docs/112 §1, ledger §52 [verified code + log] |
| P1 change counters (G1) | writer rows 1,598 / 1,941 per s; STARTs 38.3 / 19.1 per s; dirty lots per START p50 2 / 2-3, p95 6-10; `0x8321F0` 240 / 322 per s (73% / 84% from object event `0x0E`); W6 cache fills 433 / 571 per s; discourage ICs a third / a sixth of rows; R bit 7 and lot graph builds rare (0.3, 0.12 / 0.3, 0.18 per s); unattributed 16,336 / 7,841 (1.7% / 0.7%). **Old G1 FAIL**; G1' checks 2, 5, 6 PASS, 1 OPEN, 3 and 4 need P1b | docs/94 §10, §11.1, §11.5, ledger §63, §67 [verified run files] |
| Probe pass 2, main job | 1,059 sites / 1,543 pairs: 313 match, 281 resolves, 279 family, 85 new, 580 no-row; **0 contradictions** | `bp-snap-probe2` run file, `tools/indirect-live-vs-static.ts` join [reported by the join lane] |
| P1 verdict (G1, live) | BP ~1,600 / IP ~1,941 sim writer rows per s: per-START lot copies are ruled out, so **option B** (ordered leaf replay into a worker-owned clone, docs/94 §11.4) | docs/94 §11.1, §11.5 [verified run files] |
| P3 live audit (G3 first read) | BP/IP: all world inputs 0 mismatches except `tune` (580 BP / 483 IP); IP cut cost 4.28 ms/s (budget 2 ms/s); key map full at 512; **G3 not passed, fixes in progress** | `bp-snap-p3`, `ip-snap-p3`, docs/94 §14 [reported by the run lane; fixes not yet rerun] |
| In-room live reads | I-98-15 0 walkable wrap pairs (330 / 380 trees), I-101-4 ecx = P in 200 / 200 builds, U7 `X+0x4C` = 0; docs/111 §5 filled | docs/111 §5 [verified live] |
| Wildflower first minute (not the route search) | 12 fires, 3 slow = all 20 tries failed, 551-1,025 ms each, time in native `World_FindGoodLocation` cell tests | docs/110 §12 [verified live]; relevant only as a sim-thread world query outside `Route_PlanLocked` |

**Pending slots** (fill when the job reports; each names the doc section that receives it):

| Job | Answers | Result |
|---|---|---|
| P3 audit `bp-snap-p3`, `ip-snap-p3` (G3) | I-94-37 to I-94-41, world part of I-94-1 | first read in; rerun after the `tune`, cut-cost and key-map fixes → docs/94 §14 |
| Probe pass 2 main job `bp-snap-probe2` | I-94-12 to I-94-16 on the pass-2 sites; classify the 89 + 85 new pairs | join in (0 contradictions); classification pending → docs/106 / docs/109 §5 |
| Watch-stalk `bp-watch-stalk`, `ip-watch-stalk` (U1, U3, U10) | I-113-1 to I-113-3 | pending → docs/113 §6 |
| F-4b `f4b-inlot-route`, `f4b-street-route` | I-99-33, -37, -39, -41, -42 | pending → docs/99 §12.7 |
| Live reads 2 `bp-live-reads2`, `ip-live-reads2` | I-114-1 to I-114-9 | pending → docs/114 §6 |
| In-room reads `bp-inroom-reads`, `ip-inroom-reads` | I-111-1 to I-111-5 | done, docs/111 §5 filled |
| Value probe 0.24.1 | I-112-13 to I-112-15, U5, blocked-bit hash | pending → docs/108 §8 |
| P1b count run `snap-p1b.json` | G1' checks 1-4 | built (0.27.0), not run → docs/94 §11.5, §15 |

## 4. Build plan status (P0-P6)

Hours from docs/94 §5, §11.4, §12.9 and §14, reconciled: §11 removed the P4 materialiser (1-2 h of §12.9's 8-13 h), and the P3 world-image part is already spent.

| Phase | State | Spent | Left (hours) | Gate | Unlocks |
|---|---|---|---|---|---|
| P0 static maps | done (docs/91-115) | — | 0 | read set names every hooked structure: **pass** | P1 |
| P1 change counters | built (0.25.0), run BP + IP | ~1.5-2.5 (estimate, not timed) | 0 | old G1: **FAIL** (rates rule out per-START lot copies) → design B; G1' (§11.5) partly PASS | design B choice |
| P1b attribution and sizing | built (0.27.0, counters v48, docs/94 §15), count run not yet read | ~1-1.5 (estimate) | 0 + one daytime run | G1' all six checks | P3 lot side |
| P2 read-set / indirect targets | pass 1 done; pass-2 repro jobs and main job joined (0 contradictions); U1 queued | (study) | ~1 + runs | **G2:** executed ⊆ closure + listed gaps; write set known; G chosen (static: docs/101 §3, docs/94 §12) | P4 runs (U1 first) |
| P3 snapshot | world images + audit built (0.26.0); live audit read: `tune` 580 / 483 mismatches, IP cut 4.28 ms/s, key map full 512, fixes in progress; lot side (design B: epoch clone, recorder ring, worker apply, rebase, clone audit) = P3-B, building | ~3 | ~4-6 (includes the fixes and the G3 rerun) | **G3:** 0 audit mismatches on BP/IP/SV, travel and Edit Town incl. R, grid and G tiles; cut ≤ 2 ms/s; ≤ 64 MB; 0 crashes | P4 |
| P4 search shadow (G) | designed (§12), record format (§13), non-routing reads D1-D6 (§17, +2-3 h); part A building | (design) | **~10-16** + two 10-min shadow jobs | **G4:** ≥ 10k compares per world, M3 = 0, M2 = 0, ties ≤ live F-7 rate, M4 < 5%, 0 faults/managed/events/live-lock, worker time ≤ game plan time, K3 + K4 pass, U1 verified | P5 |
| P5 answers taken (`Mode=2`, `ReplanFromPosition` first) | not started; prerequisites designed (docs/94 §19) | 0 | **~3.5-5 + 1 clean night**: base ~2-3, door path (b) host-call proxy ~1-1.5 (stub branch, exemption, counters, selftest), guard M2-1 to M2-3 ~0.5; docs/88 design G needed first (docs/94 §17.4 D6). The native evaluator (a) is deferred: ~11-16 h + 2-4 live jobs, only if G5 needs it | **G5:** keyed sim waits not above off, it/s not down > ~2% (BP and IP), 0 crashes, 0 new sim waits, 0 audit mismatches | P6 |
| P6 widen and release | not started | 0 | ~2-3 + 1-2 nights | **G6:** release checklist with the snapshot on | release (opt-in, off by default) |

**Total left for G: ~20-31 h hands-on** (P2 ~1, P3 ~4-6, P4 ~10-16, P5 ~3.5-5, P6 ~2-3; plus ~11-16 h for the native door evaluator only if the proxy is not good enough) **and 2-3 clean nights** [inferred, from the per-phase estimates above; was ~17-26 h before docs/94 §17 added 2-3 h to P4 and the P3 fixes]. Option R (our own search) would add ~6-10 h and is not recommended while G's static case holds.

Cheap stop points in order: G1' (P1b built, one daytime run), G3 (after the P3 fixes and a rerun), K1 for design B (inside P3, ~1 h in), G4 (after ~10-16 h of P4).

## 5. Risks, ranked

| # | Risk | Effect if it hits | Mitigation / check | Rows |
|---|---|---|---|---|
| 1 | **Gain too small (G5).** A10 already moves the plan off the sim; the snapshot adds a recorder (~0.15-0.6 ms/s) and a cut on the sim and only removes the `+0x918` contention. IP showed no gain in the in-load A/B. | the whole build stays off after ~20 h | measure keyed waits per site (`wait-ab.ts`) early: a P4 shadow run already shows worker time and recorder cost before P5 | I-94-11, I-94-57 |
| 2 | **Lot-side sync misses a write** (in-place footprint scalar writes, portal fields without an IC slot, unattributed callers) | S1 audit mismatches; stale clone = wrong answers | P1b frames, design B clone-vs-live hash audit, K1 with random addresses | I-94-54, I-94-55, I-94-1 |
| 3 | **Unredirected global** (register-computed write the static census missed) | silent race between sim and worker, shows as M2/M3 noise | U1 before any P4 run; K4 guard page | I-113-2, I-101-1 |
| 4 | **Torn non-routing reads** (world manager lot list, `Lot+0x290`, `Lot+0x298`, physics, terrain) read with no lock | rare wrong answer or fault during build/buy or lot load | epoch check; `snap-buildbuy-edit` in the shadow; refuse during lot events | I-94-69 |
| 5 | **Replay non-determinism / order** (pointer-keyed sets, history-dependent level trees) | M1 / M1-tie at a low rate, easy to misread as ties | K1 with randomised clone addresses; tie-set rule tied to F-7 | I-94-52, I-94-53 |
| 6 | **Door answers in `Mode=2`** | proxy keeps sim round trips (limits gain); evaluator may differ from script | start with the proxy; evaluator only if G5 needs it, shadowed against script | I-105-7, I-105-12 |
| 7 | **Mods** (GoHere handler, MonoPatcher detours, replaced EA assemblies) | event-59 answers differ, or our hooks collide | docs/104 guard (not built) falls back to the sync path; `hook-sites --check` | I-104-*, I-103-6, I-107-6 |
| 8 | **Hook sharing** (T1 in `[RouteGate]` site 8, door replay in `[ProbeValues]` `0x64F4D3`, pass-through in seven modules) | crash or skewed counters | selftests per shared stub; docs/68 rows in the same commit | docs/94 §12.10 #8 |
| 9 | **Rare paths unseen live** (sailing houseboat, option `0x200000`, frozen-pond planning, build levels, travel) | wrong answer in a corner case | supported-set refusal (M4 `unsupported`) until each is seen in shadow | I-114-9, I-100-13, I-99-30 |
| 10 | **Memory** (clone 10-40 MB + 4 MB ring + world images 8-10 MB) | address-space pressure in a 32-bit process | 64 MB cap, refuse above it; docs/66 budget | I-94-5, I-94-56 |

## 6. Next steps (in order)

1. Fix the P3 audit findings (`tune` mismatches, IP cut cost, key map 512), rerun `bp-snap-p3`/`ip-snap-p3` for G3; fill §3's slot and docs/94 §14.
2. Run the remaining queued live jobs (watch-stalk, F-4b, live reads 2, value probe 0.24.1); U1 is the one P4 depends on. Pass 2, in-room reads and P1 are done.
3. Run the P1b count job (`snap-p1b.json`, G1').
4. Finish design B (P3-B) on top of the 0.26.0 world images; K1 with random addresses before any live run.
5. Build P4 (part A building, then D1-D6); two 10-min shadow jobs; apply G4.
6. Only then P5: door path (b) host-call proxy plus guard M2-1 to M2-3 (docs/94 §19); the native evaluator stays deferred.
7. Ledger pass for the rows in §2 J "ledger lag".
