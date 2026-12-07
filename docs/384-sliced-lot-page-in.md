# 384. Sliced lot page-in: freeze, ETA-paced budget, predictive ring (2026-12-07, design only)

Rodney 12-07: big lots take too long to page in during one tick. The page-in must be spread over several ticks, with the lot frozen
until it is whole. A household Sim travelling to a clouded lot gives a time window: pace the work from the ETA. Lots near household
Sims page in ahead of need. If a household Sim arrives early, the lot may load while the Sim waits at the edge, never a one-tick
flush. Rodney first asked for 2-3 s, then raised the edge-wait cap to 5 s. The §5 numbers were worked for 3 s; M0 confirms the
per-frame budget for 5 s.

Inputs: docs/370 §112-§115 (sliced re-cloud drop, `bugfix/recloud-sliced-1207`), Atlas docs/023 (page-in steps, slicing levels
L0/L1/L1b/L2, half-loaded lot rules, build A), docs/381 (cloud cap), docs/373 (progressive routing, `feature/progressive-routing-1204`).
Tags: [verified] = read in code, log or decompiled scripts; [inferred] = not proven.

## 0. Verdict

- **Most of the page-in can be sliced, but two pieces stay whole without native work.**
  - The native create (EA `0xC70320`, Atlas 023 steps 1-7) is one call: 55-245 ms on a dense lot [inferred].
  - Inside it, EA's managed read of the lot's script stream is one call: 20-150 ms dense [verified structure, Atlas 023 §3.2].
  - Everything managed after the create (script init, our checks, EA's post-load step) can be sliced in ts3fixes.
- So max tick under 16 ms needs:
  - native L1: our own create loop, a port of Atlas build A;
  - L1b: spreading the binds;
  - later, a cursor reader for the stream.
- Managed-only slicing (stage P1) already removes the long tail after the create. Its max tick is the create call. M0 measures it
  first (§7).
- **Freeze:**
  - The native clouding row stays, with a new state Loading. `HpClouded` answers yes, so the spawn gate stays shut and NPCs route
    around the lot.
  - Objects get the native hidden flags Model and Footprint (`World.ObjectSetHiddenFlags`) [verified decompiled].
  - `VnQueue.InsertHook` / `VnInst.RunHook` refuse NPC interactions. Household Sims wait.
  - One activation tick at the end.
- **ETA:** the page-in starts at queue time (`VnQueue.InsertHook` / `VnDest`) and at the route plan (a `DoRoute` pre-hook). ETA comes
  from `Route.GetEstimatedTravelTime` [verified API]. Lots in flight are ordered earliest deadline first, at 2-10 ms per frame.
- **Early arrival:** Rodney decided 12-07: **accept the delay** (option B, §5). The Sim waits at the edge, capped at 5 s, with the game running, at about 35 ms per frame. The clock hold was the recommendation; Rodney chose the delay over
  "accept the delay" (§5).
- **Preload ring:** 60 m in, 120 m out, 120 s dwell, at most 8 lots or 64 MB, stopped when memory is tight. The ring is shared with
  the near rule of re-cloud on demand.

## 1. The page-in steps today

Path: `CbPageIn` -> `CloudedIc.PageIn` -> native `ClLayerRun` (clouded.cpp:945) -> lot vtable `+0x24` = EA `0xC70320`. Then script
init on the next simulate pass. Then the `CbRunChecks` passes and `CbFinish`. One lot starts per frame (`CbStep`) [verified source].

| # | Step | Sliceable? | Native work? | Must wait for the whole lot? |
|---|---|---|---|---|
| 1 | Page file open, read, CRC (`ClLayerRun`) | Yes, on a worker read-ahead | Small | No [inferred] |
| 2 | Script stream begin + managed read (`BeginLoadObjects`, `PersistReader.Load`) | **No**: one call, references pull their targets in recursively | Cursor reader (Atlas 023 §9.9) | n/a [verified] |
| 3 | Native create per object (`0x939B60`) | Only with L1 (own create loop, N per frame) | **Yes**: port build A A1 | No [verified structure] |
| 4 | Bind (`0xD7EC50`) + `EndLoadObjects` / `IPersistPostLoad` | Bind: yes (L1b). Post-loads of one stream: no | Yes (L1b) | Post-loads once, after all binds [verified] |
| 5 | Lot cell lists (`+0x30`) | Yes, with L1 | Part of L1 | No [verified] |
| 6 | Script init (`OnLoad` / `OnStartup` / components, portals) | Only with L1b (N proxies per tick); one `OnStartup` stays whole | Yes (L1b). Not a detour on `0xD80BC0` (S3PP and HostMapIterFix own it) | Keep EA order: all binds, then all post-loads, then all inits [verified] |
| 7 | Our check passes (replays, `CbWbdNote` / `CbWbdSweep`, arch twins) | Yes: add a time budget per pass | No | The sweep: yes [verified] |
| 8 | EA `LotManager.PostLoadLot` (`PostWorldLoad` + `EnsureLotObjects`); ours: slots, cached values, metrics, caches, venue, inventories | No | No | **Yes**: activation tick [verified] |
| 9 | Census check against the mark (`CbStateMk`) | Walk N objects per frame | No | Compare at the end [verified] |
| 10 | Catch-up: lot alarms, `ObjectSpawner.TriggerSpawn`, `SgPagedIn` | No (small) | No | **Yes**: spawners must see the whole lot [verified §54, §106] |
| 11 | `MtSweep`, `RhTick`, ImposterVeto off | n/a | No | **Yes**: end only [verified] |
| 12 | Routing footprints (`0x946E90` -> `0x833680`, also from `IC_World_ObjectSetHiddenFlags` via `0x947590`), lot routing rebuild `0x835110` | Flushes are per object; the rebuild is whole | Not needed: footprints off while Loading | End [verified Atlas 023 §9.8.3] |
| 13 | Scene add / models (EA lot streaming, S3SS / Apex) | Not part of page-in | No | The lot stays on its imposter until activation [verified] |

**Cost today:**
- `CloudedCore.kMsPerObject = 0.85`, so 726 objects is about 620 ms [inferred constant].
- Atlas 023: 95-455 ms of sim-thread time for native + script, dense [inferred].
- Steps 7-11: not measured.
- The 1.95 s drop and the 1.1-1.8 s steps before it are for the **out** direction, not the page-in.

M0 (§7) replaces all of these.

## 2. The freeze

States: `Clouded -> Loading(step k) -> Activating (one tick) -> Loaded`. One lot is in flight at a time; EA's `LoadSaveManager`
statics allow one stream.

1. **Row.** Native keeps the row through the page-in, with a new state Loading.
   - `HpClouded` gets `|| CbLoading(id)` (as `RcSlicing` in §114). So the spawn gate blocks spawns into the lot, and NPC
     route-around applies.
   - Native work: the row state plus `CloudedIc.Loading(lo, hi)`, behind the `CbLive()` guard (§113, selftest
     `cloudednativeguard`).
2. **Hidden, no footprint.**
   - Each object gets `World.ObjectSetHiddenFlags(id, Model | Footprint)` (`Model = 1`, `Footprint = 2`) [verified decompiled]:
     in the create loop with L1, or right after `PageIn` returns with L0.
   - Native call only. `GameObject.SetHiddenFlags` also writes the saved `mHiddenFlags` field (GameObject.cs:2843) [verified].
   - Activation restores each script object from its own script flags (including flags its `OnStartup` set). Native-only
     objects get back the value read with `ObjectGetHiddenFlags` before hiding.
3. **No interaction.** `VnQueue.InsertHook` and `VnInst.RunHook` also check `CbLoading` of the target's lot.
   - NPC: the insert returns false and counter 6030 rises. Autonomy picks again next cycle.
   - Household, selected or unknown scope: vanilla insert. The lot jumps to the queue head with deadline "now". `RunHook` waits
     for Loaded per §5 (pattern `RhHhWaitBound`).
4. **Spawn gate:** stays shut through `HpClouded`. `SgPagedIn` runs in the activation tick.
5. **Activation tick:**
   - Restore the hidden flags. This flushes the footprints: about 726 calls, cost measured in M0. If it goes over 16 ms, defer the
     flush through the dirty bit [inferred].
   - Then in `CbFinish` order: drop the row, `PostLoadLot` group, census compare, catch-up and `SgPagedIn`, map tags, rabbit-hole
     rebind, imposter off.
   - Same order as today's `CbFinish`, so the result equals the one-call page-in by construction.

Today a lot is already half there for 1 to 61 check passes with no freeze [verified §99]. The freeze closes that too.

## 3. ETA and budget

| Source | Hook | ETA |
|---|---|---|
| Interaction queued on a lot or its object | `VnQueue.InsertHook`, `VnService.CreateHook`, `VnServiceSit.RouteHook`, `VnGig.ShowHook` -> `VnDest` -> `CbFirst` (exist) | distance / `RouteSpeed` [inferred] |
| Route planned to a point on the lot | new pre-hook on `SimRoutingComponent.DoRoute(Route)` (pattern `BuRouteHook`); lot = `LotManager.GetLotAtPoint(route end)` | `Route.GetEstimatedTravelTime(0, simId, spec)` (as Sim.cs:35282) [verified API; units inferred] |
| Following a route | `OnAboutToStartFollowingRoute`; `GetDistanceRemainingOnRoute()` every 30 frames | remaining / speed [verified API] |
| Car / taxi / bike | `DoRouteWithFollowers`, the vehicle route | vehicle time [inferred] |

**Budget:**
- `W` = estimated remaining ms: from M0's per-step model, times 1.5 until measured.
- `T` = ETA in real ms (sim seconds through the game speed), minus 1 s.
- `F` = `T / frame_ms`.
- `b = clamp(W / F, 2 ms, 10 ms)`. Preload, which has no deadline: `min(10, slack)`.

Order is earliest deadline first: household, then camera / active lot, then the ring by distance.

**Never a one-tick flush.** Save, quit and Edit Town finish across frames behind EA's own modal or loading screen (§6).

## 4. Preload ring

- **Triggers:** every 1 s (`CbScan` slot):
  - lots within 60 m of a household or selected Sim;
  - lots within 80 m of the camera target;
  - the active lot.
- **Hysteresis:** a lot leaves the ring only when:
  - it is beyond 120 m of all of these,
  - it has been Loaded for at least 120 s real, and
  - `RecloudDecide` accepts it.
  - 120 m is the same constant as re-cloud on demand's near refusal, so the two cannot fight.
- **32-bit cap:** at most 8 preloaded lots beyond the docs/381 cap, or 64 MB (estimated as objects × 60 KB) [inferred].
  - No preload while native reports memory tight (op 7 `CpTightOp`).
  - Destination page-ins are never capped.
- **Re-cloud:** never picks a lot that is Loading or within its dwell. A sliced drop is flushed (`RcSliceFlush`) when its lot enters
  the ring.

## 5. Household arrives early: edge wait

1. **Trigger:** a household Sim whose ETA to the Loading lot's boundary drops under 1 s, or `VnInst.RunHook` at interaction start.
   - **A, clock hold:** the Sim stands where it is.
   - **B, no clock stop:** needs a first leg to the boundary, a wait, then a re-plan from the edge. That path differs from vanilla.
2. **Budget:** throughput = `b / (f0 + b)`, where `f0` is the live frame (about 25 ms) or the paused frame (about 10 ms) [inferred].
   Work loaded in 3 s:

   | b | Live (B) | Paused (A) |
   |---|---|---|
   | 10 ms | 0.86 s | 1.5 s |
   | 35 ms | 1.75 s | 2.3 s |
   | 50 ms | 2.0 s | 2.5 s |

   With the 5 s cap these scale by 5/3: at 35 ms, A gives about 3.8 s and B about 2.9 s of work. 35 ms keeps about 20 fps: a dip,
   not a freeze. Pick 35 ms.
3. **Household vs vanilla:**
   - **A, clock hold (recommended):**
     - `Gameflow.SetGameSpeed(Pause, Gameplay)`, only if not already paused (the call toggles: Gameflow.cs:235) and not
       `mGameSpeedLocked`. Restore the earlier speed after.
     - Outcome identical. The player sees up to 5 s of pause, with a "Loading <lot>" notice. The player's own pause or unpause
       ends the hold.
     - Exception to pause gating: the page-in may run while *we* hold the pause.
   - **B, accept the delay (CHOSEN by Rodney 12-07):** up to 5 s real later than vanilla, with a different path. Rodney granted this as a narrow exception to the household rule; it
     needs Rodney's exception.
   - With either option: at the cap with work left, keep loading at 50 ms until done. The Sim is never moved, refused or
     stranded. Logged as `sliced-pagein: hh-ceiling lot= left-ms=`.
4. **Is the cap enough?** Estimated work is 0.6-2 s for 726 objects [inferred]. A covers it at 35 ms within 5 s. Each indivisible
   piece (L0 create, stream read) stays one long frame. M0 answers this per lot.

## 6. Save, quit, CAS, build mode, pause

| Event | Rule |
|---|---|
| Save | Finish first, across frames, behind the save modal. Hidden flags are never saved. |
| Travel, quit, Edit Town | Finish first, inside the loading screen. |
| Player pause | Changed 12-07 (Rodney, §13.2): slicing goes on at 25 ms a frame; a lot that finishes stays frozen (hidden) and is shown in the first unpaused frame. A locked pause (Build / Buy, CAS, a pausing dialog, the save menu) stays gated. |
| CAS, Buy / Build | No slicing. If the mode targets the Loading lot, finish first while the mode loads. |
| Re-cloud request on a Loading lot | Refused until Loaded plus the dwell. |

## 7. M0: measuring page-in cost (do first)

**Job** `clouded-pagein-cost-1207`. Apex baseline, no recordGif.

- **SV Central Park** (`0x7D6F001A00D62480`). Festival up, filled to 726. `recloud:`; the special-due rule pages it straight back
  in.
- **OL The Campus** (`0x37020057BB38CB80`, 725). `recloud:` then `recloud-in`.
- 3 cycles each, plus one first-visit born page-in.

**Timers:**
- Native: open / read / CRC; total of `0xC70320`; EA's script stopwatch (`ctx+0x50`) around the read and the drain.
- Managed: init frames and ms; each `CbRunChecks` pass; the `CbFinish` split; catch-up; `SgPagedIn`; `MtSweep`.
- Frames: max and count over 16 ms for the 10 frames after.
- Activation-cost proxy: 726 `ObjectSetHiddenFlags` round trips.

**Line:** `pagein-cost lot= objects= path=born|recloud open= script-read= create= drain= init-frames= init-ms= checks= finish= census= catchup= tail= frame-max= over16= total=`

**Gates:**
- Correctness unchanged (`census=equal`, round trip differs 0).
- The numbers fill §1, set `kMsPerObject` per step, and answer §5.4.
- No pass or fail on time.

### 7.1 M0 built (2026-12-07, `bugfix/pagein-cost-1207` on `bugfix/recloud-sliced-1207` 096ef38a9 (flush-settle fix 69b170f33 included), not run)

Rodney 12-07: "measure first". Only M0 is built; no slicing.

**Switches (both default off, diagnostics only, no game state changed):**
- Native `[Clouded] PageInCost=1` (clouded.cpp, needs Born=1). One line per page-in:
  `clouded: pagein-cost-native lot= world|page open-us= load-us= begin-us= drain-us= create-us= names-scene-us= ea-script= objects=`.
  Read back as `OK   clouded: page-in cost timers PageInCost=1`. ts3native `0.36.312-pc1207`. New icall `CloudedNative.PageInCost(what)`,
  `CL_IC_VERSION` 3; ts3fixes calls it only when `CloudedIc.Version() >= 3`.
- ts3fixes `kCloudedPageInCost` (`CloudedPageInCost.cs`). One `pagein-cost` line per finished page-in check, 10 frames after it.

**Timers and addresses:**
- `open`: page check (header + page read, CRC) + package open + stream context, I/O set, resource table. QPC.
- Lot vtable `+0x24` call (EA `0xC70320`) total = `load-us`.
- `script-read` and `drain`: the script context (vtable `0x1043F8C`) points at a private copy of its 9-slot vtable for this one
  load. Slots `+8` (`0x950240`) and `+0xC` (`0x94FB60`) are QPC-timed thunks; both are thiscall with 2 stack args, `ret 8`
  [verified capstone]. EA's vtable goes back in the `__finally` before the set is destroyed. EA's table is never written.
  `create` = load - script-read - drain (create loop, list reads, cell lists).
- EA's own stopwatch [verified capstone]: `0x408700` (start, `this` = ctx+0x48) is called from the begin `0x94FF00` at `0x950054`.
  `0x4F3220` (stop) is called from the drain `0x94EF80` at `0x94F12B` (`this` = ctx+0x48). The drain is reached from slot `+0xC`
  `0x94FB60` at `0x94FBB4` with `ecx` = the context. The sum is at ctx+0x50 (64-bit), the mode at ctx+0x58 (1 = `rdtsc`, else
  QPC). So `ea-script` spans begin start to drain end, the native create included: a cross-check of script-read + create + drain,
  not of the managed part alone. Mode 1 is logged as raw ticks (`tsc`).
- `names-scene`: `0xC71740` + `0xAC1130` after the load.
- Managed:
  - `init-frames` / `init-ms`: PageIn's return until `CbRunChecks` first passes `CheckReady` (no proxy of the lot waits for
    init). `init-work` = those frames' time over f0.
  - `checks`: our `CbRunChecks` time for the lot, with `checks-max` and `passes`.
  - `finish`: `CbFinish` up to the census (inventories, `EnsureLotObjects`, cached values, metrics, venue).
  - `census`: the census and its compare. On re-cloud this is `RcFinish` (reattach + census); no catch-up runs on that path.
  - `catchup`: `CiPageIn`, day replay, `CxCatchUp`, time statues, `SwPageIn`.
  - `tail`: `SgPagedIn` + the `MtSweep` of the finishing frame.
