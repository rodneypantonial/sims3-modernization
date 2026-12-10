# 405 Native event re-entry audit: heavy work inside EA native events and callbacks (2026-12-10, static only, nothing built or run)

Question (12-10 crash, docs/370 §203, ledger §780): which of our hooks can run heavy work (lot page-in or page-out, sliced
flush, object create or destroy, lot load) synchronously inside a native EA event or callback whose outer native frame keeps raw
pointers or iterators across the call? The model case is H8: `Sim.InternalOnSetLotCurrent` paged a lot in inside world event
`0x11`, fired from `0xC8AF30` (keeps the new lot pointer and a slot-child iterator across the event). Fixed by
`kCloudedArrivalDefer` (branch `bugfix/clouded-nested-flush-1210`). Ledger §782.

## 1. Method

- **Native to managed entry surfaces [verified, decompile].** The engine calls script code synchronously through registered
  callbacks: `World.RegisterAllCallbacks` (SimIFace `World.cs` ~1567, 79 `WorldEvent`s, each a private static `World.On*`
  method that invokes the subscribed delegates), `CameraController` (`CameraController.cs` 57-68), `VisualEffect` swarm
  events (`VisualEffect.cs` 219-228), synchronous animation (SACS) events (`StateMachineClient.cs` 1385,
  `OnSynchronousEvent`, handlers added with `Add*SynchronousScriptEventHandler`), and route callbacks (`Route.RegisterCallback`,
  `Route.cs` 1449). Object creation calls `ScriptProxy.SetLogic` -> `GameObject.Init` / `OnStartup` / `OnCreation` /
  `OnLoad`.
- **Lot dispatch [verified, decompile].** `LotManager` (Sims3GameplaySystems `LotManager.cs` 811-818) subscribes one handler,
  `OnWorldEvent` (1826), to `OnLotAdded`, `OnLotRemoved`, `OnObjectLotUpdate`, `OnObjectPendingDestruction`,
  `OnObjectVideoStopped` and `OnObjectSoundMaterialUpdated`; `DispatchMessage` (2462) runs `UpdateObjectLot` (2412: lot change
  -> `RemoveObjectFromLot` + `AddObjectToLot`, same lot -> `InternalOnSetRoomAndLevel`), `RemoveObjectFromLot(destructed)`,
  `AddLot`, `RemoveLot` and `OnObjectVideoStopped` in place. Only the display-level messages post a `OneShotFunctionTask`.
- **Reachability.** Managed call graph (`game-copy/analysis/callgraph/index.json`, `tools/managed-callgraph.ts`): each
  subscription site pairs `add_*` with the delegate it subscribes; forward closure from the handlers, depth 9-10, overrides
  expanded for the first 3-6 hops; intersected with the 1427 swap rows of `docs/data/swap-stack-audit.csv`. Then a
  source-level call graph of `mods/ts3fixes/src` (hook body keyed by its class, static calls followed) from each reached hook to
  the heavy set: `CbPageIn`, `SpiBeforeSync` / `SpiSliceRest` / `PageInSlice` / `ClSlFlush`, `RcSliceFlush` / `RcOut`,
  `FpoBegin`, `.Destroy` / `DestroyObject`, `CreateObject`. The scripts stayed local (scratch); see the open items.
