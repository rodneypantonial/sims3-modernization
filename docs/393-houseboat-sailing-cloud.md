# 393. Clouded NPC houseboats while they sail: moving imposter, port reservation, saves (2026-12-08, design only)

Design only (Rodney 2026-12-08: "We design it now but don't implement it"). Nothing was built or run for this doc. The evidence is static:
the decompiled Steam 1.67 script DLLs (`game-copy/decompiled`, local only) and capstone reads of `game-copy/Bin/TS3W.exe`. EA 1.69
was not checked. It builds on docs/370 §44 (houseboat units), §30 (hull pins), §42 (UnloadDesim), docs/248 §10 (unseen boat
shortcut, houseboat starts), docs/853 (gangway rescue), docs/382 (clouded lot imposters, veto `0xAE6080`), docs/100 §1 item 7 and §8
(houseboat lots in routing space), docs/345 / docs/355 / docs/900 (far-Sim). Ledger: docs/51 §724.

Scope after Rodney's re-scope: the **moving visual is the core** of the feature. We compare two options: (A) move the existing
lot imposter, and (B) a stand-in object that EA routes. Port reservation, ETA, saves, gates and the far-Sim interface support them.

## 0. Answer

- **Verdict: HARD. Park it for the next release candidate** (§13). It does not need new renderer work if we take option B0, but it adds a
  new EA state: a live hull whose houseboat lot is paged out, and a hull that ends up docked at a port whose layer does not hold it.
  It also stands on three things that are built but have never run (docs/370 §42, §44, §55), and the part that makes it a "moving
  imposter" is [inferred], not verified.
- **Recommended option: B0, "the real hull sails, the lot is paged out".** Keep EA's own `Houseboat` hull object live and page out
  only the houseboat lot's objects. Sail the hull with EA's driverless autopilot (`AutopilotReturnToPort`, the driver is `null`).
  EA's renderer already parents the houseboat lot's renderer to the hull's scene object, so the lot's stored imposter should ride
  along with no renderer code from us [inferred, §2.1]. Option A without a live hull is new renderer work. Option B1 (a fake proxy
  object) is the real hull with extra risk.
- **(a) Port reservation [verified]:** EA marks a port as taken only through `Gangway.mHouseboatId`. `Lot.IsUnoccupiedPortLot`
  (`Lot.cs:9597`) needs a live `Gangway` whose `GetHouseboat()` is null. Every lister reads it: the helm (`Helm.cs:493`,
  `GetValidPortsForHousehold` `Helm.cs:1530`), the move dialog (`MovingDialog.cs:72`) and the map tags
  (`GameEntryMaptagManager.cs:501`). A boat on its way reserves its destination, but only from the moment `MoveToPort.Run` calls
  `SetPortGangway` (`Helm.cs:547`). That call comes after `LeavePort` (`Helm.cs:545`), which yields for the whole leave-port
  route. Vanilla can therefore double-book a port (§3.2).
- **(c) Mid-trip page-in [verified for the lot, inferred for the visual]:** a houseboat lot never moves in world or routing space.
  It sits in an off-map 72 m slot (`WorldManager_FindHouseboatLotSlot 0xC6ACB0`, docs/100 §8), and sailing changes only its
  display transform. Paging the lot in mid-trip therefore loads objects at a fixed place, whatever the hull's position. With B0 the
  hull keeps sailing and nothing has to be re-planned.