- `frame-max` / `over16`: `CbStep`'s frame time for the 10 frames from the finishing frame.
- `f0`: median of the last 30 frames with no page-in in flight.
- `total` = PageIn + checks + finish + census + catchup + tail (init excluded; see `init-work`).
- `act` / `act-n`: activation proxy. One `World.ObjectGetHiddenFlags` + `ObjectSetHiddenFlags` (same value) per object of the
  lot, after the 10 frames. Net zero. Never on a household lot, the active lot or a Sim.

**Queue** `tools/harness/queues/clouded-pagein-cost-1207.json` (NOT RUN, correctness gates only, Apex baseline, no recordGif):
- `pagein-cost-sv-1207` (repro `clouded-pagein-cost-sv`): born game, fill (Central Park born page-in), spawn-gate `seed` (since 69b170f33 on a lot that is not special due; Central Park keeps
  its festival count), then 3 x
  (`recloud:0x7D6F001A00D62480`, special-due page-in or `recloud-in`, wait for the line), round trip differs 0.
- `pagein-cost-ol-1207` (repro `clouded-pagein-cost-ol`): trip 2 fill (The Campus born page-in), then 3 x (`recloud:0x37020057BB38CB80`,
  `recloud-in`, wait for the line).
- Each requires, per lot: `pagein-cost` path=recloud x3 with native values, path=born x1, the native line x3, `recloud in
  census=equal` x3, `recloud out ... left=0` x3, both switch read-backs, the version line, `scriptErrorsMax: 0`. Builds
  `ts3native.asi.pagein-cost-1207`, `ts3fixes.package.pagein-cost-1207` (47 kClouded* + kCloudedPageInCost). ETA about 1 h 10 min
  (SV ~30 min, OL ~40 min).