- **Native hooks.** ts3native (67 source files with detours; `node tools/hook-sites.ts`) calls into Mono only through
  `mono_runtime_invoke` at the script tick seams (`taskseam.cpp`: OneShotObjects and ScriptTick, the sim's own safe points),
  the JIT host (`monojit.cpp`) and the routing worker's managed planner calls (docs/18, worker host guarded). None of them runs
  inside a world event dispatch [inferred, comments and docs/18; not re-read in the disassembly here]. No native hook
  pages lots in by itself; heavy lot work starts only in managed code.

## 2. Results by entry family

Ratings: **crash-class** = a real EA chain reaches a heavy call of ours inside the native event and its gates pass in normal
play; **rare** = same shape, but the chain needs an unusual event; **unlikely** = the chain exists in the graph but the gate
(type filter, harness only, over-approximated virtual) stops it or the path is a graph artefact; **safe** = no heavy reach.
Every chain ends in the same choke point, `CbPageIn` (CloudedBorn.cs 1312), whose first step `SpiBeforeSync` may flush a
sliced page-in in flight, as in the 12-10 crash.

### 2.1 `OnObjectLotUpdate` (event 0x11, inside `0xC8AF30` under transform update / SetPosition / animation root motion) [verified path, docs/370 §203]

| Hook (file) | EA chain from `LotManager.UpdateObjectLot` | Heavy reach | Rating |
|---|---|---|---|
| `VnSim.SetLotHook` (CloudedVenues.cs) H8 | `Lot.Add/RemoveObjectFromLot` -> `Sim.InternalOnSetLotCurrent` | `VnDest` -> `CbFirst` -> `CbPageIn`; `CaArrive` -> `RcSliceFlushLot` | crash-class, **fixed** (`kCloudedArrivalDefer`) |
| `UdHooks.GoHomeHook` (UnloadDesim.cs 469) | same-lot branch -> `GameObject.InternalOnSetRoomAndLevel` -> `Sim.RoomChanged` -> `VisitSituation.OnSimLeavingLot` -> `Sim.MakeSimGoHome` | `BeforeEnter(sim.LotHome)` -> `CbFirst` -> `CbPageIn` | **crash-class** (a visitor walking off a lot, home clouded) |
| `AlLeaveHook.LeaveHook` (AptLeave.cs 243) | `Sim.RoomChanged` -> `VisitSituation.OnSimLeavingLot` | `RhLjEnter` -> `RhGate` -> `RhPageOwn` -> `CbFirst` -> `CbPageIn` | **crash-class** (same trigger, gate: lent job lot) |
| `RhHhSimHook.WorklotHook` (CloudedRabbitHoleHousehold.cs 951) | `AddObjectToLot` -> `Sim.LotChanged` (Sim.cs 53989) -> `IsScenarioForSetObjectWorklotBonus` (54001) | `RhHhLend` -> `RhHhDemand` -> `RhPageRows` -> `CbPageIn` | **crash-class** (every lot change of a household Sim with a parked job) |
| `RhHhLocHook.LocHook` | same, -> `Career.get_CareerLoc` | `RhPageRows` -> `CbPageIn` | **crash-class** (same trigger) |
| `CbAdvKeyHooks.CleanupHook` (CloudedSpecial.cs 438) | `Sim.InternalOnSetLotCurrent` -> `Lot.TryFailLocationOpportunity` (Sim.cs 53781) -> `Opportunity.Cleanup` | `CbAdvKeysDemand` -> `CbPageIn` (+ `DestroyObject`) | **rare** (a location opportunity failed by leaving its lot) |
| `RhLiveQueryHook.CountObjHook` | `Sim.InternalOnSetLotCurrent` -> `Lot.CountObjects<IGreetingCardPhotoBooth>` (Sim.cs 53728) | `RhCount` -> `RhqNarrow` -> `RhPageRows` -> `CbPageIn` | unlikely (photo booth is not a rabbit-hole type; narrow should drop it) [inferred] |
| `RhLiveQueryHook.GetObjectsHook`, `SpatialCacheHook.GetObjectsHook` | `Sim.RoomChanged` -> `LightGameObject.AutoLightsOn` -> `Queries.GetObjects` | `RhqStations` -> `RhqPageOne` -> `CbPageIn` | unlikely (lights, not stations) [inferred] |
| `VnQueue.InsertHook` (CloudedVenues.cs 223), `CcQueue.InsertHook` | `GameObject.InternalOnSetLotCurrent` -> `Sim.PushSwitchToOutfitInteraction` -> `InteractionQueue.InsertInteraction` | `VnDestOf` -> `CbFirst`; `RcSliceFlushLot` | unlikely (outfit switch targets the Sim itself) [inferred] |
| `VlParkHook.PickHook` (VehicleLeaks.cs 245) | `Sim.InternalOnSetLotCurrent` -> `CarOwnable.Park` (Sim.cs 53750) | none (reservation repair only) | safe |
| `WpSimHook.*`, `BSlUseHook` / `DrUseAddHook.AddHook`, `BuffAddHook`, `FestivalHiddenHook.CimHook`, `CmfHook` | various | none | safe |

`Sim.InternalOnSetLotCurrent` also invokes `sOnLotChangedDelegates` (Sim.cs 53788); subscribers of ours were not followed
(delegates are not in the graph) [open].

### 2.2 `OnObjectPendingDestruction` (native object destroy in progress) [path verified in decompile; firing context inferred]

`LotManager.RemoveObjectFromLot(destructed)` reaches nothing heavy of ours. The other handlers do:
`PlumbBob.OnObjectPendingDestruction` -> `SelectActor` -> `CheckForChangeInActiveHousehold` -> `Sim.OnBecameSelectable` /
`SetupSelectableSimManagers` -> `RhHhOppMgrHook.SetupHook` / `TargetHook`, `RhGateManagerHook.AcqHook`, `RhGateXpHook.XpHook`,
`RhGateStaticHooks.ActiveHook`, `RhqHelperHook.OfTypeHook`, `CbAdvKeyHooks.ListenerHook` / `MarkerLotHook` / `CleanupHook`,
`FhsLevelHook.XpHook`, `UdDescHook.InstHook` / `PosHook` (all -> `CbPageIn`). `PaperBoySituation.OnObjectPendingDestruction`
-> `Situation.Exit` -> `ServiceSituation.CleanUp` -> `Sim.MakeSimGoHome` -> `UdHooks.GoHomeHook`; `MapTagManager.RemoveTag`
-> `MtHooks.TargetHook` (`MtNeed` -> `CbPageIn`). Rating: **rare** (the selected Sim or a paper boy destroyed), same shape.

### 2.3 `OnLotAdded` / `OnLotRemoved` and object creation (inside EA's lot load / unload, so inside our own page-in or page-out)

`AddLot` / `RemoveLot` and the object `Init` / `OnStartup` / `OnCreation` / `OnLoad` overrides reach `CbLotHook.MoveInHook` /
`MoveOutHook`, `RhGateSimHook.CreateHook`, `RhGateHouseholdHook.AddHook`, `RhHhSchoolHook.AssignHook`,
`RhHhSimHook.GradHook`, `RhLiveLocHook.LocHook`, `RhqHelperHook.OfTypeHook`, `MiniHomeLotHook.SetLotHook`, `IpSimHook`,
`SpawnFixHook`, `NcCarHook` and the jig / pole `StartHook`s (-> `CbPageIn` through `RhGate` / `RhHhLend` / `CbFirst`), and
`PhoneGiveHook` / `InvNotYetHook` (`Destroy`). A page-in requested there is a lot load nested in a lot load. Rating: **rare**
[inferred]: our page-in counts the objects it makes as ours (`sCdOwn`), but no general re-entry refusal in
`CbPageIn` was found; whether EA fires `ScriptProxy.SetLogic` synchronously from its native create during `0xC70320` is not
re-read here.

### 2.4 Route callbacks, synchronous SACS events, VFX, camera

- Route callbacks: `LearnToDriveSkill+LearnToDrive.RouteCallbackGoHome` -> `Route.Plan` / `ReplanFromPoint` ->
  `RouteBackoffHook.PlanHook` -> `LfsAfterPlan` -> `VnRoute` -> `VnDest` -> `CbPageIn`: **rare** (driving lessons; route
  callbacks fire from the native route follow [inferred]). The `Toilet` callbacks' chains run through over-expanded virtuals
  (`BBallHoop.get_InUse`): graph artefacts, unlikely.
- SACS synchronous events: `SingerCareer+PerformSong.AnimationFinishedCallback` -> `XpBasedCareer.UpdateXp` -> `LevelUp` ->
  `RhGateXpHook.XpHook` / `FhsLevelHook.XpHook` -> `CbPageIn`: **rare** (singer level-up on a song end). The other SACS chains
  pass `InteractionInstance.RunInteraction` (virtual over-expansion): unlikely.
- VFX `OnEffectFinished`, camera events: unlikely / safe.

## 3. Recommendation: one shared native-event gate in `CbPageIn` (not built; budget)

Every crash-class and rare chain ends in `CbPageIn`, and `CbPageIn` already has a deferral queue: `sCbAfterFlush`
(`RecloudCore.AfterFlush`, drained once a frame by `CbAfterFlushStep` in `CbStep`, skipping lots already paged by another path).
So one helper fixes the class, no per-hook copies:

1. `sCbNativeEv` depth counter, raised around the EA handler by one swap on `LotManager.OnWorldEvent(object, EventArgs)`
   (covers 0x11, pending destruction, lot added / removed, video stopped), plus `PlumbBob.OnObjectPendingDestruction` and the
   route-callback and SACS-synchronous dispatchers if the rare rows matter (`StateMachineClient.OnSynchronousEvent` lives in
   SimIFace: check that the swap mechanism reaches it).
2. At the top of `CbPageIn`, before `SpiBeforeSync`: in a native event and not a harness arm -> `sCbAfterFlush.Defer(id, why +
   " native-event")`, one counter, return false (the existing "not in yet" answer every caller already handles). The same
   check in front of `RcSliceFlush` and `FpoBegin` callers outside `CbPageIn`.
3. Switch `kCloudedNativeEventDefer` (default on, crash guard); pure predicate next to `CloudedVenuesCore.ArrivalDefers` with
   cloudinggates cases and mutants. Household / selected / unknown scope: the page-in lands at the next `CbStep` (one frame),
   the same rule accepted for H8 in docs/370 §203; return-value readers (`RhCount`, `RhHhLend`, `BeforeEnter`) get their existing
   not-paged answer for that one call.
4. Then `kCloudedArrivalDefer` becomes a special case of it (keep it: H8's `CaArrive` / `FpoDirtyArrive` order stays).

## 4. Open items

- Promote the two scratch scripts (entry-handler closure, mod-source heavy reach) into `tools/native-reentry-audit.ts` with a
  self-check, so new hooks get the same gate check.
- `sOnLotChangedDelegates` and other delegate subscribers of ours inside these events (delegates are not followed).
- Verify in Ghidra that `OnObjectPendingDestruction`, `OnLotAdded` / `OnLotRemoved` and route callbacks fire synchronously
  from frames that keep pointers (only `0x11` is verified, docs/370 §203).
- Gates of the crash-class rows (`BeforeEnter`, `RhHhLend`, `RhGate`) were read as reachable, not proven to pass in a given
  save; a repro: NPC visitor walks off a lot whose home is clouded (`UdHooks.GoHomeHook` inside 0x11).

## 5. Built 2026-12-10 (branch `bugfix/clouded-native-event-defer-1210` off 3f4c32a3a, build `ts3fixes.native-defer-1210`, NOT RUN in game)

Switch `kCloudedNativeEventDefer` (default ON, crash guard; harness arms `sVnTeleArm` / `sCaArm` keep the in-place order). Counters
[6176] deferred (page-in and flush asks held back), [6177] run (held asks that ran at `CbStep`). Probe line (first 50):
`cloudedborn: native-defer kind=pagein|flush lot=0x... depth=N`.
- One swap on `LotManager.OnWorldEvent(object, EventArgs)` (public static, verified in the decompile): `NevWorld.EventHook` raises a
  plain-static depth counter (`CloudedVenuesCore.NativeEvDepth`, no `[ThreadStatic]`) and lowers it in `finally`, so a throwing
  handler cannot leave the gate on. Nesting counts.
- `CbPageIn`: inside an event, a lot that is clouded, mid-drop (`RcSlicing`) or the sliced page-in in flight is queued in
  `sCbAfterFlush` (`why + " native-event"`) before `SpiBeforeSync` / `RcSliceFlush` and answers false (the existing not-in-yet
  answer). A lot that is not born and not mid-drop answers true as before, without finishing another lot's sliced page-in there.
  The queue drains one per frame in `CbStep`; household / selected / unknown-scope Sims get the page-in at the next `CbStep`, no refusal.
- `RcSliceFlushLot` (callers `CaArrive`, the venue interaction hooks): queued per lot (cap 256), flushed by `NevStep` in `CbStep`
  before the after-flush drain. `RcSliceFlushAny` (save / quit) is never inside a world event: unchanged.
- `FpoBegin` is reached only through `RcOut`, whose callers are the recloud ops and unit steps (`RcStep`, harness, `CloudedRecloudUnit`),
  none from a hook inside a world event [verified, grep of every `RcOut(` call]: no guard added there.
- `kCloudedArrivalDefer` stays (H8's `CaArrive` / `FpoDirtyArrive` order); the new gate also covers a venue page-in H8 would have run.
- Pure predicate `CloudedVenuesCore.NativeEventDefers` + `NativeEvDepth`; cloudinggates cases: switch on / off, harness arm, depth 0 / 1 / 3
  for each audited caller (GoHomeHook, LeaveHook, WorklotHook, LocHook, CleanupHook), nesting, exception in a handler resets depth,
  Leave never below 0; 8 core mutants + 6 shape pins.
- Not done: `tools/native-reentry-audit.ts` (the two scratch scripts are not in the worktree); `clouded-objdiff.ts` does not exist on this
  base, so no regex case for the probe line; `PlumbBob.OnObjectPendingDestruction`, route-callback and SACS dispatchers are not swapped
  (rare rows; the `OnWorldEvent` swap covers the pending-destruction event only where it is the LotManager handler).
- Run needed: repro of a visitor walking off a lot whose home is clouded (`GoHomeHook` inside 0x11): `native-defer kind=pagein` > 0 and
  no crash. Correctness queue not written here (no game run allowed).

## 6. Repro + correctness queue (2026-12-10, lane B2, harness only, NOT RUN; branch `test/native-defer-repro-1210` off dev `merge/clouded-cost-1208v` de0c4f511)

The §5 "run needed" repro, written; no game run.
- Repro `clouded-native-defer-sv` (tools/harness/repros.json): Sunset Valley, first-visit mark + Play (copy of the `clouded-rhskip-sv` game steps), then `pick_sims` (8 adult townies), `npc_home_recloud choose` (picked:1 = an NPC of another household, not selectable, own home lot that is not the household's), `setup_sims` onto the household lot (EA Teleport Me Here, autonomy off: `Sim.LotChanged` makes its `VisitSituation`), `npc_home_recloud recloud` (harness op `recloud:0x<home>` while the visitor is away; polled with `recloud-poll`), then `sim_visit_lot how=goto lot=far autonomous=false` so it walks off: `VisitSituation.OnSimLeavingLot -> Sim.MakeSimGoHome -> GoHomeHook` inside event 0x11 [inferred from the §2.1 chain, not seen live]. NPCs only; household Sims never named (the new ts3agent command `npc_home_recloud` refuses household, selectable and unreadable-scope Sims, and lot-less ones, with an error, never a force).
- New ts3agent command `npc_home_recloud {phase: choose|recloud, sim?}` (ReproHandlers.cs): test-only, calls `Ts3Fixes.Fixes.CloudedBornCheck("recloud:0x<home>")` by reflection. Agent package `ts3agent.package.native-defer-repro-1210` (1208v agent tree + this handler, registered in builds.json, sha256 d70e4514...).
- Queue `tools/harness/queues/clouded-native-defer-1210.json`, one job `sv-clouded-native-defer-1210`, `rewind: auto` (one job: fresh start), set 1208v (asi / ini / ts3fixes main `clouded-cost-1208v`, which includes `89efc5f0f`; version read-back `0.36.335-cc1208v`, switch read-back `kCloudedNativeEventDefer`), `scriptErrorsMax 0`. logRequire: `recloud out lot=` (early step check), `native-defer kind=pagein lot=0x.. depth=[1-9]` (early check 60 s after the walk-off), switch line. logForbid: the clouded crash / fault set of the 1208v sweeps plus `clouded-desim: household-touched` and `cloudedborn: household-born lot=` (household untouched). Harness arms `sVnTeleArm` / `sCaArm` stay off (they keep the in-place order).
- Hollow rule: if EA leaves the Sim by a script `MakeSimGoHome` (depth 0) the page-in runs in place, no native-defer line, and logRequire FAILs: read the job as HOLLOW (trigger missed), not as a defect of the defer. Then add a second trigger (autonomous leave at the end of a visit) before judging.
- Merger: the job carries `pinReason` (agent package); when the next agent build merges `test/native-defer-repro-1210`, repin it to that set and drop `pinReason`.