- **(d) Saves [verified code, outcome inferred]:** a save must never hold our autopilot state (the queue of `[Persistable]`
  `AutopilotRoute` objects persists, but the one-shot function that drains it does not), and it must never hold a paged-out
  houseboat lot that EA cannot rebuild. Rule: if the boat is unseen at both ends, finish the trip before the save (snap to the
  destination docking slot, `SetDocked`, reset the autopilot through EA's `DoReset`). If it is seen, page the lot in and let the
  trip run as EA's own drive. A memory-only move of a fully clouded unit is either applied before the save (unseen both ends) or
  dropped, which leaves the boat at its old port. That is a valid EA state.

## 1. EA's houseboat model (Steam 1.67) [verified, decompiled unless marked]

| Fact | Where |
|---|---|
| The hull is `Houseboat` (`ICanExistNotOnLot`, `IHasWorldBuilderData`, `IBoat`). Its fields: `mHouseboatLotId`, `mPortGangwayId`, `mDriver`, `mStatus` (`Docked` / `Routing` / `StationaryAtSea`), `mAutopilotRoutes`, `mSafeToMoveTime` | `Houseboat.cs:28`, `:1197-1230` |
| NPC port move: an alarm on the hull, `NeverPersisted`, added in `OnStartup`, is `NpcMovePortCallback`. It returns for an active household. With probability `kNpcMovePortDailyChance` (0.15) it picks a random young-adult-or-older household Sim **on the boat lot** and pushes `MoveToPort(GetRandomValidPortForHousehold)`. If the dice fail and the boat is `StationaryAtSea`, it pushes `ReturnToPort`. Next check at 8-20 h on another day | `:1329`, `:2153-2226` |
| `PushSimToMoveHouseboatToPort` queues `Helm.MoveToPort` on the preferred helm of the Sim's `LotHome` (priority `NonCriticalNPCBehavior`, `AddNextIfPossible`) | `:1860-1870` |
| `MoveToPort.Run`: `LeavePort(Actor)` if docked, then `SetPortGangway(destination gangway)`, then `ReturnToPort` as a continuation | `Helm.cs:516-553` |
| `ReturnToPort(driver)`: route to the gangway's lead slot, `EnableDockingFootprint` (pushes Sims off), back into the docking slot, `SetDocked` | `Houseboat.cs:1663-1708` |
| `DoRoute` sets `Routing` and `mDriver`, and in `finally` always sets `StationaryAtSea` and clears the driver | `:1586-1610` |
| **Driverless sailing exists:** `RequestAutopilotReturnToPort` queues `AutopilotReturnToPort`, which calls `ReturnToPort(null)` from the hull's own one-shot function. `WaitForSafeToRoute` handles `driver == null` | `:162-170`, `:1612-1646`, `:1769-1796`, `:1823-1827` |
| `SetPortGangway` unsets the old gangway's back-reference and sets the new one without any check. `Gangway.SetHouseboat` just writes `mHouseboatId` | `Houseboat.cs:1978-1993`, `Gangway.cs:78`, `:203-206` |
| **Disposing the hull deletes its houseboat lot** (`DetachAndDestroyHouseboatLot` -> `World.DeleteHouseboatLot`) | `Houseboat.cs:1388-1396`, `:1902-1910` |
| `DoReset` clears the driver and route, turns `Routing` into `StationaryAtSea` and clears the autopilot list | `:1373-1386`, `:1811-1815` |
| EA's own houseboat teleport precedent: `DEBUG_Teleport` moves the active houseboat and turns `Docked` into `StationaryAtSea` | `:889-930` |
| The lot is parented by object id: `Lot.ParentToHouseboat` -> `World.ParentLotToHouseboat(lotId, hullId)`, re-applied in `Lot.PostWorldLoad` from the saved `mHouseboatParent` | `Lot.cs:9544-9556`, `:3979-3983` |
| Route length is readable: `Route.GetRouteLength()`. No script tunable exists for houseboat speed: speed comes from the walk style `HouseboatObjectWalk` / `HouseboatObjectRun` (`GetBoatWalkStyle`, fast only with the engine upgrade) | `Route.cs:1383`, `Houseboat.cs:1489-1496`, `Sim.cs:43630-43637` |

Native [verified, capstone]: `IC_World_ParentLotToHouseboatImpl 0x7888B0` -> `Lot_SetHouseboatParent 0xAB9C40` (boat id `Lot+0x460/+0x464`,
flag `+0x444`, display offsets `+0x470..+0x4AC`), `Lot_GetHouseboatDisplayTransform 0xAB33F0` (17 direct callers) (docs/100 §8).

## 2. The moving visual: options

### 2.1 What EA already draws for a sailing houseboat [verified addresses, role partly inferred]

- The lot renderer keeps a boat object id at `renderer+0x2A8/+0x2AC` and a flag at `+0x3D5`. A setter (call target `0xAE54B0`,
  callers `0xAE59F4` in the renderer init and `0xAE9DEA` in the lot message handler) writes a transform to `+0x2C0..+0x2F0`, the id
  and the flag (`0xAE5545`), and calls `LotRenderer_HouseboatAttachment 0xAE3CD0` when the id is non-zero (`0xAE554F`).
- `0xAE3CD0` returns at once unless `+0x3D5` is set and the id is non-zero (`0xAE3CE1`-`0xAE3CFA`). It looks up the boat's scene
  object through `SceneObjMgr_GetGlobal 0x6FDE10` / `SceneObjMgr_FindObjectPtr 0x6FE3B0` and returns when that fails
  (`0xAE3D07`, `0xAE3D28`). It then creates two child holders (`+0x2A0`, `+0x2A4`) and attaches the renderer's node `+0x264` under the
  boat object (`0xAE3F25`-`0xAE3FBE`). The per-frame lot update calls it again (`0xAEA20F`), so the lot follows the hull's transform
  every frame.
- **[inferred, I-724-1]** The stored lot imposter (shown by `0xAD9F80` and keyed by lot id, docs/382 §1) hangs under the same
  renderer node `+0x264`, so a vetoed (imposter-only) houseboat lot draws its imposter at the hull's position while the hull sails.
  Not traced: the imposter's scene parent inside `0xAD9F80`.
- No other mod hooks `0xAE3CD0`, `0xAE54B0`, `0xAEA20F`, `0xAB33F0` or `0xAB9C40` (grep of docs/68 and `docs/data/apex-sites.csv`).
  Owner: EA's scene graph. The veto `0xAE6080` is ours (ts3native `clouded.cpp`, docs/382 §8).

### 2.2 Option A: reuse the lot imposter and move its transform

| | A1: hull live (same as B0's visual) | A2: hull paged out, we drive the transform |
|---|---|---|
| Bound to | lot id (resources) + boat object id (placement) | lot id; with no boat object, `0xAE3CD0` returns early and the lot draws at its off-map slot, out of view |
| Per-frame move | EA, through the attachment | ours: write the renderer transform `+0x2C0..` and re-parent every frame on the main thread, from a sim-thread trip record |
| Fidelity | the stored imposter: last-saved look, no animated deck objects, no Sims on deck; the hull mesh itself is real | the imposter without the hull mesh (if the hull is in the imposter at all: not checked), position interpolated from our ETA |
| Cost | ~0 MB (docs/382 §3) | ~0 MB, plus a main-thread hook |
| Work | no renderer code | **new renderer work** (scene parent, transform, culling bounds) |

### 2.3 Option B: an object that EA routes along the water

| | B0: the real hull (recommended) | B1: a fake proxy object |
|---|---|---|
| What | EA's `Houseboat` stays live; only the houseboat lot's objects page out | a new script object (a hull-like mesh) that EA routes; the real hull and lot page out |
| Routing | EA's own `BoatRoutingComponent`, water-only (`DisablePlanningOnLand`), houseboat-size boat-class grid (docs/100 §1 item 4), docking slot routes, `EnableDockingFootprint` | it must be a boat follower of the right size to get the same grids and slots; a non-`Houseboat` class misses `HouseboatInfo` slots and walk styles. In practice it means sub-classing `Houseboat`, which is B0 with a second hull |
| Visual | real hull + lot imposter riding on it (§2.1) | proxy mesh only, unless the lot is parented to the proxy's id (EA accepts any object id in `World.ParentLotToHouseboat`, but script `Lot.GetHouseboat()` then returns null) |
| Camera gets close | page the lot in at its fixed slot; the hull keeps sailing (§5) | swap the proxy for the real hull mid-water (teleport + re-plan) or keep the proxy until docked (an empty-looking boat up close) |
| Save | the hull is EA state anyway; we only must not save our autopilot or a paged-out lot (§6) | the proxy must be destroyed before every save (no mod data in saves), and the real hull put back somewhere valid |
| EA-state risk | lot paged out under a live hull (new); hull at a dock whose layer does not hold it (new, §4.3) | all of B0's risks, plus an extra object in the world, plus a hull teleport on every swap |

**Recommendation: B0** (A1's visual comes with it). A2 and B1 each cost more than B0 and add their own risks.

## 3. (a) Port occupancy and reservation

### 3.1 How EA marks a port taken [verified]
- Taken = the dock lot's first `Gangway` (`Lot.GetGangway`, `Lot.cs:9577`) has `mHouseboatId` set. There are no docking-slot
  reservations: `EnableDockingFootprint` only pushes Sims while a hull moves in or out (`Gangway.cs:213-231`).
- A port with no live `Gangway` object (a clouded dock) reads as **not unoccupied**, so nobody lists it (docs/370 §44.1).

### 3.2 Vanilla: two boats, one port [verified code path, frequency inferred, I-724-2]
`MoveToPort.Definition.Test` checks `IsUnoccupiedPortLot` (`Helm.cs:493`), but `Run` writes the reservation only after
`LeavePort` (`Helm.cs:545-547`). `LeavePort` waits and routes, so it yields for seconds to minutes. A second NPC boat whose
interaction is tested in that window passes the same test, and the last `SetPortGangway` wins (`Gangway.SetHouseboat` has no
check). Both hulls then hold `mPortGangwayId` to the same gangway and both `ReturnToPort` into the same docking slot. EA has no
guard. This is an EA bug window, not a design input.

### 3.3 Our reservation
- **Trip start (loaded destination dock):** do exactly EA's order: `LeavePort(null)`, then `SetPortGangway(dest)`, then
  `RequestAutopilotReturnToPort()`. Every lister then sees what vanilla shows: the source is free once the hull has left, and the
  destination is taken from the same point as in vanilla. The household's helm, move dialog and map tags see vanilla results.
  Optional EA fix (household-visible, so a separate switch): re-test `IsUnoccupiedPortLot` right before `SetPortGangway` and fall
  back to `ReturnToPort` home if it fails (closes §3.2).
- **Clouded destination dock:** the NPC's own pick cannot choose it (no live gangway, `GetValidPortsForHousehold` `Helm.cs:1530`).
  Only the far-Sim picks clouded destinations (§8). It keeps a memory-only reservation table `port lot -> unit` and our listers
  treat that port as taken. EA's listers already skip it because it is clouded. The household sees no difference: while the
  household lives on or stands on a houseboat, every port stays loaded (docs/370 §44.2), so the far-Sim never holds a clouded-port
  move in that state.
- **Household picker vs. an NPC heading to the port:** equal to vanilla in both cases above. In the loaded case the gangway holds
  the hull as in vanilla. In the clouded case the household is not on a houseboat, so no household picker that lists ports is open
  (the move dialog's port select pages ports in first: `CbPageAll` for the move dialog, docs/370 §44.3, which must then apply
  pending far moves before it lists them, task T7).

## 4. (b) ETA

- **B0 needs no ETA:** EA moves the hull. The trip ends at EA's `SetDocked` inside `ReturnToPort` (`Houseboat.cs:1701`).
- **Far-only moves (fully clouded units, no hull):** ETA = straight-line distance x detour factor / speed. The route length could
  come from `Route.GetRouteLength()` (`Route.cs:1383`) only after a `Plan`, which costs a water A\* (docs/100), so do not plan.
  The speed of `HouseboatObjectWalk` (and `...Run` with the engine upgrade) is not in script: it comes from the walk-style
  animation in native data [inferred, I-724-6]. One measurement on Isla Paradiso (hull m/s, slow and fast) fixes it. Until then use
  a far-Sim-plausible window: travel 1-120 sim-min is accepted (teleport-gate decision 12-08, docs/345 `FarTransit`).
- **How close a static estimate can get [inferred]:** IP docks lie on the open coast and the boat-class grids for houseboats
  (docs/100 §1 item 4) mostly route around headlands. A detour factor of 1.1-1.5 over straight-line is expected. Leave-port and
  docking manoeuvres add a near-constant time. Accuracy does not matter for unseen boats (far-Sim is plausible, not accurate).

## 5. (c) Page-in at a water position mid-trip

| Trigger | B0 handling | Evidence |
|---|---|---|
| Camera approaches the hull (the imposter is on screen and the lot scores active) | page the houseboat lot in at its fixed slot; the veto lifts (docs/382 §8 `ClPageInBody`); the hull keeps sailing; residents stay away (de-simmed) and come home by EA's own go-home paths, or the far-Sim go-live puts them on board (§8) | lot never moves in routing space [verified docs/100 §1 item 7]; whether camera scoring of a houseboat lot uses the display position or the off-map slot is not traced [inferred, I-724-5] |
| A household Sim routes to the boat (visit, ask to change port, swim to it) | `UnloadDesim.BeforeEnter` / the D4 instantiate hook page the lot in before EA's body (docs/370 §42, D3/D4); the hull is real, so EA's routing onto the hull is unchanged | docs/370 §42.1 |
| A household Sim is on the source or destination dock when docking | EA's `EnableDockingFootprint` pushes Sims (vanilla); this is gated anyway (§7) | `Gangway.cs:213-231` |

- **Hull paged out (A2 / far-only):** placing a hull at a water point is EA-possible (EA's `DEBUG_Teleport` precedent, `Houseboat.cs:889-930`,
  then `EnableDynamicFootprint` and `RequestAutopilotReturnToPort`) [inferred: safe only on a free deep-water cell of the hull's size
  class; a blocked cell has no EA check]. **Fallback (as briefed):** stay hidden until arrival, or snap to the destination docking
  slot when nobody sees either end (`UbBoatUnseen`-style 15 m test at the hull, docs/248 §10).
- `World.ParentLotToHouseboat` needs nothing at page-in: the lot keeps `mHouseboatParent` (save data) and the native parent id
  through a page-out [inferred: the page-out keeps the lot record and renderer, docs/382 §2].

## 6. (d) Saves (no mod data in saves)

| State at the save | Action before EA writes | Result |
|---|---|---|
| B0 trip, unseen at both ends (hull and destination) | snap: `SetPosition` / forward to the destination gangway's docking slot, `SetDocked`; then `DoReset`-equivalent autopilot clear (`OnAutopilotReset`) so `mAutopilotRoutes` is null | EA state equals a finished vanilla trip; the houseboat lot stays clouded under the §44 / §55 save path (paged lots are save data, docs/370 §4) |
| B0 trip, either end seen | page the lot in (synchronous, before EA serializes); turn the autopilot trip into EA's drive state or let it finish; never save with `mAutopilotRoutes` non-null [inferred EA bug: the list persists, the drain function does not, so after a load `EnqueueAutopilotRoute` never restarts it, I-724-3] | the save holds a normal EA object state; a short hitch on that save is accepted |
| Fully clouded unit with a pending memory-only move | unseen both ends: page the unit in (hidden), apply the move (as in the snap row); otherwise **drop** the move | dropped = the boat never moved: a valid EA state |
| Port reservation table | memory only; rebuilt from live gangways at load | nothing saved |

The household is never part of a sailing trip (§7), so its save results are vanilla.

## 7. (e) Gates

A trip starts in our mode only if **all** of these hold. Otherwise EA runs its vanilla `MoveToPort` with a driver and the lot stays loaded.
- The houseboat lot's household is not active, not of unknown scope (`HhExempt`, `Fixes.HouseholdExempt`), and none of its members
  is selectable or selected.
- No household, selected or unknown-scope Sim is on the houseboat lot (visitors on board), on the source or destination dock lot, or
  heading to any of the three (queued interaction targets, route end; unreadable = refuse, as docs/382 §8 `ClImpWhy`).
- No odd Sim on board (carried, riders, role, genie, imaginary friend: docs/370 §42.1 D7 `UdOdd`), and no Sim on board that the
  UnloadDesim walk-off has not cleared yet (`desim in flight`).
- Hull, source dock and destination dock are unseen at the start (the 15 m hull test of docs/248 §10 plus `TownieUnseen` for the
  lots). Once under way the hull may come into view: that only lifts the veto or pages the lot in (§5); it never stops the trip.
- The game is live: not paused, not in CAS, Build/Buy, Edit Town, travel or a menu (pause/CAS gating rule; page-in during a pause is
  allowed, with the reveal at unpause).
- **HouseholdToo never applies:** the de-sim and the snap are fakes/teleports (CLAUDE.md exception list).
- The switch needs `kCloudedBorn`, `kCloudedHouseboats` and `kCloudedDesimStub`. Off: everything stays vanilla.

## 8. (f) Far-Sim interface (Dalexlol's track; docs/900 FX-1 surface not built)

| Direction | What |
|---|---|
| We give | at trip start: the household id, residents, hull id, houseboat lot id, from/to port lot ids, start sim time, ETA (B0: none, ends on `SetDocked`); residents enter `FarTransit` with the boat as their place (docs/345 row 4: the object stays hidden until arrival) |
| We give | arrival: `unit docked at port P` (B0: EA's `SetDocked`; far-only: the ETA) -> residents go to `FarHome` on the boat |
| We take | for clouded docked units (no hull, so no EA alarm: the alarm is on the hull and `NeverPersisted`, `Houseboat.cs:1329`, `:2158`): the next-move decision, i.e. `stay` / `move to port P at time t` / `return to port` with EA's odds (`kNpcMovePortDailyChance`, the 8-20 h window); P comes from our reservation table, never from a port that is taken or loaded-and-occupied |
| We take | at page-in: go-live of the residents (docs/355 contract), placed on the houseboat lot after its objects are bound (EA's `Instantiate` on the lot, D4 hook) |
| Today | **a clouded NPC houseboat never moves port** (no live hull, no alarm) [verified]. Without far-Sim, B0 covers only boats that start their trip loaded |

## 9. (g) Gain (offline, `tools/clouded-world-scan.ts --houseboats --desim`, 2026-12-08)

- Only **Isla Paradiso** has houseboats among the 14 installed worlds (scan kinds: houseboat/dock rows only on IP) [measured, offline].
- IP: **10 houseboat lots, 1,406 objects** (mean 141, min 50, max 358), 10 hulls (3 small, 4 medium, 3 large), 10 dock lots with
  295 objects. At a new game 6 houseboat lots hold a household (docs/370 §44.4).
- **What the sailing state adds** over docs/370 §44 (which already clouds docked NPC units): one sailing NPC boat's lot, ~141
  objects on average and up to 358, stays out for the trip, and so do its residents (de-simmed). A trip happens at most once a day
  per NPC boat with an adult aboard (p = 0.15/day), so the time-averaged gain is small. The real value is behaviour: without this,
  every loaded NPC boat that sails forces its unit loaded, and clouded units never sail.

## 10. (h) Failure modes, logs, counters

| Failure | Guard | Log line (light) |
|---|---|---|
| A hull destroyed by any path while its lot is paged out (EA deletes the lot, `Houseboat.cs:1392`) | the hull is a pin while sailing; page-out never lists a hull that is not `Docked` at its born dock (docs/370 §30 pin classes) | `hbsail: hull-destroy-blocked hull=.. lot=..` (must never print) |
| Docking slot blocked / `ReturnToPort` fails (autopilot returns false) | retry once via EA's `ReturnToPort`, then page the lot in and leave the hull `StationaryAtSea` (EA's next alarm handles it) | `hbsail: dock-fail hull=.. port=.. try=N` |
| Two boats, one gangway (§3.2) | re-test before `SetPortGangway`; never write over a non-null `mHouseboatId` | `hbsail: port-taken port=.. by=..` |
| A household Sim comes into scope mid-trip | page in now (hull keeps sailing) | `hbsail: pagein hull=.. why=household-target` |
| A save during a trip | §6 rows | `hbsail: save snap|pagein|drop hull=..` |
| Off-map lot never scored active, so the camera close-up still shows the imposter | page in on hull distance, not lot score (I-724-5) | `hbsail: pagein hull=.. why=camera dist=..` |
| A stale reservation after a world quit | the table is cleared at world load and quit | - |
| The household touched | the gate | `hbsail: household-touched` (must never print) |

Counters to reserve at build time (not allocated): trips started, trips refused (by reason: household, seen, odd Sim, desim in flight,
not live), arrivals docked, dock failures, mid-trip page-ins (camera / household target), save snaps, save page-ins, save drops,
port-taken refusals, far moves applied, far moves dropped, household-touched (guard). That is about 14 ts3fixes slots
(`node tools/registry.ts reserve fixes 14`).

## 11. Task table (wall-clock with agents; game runs listed apart)

| # | Task | Effort |
|---|---|---|
| T0 | Static RE: confirm the imposter hangs under renderer `+0x264` (`0xAD9F80`), houseboat-lot camera scoring (`0xC6C290` position source), the native page-out path for a lot under a live hull | ~1-2 h (one RE agent) |
| T1 | `HbSailCore` rules + trip record + reservation table + selftest | ~45 min (1 build) |
| T2 | Trip start hook on `NpcMovePortCallback` (gate, de-sim residents, lot-only page-out, EA order `LeavePort` / `SetPortGangway` / autopilot) | ~1 h (1-2 builds) |
| T3 | Arrival: re-pair the hull with the new dock unit (§44 unit membership is world-file based; the arriving hull is not in the new dock's layer) | ~2-3 h (2-3 builds, new EA-state risk) |
| T4 | Mid-trip page-in triggers (camera distance, household target) | ~45 min (1 build) |
| T5 | Save hook (snap / page-in / drop, autopilot clear) | ~1 h (1-2 builds) |
| T6 | Far-Sim decision for clouded docked units | blocked on Dalexlol's FX-1 surface (docs/900, not built) |
| T7 | Move dialog / `CbPageAll`: apply pending far moves before listing ports | ~30 min (1 build) |
| Runs | IP forced sail (repro pushes the alarm path), save mid-trip x2 (seen / unseen), camera fly-to mid-trip, unit round trip after arrival, one visual check | 6 game runs, ~10-15 min each |

Prerequisites that must be green first: docs/370 §42 (`clouded-desim-gapf2-1205`), §44 (`clouded-lever2-1205`) and §55, none of them run yet.

## 12. Open questions for Rodney

1. B0 keeps the hull (one object plus its footprint) live while it sails, and clouds only the lot. Is that acceptable, or must the
   hull page out too (A2: new renderer work)?
2. Residents de-simmed for the trip come home by EA's own paths after a mid-trip page-in, or the far-Sim go-live puts them back
   on board. Which one for stage 1?
3. The vanilla double-booking fix (§3.2): add it as a separate EA-bug switch (household-visible, so default per "fix EA bugs too")?
4. A save with a seen trip pages the lot in during the save (a hitch on that save only). Is that OK, or should the trip be refused
   whenever a save might come (not knowable)?
5. Clouded units never sail today (no alarm). Leave that frozen until far-Sim T6 lands, or add our own stand-in alarm with EA's odds
   that only applies far moves (memory only, dropped at save if unseen)?

## 13. Verdict: HARD (park for the next release candidate)

- **Effort:** about 8-11 agent builds (T1-T5, T7) plus one RE pass, and 6 game runs, plus T6 blocked on another lane. That is more
  than "a few".
- **Renderer:** none for B0 if I-724-1 holds; A2 would be new renderer work.
- **New EA-state risk:** yes. A live hull over a paged-out lot (EA deletes the lot if the hull is disposed); a hull docked at a port
  whose world-file layer does not hold it (T3: §44 units pair hull and dock from world-builder data); our driverless autopilot state
  must never reach a save.
- **Still inferred:** the imposter riding the hull (I-724-1), the camera scoring of an off-map houseboat lot (I-724-5), the speed
  (I-724-6), the autopilot-after-load stall (I-724-3). It also stands on docs/370 §42 / §44 / §55 being green in game, and none has run.
- A run of the §44 queue and the T0 RE pass are what could move this to EASY for a smaller slice: "sail with the lot paged out and
  page it back in at arrival" (no destination clouding, no T3/T6). That slice would be about 4 builds and 3 runs.