**Reading:** `node tools/harness/pagein-cost.ts <job folders>` prints mean / max per step per lot and path. It then answers §5.4 per
lot for b = 10 and 35 ms with f0 from the run:
- P1: the load as one frame + the rest sliced.
- L1: all of it sliced.
- Each against the 5 s cap.

## 8. Household exemptions

- The household lot is never clouded or Loading.
- A household destination always goes to the queue head.
- Any household reader of a Loading lot waits for Loaded. It is never refused, rerouted or teleported.
- Selected Sim = household. Unknown scope = household (`Fixes.HouseholdExempt`, `HhExempt`).
- NPC route-around and refusal apply only to non-household Sims.

## 9. Risks

- L0 leaves the create call whole (up to 245 ms [inferred]): P1 alone does not meet 16 ms.
- The build A port holds the create state across frames, and `lot+0xD0` is held per slice (Atlas 023 §9.8.4).
- `OnStartup` code reading siblings sees hidden siblings. EA order is kept, so every sibling exists [inferred harmless; check
  objdiff].
- Portals registered during the freeze: NPC route-around covers them, and household Sims wait.
- Restoring footprints for 700+ objects in one tick may cost more than 16 ms (M0).
- `GetEstimatedTravelTime` units and car legs [inferred]. ETA error is absorbed by §5.
- Hold-pause conflicts: other mods, `mGameSpeedLocked`, the toggle quirk.
- 32-bit: the ring cap plus the memory-tight stop. Live size per lot is not measured.

