# 329. Non-Sim sim-thread split: who owns the other 65%, and what a far-lot model could take (2026-11-22)

docs/160 §"Results m1122" left **652 / 644 / 652 ms/s (BP / IP / SV)** of the sim thread as "non-Sim + unattributed": everything
outside the four docs/322 band sites (Sim loco, Sim pose, the Sim's own task, AutonomyManager by actor). The far-NPC rows are
208-258 ms/s and are the far-Sim model's (docs/324). This doc splits the rest per owner, per distance band and per far-lot
class, so a deterministic far-lot model (Minecraft-style catch-up on approach or lot load) can be scoped by measured ms/s.

Branch `feature/nonsim-split-1122` (off master e555c9a9c = m1122). ts3native **0.36.299-nsplit1**, ts3fixes nonsim-split-1122.
Ledger §582. Tags: [verified] = our source, decompiled code or disassembly; [measured] = a run; [inferred] = to confirm (docs/51 §582).

**Status: built + selftests, queue written and dry-run, NOT RUN** (the game chains inst-probe -> unbounded-caps -> overflow-fixes
hold the machine; this queue runs after them, §5). §3 has **provisional** numbers from the m1122 run (managed-sample shares, no
bands); §3 is replaced by the measured table once `nonsim-split-1122` has run.

## 1. What was built

`[Diag] NonSimSplit` (ts3native.ini, **default 0**; read at game start; needs `[Diag] TaskSeam=1`, bands from `[UnseenProbe]
Enabled=1 Bands=...`). File `native/ts3native/nonsim.cpp`, hooks in `taskseam.cpp` (after each run, outside its timed span).
Measurement only: every run calls EA exactly as before; the code reads ids, positions and fields and adds sums.

- **Owner per task run**, resolved once per TaskSeam node slot (again when the slot gets a new task) [verified, our source]:
  the ScriptProxy target's class (objects, lots, managers); a target holding a Sim in `mSim` or `mActor` (e.g. `SimUpdate.mSim`
  [verified, decompiled field name]) = kind **simdrv**, put in **that Sim's band**; the delegate's method for
  `OneShotFunctionTask` / `FunctionTask` / our `LoopTask` (`mFunction`); the invoked object's class for OneShot / ScriptTick
  invokes; else the task object's class. Kinds: object, lot, simdrv, sim, autonomy (these two are already the docs/322 rows),
  delegate, task, invoke. Up to 2048 owner rows (3/4 fill), overflow in one row, counted.
- **Band per node**, refreshed every 10 s (simdrv every 1 s): docs/322 `UbRow` (nearest of camera target / position and
  household Sims) on the object's own position; a **lot** uses its centre from the lot table (below); rows: bands 0..n, hh,
  none (no position), glob (delegates and managers: no position by design; the world lot).
- **Household exemption (in code, `nonsim.cpp` header):** a run is household (row hh) when its object is a household actor
  (fresh held table), is a household lot or lies inside one (lot table flag 1, circle of the half diagonal), or the held table
  is stale (unknown scope = household). The report always puts hh rows in class (a): household lots and household-owned objects
  stay live; no model may take them.
- **Lot table** (ts3fixes `UnseenViewers.cs` `PushLots`, viewer channel codes 29-37, docs/registry.md): every lot's ObjectId,
  centre (`Lot.GetCenterPosition`), half diagonal (`GetClosestCornerToPoint` from the centre, squared distance, so sqrt
  [verified, decompiled]), flags (1 active household's home lot, 2 world lot). At load and every 200 viewer pushes (~1000 ticks).
  Heap-grown table, no cap tied to the lot count. Sent only when ts3native answers code 29 (split on); refused = no more sends.
- **Sim work outside the Sim's own task:** simdrv rows (by the Sim's band), plus the docs/322 footprint and plan sites of Sims
  that ran inside a non-Sim run (`nonsim outside footprint|plans`, per band; part of that run's owner row, shown apart).
- **Self cost:** every 64th `NsRun` timed (QPC pair), printed as `self N ns per run` in the dump line.
- **Output:** a dump in ts3native.log every 60 s on TaskSeam's writer thread (`nonsim split:` head, two `nonsim outside` lines,
  top 60 `nonsim class` lines, one rest line; rows in us). Report `node tools/harness/nonsim-split-report.ts [<tag> ...]`
  (`--provisional` without a dump, `--self-check`), §2.

**4x / streamed worlds:** bands are metres from the viewers (ini edges), the lot table grows with the lot count, owner rows are
by class (not by object), per-run work is one cache check; a locate is one id lookup + transform read per node every 10 s.

## 2. How the report splits the thread (ms per wall second, sums to 1000)