## 10. Test plan

1. M0 (§7).
2. **Freeze repro** `clouded-sliced-pagein-sv` / `-ol`, at a forced 2 ms budget.
   - While Loading: `spawngate blocked` rises, counter 6030 rises, objects sampled as hidden (`ObjectGetHiddenFlags & 3 == 3`), no
     NPC on the lot.
   - After: one `sliced-pagein: activated lot= ticks= max-tick-ms=` line, `census=equal`, differs 0.
3. **ETA repro:** a `venuehh` visit from about 150 m. `activated` must come before arrival, with `max-tick-ms < 16` (after L1).
4. **Early arrival:** the same visit from 20 m. `hh-wait` 5 s or less, no `hh-ceiling`; under A, the sim clock equal.
5. **Household regression:** `cloudedhousehold` selftest plus a Go Here A/B against vanilla.
6. **Gating:** pause 60 s, CAS, Buy/Build, and a save during Loading.
7. **Ring soak:** 1 h. No lot in or out more than once per 120 s; preloaded count within the cap.
8. **Selftests:** budget formula, EDF order, hysteresis, `CloudedIc` guard scan, hook wiring.

## 11. Stages and effort (agent wall-clock)

| Stage | Work | Agent time |
|---|---|---|
| M0 | timers, repro, queue | 45-60 min |
| P1 | freeze, sliced managed tail, activation tick, save / quit / mode rules | 2.5-3.5 h |
| P2 | native L1 create loop (build A port) + L1b bind spread | 4-6 h |
| P3 | ETA hooks, EDF budget, edge wait (A and B behind one switch) | 2-3 h |
| P4 | preload ring + hysteresis + cap | 1.5-2 h |
| P5 | cursor reader (only if M0 shows the read is over 16 ms) | 4-6 h |
| Tests | selftests, repros, queues | 1.5 h |