| Row | Source | Tag |
|---|---|---|
| Sim rows (household, NPC near < 150 m, NPC far >= 150 m, no position) | docs/322 sites loco + pose + Sim task + autonomy | measured |
| owner rows by band | NonSimSplit rows of kind object / lot / simdrv / delegate / task / invoke | measured |
| lot sub-owners | a lot row split by the managed samples under `Lot.Simulate` (reactions, alarms by callback, detail priority, rest) | split inferred (I-582-5) |
| scheduler outside task runs | the four scheduler stages minus every seam run | measured remainder |
| non-Sim anim + locomotion + publish | `animSacs + animPose + locomotion + publish` minus the Sim loco / pose sites | measured |
| GC step + finalizers, svcUpdate, preLoco, pump | stutter-profile timers (docs/28 §0.3) | measured |
| other | 1000 minus all of the above | remainder |

Classes: **(a)** live (visible, global, household); **(b)** per-lot / per-object state a far-lot model can compute lazily on
approach or lot load (deterministic from elapsed time, keyed by lot, sidecar only if needed, nothing in the .sims3); **(c)**
throttle; **(d)** engine. Rules (`nonsim-split-report.ts` `GLOBAL_C`, `LOT_PARTS`): near and household rows of (b) owners count
as (a); far object / invoke / lot-state rows are (b); simdrv far rows are (b) but belong to the far-Sim model (docs/324), listed
apart; UI, camera, seasons, clock and situations are (a); services, population, role managers, our own loops are (c); every
engine row is (d).

## 3. Provisional split from the m1122 run (no bands) [measured buckets x sample shares, inferred split]

`TS3_REPO=<main checkout> node tools/harness/nonsim-split-report.ts --provisional sim-budget-m1122-2026-11-22-{bp,ip,sv}-sim-budget`.
Script owners = the scheduler stages (664 / 694 / 690 ms/s) x the share of managed samples under each root (~570-600 non-empty
samples per world, 5 Hz, minutes 1-4: one sample = ~1.1 ms/s, so rows under ~10 ms/s are rough).