- **Total:** about 12-17 h without P5, 16-23 h with it. About 6-8 h wall-clock with 3 agents in parallel after M0.
- **Game runs:** about 6.5 h plus reruns:
  - M0: 1 h
  - P1: 1 h
  - P3: 1.5 h
  - P2: 1 h
  - gating: 30 min
  - soak: 1 h
  - household A/B: 30 min

**Not checked:** `GetEstimatedTravelTime` units, car-leg plans, the footprint restore cost.

## 12. Interfaces between the stages (2026-12-07, `feature/sliced-pagein-1207`)

P1 + P3 are built in ts3fixes `CloudedSliced.cs` / `CloudedSlicedCore.cs`. P2 (native) and P4 (ring) are other lanes. They meet only
here.

### 12.1 P2 (native) -> P1: `PageInSlice`

- New icall `Ts3Fixes.CloudedNative::PageInSlice(uint lo, uint hi, int budgetUs)`, registered only by a ts3native whose
  `CL_IC_VERSION` is **5** or more (3 = M0 `PageInCost` §7.1, 4 = `TreeMerge` docs/370 §120). Managed calls it only when `CloudedNative.Version() >= 5`; an unregistered icall jumps to 0
  (§113), so the version bump and the registration ship together.
- `budgetUs > 0`: run one slice of the lot's page-in (open/read/CRC, script stream, create loop, binds), stop at the budget.
  `budgetUs < 0`: run the rest now (save, mode change, a sync reader, the edge-wait hard cap).
- Return: `1` = work left (call again next frame with the same lot). `<= 0` = done, the value is the rc `PageIn` would have
  returned (`0`, `-7`, `-21`, ...). That return is the done callback: managed then runs `CbPageIn`'s post steps with that rc
  (no second native call) and `Done(lo, hi, rc, 1)` as today.
- One lot in flight. A call for another lot while one is in flight may return `-50` (busy); managed never does that (it finishes the
  flight first, `SpiBeforeSync`).
- The row stays until `Done`, as with `PageIn` (so `HpClouded` holds through the slices).
- Native does not hide objects. Managed hides the page-in's new objects (lot vector ids not present before the first slice, never
  a Sim) right after the done return, and restores them at activation. Objects made in slices before done are visible for those
  frames; the lot is on its imposter and NPCs route around it [inferred harmless; P2 may hide in its loop later, then this
  section changes].
- Without P2 (`Version() < 5`) the managed side calls today's `PageIn` once and logs
  `sliced-pagein: p2 missing (native ic version N < 5), single-call page-in` once per session (counter 6028).

### 12.2 P1 -> P4 (ring) and P3: request / cancel

All `public static` on `Ts3Fixes.Fixes`, sim thread only, no-ops unless `kCloudedSlicedPageIn` is on and clouding is live:

| Call | Meaning |
|---|---|
| `SpiRequest(ulong lot, int prio, double etaMs, float distM, string why)` | Queue a clouded lot. `prio`: `CloudedSlicedCore.kPrioHousehold` 0, `kPrioCamera` 1, `kPrioRing` 2, `kPrioFill` 3 (lower first). `etaMs < 0` = no deadline (preload: budget `min(10, slack)` only). A better prio or earlier deadline replaces the queued one. No-op when the lot is not clouded or already Loading. `prio == kPrioRing` counts 6027 and logs `sliced-pagein: preload lot= dist=` at its start. |
| `SpiCancel(ulong lot)` -> bool | Drop a lot still queued. A lot in flight or Loading always finishes. |
| `SpiState(ulong lot)` -> int | 0 none, 1 queued, 2 native in flight, 3 Loading (frozen, waiting for its check), 4 Loaded (activated this session). |
| `SpiLoadedAtUs(ulong lot)` -> long | `CbNowUs` of its activation, -1 if none (P4's dwell). |
| `SpiRecloudRefusal(ulong lot)` | Re-cloud refusal hook in `RcOut`; P1 refuses `sliced-loading`. P4 adds its ring and dwell reasons here. |

Order: earliest deadline first within the priority class (`CloudedSlicedCore.Pick`): class, then deadline, then distance. Ring
budgets come from `CloudedSlicedCore.BudgetMs(..., preload: true, slack, ...)`.

## 13. P1 + P3 built (2026-12-07, `feature/sliced-pagein-1207` on merge/clouded-1207, not run)

**Switches** (ts3fixes tunings, all default off, need the `cloudedborn` switch and clouding live):
- `kCloudedSlicedPageIn` (P1): live page-ins (must-load, fill, P3 and P4 requests) go through one queue, earliest deadline first,
  one lot per frame, nothing while paused. Native part through `CloudedIc.PageInSlice` (§12.1; single call without P2). After it
  the lot is Loading until its check's `CbFinish`: its new objects hidden (`Model | Footprint`, native flags only), `HpClouded`
  yes, NPC queue inserts and runs on it refused (counter 6024, `sliced-pagein: npc-refused lot= via=`). `CbFinish` activates
  first (`sliced-pagein: activated lot= ticks= max-tick-ms= hidden= restored= total-ms= path=`, counter 6023). Save / travel,
  leaving live mode (CAS, Buy / Build, Edit Town), a sync reader (`CbFirst`: move-in, real estate) and switching off activate at
  once. `CbRunChecks` stops after 10 ms a frame (not during a save drain). `RcOut` refuses a lot in the pipeline.
- `kCloudedPageInEta` (P3, needs P1): the venue queue insert of a household / selected / unknown-scope Sim queues the clouded
  lot with deadline = now + ETA (distance / walk speed / game speed, I-706-3) instead of today's sync page-in; a household
  route (`BuRouteHook`, successful plan) ending on a clouded / Loading lot does the same. Edge wait (option B, Rodney 12-07):
  - at the interaction run, or a route that ends under 1 s away: the household Sim waits until the lot is activated;
  - a longer route waits only while the work left (at 35 ms a frame) is longer than the trip;
  - the game keeps running; only unpaused time counts; 35 ms budget while a Sim waits;
  - at 5 s: `hh-ceiling` (counter 6026), 50 ms budget, the Sim keeps waiting only for the native part, then the lot activates
    (`path=ceiling`) and the Sim goes on; at 30 s the rest runs at once (`path=hard-cap`). Never refused, moved or cancelled.
  - `sliced-pagein: hh-wait lot= ms= why=` (counter 6025).
  - Difference from §5 B: the wait happens where the Sim stands when its run or last leg starts (no first leg to the boundary),
    so the path stays vanilla's and only the arrival time differs (at most 5 s, the granted exception). Decision for Rodney.
- `kCloudedSliceBudgetMs` (test knob, 0): fixed slice budget for deadline and preload slices.
- Counters 6023-6028 (registry fixes-6023): activated, npc-refused, hh-wait, hh-ceiling, preload starts (P4), p2 fallback.
- Household: refusals use `IsPlayerSim` (selected and unknown scope = player; not `HouseholdExempt`, because HouseholdToo must not
  lift a refusal). The wait is the only household change.
- Harness: `Ts3Fixes.Fixes.SlicedPageInCheck(op)`: `status`, `want:<hex>`, `hhvisit` / `hhvisit2` (selected Sim visits the
  biggest / second biggest clouded venue), `last` (state 0-4), `freeze` / `thaw` (page-in checks held).

**Build** `ts3fixes.package.sliced-pagein-1207` (44 kClouded* of the M0 set without `kCloudedPageInCost`, plus the two switches).
Native: `ts3native.asi.clouded-1207m` (ic version 4, so P2 is absent and the fallback line is required).

**Queue** `tools/harness/queues/clouded-sliced-pagein-1207.json` (NOT RUN, correctness, SV, Apex baseline, dry-run clean):
- `sliced-hhvisit-sv-1207` (repro `clouded-sliced-hhvisit-sv`): household visit to the biggest clouded venue; requires the
  `hhvisit queued=True` line, `activated ... hidden>0 path=single`, both switch read-backs, the p2-missing line; forbids
  `hh-ceiling`, `hard-cap`, census differs.
- `sliced-edgecap-sv-1207` (repro `clouded-sliced-edgecap-sv`): checks frozen, the visit waits; requires `hh-ceiling`,
  `activated path=ceiling`, `hh-wait ms>=5000 why=run`.
- Not built here: the preload ring queue (P4 lane) and a 150 m ETA timing job (needs P2 to mean anything).

**Selftest** `tools/selftest/cloudedsliced/run.ts`: budget, EDF, ETA, wait states, line shapes, wiring (switches off, version-5
gate, freeze / activation order, household never refused, the wait never cancels or moves), queue regexes.

**Risks:**
- The `BuRouteHook.RouteHook` body changed (one call): a Sim saved mid-route resets once at the first load with this build
  (docs/242 §2).
- Objects made by P2 slices before done are visible until the done return (§12.1).
- While paused, must-load lots wait in the queue (today they page in while paused). Fixed for a player pause by §13.2; in a locked
  pause (dialog, Build / Buy entry) they still wait.
- Ledger §706 (I-706-1..5).

### 13.1 Handoff (2026-12-07, `feature/sliced-pagein-1207`)

- **Done:** P1 freeze + P3 ETA / edge wait (§13), selftest `cloudedsliced`, repros + queue `clouded-sliced-pagein-1207`
  (dry-run clean, NOT RUN), build `ts3fixes.package.sliced-pagein-1207` registered, ledger §706, PLAN / index lines,
  interfaces §12 (pushed early for P2 and P4).
- **Left:** run the queue; read `activated hidden=` against the page-in object count (I-706-1); P2's `PageInSlice` (ic
  version 5) then a 150 m ETA job (`activated` before arrival, max tick under 16 ms); the P4 ring lane fills
  `SpiRecloudRefusal` and uses `SpiRequest`.