| Owner (ms/s) | BP | IP | SV | class |
|---|---:|---:|---:|---|
| `SimUpdate` (motives, mood, environment score, `AutonomyUpdateHook.Update` 47 / 32 / 52 of it) | 99.0 | 102.1 | 124.6 | b, Sim-driven: far part = far-Sim model |
| Lot: reaction broadcaster pulses | 31.4 | 34.4 | 28.5 | b far / a near |
| Lot: zombies, door privacy, rest of `Lot.Simulate` | 21.0 | 19.5 | 19.0 | b far / a near |
| Lot: alarms, object state (spawners, plants, wildflowers) | < 6 (below the report's top 25) | 3.4 | 2.4 | b far / a near |
| Lot: alarms, other callbacks (pets, phone, meta autonomy, ours) | 16.3 | 20.6 | 32.0 | c |
| Lot: detail priority (lot LOD) | 14.0 | 26.4 | 17.8 | c |
| our ts3fixes loops (`LoopTask`: `DeadRefSweepRun` 14 / 24 / 29, viewer push 7 / 7 / 15, pet / decay / lot cleanup passes) | 26.8 | 37.8 | 68.8 | c (ours) |
| `World.OnObjectLotUpdate` (event handlers) | 19.8 | 17.2 | 13.1 | c |
| `SimBuilderTask` (outfits on age-up) | 19.8 | 14.9 | 11.9 | c |
| services, traffic, role manager, alarm one-shots, function tasks, events (sum of the report's smaller rows, rounded) | ~45 | ~35 | ~60 | c |
| UI, camera, tooltips, seasons | ~35 | ~45 | ~33 | a |
| script roots under 3 samples | 34.9 | 33.3 | 42.7 | c |
| non-Sim anim + locomotion + publish | 75.7 | 62.2 | 44.5 | d |
| pre-locomotion step `0x7FD520` | 35.9 | 35.8 | 37.2 | d |
| services `0x59ED70` (UTFWin visuals, audio, camera) | 30.4 | 38.1 | 30.2 | d |
| GC step + finalizers | 7.6 | 7.6 | 8.7 | d |
| pump | 1.9 | 0.9 | 1.7 | d |
| other (untimed remainder) | 102.3 | 87.8 | 61.6 | d |

| Class (ms/s, share of the thread) | BP | IP | SV |
|---|---:|---:|---:|
| (a) live (incl. household + near-NPC Sim rows 102 / 98 / 140) | 138.2 (13.8%) | 144.0 (14.4%) | 173.6 (17.4%) |
| (b) lazy catch-up (incl. all of `SimUpdate`) | 152.6 (15.3%) | 159.4 (15.9%) | 174.5 (17.4%) |
| (c) throttle | 209.7 (21.0%) | 206.4 (20.6%) | 259.9 (26.0%) |
| (d) engine | 253.9 (25.4%) | 232.5 (23.3%) | 184.0 (18.4%) |
| far NPC Sim rows (far-Sim model, docs/324) | 245.7 (24.6%) | 257.6 (25.8%) | 208.1 (20.8%) |

Readings [inferred until the run]:
- **Per-lot state a far-lot model could take (class b without SimUpdate): ~52 / 57 / 50 ms/s at most** (all bands; the run
  gives the >= 150 m part). Lot reactions and the rest of `Lot.Simulate` are the bulk; plant / spawner alarms are small in
  these profiles (a 10-minute window holds few growth ticks).
- **`SimUpdate` (99-125 ms/s) is the largest single non-Sim owner and is Sim-driven:** it runs in its own task, so docs/322
  counted it as non-Sim. Its far part is the far-Sim model's (motives / mood lerp / environment score catch-up), not the
  far-lot model's. If it follows the NPC split of docs/322 (85-89% beyond 150 m), ~70-95 ms/s of it is far NPCs [inferred].
- **Our own ts3fixes loops are 27-69 ms/s**, led by `DeadRefSweepRun` (14-29) and the viewer push (7-15, mostly `PushHeld`
  walking `LotManager.Actors`). Class (c), owned by us: a cheap target independent of any model.
- Engine (d) 184-254 ms/s cannot be modelled; the non-Sim anim / locomotion part (45-76) is objects, vehicles and pets rigs.

## 4. Blind spots

1. Window: the dump and the ub counters span the whole profile (first 60 s included); the csv rows drop the first 60 s.
2. An owner row's time includes everything its run calls (ICs, route plans, forced GC). A Lot alarm that runs a Sim's logic
   (e.g. `Sim.RunIdleLogic`) stays on the lot row; only `mSim` / `mActor` holders are moved to a Sim (I-582-2).
3. Lot sub-owners come from managed samples, applied with one mix to every band (I-582-5).
4. Object band = the object's own position, not its lot's centre (error up to half a lot diagonal, I-582-4). Household lot test
   is a circle around the lot centre (counts a few metres around the lot as household: errs toward live).
5. Household-owned objects off the household lot (a parked car, an inventory item with a task) are only household when the
   object is a household actor; otherwise by position. The held table covers Sims, pets and horses.
6. Delegates and managers have no position (row glob); a delegate that acts on one far lot stays global.
7. Code outside script tasks (inline event listeners, the native UI services) stays in the engine rows.
8. Samplers (5 Hz, minutes 1-8) suspend the thread inside whichever run is active (docs/160 blind spot 2).
9. `-disablestoryprogression` is on in these queues (as sim-budget-m1122): story progression is absent from every table.

## 5. Queues (written, dry-run OK, NOT RUN)

`tools/harness/queues/nonsim-split-1122.json`, Bin state `apex` (Apex latest + RTX Remix bridge, snapshot -> state -> restore),
asi / ini / ts3fixes `game-copy/*.nsplit1` (builds.json `*.nonsim-split-1122`, asi sha256 c66bc9a06fc9), agent m1122. Runs
`queue.ts` from the lane worktree (its builds.json names the builds; outputs in the worktree's `probe-out`).

| Job | What | Pass |
|---|---|---|
| `bp-nonsim-split-smoke` | BP 3 min, full arm, stops the queue on fail | version `0.36.299-nsplit1`, HitchAttr / bands edges / task seam / anim split / nonsim OK lines (bands), a dump with runs, owners, lots with a household lot and simdrv nodes, Apex + bridge lines, 0 script errors, ub counters moved |
| `bp-` / `ip-` / `sv-nonsim-split` | 10 min seeded natural play (seed 12345), release defaults + `[HitchAttr]` + `[UnseenProbe] Bands=50,150,400,1000` + `[AnimPhase] Split` + `[Diag] TaskSeam` + `[Diag] NonSimSplit` + both samplers | same reads; attribution shares, not timing |
| `bp-nonsim-split-light` | tool cost: BP 10 min, bands + TaskSeam + NonSimSplit, no samplers, no anim split | version + OK + dump lines, 0 script errors; pair with sim-budget-m1122 `bp-sim-budget-light` (HitchAttr only, same save / seed); dump `self N ns per run` and the task seam summary give the per-run cost. One pair: **needs quiet machine** for a timing number |

Household untouched: read-only by construction (no switch changes a Sim, lot or save; seed 12345 as m1122; save guard hashes).
Order (chains): inst-probe -> unbounded-caps -> overflow-fixes -> **this** -> sp-instantiate-guard. Waiter
`probe-out/nsplit-wait-1122.sh` (no `chain-` prefix, outside `probe-out/queue`, so track.ts does not list it and the caps
chain's "no other chain" wait is not blocked) starts `probe-out/queue/chain-nonsim-split-1122.sh` once no chain is listed and
`chain-overflow-fixes-1122.log` has CHAIN END or CHAIN STOP. Est ~80 min. Read: `node tools/harness/nonsim-split-report.ts`
(from the worktree).

## 6. Next

After the run: replace §3 with the measured per-world owner x band x class table and the far-lot removable ms/s (class b,
>= 150 m, household excluded); then scope the far-lot model on the top (b) owners, and hand `DeadRefSweepRun` / viewer push
cost (ours, class c) to the ts3fixes owner as a cheap win.