- **Next step:** run `clouded-sliced-pagein-1207` on a quiet game slot; FAILs through triage-diff.ts.
- **Risks:** §13 risks; the edge wait happens where the Sim stands (not at the boundary): Rodney to confirm; a rebase onto
  newer merge/clouded-1207 heads conflicts in `CbRunChecks` / `CbFinish` (M0 timers sit beside the sliced lines).
- **Update 12-07 (§13.2):** paused page-in built; the queue now has 3 jobs and pins `ts3fixes.package.sliced-pagein-paused-1207`.

### 13.2 Paused page-in: load in a player pause, show at unpause (2026-12-07, Rodney's rule, built, NOT RUN)

Rodney 12-07: "They should load in during a pause but only update the display when pause ends. That way we get work done when
user pauses the game itself." Part of `kCloudedSlicedPageIn` (no new switch: the rule replaces "nothing while paused").

**Player pause** (`SpiPlayerPaused`): game speed Pause, `Gameflow.GameSpeedLocked` false, live mode, not travelling, not saving.
Every pause that is not the player's takes the speed lock: Build / Buy (`LotManager.EnterBuildBuyMode`), CAS (`CASModeState`),
a pausing modal dialog (`ModalDialog` `PauseMode.PauseSimulator`), the save menu (`OptionsModel`), thumbnails and
`MiniSimDescription` [verified, decompiled callers of `LockGameSpeed`; I-706-8]. CAS / Build / Buy / Edit Town also leave live mode,
so `SpiModeGate` flushes as before. The harness `set_speed pause` is a player pause (`SetGameSpeedContext.User`).

**Built** (feature/sliced-pagein-1207):
- `SpiStep(tickMs, paused)`: in a player pause the lot in flight gets `PausedBudgetMs` = 25 ms a frame (frames are idle; the
  `kCloudedSliceBudgetMs` knob only lowers it), the slack rule for preloads is skipped, the EDF order is unchanged (household
  first). A unit lot (docs/370 §44, paged whole, never frozen) waits for unpause. Without P2 (ic version < 5) the page-in is one
  uncapped call; the next paused start then waits 3x that call's time (`sSpiPausedNextUs`, UI keeps >= 75 % of the frames;
  shortcut until P2 caps the slice).
- `SpiPark` (in `CbRunChecks`, right before `CbFinish`): a check of a Loading lot that passes during any pause (not a save drain) is
  parked: the lot stays Loading (hidden Model | Footprint, no footprint, `HpClouded` yes, NPC queue / run refused) and its
  `CbFinish` waits. Counter **6064**, line `clouded-sliced: paused-load lot=0x... ms=<start to loaded>`. A parked check is
  skipped by later passes (no pass count, no data-object late kill).
- `SpiRevealAtUnpause` (in `CbStep`, before the checks run): the first frame with speed not Pause hands every parked check back,
  household-needed first (a household Sim waiting on the lot, then request class household / camera / ring / fill;
  `CloudedSlicedCore.RevealAppendOrder`). `CbRunChecks` walks from the end and stops after 10 ms, so the first lot is shown in the
  first unpaused frame and the rest follow a frame each when many finished. Each lot comes back whole in its own `CbFinish`
  (`SpiActivate` path `unpause`, then EA's post-load step, census, catch-up as before). Counter **6065** (lots revealed), line
  `clouded-sliced: reveal-at-unpause n=<parked>`.
- A save / travel flush, a sync reader (move-in, real estate), the edge-wait ceiling or the hard cap activate a parked lot at once
  (`SpiActivate` clears the park; the check finishes as usual). Hidden flags are never saved.
- Edge wait: a household Sim waiting on a lot parked in the pause keeps waiting until the reveal; wait time counts only unpaused
  frames (unchanged), so the 5 s cap is not used up by the pause.
- Harness `SlicedPageInCheck`: `pausewant` (in a player pause, request the biggest clouded community lot, camera class, deadline
  now; refused when not a player pause), `hidden` (that lot's state, park, objects still carrying Model | Footprint), `status`
  adds `paused-load= revealed= parked=`.

**Household:** the paused load changes no Sim; it only moves page-in work into the pause. Results for controlled Sims: a household
Sim reaches a lot that was loaded while paused with no wait (better than §5); the arrival rules of §13 stay.

**Nothing in the paused path advances sim time or runs a Sim interaction** (I-706-9):
- [verified, code read] the managed path that runs in a pause: `SpiStep` / `SpiStart` -> `RcSliceFlush`, `RcBeforePageIn`,
  `CloudedIc.PageInSlice` or `CbPageIn` (native page-in, `CbClearEnsure`, `BsBind`, `SgPagedIn`), `SpiFreeze`, the check passes
  (`CbDropArchTwins`, `CbWorldStartReplay`, `CwtReplay`, `CbOowCleanup`, `CbWbdLateKill`, `CbWbdSweep`, `PcInitDone`). A scan of
  these bodies and their Cb / Rc / Sg / Bs / Cwt / Hb / Pc / Cd callees for clock writes, game speed, `Simulator.Sleep`, alarms,
  interaction queues / `CreateInstance`, autonomy, routing and `SetPosition` finds: `BsBind` re-adds held world-file alarms to
  `AlarmManager.Global` (they fire only when sim time moves), `CbWorldStartReplay` moves an end table into its bed slot
  (`TableEnd`, never a Sim) and adds art-pedestal interactions to the displayed object (registration, nothing runs),
  `CbOowCleanup` removes out-of-world objects. No Sim is queued, run, moved or timed.
- `CbFinish` (EA's post-load step, census, catch-up) now runs only unpaused, except the forced flushes above.
- [verified, code read] today's page-in path already ran in a pause: a must-load called `CbPageIn` before the pause test in
  `CbStep`, and `CbRunChecks` / `CbFinish` ran in every pause. Object startup scripts that EA's create loop runs inside the native
  page-in (`OnStartup`, script init) are the same as today [inferred: unchanged code path, now also reached by fill / ring /
  camera requests in a player pause].
- [inferred, I-706-6 / I-706-7] the CloudedBorn task (`CbStep`) runs every frame of a pause, and a page-in check (script init done)
  can pass while paused: the existing pause tests in `CbStep` only make sense if it does; the queue job proves both
  (`hidden ... parked=1` while paused).

**P4 ring** (feature/preload-ring-1207, separate commit): `PlGated` lets a player pause through (`PlPlayerPaused`, the same
predicate); every other freeze still gates (counter 6044). The ring keeps judging anchors and requesting while paused. Its one-call
seam fallback (`PsStep`) starts nothing in a pause, because it cannot hide a lot; after the merge the seam maps onto `SpiRequest`
(§4.1) and the request loads hidden as above. Ring repro `clouded-preload-ring-sv`: the 60 s pause now expects `flat ok gated=0`
(not gated, no request since the armed lot stays outside the ring while the Sim stands, nothing started). Build
`ts3fixes.package.preload-ring-paused-1207`.

**Queue** `clouded-sliced-pagein-1207` job 3 `sliced-paused-sv-1207` (repro `clouded-sliced-paused-sv`, NOT RUN, dry-run clean):
pause (player), `pausewant`, wait until `hidden` shows `state=3 parked=1 objects=N still-hidden=N paused=1`, 15 s more paused and
the same again, `status ... paused-load>=1 revealed=0 parked=1`, unpause, `last` state=4, `status ... revealed>=1 parked=0`;
log requires `paused-load`, `reveal-at-unpause n>=1`, `activated ... restored>=1 path=unpause`. All three jobs repinned to
`ts3fixes.package.sliced-pagein-paused-1207`.

**Selftest** `cloudedsliced`: paused budget, reveal order (household first, stable), the line shapes, wiring (player-pause
predicate terms, park only for a Loading lot in a pause and never in a save drain, parked checks skipped, park before
`CbFinish`, reveal before the checks, `SpiActivate` ends a park, unit lots wait). `cloudedpreload`: the gate's player-pause
exception and the seam's pause stop.

**Risks:** without P2 a paused page-in is one uncapped call (a 0.1-1 s UI stall per lot while paused, duty-cycled); the reveal
of many lots spreads over frames at 10 ms each (household first); a `CbFinish` that throws for a parked lot leaves it as
before (logged).

### 13.3 Handoff (2026-12-07, §13.2 paused page-in)

- **Branches:** `feature/sliced-pagein-1207` (this commit, §13.2) and `feature/preload-ring-1207` (ring gate commit on 4c3c9e5a4).
- **Done:** §13.2 code, selftests `cloudedsliced` / `cloudedpreload` pass, queue job `sliced-paused-sv-1207`, both queues dry-run
  clean, ledger I-706-6..9, packages parked in game-copy (`ts3fixes.package.sliced-pagein-paused-1207`,
  `ts3fixes.package.preload-ring-paused-1207`).
- **Left:** full `selftest-all` was cut by the usage stop (all PASS so far except two load flakes that pass alone:
  `offload3-closure`, the pre-existing repros order now fixed); register both packages in builds.json
  (`node tools/builds.ts add game-copy/ts3fixes.package.sliced-pagein-paused-1207 --name ts3fixes.package.sliced-pagein-paused-1207 --commit <this>`;
  same for the ring package on its branch); run both queues.
- **Next step:** `node tools/selftest-all.ts`, then the builds.ts adds, then run `clouded-sliced-pagein-1207` on a quiet slot.
- **Risks:** §13.2 risks; ring branch rewind toy selftest has one pre-existing FAIL (`gone != nullptr`), not touched here.
