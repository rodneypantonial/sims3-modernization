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

## 6. Follow-up audit 12-10: native firing context of the §2.2 / §2.4 dispatchers (static only, nothing built or run)

Question: do `PlumbBob.OnObjectPendingDestruction`, route callbacks and synchronous SACS events run synchronously inside native
frames that keep raw pointers or iterators after the managed call (the 0x11 hazard class gated by `kCloudedNativeEventDefer`)?
Method: Ghidra headless (read-only, `game-copy/ghidra`) plus a capstone byte scan of `game-copy/bin/TS3W.exe` (Steam 1.67) for
`E8`/`E9` rel32 and absolute references, decompile reads for the managed side. Scripts stayed in the session scratchpad (§4 open item).

### 6.1 Event fire table [verified]

`World_FireEvent 0x78F2B0` (cdecl: result, event id, argv, argc; handler table `0x11D6A78 + id*0x24`; calls script host slot `+0x134`
or `+0x138`, no queue) has 75 direct call sites, each with an immediate event id. Relevant ones: `0x11` only from `0xC8A290`
(`0xC8A346`), `0x13` `OnObjectPendingDestruction` only from `0xC8A3F0` (`0xC8A473`), `0x39` `OnRoutingEvent` only from `0x791510`
(`0x791B7C`), `0x3A` only from `0x796580` (`0x79674D`). Enum order from `WorldEvent.cs` (SimIFace): 0x11 = index 17, 0x13 = 19, 0x39 = 57.

### 6.2 `OnObjectPendingDestruction` (0x13): fired from the native destroy, before the erase [verified]

- Native chain: `ObjectService_DestroyById 0x939420` takes a reference on the object (`lock xadd [obj+4]`, `0x939458`), then fires
  object event 5 through `GlobalHandlerChain 0x936C90` (`0x939461`); the registration routine `0xC8B2D0` (it also registers the lot-tracker handlers `0xC8A580`, `0xC8B240`, `0xC8B2A0`) registers `0xC8A5B0` for object
  event 5 (`ObjectEvents_Register 0x936BC0`, push at `0xC8B329`); `0xC8A5B0` gets the lot-tracker component (`0x935770`, type
  `[0x11ECF08]`) and calls `0xC8A3F0` (`0xC8A5CE`), which fires world event 0x13 (`0xC8A473`) only for objects whose
  `[obj+0x2C] & [0x11E90F8]` is set (`0xC8A40C`). Neither `0xC8A3F0` nor `0xC8A5B0` has an analysed xref in the Ghidra project (rel32
  in code Ghidra never made a function); the byte scan finds them. This refutes docs/88 §2 "no handlers registered for events 5/6".
- Managed side [verified, decompile]: all subscribers of 0x13 share one dispatcher, `World.OnObjectPendingDestruction(ulong, ulong)`
  (SimIFace `World.cs` 1823, registered by `RegisterCallbackMethod` at 1588), which invokes the multicast
  `sOnObjectPendingDestructionEventHandler`: `LotManager.OnWorldEvent` (LotManager.cs 816), `PlumbBob.OnObjectPendingDestruction`
  (PlumbBob.cs 489 / 492), `PaperBoySituation` (187 / 221), `AcademicSituationBase` (197 / 242), `PieMenu` (50 / 311). So the §5 swap on
  `LotManager.OnWorldEvent` does **not** cover PlumbBob or PaperBoy: they are separate delegates in the same multicast.
- Frames held after the managed call [verified]: `0xC8A3F0` only stack locals; `0x936C90` the raw handler node `esi` (static nodes,
  never removed by script [inferred]); `0x939420` the referenced object (safe), then owner removal (`[obj+0x30]` vtable `+0x3C`),
  `0x938CA0`, `0x938D00` erase, event 6. Callers of `0x939420` (18 rel32 sites): lot owner unload loops `0xC71310` / `0xC71A90`
  (`0xC7132B`, `0xC71B81`) and `Animation_DrainDeferred 0x571A50` (`0x571AB4`) re-read begin / end every pass (pop-back, re-entry
  tolerant); `0x84CE30` (`0x84CEA4`, locomotion effect list `this+0xA4`) keeps the raw list node `edi` across the destroy (hazard if a
  handler changes that list); `IC_Simulator_DestroyObjectImpl 0x76D120` is called from managed `Simulator.DestroyObject`, so a page-in
  there nests inside whatever managed frame destroys (our own page-out and recloud destroys included).
- Verdict: **needs gate: yes** (rare trigger: selected Sim or paper boy destroyed; nested page-in inside a native destroy or inside our
  own destroy loop). Gate at the shared dispatcher `World.OnObjectPendingDestruction`, not at `LotManager.OnWorldEvent`.

### 6.3 Route callbacks (0x39 / 0x3A): fired from locomotion with raw agent pointers and a held lock [verified]

- Managed chain [verified, decompile]: `World.OnRoutingEvent` (World.cs 2231, `RegisterCallbackDelegate`, 1632) -> the
  `OnRoutingEventCallback` multicast -> `LotManager.OnRoutingEventHandler` (LotManager.cs 768, added at 852) ->
  `RoutingComponent.RoutingDelegate` (RoutingComponent.cs 1058) -> `SteeringAdaptor.HandleRouteEvent` (SteeringAdaptor.cs 155, added
  at 42) -> `CallRouteCallbacks` -> `Route.EvaluateCallbacks` (SimIFace Route.cs 1418) -> `RouteCallbackEntry.Execute` -> the callback.
  All synchronous, no task or queue. This resolves docs/82 §1 open item "managed receivers of 0x39 / 0x3A" (was name-only inferred).
- Native chain: route listener vtable `0x10047CC` slot 8 `0x7521B0` takes `Lock_Acquire 0x4E16F0` on `listener+0xB0` (`0x7521DD`),
  fires 0x39 through `0x791510` (`0x752405`) and only then releases the lock through the saved pointer (`0x75240A`, `0x752411`): the
  lock (recursive critical section) is held across the managed callbacks. Reached from the steering behaviour
  `ObstacleAvoidance 0x847390` (agent vtable `+0x64` at `0x8476AD`); 0x3A from `Locomotion_UpdateAgent 0x957210` (agent `+0x60` at
  `0x9573DB` -> `0x74B280` -> `0x796580`). `Locomotion_UpdateAgent` reads its raw agent (`esi`, not referenced) after the behaviour
  returns (`+0xC8`, `+0xE4`, `+0x10C`, `+0x94`, path link `+8`) and after 0x3A releases two referenced helpers only.
  `Locomotion_Update 0x83CED0` walks the intrusive agent list with the next cursor kept in the manager (`[mgr+0x48]`, `0x83CF3D`) and a
  fixed end sentinel; whether agent removal advances that cursor is not read [inferred: the member cursor exists for that].
- Hazard: a page-out or de-instantiate inside a route callback that frees the routing Sim's agent leaves `0x957210` on a freed agent;
  a page-in that plans routes on the routing worker while this thread holds `listener+0xB0` can wait on that lock [inferred].
- Verdict: **needs gate: yes**. Swap point: `LotManager.OnRoutingEventHandler(object, OnRoutingEventArgs)` (public static, two args;
  covers every EA route callback; the 16-argument `World.OnRoutingEvent` is the alternative that also covers mod subscribers).
  Per-tick hot path: the swap must stay a depth increment plus a `try/finally`.

### 6.4 Synchronous SACS events: fired from the SACS driver loop with a cached iterator [verified]

- Native chain: SACS driver update `0x804580` -> `0x801D90` (5 call sites in `0x804580`; 26 direct overall) -> walker queue push
  `0x742710` (`0x801E51`), which calls the script host slot `+0x134` (`0x7428B0`) when the queue delegate `[queue+8]` is set.
  `0x742710` and `0x801D90` keep only the referenced event object after the call (release at `0x7428F5`, `0x801E62`).
  `0x804580` keeps its raw `this` (`esi`, not referenced) and, in the loop `0x8046A1`-`0x80473E`, a raw element pointer `ebx` and a
  cached end `ebp` of the vector `[this+0x10]`..`[this+0x14]` across `0x801D90` (`0x8046F2`, `0x80472E`); after the call it reads
  `[esi+0x3C]`, `[esi+0x40]`, `[esi+0x140]`, `[esi+0x11C]`.
- Managed side [verified, decompile]: `EventQueue.OnNativeEvent` (ScriptCore EventQueue.cs 66) runs `PermissiveOnEvent` and, if
  set, `OnEvent` synchronously before it would enqueue; `StateMachineClient` sets `PermissiveOnEvent = OnSynchronousEvent`
  (StateMachineClient.cs 206, 1385) whenever a synchronous script-event handler exists (10 gameplay files register one, e.g.
  `SingerCareer`, `Sim`, `InteractionInstance`, `JumpOnObject`, `BoxStall`).
- Hazard: a handler that resets or destroys the actor, or changes the state machine's actor list, leaves the `0x804580` loop on stale
  `ebx` / `ebp` [inferred: which vector `[this+0x10]` is was not named].
- Verdict: **needs gate: yes** (rare: the §2.4 singer level-up chain). Swap point: `EventQueue.OnNativeEvent` (ScriptCore, private
  instance; covers both the permissive and the `OnEvent` synchronous paths) or `StateMachineClient.OnSynchronousEvent` (SimIFace,
  private instance; narrower). Both classes are already swap targets in ts3fixes (`SmcSetActor.cs`), and `Patch` binds non-public
  members (Fixes.cs 3269).

### 6.5 EA 1.69 mapping (only rows already in the repo maps)

`0x78F2B0` -> `0x790440`, `0x847390` -> `0x845DB0`, `0x957210` -> `0x957920` (`docs/data/sigmap-ea169.json`), `0x939420` ->
`0x9397E0`, `0x84CEA4` -> `0x84BAE4`, `0x571AB4` -> `0x5713E4` (`ea169-clouded-addr-map-1208.csv`). Not mapped: `0xC8A3F0`, `0xC8A5B0`,
`0x7521B0`, `0x791510`, `0x804580`, `0x801D90`, `0x742710`. The gate is managed only, so it needs no EA address.

### 6.6 Result and next step

All three dispatchers run synchronously from native frames that keep raw state after the managed call; all three need the gate.
The fix is to move the depth counter from `LotManager.OnWorldEvent` to the shared dispatchers (World event statics for 0x11 / 0x13 /
0x0D / 0x0E, `LotManager.OnRoutingEventHandler`, `EventQueue.OnNativeEvent`). Build brief: `docs/handoff/native-reentry-followup-1210.md`.
Ledger §782 follow-up rows. Open: whether `Patch` on a `RegisterCallbackMethod` target is reached when native invokes it by method
lookup (`0x7896D0` + slot `+0x138`) [inferred yes: the swap replaces the method's code, not the delegate]; the vector at SACS
`[this+0x10]`; agent removal vs the `[mgr+0x48]` cursor.

## 7. Built 2026-12-10: the §6 gate at the shared dispatchers (branch `feature/native-reentry-gate2-1210`, build `ts3fixes.native-reentry-gate2-1210`, NOT RUN in game)

- **Does the swap reach native callers? Yes [verified, disassembly]**: `World_FireEvent 0x78F2B0` calls host slot `+0x138` (`0x78F363`) =
  `0xD7D2F0`, which resolves the registered type + method name to a MonoMethod (`0xD7C660`, `0xD7D53A`) and calls `mono_runtime_invoke
  0xEA1090` (`0xD7D5AC`). `Patch` rewrites that MonoMethod in place and keeps its name, so the lookup finds the hook body. Delegate
  targets (route handlers, `EventQueue.OnNativeEvent`) go through the MonoMethod the same way. Condition: target not compiled at
  tuning time (Patch refuses and logs; the fallbacks bind then).
- **Swaps** (`CloudedVenues.cs`, same switch `kCloudedNativeEventDefer`, default as §5): World `OnObjectLotUpdate`,
  `OnObjectPendingDestruction` (0x13), `OnLotAdded`, `OnLotRemoved`, `OnObjectVideoStopped`; `LotManager.OnRoutingEventHandler`,
  `OnRoutingEvent_ObstaclesEncountered_Handler`; `ScriptCore.EventQueue.OnNativeEvent` (SACS). Fallbacks: `LotManager.OnWorldEvent` (only if
  0x11 or 0x13 failed), `StateMachineClient.OnSynchronousEvent`. Hook = `NativeEvDepth.Enter(src)` / try / finally `Leave(prev)`, nothing
  else (hot path). Log line `cloudedborn: native-gate bound=...`; probe lines carry `src=`.
- **Counter** [6206] (`fixes-6206`): defers raised by the extended sources. Harness op `CloudedBornCheck("nevforce:world13|video")`.
- **Audit tool** `tools/native-reentry-audit.ts` (+ `--self-check`, 6 mutants killed): managed call chains from each native dispatcher to
  heavy work. Real run: 44 chains, 0 FAIL, 2 REVIEWED (both from `OnRoutingEvent_ObstaclesEncountered_Handler` via overrides).
- **Selftest** `tools/selftest/cloudinggates`: 10 sources x depth / nesting / exception; 120/120 core mutants killed; shape and signature pins.
- **Queue** `tools/harness/queues/clouded-nevgate-1210.json` (correctness, BP, repro `clouded-nevgate-bp`, not started). Dry-run clean; 4 WARNs
  on regexes over run-time-joined strings (not checkable offline).
- **Pre-mortem**: Patch refused on a compiled target (`EventQueue.OnNativeEvent` if a queue fired before tuning): bound line lacks `sacs`,
  fallback `sacs-smc` binds, and the queue's bound regex FAILs on purpose.
- **EA 1.69**: managed only, no address involved.

## 8. Repro + correctness queue (2026-12-10, lane B2, harness only, NOT RUN; branch `test/native-defer-repro-1210` off dev `merge/clouded-cost-1208v` de0c4f511)

The §5 "run needed" repro, written; no game run.
- Repro `clouded-native-defer-sv` (tools/harness/repros.json): Sunset Valley, first-visit mark + Play (copy of the `clouded-rhskip-sv` game steps), then `pick_sims` (8 adult townies), `npc_home_recloud choose` (picked:1 = an NPC of another household, not selectable, own home lot that is not the household's), `setup_sims` onto the household lot (EA Teleport Me Here, autonomy off: `Sim.LotChanged` makes its `VisitSituation`), `npc_home_recloud recloud` (harness op `recloud:0x<home>` while the visitor is away; polled with `recloud-poll`), then `sim_visit_lot how=goto lot=far autonomous=false` so it walks off: `VisitSituation.OnSimLeavingLot -> Sim.MakeSimGoHome -> GoHomeHook` inside event 0x11 [inferred from the §2.1 chain, not seen live]. NPCs only; household Sims never named (the new ts3agent command `npc_home_recloud` refuses household, selectable and unreadable-scope Sims, and lot-less ones, with an error, never a force).
- New ts3agent command `npc_home_recloud {phase: choose|recloud, sim?}` (ReproHandlers.cs): test-only, calls `Ts3Fixes.Fixes.CloudedBornCheck("recloud:0x<home>")` by reflection. Agent package `ts3agent.package.native-defer-repro-1210` (1208v agent tree + this handler, registered in builds.json, sha256 d70e4514...).
- Queue `tools/harness/queues/clouded-native-defer-1210.json`, one job `sv-clouded-native-defer-1210`, `rewind: auto` (one job: fresh start), set 1208v (asi / ini / ts3fixes main `clouded-cost-1208v`, which includes `89efc5f0f`; version read-back `0.36.335-cc1208v`, switch read-back `kCloudedNativeEventDefer`), `scriptErrorsMax 0`. logRequire: `recloud out lot=` (early step check), `native-defer kind=pagein lot=0x.. depth=[1-9]` (early check 60 s after the walk-off), switch line. logForbid: the clouded crash / fault set of the 1208v sweeps plus `clouded-desim: household-touched` and `cloudedborn: household-born lot=` (household untouched). Harness arms `sVnTeleArm` / `sCaArm` stay off (they keep the in-place order).
- Hollow rule: if EA leaves the Sim by a script `MakeSimGoHome` (depth 0) the page-in runs in place, no native-defer line, and logRequire FAILs: read the job as HOLLOW (trigger missed), not as a defect of the defer. Then add a second trigger (autonomous leave at the end of a visit) before judging.
- Merger: the job carries `pinReason` (agent package); when the next agent build merges `test/native-defer-repro-1210`, repin it to that set and drop `pinReason`.

## 9. Built 2026-12-11: our own destroy loops raise the gate depth (branch `feature/clouded-reentry-cpark-1211`, build `ts3fixes.package.clouded-reentry-cpark-1211`, NOT RUN in game)

Switch `kCloudedDestroyGate` (Instantiator.cs, ON like every clouding switch since 12-10; needs `kCloudedNativeEventDefer`). Counter 6271 `kDgDeferred` (a page-in or flush deferred while `ourdestroy` was the innermost source; also counted in 6206 extended).

- Static result [verified, byte scan + capstone, Steam 1.67 TS3W.exe]: `ObjectEvents_Register 0x936BC0` has 113 rel32 call sites. Event 5 handlers: `0xC8A5B0` (push at `0xC8B329`, reaches `World_FireEvent 0x78F2B0` via `0xC8A5CE -> 0xC8A473`, event 0x13) and `0x944250` (reg `0x944B83`; component cleanup via `0x935770`, `0x862980`, `0x9441F0`, no call to `0x78F2B0` nor host slot `+0x134/+0x138` within 5 levels of direct calls). Event 6 handlers `0x942DD0`, `0x9495B0`, `0x94A500`, `0x94EA70`, `0x95B6A0`, `0x94F5A0`: none reaches managed dispatch (depth 4). So the native destroy's only managed entry is 0x13, gated by §7. [inferred] indirect (vtable) calls were not followed; managed `Dispose` runs at the next script tick (V-631-10), not nested.
- The remaining nesting is our own managed destroy loops: EA's `Sim.Destroy`, situation exits and map-tag removal run synchronously before `base.Destroy` [inferred from the decompile paths of §2.1, not seen live]. Each loop now raises `sCbNativeEv` with source `ourdestroy` (`CloudedReentryCore.DestroyEnter / DestroyLeave`): born sites `CbClearEnsure`, `CbDropArchTwins`, `CbWbdLateKill`, `CbWbdSweep` via `CbDestroyGated`; `RcSliceTick` around its drop loop (leave in the existing finally); `FpoKillAfterPageIn`. A `CbPageIn` / flush asked inside waits for the next `CbStep` (`NevDefers`, same path as §5 / §7).
- Household: unchanged decisions. The gate only moves a page-in one frame later; it skips nothing and decides nothing per Sim, so household, selected and unknown-scope Sims get the same page-in, one frame later (the §3 accepted rule). No `HhExempt` site: nothing realistic-only is lifted.
- Tests: `tools/selftest/cloudinggates` area VEN (CloudedReentryCore.cs added): off raises nothing (also inside world13: the event's depth untouched), on raises depth 1 with source `ourdestroy`, Leave restores, nested inside world13 restores world13; 7 core mutants killed; shape checks pin the four born sites through `CbDestroyGated` with its finally and the `RcSliceTick` leave in the finally. `tools/selftest/frozenpageout` pin moved to the gated kill line.
- Queue `tools/harness/queues/clouded-destroy-gate-1211.json` (NOT RUN, not armed): repro `clouded-destroy-gate-sv`, Sunset Valley, NPCs only: the §8 visitor walks to a far community lot, its home is clouded again there, then the community lot is re-clouded under it (new test-only phase `npc_home_recloud recloud-here`, refuses the household home / household-owned lots; agent `ts3agent.package.clouded-reentry-cpark-1211`). Pass: `native-defer kind=pagein ... src=ourdestroy` >= 1, switch read-backs, scriptErrorsMax 0, household-touched / household-born 0. Hollow rule: no `src=ourdestroy` line = EA de-simmed the visitor by its own fade outside our loop (trigger missed), not a defect.

### 9.1 Static review (diff vs this section)
- Every `Destroy()` in the four born loops goes through `CbDestroyGated` (shape check counts 4); the try/finally leaves on an exception.
- `RcSliceTick`: `dg` is taken before the drop loop's try and left in the existing finally after `sMgOwn--` and the ring record; `FpoKillAfterPageIn` gets its own try/finally.
- Off: `DestroyEnter` returns null and `DestroyLeave(null)` does nothing (selftest: also inside world13).
- `NevDeferPageIn` / `NevDeferFlush` count 6271 when the innermost source is ours; the `ExtendedSrc` pin line kept its neighbour.

### 9.2 Pre-mortem
- A page-in asked inside our loop now answers "not in yet" for one frame; a reader that needed the lot that frame takes the accepted §3 path.
- A destroy that throws leaves the gate in its finally; a throw between `DestroyEnter` and the try (none: one statement) would leak depth until the next world reset.
- The trigger may be rare in play (EA's fade de-sims visitors outside our loop): the queue can be HOLLOW; 6271 stays 0 then.

## 10. Built 2026-12-11: Central Park re-clouds after EA's venue placement (same branch and build, NOT RUN in game)

Switch `kCloudedEpVenueRecloud` (ON, clouding rule). Counters 6272 handed, 6273 out, 6274 refused / stays in.

- On a new game the B4 EP-venue targets are kept loaded at the mark (`CloudedCore.EpMarkKeep`: EA rebuilds them in `PlaceRequiredEPVenues`); in Sunset Valley that is Central Park `0x7D6F001A00D62480`. Before this they stayed paged in for the whole session.
- `CbMark` records the kept ids (`sEvrKept`, cleared at each mark; `sEvrPlacing` = this mark ran on a placing load). `CbEpVenueHook.RequiredHook` calls `EvrQueue()` after `RequiredOrig()` (EA's placement returned), once: the kept list moves to the queue and is cleared. `CbStep` calls `EvrStep()` before `ScStep` / `RcStep`: once the game is live, no save runs and `sRcJob` is free, it hands `recloud:0x<id>` to the re-cloud job. `RcOut` keeps every household / selected / unknown-scope refusal; nothing is forced.
- Shared re-cloud job: `sRcJob` is also taken by the save-complete feed (`ScStep`), the born second pass, lane B's auto trigger (`feature/clouded-recloud-trigger-1211`) and harness ops (`recloud-poll` refuses "busy"). `EvrStep` hands only when `sRcJob` is null (waits otherwise, never drops), remembers the op string it handed, and judges the end with `CloudedReentryCore.EpAfter`: our op still running = wait; the lot clouded (`CbIndex` / `RcIsOut`) = out; another op holding `sRcJob` = our answer was lost, hand again once, then "stays in"; else `SaveAllCore.After` on the answer (retry for "(retry)" answers within 60 s with the job's own gap). No change in CloudedRecloud.cs for this part (fold-friendly).
- No loop: the kept list is filled only by the mark and emptied by the one `EvrQueue`; a lot is handed again only on a "(retry)" answer (60 s cap) or one lost answer. A festival-due Central Park paging straight back in (`special due`) is accepted (EA needs it); nothing re-queues it. At most one re-cloud attempt per Play.
- Tests: cloudinggates VEN truth tables for `EpQueue` (16 rows + negative kept), `EpHand` (16 rows + due edge) and `EpAfter` (wait / lost once / lost twice / free answers); 14 core mutants killed; shape checks: `RequiredHook` calls `EvrQueue` right after `RequiredOrig`, `CbStep` calls `EvrStep` before `ScStep` and `RcStep`.
- Queue `tools/harness/queues/clouded-epvenue-recloud-1211.json` (NOT RUN, not armed): repro `clouded-epvenue-recloud-sv` (new game on Sunset Valley, Play, 90 s at normal speed). Pass: `ep-venue recloud queued=[1-9]`, `ep-venue recloud lot=0x7D6F001A00D62480 out`, at most one answer line for that lot (no loop), no `answer lost to`, switch read-backs, scriptErrorsMax 0, household untouched.

- Changed 2026-12-19 (clouding-recloud-slot-1219, not run in game): the lost-answer rule above is replaced. The answer is kept per op (`JobAnswers`, `RcAnswerOf`) and every queue (ep-venue, save-complete, second pass, houseboats, stone, trigger) reads its own. A due ep-venue lot goes before the next second-pass lot (`SecondYields`, 60 s maximum per second-pass lot); the second pass runs in the venue lot's retry gap. Time a due venue lot waits behind another job is given back to its 60 s retry limit, 60 s at most (`GiveBack`). Counter 9580: answers read after another job had taken the slot. "answer lost to" now means a job that ended with no answer (world quit).

- Changed 2026-12-20 (bugfix/savematrix-slot4-1220, build `ts3fixes.package.savematrix-slot4-1220-ea169`, not run in game): a save cancels a frozen re-cloud (`REFUSED frozen lot cancelled (save)`, design: restart after the save), but `SaveAllCore.After` counted it as final and `EvrStep` never handed the lot again (job sv-save-epvenue-pending-slot, venue lot stayed loaded, no data loss). `CloudedReentryCore.EpSaveCut` re-hands it after the save, at most 3 cuts per lot, wait clock restarted; counter 9586; `(household)`/`(off)` cancels stay final. cloudinggates 176/176, 25/25 mutants. Queue `save-matrix-recloud-slot-rerun5-1220`.

### 10.1 Static review (diff vs this section)
- `EvrQueue` runs inside the `RequiredHook` try after `RequiredOrig()`; its own try logs a throw and never skips EA's placement.
- `EvrStep` returns before any work while `sRcJob` holds our op; it never writes `sRcJob` while another op holds it (`EpHand` jobFree).
- `sEvrFirst` / `sEvrLost` reset only on a fresh lot (`sEvrDue == 0`), so the 60 s retry cap and the one lost-answer retry span the retries of that lot.
- World reset: the mark clears every field; a world change mid-op leaves `sEvrRunning` until the next mark clears it (the re-cloud job itself is cleared by the world reset in CloudedRecloud.cs).

### 10.2 Pre-mortem
- EA's placement may not return on loads where `ShouldPlaceRequiredEPVenues` is true but the hook is not bound (EA 1.69 binding): no queue line, the park stays in (today's behaviour).
- Central Park can be refused by `RcOut` (a household Sim near it on a new game): "stays in", counted 6274; correct, not a defect.
- A harness op that reuses the exact string `recloud:0x7D6F001A00D62480` while ours runs is read as ours (same op, same answer).
- The festival page-in right after the re-cloud costs one page-out + page-in on a new game.

## 11. Gap B rerun 1: gapb-sitkeep re-cloud step and gapb-liveness force ops (2026-12-19, `bugfix/gapb-sitkeep-liveness-1219` off 75a37317a, build `ts3fixes.package.gapb-rerun-1219-ea169`, NOT RUN)
Queue clouding-gap-b-1219 (EA) gave two hollow jobs; detail in docs/handoff/gapb-sitkeep-liveness-1219.md.
- gapb-sitkeep: the re-cloud step was a plain `recloud:` with a 60 s until; a HouseParty guest routing near the lot refuses it by design. The step is now `recloud_free` (maxS 180). No fix code changed.
- gapb-liveness: 40 sim hours at fast speed ended with `held=0`, no community lot with EA demand near the viewers, so `short` grew and no wake or draw happened [verified: the hour lines, the far census]. Test-only `LivenessOp("floor-force")` (one G1 wake now: first idle T4 record LgT4 would wake, venue from LgVenue else the nearest community lot that is not out) and `LivenessOp("visit-force")` (the day's G2 draw made now, planned due now). No switch added or changed; both refuse unless `LivenessCore.ForceMay` holds (held, no Sim, not household, not selected, known scope; no active household = unknown scope = refused).
- Repro far-gapb-liveness-sv now runs at normal speed: `FarSimT4Check demote-arm 8`, farcensus until `held=[1-9]` (60 s, HOLLOW), floor-force and visit-force each polled until the first `ok` (60 s, HOLLOW; the last reply names the refusal), LivenessStatus until `wakeT[34] [1-9]` and `vDraws [1-9]`, then 20 s at fast to cross one hour so the hour line carries the counters (they are cumulative). Queue clouding-gap-b-rerun1-1219: both jobs on the new package, other pins as clouding-gap-b-1219.

### 11.1 Static review
- `LgForcePick` takes only ids from `sFt4` that `LgT4` resolves, not pending (`sLg.IsPending`) and idle (`LgIdle`), so a forced wake never doubles an LgFloor wake of the same record.
- Scope: `ForceMay` gets `IsPlayerDesc(d) || d.Household == act` as household and `c == PlumbBob.SelectedActor` as selected; `d.Household == null` or no active household counts as unknown scope and refuses. Selftest cases + 3 mutants in LivenessCore.cs (liveness selftest PASS).
- floor-force goes through the same `LgWakeT4` as the hourly floor (go-live budget, errors counted); the venue fallback skips world lots, owned lots and lots that are out (`CbOut`).
- visit-force only counts a draw when `DrawDue` allows the day's draw and plans inside `WakeNow`'s window; the wake itself stays LgVisits' (EA visitor limits apply).
- The repro calls each force op only through its `until` poll, which stops at the first `ok`: one wake and one draw per run.

### 11.2 Pre-mortem
- No T4 record within 60 s of demote-arm (every far Sim seen or near the viewers): HOLLOW at the census step, not a FAIL.
- The only T4 record is the one floor-force woke: visit-force refuses (`no T4 record to arm`), HOLLOW; demote-arm 8 is there to leave more than one.
- 20 s at fast may not cross the hour on a slow load: the log_match step (60 s at normal) still waits for the 12:00 line.
- The hour line before the force ops (11:00) also matches the reach regex; the wake and draw counters are checked by the logRequire lines, which only a line after the ops can satisfy.

## 12. Gap B rerun 2: gapb-farwake home pick and gapb-occult park point (2026-12-19, `bugfix/gapb-farwake-occult-1219` off 75a37317a via the §11 branch, build `ts3fixes.package.gapb-rerun2-1219-ea169`, NOT RUN)
Queue clouding-gap-b-1219 (EA): gapb-farwake HOLLOW (re-cloud refused `a household lives here`), gapb-occult FAIL (`nothing parked`, every farsim hour line `goFar=0`); detail in docs/handoff/gapb-farwake-occult-1219.md.
- gapb-farwake (e84dc3449, test op only, no switch): `UhPlaceNpc` asks `UhHomeRefusal` first and takes only a home `UD.PlaceHomeOk` accepts (NPC home, not the player's, scope known, `RcPickOk` accepts); else `farnpc <lot> none accepted (<why>)`. farnpc-visit asks again after the visitor. Run 1 had taken the `any` fallback of `RcRankNpc`, a home the re-cloud refuses (kOccupied) [inferred: no `recloud refers` line is written for kOccupied].
- gapb-occult (e271d3961): the live `LoopIdleHook.IdleHook` calls `FpIdle(me)` again after `QwIdleAfter(me)`. Merge 401741db5 (clouding line into the v0.3.5 main sync, 12-16) put the far stack's `FpIdle` line into the frozen `IdleHook_v034` instead of the live body, so the park point never ran [verified: `git show` of e4e77ddca and HEAD].
- 0919b52f3: `IdleHook_v034` without `FpIdle` again, equal to v0.3.4's released `IdleHook` [verified: diff against the v0.3.4 tag]. `IdleHook_v035` equals release/v035-final-3's `IdleHook` [verified: diff]. v0.3.5 had no far park point at all: no `FarSimPark.cs` and no `FpIdle` in tag v0.3.5 or release/v035-final-3 [verified: git grep], so this is not a shipped regression.

### 12.1 Static review
- No game path or default changes in the farwake fix: test op only; household, selected and unknown-scope homes are refused by `PlaceHomeOk` before any change.
- `FpIdle` runs for every Sim after EA's idle, as in the far stack's own design (docs/355 §3.1). It returns at once unless the far model `sFs` exists and the Sim has a far record in `GoFarPending` (FarSimPark.cs 128-133) [verified]; household Sims never get such a record (far-set admission guard) [inferred, not re-read here].
- hookbodies PASS against release/v035-final-3 (IdleHook changed, released body kept as IdleHook_v035); unloaddesim selftest PASS with the live-FpIdle pin and its mutant.

### 12.2 Pre-mortem
- No accepted NPC home in the save: gapb-farwake HOLLOW with `none accepted (<why>)`, not FAIL; the reason names the next fix.
- The forced go-far Sims may still not reach a park point within 240 s (suspect (a) in the handoff: `set FarRadiusM 200` shrinks R_far, speed before step 12). Then `goFar` should now be >= 1 in the hour line while `parks` stays 0: the next triage reads speed and the GoFarPending lines.
- FpIdle back on the live path is new code in play for every far Sim: a throw there would show as a ScriptError (`scriptErrorsMax: 0` catches it).
- The kOccupied refusal still writes no `recloud refers` line (diag not added: it needs a new build); a farwake HOLLOW at the re-cloud step stays unnamed.

## 13. Gap B2 rerun 1: gapb2-homeskeep relationship compare and gapb2-generic-decay re-cloud retry (2026-12-19, `bugfix/gapb2-homeskeep-decay-1219` off e271d3961 plus the §12 merge, package `ts3fixes.package.gapb-rerun2-1219-ea169` sha 5e16d6cd, NOT RUN)
Queue clouding-gap-b2-1219 (EA): gapb2-homeskeep FAIL, gapb2-generic-decay hollow; detail in docs/handoff/gapb2-homeskeep-decay-1219.md. Harness and repro only, no mod code. Rerun queue clouding-gap-b2-rerun1-1219 (the two jobs, other pins as b2).
- gapb2-homeskeep: the held baby Sam lost two `Stranger 0` relationships after the load; the strict compare printed `-> none`. EA reads a missing relationship as Stranger 0, so nothing is lost; `check()` now treats a missing one that was exactly `Stranger 0` as equal, any other lost one still fails [verified: ledger line and handoff, self-check cases + mutant]. The proving condition (homes-kept=17, held 1) did happen.
- gapb2-generic-decay: the guard flushed the re-cloud (`guard act=flush ... E3`, then `frozen cancel why=guard-E3`), so the lot was paged back before the clock jumps [verified: ts3native.log lines in the handoff]. Repro now settles 5 s, requires the last `recloud: frozen` for the picked lot after its last `recloud out` to be `done`, and re-sends catchuprecloud on a `why=guard-*` cancel (retryOn, 100 s) [inferred that the TerrariumLizard slot-parenting is the E3 source].

### 13.1 Static review
- No game path, switch or default changes; household, selected and unknown-scope handling untouched (the mod guard stays the safety design, its flush is the expected answer).
- log_match cost on a 16 MB log: one lookahead scan per `recloud out` line of the pick. A retry while the page-back is pending gets a refusal and the next poll retries again. repro-loop --self-check PASS, npc-ledger self-check PASS (both mutants killed by hand).
- repro.ts and npc-ledger.ts change: merge between game runs.

### 13.2 Pre-mortem
- A non-guard cancel ends hollow at maxS 150, not at once; the hollow text carries the last answer.
- The retry may never find the lot clouded (guard fires every time): hollow with the guard name, next fix is the E3 source object.
- Soft step 19 (`chocolatespoil` has no catalog candidate on this install) stays soft; not a cause.
- A lost non-zero relationship is still a FAIL; a real loss of Stranger 0 is invisible by design (no gameplay effect).

## 14. Gap B2 rerun 2: gapb2-homesatload household-rule fix (2026-12-19, `bugfix/gapb2-recskip-homesat-1219`, package `ts3fixes.package.gapb2-rerun2-1219-ea169`, NOT RUN)
gapb2-homesatload FAIL: Shang Simla Base Camp (0xADE5002963814510), where the travelling active household lands, was marked born at China visit 1 (`marked-venue ... sub=kEP1_BaseCamp`, household unknown at the mark) and at visit 2 its page-in was refused (`before-objects before=4 kept=0: -7`, sticky foreign), `left` stayed 1 for 669 s [verified: job ts3native.log]. **Household-rule bug**: a travel home is a household (or unknown-scope) lot and must never be born. Only with `kCloudedHomesAtLoad=1` (default OFF; on in no release or RC set, only in the §216 test jobs `ea-homes-at-load-1211` and `clouding-gap-b2*`): the OFF path (`CloudedCore.MarkHomeGate`) already kept every travel home loaded.
- Fix: `CloudedHomesCore.MarkGate` on-path returns `kHomeUnknownHh` for every travel home (`CbTravelHome`: base camp, kEP1_PlayerOwnable vacation home, dorm, apartment, residential on a travel world), as the OFF path does. §216 keeps only empty homes on base worlds (Lot.MoveIn pre-hook).
- No bounded skip for a refused `left` lot: a household-scope lot that stays born is the bug itself, not a case to skip; the gate removes the cause. The 4 before-objects stay unnamed (open, [inferred] arrival objects).

### 14.1 Static review
- Only the switch-ON gate changes and only toward "stays loaded"; switch OFF untouched. householdexempt selftest PASS, new mutant `homes: travel home (base camp) born` killed (135/135); 11 pre-existing scope-site FAILs in CloudedGapsA2.cs / Liveness.cs (files not touched here, sites.json unchanged).
- Job gapb2-homesatload-r2 proof changed: arrival `candidates=0 born=0 left=0`, forbid `marked-venue ... sub=kEP1_BaseCamp`, need `homesBornAtArrival` dropped; regexCases updated.

### 14.1b Unknown-household deed lots (follow-up, same branch)
- [verified, code] With the active household unknown the mark gate kept travel homes and (switch OFF) homes loaded, but a lot any household holds a deed on (venue, rabbit-hole share, owned empty home) was still born: `hhLot` was only computed with the household known. Now `AnyHhDeedHolds` answers while unknown and both gates return kHomeUnknownHh for it (unknown scope = household). Mutants killed; householdexempt inventory now also lists 6 base sites (CloudedGapsA2, CloudedCatchUpCoop) and 5 Liveness force-op sites.

### 14.2 Pre-mortem
- A born list written by an older build (before this gate) still bears the base camp; the job clears `lw/clouded/skip` only, so stale `lw/clouded` China lists could replay it: then `unfinished scope=household` fails the job (forbid), not silent.
- The arrival line may not print at visit 2 if HlArrivalWorldStart skips on an empty born list: then logRequire misses = FAIL with no household harm; fix the require, not the gate.


## 11. Gap2 rerun set: tied-Sim re-cloud, save-matrix --recloud-first, save-guard plant fruit (2026-12-19, `test/clouding-gap2-rerun-1219`, built, NOT RUN)

Scope: harness `recloud_free` cancels the queue of a tied NPC (`clouddesimtied`: pregnant, or tied to the household) that refuses a re-cloud, then asks again; `save-matrix.ts --recloud-first` takes one lot out through it before the first case (the slot matrix saved with no lot out, carried=0 everywhere); `queue-rewind.ts` stepKey ignores an until's read-only `progress` key; repro.ts runs `value_mark` / `value_check` locally (as profile-world.ts); far-away-sv homes use `recloud_free` (farawayhomes selftest reads `args.op` / `args.accept`); save-guard (b1071e9ce) leaves the born census's random objects (`CbRandomObj`: plant fruit, auto shrooms, pedestal stock, transients, late pieces) out of the doubled check. No switch default changed; the save-guard check is log-only (no save refused by it). Set `clouding-gap2-rerun-1219-ea169`, queues `clouding-gap2-rerun-1219.json`, `save-matrix-recloud-slot-rerun1-1219.json`, both hollow/recloud rerun1 queues, dry runs exit 0.

Household: `recloud_free` cancels only a name absent from `household_where`; an empty or failed member list (unknown scope) is hollow, nothing cancelled [verified, recloud-free.ts and its self-check, save-matrix self-check asserts `cancel_interactions` is never sent for household or unknown]. The selected Sim is a household member, so it is covered by the same list. The re-cloud op itself keeps its household / selected / unknown-scope refusals (CloudedRecloud.cs, unchanged). Save safety: no save data written by any of these; the save-guard change only narrows a log line.

Pre-mortem (how this fails in game):
- A tied Sim's queue is cancelled every ask and the Sim re-queues the same route (pregnancy keeps the tie): the step stays blocked to `maxS` (60 s, matrix 120 s) and reads hollow with the ask count, never PASS.
- `cancel_interactions` resolves the name with `Util.FindSim` (first match): a second, non-household Sim with the tied Sim's name gets its queue cancelled instead. A household Sim of that name is refused before the call. Test-only, no save.
- `--recloud-first` leaves the game at normal speed and the lot out for the cases; a case that assumed a paused start reads differently. The cases set their own speed (save-matrix.ts case code).
- `keptAt` reads the last 16 MB of ts3native.log (save-matrix) instead of the run's own part: an older `desimrefs: kept` line for the same Sim name could name a stale lot; `situation_clear` then finds nothing and the step reads hollow, not PASS.
- Save-guard: a real doubled pedestal stock item or transient is now not logged as doubled (it is in `CbRandomObj`, not only plant fruit). Log-only check; the born census and its mark already skip the same set, so the three agree.
- A queue keyed on `progress` differences now shares one rewind snapshot; `progress` only reads the stall watch, so the game state at the cut is the same.

Static review (2026-12-19, diff `test/clouding-combined-1219...HEAD`): read recloud-free.ts, save-matrix.ts, repro.ts, queue-rewind.ts, CloudedSaveGuard.cs, CloudedRecloud.cs, the agent's `CancelInteractions` (ControlHandlers.cs) and both selftests. Finding fixed (dd971dd80): a hollow `--recloud-first` called `process.exit(1)` before the restore block, so `--script-on` switches, autopilot and speed stayed as set and no results file was written; it now records a FAIL row `recloud-first`, runs no case and leaves through restore + writeMd (exit 1). Listed, not fixed: the FindSim name collision and the 16 MB log window above (test-only, both fail hollow, not PASS).

## 15. Gap2 rerun 2: destroy-gate busy slot, festival late kick, claims-tied rebuild (2026-12-19, `bugfix/gap2-rerun2-fixes-1219`, package `ts3fixes.package.gap2-rerun2-1219-ea169` sha fab719f8, NOT RUN)
- gap2-destroy-gate (hollow repro): the release ep-venue re-cloud holds the single slot between retries; `recloud_free` now waits 1 s and asks again on `recloud: REFUSED busy with X` until maxS (180 s), then `hollow: slot held by X` [verified: recloud-free.ts self-check with the real line; mutant killed by hand].
- gap2-festival (hollow repro): EA's kick ran late (hour 1.49), FestivalTNS re-armed, refusal `festival notice pending`; repro jumps to 0:00 again and waits (120 s, bounded) for `kick=0 ... window=0` before the first re-cloud; regexCases from the real line.
- gap2-claims-tied (our bug): the run's build lacked e271d3961 (FpIdle); this package is built from a head that has it. No mod code changed on this branch.
- Queue `clouding-gap2-rerun2-1219.json` (3 jobs), dry run exit 0. gap2-far-away also FAILed (hollow: `situation_clear refused: lot: unknown scope (no household)`): not in this queue, needs its own triage.

### 15.1 Static review
- Harness-only diff; no switch default, no Sim-affecting code. The busy wait sends only the same re-cloud ask; household/unknown handling of `recloud_free` unchanged (existing self-check cases still pass).
- 12 of 13 log texts without a source literal are built by format/concat (handoff list); the dead forbid `far gate closed \(first missing stood down\)` on gap2-claims-tied never matches: harmless, left.

### 15.2 Pre-mortem
- The ep-venue job retries for longer than 180 s (route cancel keeps coming back): destroy-gate reads `hollow: slot held by recloud:0x7D6F...`, never PASS.
- The second 0:00 jump makes a new day where the kick again runs late: the until times out and reads hollow with the notice text.
- claims-tied still WRONG on the new build: then FpIdle is not the whole cause; check `farsim: hour ... goFar=0` lines first.

## 16. Gap2 far-away: recloud_free skips a home whose blocker may not be ended (2026-12-19, `bugfix/gap2-faraway-1219`, harness only, package unchanged `ts3fixes.package.gap2-rerun2-1219-ea169`, NOT RUN)
- Cause (clouding-gap2-rerun-1219 gap2-far-away, HOLLOW): step 2 asked NPC home 0x6C11001AE960E9F0; refused "a Sim a running situation names routes to the lot: sim=Miraj Alvi"; his kept situation was `desimrefs: kept sim=Miraj Alvi situation=GoHereWithSituation lot=0x6C11001C113080A0 home=0` (Varg's Tavern, a community lot). situation_clear refused "lot: unknown scope (no household)". That refusal is correct (unknown scope = household; and it ends VisitSituation only). The repro's lot list is fine: the scope lookup ran on the blocker's lot, not on the home.
- Fix: tools/harness/recloud-free.ts: on a refused clear with a `recloud:a,b,..` list, the refused home goes last and the next home is asked; each home once, then hollow "every home blocked: <lot> <refusal>; ..."; a single lot stays hollow at once. Self-check with the real lines; mutant on the bound. No mod code, no clear weakened.
- FpIdle (e271d3961): not needed by this job: the away brings take unload takes and stub claims (`src=(take|claim)`), not parked far Sims [inferred from Liveness.cs]; the pinned package has it anyway.
- Pre-mortem: (1) all six homes blocked by unendable blockers: hollow naming each, not a pass; (2) skipping leaves fewer than 3 homes out: the away-arm gate is HOLLOW, as before; (3) a household Sim's blocker: still never ended, the home is skipped; (4) maxS still bounds the step (120 s); timeoutMin raised 35 to 45.
- Static review: rotation only when the refused lot is in the op list (no growth), bound `skipped + 1 >= ids.length`, no change to the tied/busy/party paths.

## 17. Save matrix re-cloud slot rerun 2: travel label, ep-venue mark, busy slot (2026-12-19, `bugfix/savematrix-slot-1219`, harness and repro only, package unchanged `ts3fixes.package.gap2-rerun2-1219-ea169`, NOT RUN)
- Source run: save-matrix-recloud-slot-rerun1-1219 (build 89e78070b, ts3native 0.36.370-rc1219n), 3 HOLLOW jobs; handoff docs/handoff/savematrix-slot-1219.md.
- Save damage: none. sv-travel-in-recloud-slot `save_lot same=yes objects=82 of 82 more=0` (ref 82). The 8 `recloud save page-in lot=0x6C11001CBF267060 objects=0 ms=.. rc-fail` lines are a deferred page-in, not a lost lot [verified in source and log]: CloudedRecloud.cs RcSaveFinish (line 2653) prints `rc-fail` when no born check exists (`k == null`), because CbPageIn (CloudedBorn.cs 1687) deferred the page-in (`cloudedborn: pagein-after-flush ... deferred cause=both handles=40`: the drop had just been flushed); `objects=` is the native count beside the page, 0 while out. Each pass first logs `recloud save paged lot=.. page=82 beside=0 saved=82`: the lot stays out and is saved as its page (§86, RecloudCore.PagedSaveCensus). The settle loop then pages it in for real before the barrier ends: `clouded: in lot=.. objects 82 (vanilla 82) from its page`, `recloud in ... census=equal objects=82/82`, `recloud save page-in ... objects=82` (no rc-fail), then `save-barrier: passes=2 ... kind=travel hold`; EA's travel write (`kind=travel save`) comes after. All 8 are in the travel-hold barrier, none in the travel save. Lot: residential NPC lot, `spawngate ... hh=0` (not household) [inferred from the log, the re-cloud refuses household lots]. Optional later (needs a build): a deferred page-in logs `deferred` instead of `rc-fail`.
- sv-travel-in-recloud-slot: harness regex. The repro's drop was held (`quitstate ... at=40 hold=1`) and flushed by the travel-hold barrier, which runs SbRunOnce with travel=false (CloudedSaveBarrier.cs SbPass `RcSliceFlushAny(travel ? "travel" : "save")`): `recloud: sliced lot=0x6C11001CBF267060 ticks=3 total-ms=5363.6 ... flushed-by=save` before EA's travel write. Earlier agent read the born-second-pass drop (`total-ms=132.6`, no flushed-by). Fix: logRequire `flushed-by=(travel|save)\b` plus `desimsave: held [1-9]\d* .* kind=travel hold ` (the flush happened inside a travel); regexCases with both real lines.
- sv-save-epvenue-pending-slot: repro bug. `page_files mark` named the venue lot 0x7D6F001A00D62480, whose re-cloud has by construction not written a page at the save (`recloud refused ... route cancel in flight 1 (retry)`). Fix: page-files.ts `mark` without `lot` takes the single game folder of the world with any page newer than the run start; the repro drops `lot`. Self-test: named lot without a page fails, no lot passes, no new page anywhere fails (hollow).
- bp-savematrix-recloud-slot: `recloud: REFUSED busy with recloud:0xF5900033BA9E8C60` (the game's own re-cloud of Marina Field retrying after `recloud frozen user-cancel ... scope=npc`). recloud-free.ts waits out a busy slot since cd370dddf (in this base, not in 89e78070b); save-matrix.ts --recloud-first maxS 120 -> 180 like destroy-gate.
- Pre-mortem: (1) the travel hold barrier no longer runs (hold refused): `kind=travel hold` missing, job FAILs, not a silent pass; (2) a later drop flushed by a plain save would match `flushed-by=save`: the repro holds only one drop and the hold require ties it to the travel; (3) lotless mark picks a folder of an older run: only pages newer than the run start count, and 2+ folders fail; (4) the Marina Field re-cloud retries past 180 s: hollow naming the holder, not a pass; (5) mod code unchanged, so household, selected-Sim and unknown-scope handling is as in fab719f8.
- Static review: page-files.ts keeps WORLD/GUID validation for a given lot, `pre` is `page.` only when lot is absent; no mod or agent change; queue pins unchanged except fixesPackage and gateBranch; dry run exit 0.

## 18. Gap A2 time statue: portal intro through EA's own task (2026-12-20, `bugfix/gapa2-timeportal-1219`, package `ts3fixes.package.gapa2-timeportal-1219-ea169` sha c889c9b9, NOT RUN)
- Source run: clouding-gap-a2-rerun1-1219 gapa2-timestatue HOLLOW `no time portal exists (gapa2-portal: before=0 spawned=0)`; EP11 installed (registry pack list). Our bug in a test-only op, not EP11 or the world.
- Cause [verified, IL of EA 1.69 Sims3GameplayObjects]: `TimePortal.TrySpawnTimePortal` (public static, no args) = ClearIntroAlarm; exists? return; !CanRunIntroSpawn? SetupIntroAlarm, return; CreateObjectOutOfWorld ... `Simulator.Sleep` ... AddToWorld. Op `gapa2-portal` called it inline from reflect_call (no sim task): once CanRunIntroSpawn held, Sleep threw TargetInvocationException after the alarm was cleared, so EA never spawned and one out-of-world portal leaked per poll.
- EA 1.69 members [verified, ildasm]: `.field private static int32 kPortalIntroStartTime` (tunable), `private static void SetupIntroAlarm()` (CanRunIntroSpawn true: `Simulator.AddObject(new OneShotFunction(TrySpawnTimePortal))`, else 10-min `RepeatSpawnPortalAlarm`), `private static void ClearIntroAlarm()` (removes `sRepeatUntilSpawnedAlarm`).
- Fix: repro game 1 (steps 5-7) sets kPortalIntroStartTime=0, ClearIntroAlarm, SetupIntroAlarm. Game 2 still polls the op, so `Ga2Portal` (CloudedGapsA2.cs) now does the same by reflection and never calls TrySpawnTimePortal itself; it queues again only after a sim hour or when the clock went back (new game), so a spawn still sleeping is not doubled. Reply format kept (`before=1 spawned=0` once EA made the portal), so mustMatch and hollow text are unchanged. Future-world refusal unchanged; the op touches no Sim.
- Queue clouding-gap-a2-rerun2-1219 repinned to the new package, dry run exit 0 (41 ok, 0 warn, 0 fail).

### 18.1 Static review
- One spawn task: ClearIntroAlarm runs first, SetupIntroAlarm with CanRunIntroSpawn true queues one OneShotFunction and leaves the alarm null; TrySpawnTimePortal rechecks TimePortalExists.
- Test tuning only: kPortalIntroStartTime is an in-memory static (reset at restart), set only by the test op or repro; no fix behaviour changes. The portal lands where EA puts it (active household lot, EA's own intro): household untouched beyond EA's own intro.
- refs-resolve-check ran against game-copy/assemblies (Steam); the three members were checked in the EA 1.69 IL by hand.

### 18.2 Pre-mortem
- CanRunIntroSpawn still false at the first poll (HoursUntil(day 1 00:00) < -2 needs 02:00 of day 1; new games start 08:00): SetupIntroAlarm then re-arms EA's 10-min alarm and the op queues again after a sim hour. HOLLOW, not FAIL, if no portal within 1500 s.
- Game 2 first poll inside [game-1 queue hour, +1 h): waits up to one sim hour; ultra speed covers it.
- reflect_set mustMatch `^0$` on game 1 fails loud if Describe output differs.

## 19. Gap A2 protest page-in compare and holiday lights re-cloud (2026-12-20, `bugfix/gapa2-protest-lights2-1219`, package `ts3fixes.package.gapa2-protest-lights3-1219-ea169` sha 16ea902a, NOT RUN)
- Source run: clouding-gap-a2-rerun1-1219. protestpage MISMATCH: EA ImprovedProtestSituation places Podium + ProtestBanner after our protest-start page-in; the born compare counted them as extras. holidaylights HOLLOW: a legit `frozen cancel why=household`, answer lost by the repro.
- Fix 1 (CloudedBorn.cs, CloudedCore.SitPropsOut): ids owned by the lot's protest situation (FindProtest: SetupJig + `mObjects`), absent at check start and not in the mark, leave the compare via CbSpawnOut; log ` situation-props=`. Rides `cloudedborn`, no new switch.
- Fix 2 (CloudedGapsA2.cs): lights-out = normal re-cloud job, poll op, next candidate on a household cancel (max 5, then HOLLOW). Repro steps 15-16 changed.
- Queue clouding-gap-a2-rerun3-1219 (gapa2-holidaylights + gapa2-protestpage), pins as rerun2 except this package; dry run exit 0. refs-resolve-check vs assemblies-ea169: 0/0/0/0. repro-loop and fix-repro-check self-checks pass.

### 19.1 Static review
- Household: SitPropsOut only removes objects the protest situation itself owns and that were created after check start; same-class objects not owned still differ. Lights retry never skips the household guard (FpoFCancel / FarLotExempt unchanged); candidates exclude TlHousehold, FarLotExempt and HhLinkedNpc lots, unknown scope counts as household.
- CbSitOwned throws are caught: null = origin unknown, nothing dropped (fails toward reporting a difference).

### 19.2 Pre-mortem
- FindProtest returns null at judge time (situation ended): props stay in the diff, FAIL as before; the queue shows it.
- Props were placed before the check start: in SitPre, kept (differs honestly, not hidden).
- All 5 candidate homes cancel for household: HOLLOW with the lot list, not FAIL.
- Re-cloud job answer text differs from the regex: mustMatch fails loud; regexCases built from real lines.

## 20. Gap2 rerun 3: destroy-gate, festival, claims-tied repros (2026-12-20, `bugfix/gap2-rerun3-1219`, harness, repro and agent only, ts3fixes unchanged `ts3fixes.package.gapa2-protest-lights3-1219-ea169`, NOT RUN)
- gap2-destroy-gate (HOLLOW, not a gate fault): `npc_home_recloud` picked a pregnant visitor; farrebuild kept her tied (`why=pregnant`) and the home re-cloud was refused (`a household lives here (desim kept: ...)`), so no destroy ran under the visitor. The gate itself fired (`native-defer kind=flush ... src=sacs`). Agent fix: the pick skips pregnant Sims (ReproHandlers.cs). Agent `ts3agent.package.gap2-rerun3-1219-ea169` sha 1d90c92d (EA 1.69 refs; refs-resolve-check 0/0/0/0 vs assemblies-ea169).
- gap2-festival (HOLLOW): `recloud: REFUSED lot ... is held by the preload ring (docs/384 sec. 4)`; the household was 302 m away (inside kCldFarM+120 m), so waiting never helps. The repro now calls the harness-only `CloudedPreloadCheck ["off"]` before its first re-cloud and `["on"]` at its end (as p2gc-recloud-sv-1207); one span, as an "on" between cycles would let the ring page the out lot back in. Ring code unchanged; the ring has its own repros. regexCases for both lines.
- gap2-claims-tied (HOLLOW control half): recloud_free `clearKept` ends the visit that keeps the tied host (household lots refused), see docs/handoff/gap2-rerun3-1219.md.
- Queue clouding-gap2-rerun3-1219 (3 jobs, independent), asi/ini rc1219d-fold-1219-ea169; dry run exit 0. Correctness only.

## 21. Save matrix re-cloud slot rerun 3: held drop begin, ep-venue paused hand (2026-12-20, `bugfix/savematrix-slot2-1219`, harness and repro only, ts3fixes unchanged `ts3fixes.package.gap2-rerun2-1219-ea169`, agent `ts3agent.package.gap2-rerun3-1219-ea169`, NOT RUN)
- Source run: save-matrix-recloud-slot-rerun2-1219 (ts3native 0.36.370-rc1219n), 2 HOLLOW jobs.
- sv-travel-in-recloud-slot: the drop of 0x6C11001CBF267060 never began (`recloud: quitstate lot=0x0000000000000000 at=0 hold=1` for 180 s). Every begin was refused pre-write by correct safety refusals [verified in its ts3native]: running-situation routes, a tied Sim (`(retry)`), `route cancel in flight N (retry)` and 8x `a household lives here (desim kept: keep Cora Francisco; )` from a farrebuild tie (`why=guest`, then `why=carried`), with no `desimrefs: kept` line. The plain resend cleared nothing. Fix: the step is `recloud_free {clearKept, held, maxS 240}` (recloud-free.ts, 6cad096b5: asks recloud-quitstate while the held job is "running", asks retry refusals again, sends a kept non-household guest home with sim_go_home; household_where members and unknown scope = hollow), then a `recloud-quitstate` mustMatch proof step.
- sv-save-epvenue-pending-slot: repro timing. CloudedBorn.cs CbStep runs EvrStep (hands while paused) then RcStep (waits while paused) in one step; unpaused, the hand and the whole job (~1.2 s) ended before `set_speed pause`, with the correct final `festival window` refusal. Fix: `set_speed pause` straight after Play, so the job is handed and held. Open [inferred]: if EA's Play unpauses, the race remains; the `done`/`refused` atMost 0 hollow checks catch it.
- Pre-mortem: (1) recloud_free sends home a Sim the player controls: household_where members and unknown scope are refused (hollow); (2) the held drop is read as an answer before it began: accept needs `at=[1-9]`; (3) a pause after Play blocks the hand: value_check handed atLeast 1 untilS 60 goes hollow, not a pass.
- Queue save-matrix-recloud-slot-rerun3-1219 (2 jobs), pins as rerun2 except agentPackage and gateBranch; dry run exit 0. Correctness only.

## 22. Save matrix re-cloud slot rerun 4: route blocker retried, page mark after the re-clouds (2026-12-20, `bugfix/savematrix-slot3-1220`, harness and repro only, packages as rerun3, NOT RUN)
- Source run: save-matrix-recloud-slot-rerun3-1219 (sec. 21), 2 HOLLOW jobs.
- sv-travel-in-recloud-slot: recloud_free ended after 9 s on `situation_clear refused: ["lot: unknown scope (no household)"]` for blocker Agnes Crumplebottom (`route=near (retry)`, GoHereWithSituation on no lot after the repro's vacate_home) [verified in the run log]. The guard is right. Fix: recloud-free.ts asks a refused route `(retry)` blocker on a single-lot op again each second until maxS 240 (nothing ended); other refusals stay hollow at once. Risk: a route that never ends goes hollow at 240 s; then run vacate_home after recloud_free.
- sv-save-epvenue-pending-slot: `page_files mark` ran paused right after Play, before any re-cloud wrote a page (0 folders). Fix: the mark step moves to just before `main_menu`. EvrReset (EP-venue state across a world quit) is not the cause here [inferred: fresh launch, no earlier quit]; it may matter at the job's quit + reload.
- Queue save-matrix-recloud-slot-rerun4-1220 (2 jobs), pins as rerun3 (builds.json "reused by" notes), gateBranch bugfix/savematrix-slot3-1220; dry run exit 0. Correctness only.
## 26. Gap2 rerun 7: the born-second-pass feed op slices its walk (claims-tied lot-limit 15135 ms) (2026-12-20, `bugfix/gap2-rerun7-1220`, ts3fixes `ts3fixes.package.gap2-rerun7-1220-ea169`, NOT RUN)
- Finding [verified by source + log count, docs/handoff/gap2-rerun7-1220.md]: claims-tied `lot-limit: load lot=0x6C11001BA7277F80 ms=15135` was our own starvation, not the repro. In the 69-tick page-in window 20 `clouded: cost rcwalk-house n=~41300` walks summed to 9990 ms: 10 refused re-cloud attempts of the §187 feed, each with two unsliced household walks (RcPreDecide, then RcFacts), each walk one 300-750 ms sim-thread call.
- Cause [verified by source]: RcOutIter took the sliced walk (RcSlicedWalk, shared by both checks through sRcOp, docs/416 §5) only for `stepped && RtOurs(id)`. The feed runs its op through RcHarness, and RcStep gives every frozen step a fresh RcWalk, so the pre-decide and the facts each walked again in one call.
- Fix: `CloudedCore.RecloudSlicedWalk(stepped, trigger, feed)` = `stepped && (trigger || feed)`; RcOutIter passes `Cb2Feeding(id)` (id == sCb2FeedLot). Cb2FeedStep now sets sCb2FeedLot before RcHarness (the first drive runs inside RcHarness and can reach the choice within its budget) and clears it when the op does not begin. No new switch: the feed is behind the §187 switch and RecloudOn; only the walk schedule changes.
- What stays RtOurs-only (unchanged): RtBudget (drive budget), RtNpcHold, the route-cross rule (docs/416 §1, §8). Refusal rules are the same; an incomplete sliced walk counts as unknown scope (refuse), and RcStale adds a "walk stale (retry)" refusal for feed ops too.
- Household: unaffected. The household, selected-Sim and unknown-scope refusals read the same walk data, now one shared read instead of two; household lots are refused before and after. Controlled Sims see no change.
- Pre-mortem: (1) the feed op refused as stale more often (the walk spans several steps): the candidate stays loaded, same as any refusal; the feed takes one answer per candidate, so a lot may stay live where it would have gone out [inferred, low: the gap window is a few steps]. (2) sCb2FeedLot set while RcHarness throws: the next Cb2FeedStep sees sRcJob != op, logs the answer and clears it (existing path). (3) Another op on the same lot while the feed holds sCb2FeedLot: the feed waits for any running op (SecondFeedDue jobBusy), so only the feed's own op runs. (4) Walk never ends: RcSlicedWalk returns 2 on a throw (refuse, unknown scope); phases are bounded by Sims and household counts.
- Static review: callers of RcOutIter = RcOutBody (stepped false, unchanged) and RcOut's frozen path (stepped true); RtOurs callers unchanged; sCb2FeedLot readers = Cb2FeedStep, the status line, Cb2Reset, Cb2Feeding. FrozenPageOutCore.Drive stops on `yield return false`, so each walk slice ends the sim step.
- Selftest: HhTest 4 cases (feed sliced, trigger sliced, one-call op not, harness op not); run.ts mutants "feed op walks unsliced (pre-rerun7 lot-limit)" (the old condition) and "one-call op sliced", both killed (139/139); wiring shapes for the RcOutIter call and the early sCb2FeedLot set. Pre-existing, not from this change: run.ts lists 3 unlisted scope sites in CloudedRecloud.cs (RcHomeRefusal / npcHome, from 3dd3dc9f9).
- Expect in the rerun: no `lot-limit: load` at world start on claims-tied, feed ops log `walk-sliced` / `walk-sliced-end` and no `stage=walk-house` pair.

## 23. Save matrix slot rerun 9: race hold before the owner read (2026-12-21, `bugfix/savematrix-slot4-1220`, build `ts3fixes.package.savematrix-slot4-1220-r9-ea169`, NOT RUN in game)
- Cause of the rerun8 HOLLOW [verified in log]: a must-load page-in flushed the owner's sliced drop at the tail of `CbStep`, after `Cb2FeedStep` had run, so the owner job ended before any competitor could begin; `EvrStep` then read its own answer.
- Change: `CloudedReentryCore.EpRaceHold` makes `EvrStep` hold the owner read up to 10 s until another job holds the slot, plus diag lines in `RcSliceFlush` and `Cb2FeedStep`. Test only: switch `Fixes.sEvrRaceTest` (public static bool, default false, set by the repro step `reflect_set`, same way as `sSwCacheOff`); off = identical code path. cloudinggates 176/176 core mutants killed.
- Pre-mortem: (1) competitor never begins in 10 s (feed blocked: recloudOn/hh/live/saving): the feed-wait line names why, the round ends as a real HOLLOW; (2) the competitor answered at once (begin failed): owner read sees its own answer, HOLLOW, read the feed line; (3) `reflect_set` on a static field fails: step error, FAIL early, not hollow.
- Static review: the hold is bounded by `CbNowUs` and the 10 s ceiling, runs only on the sim-thread step already used by `EvrStep`, touches no save data and no household path (no teleport, fake or save change); flag off returns before the new branch. Queue `save-matrix-recloud-slot-rerun9-1221`, correctness only.

## 31. Save matrix slot rerun 12: feed op slices its walk, race-test read line (2026-12-22, `bugfix/savematrix-slot4-r12-1222`, build `ts3fixes.package.savematrix-slot4-r12-1222-ea169`, NOT RUN in game)
- Cause of the rerun10/11 FAIL [verified in the rerun11 log]: no plant was lost. The lot file has the same script classes after the reload (`save_lot same=yes`, 726 of 726); only the live catalog names changed. The FAIL that is left is ours: `lot-limit` load of 15156 ms, limit 15000 ms, with 20 unsliced household walks (10.4 s) in the window.
- Change 1: the fix of section 26 (`CloudedCore.RecloudSlicedWalk`, feed op) is picked into this lane; it was missing in the rerun9 to rerun11 package.
- Change 2 (test only): `CloudedReentryCore.EpRaceRead` logs one line per owner read under `Fixes.sEvrRaceTest` with the slot holder and whether the owner's own answer was kept. In rerun11 the feed took the slot in the same step in which the owner job ended, so the hold of section 23 was never needed and its line cannot be required [verified in code and log]. The queue now requires the new line for both owner lots, with another lot in the slot and `own-answer=yes`.
- Open risk, not fixed here: about half of the walk time (roughly 5.5 s, by the preceding `stage=census` line) belongs to the ep-venue op on 0x7D6F001A00D62480, which still walks unsliced. That slice is its own lane. That this pick alone brings the load under 15000 ms is [inferred].
- Household: no change. Refusals read the same walk data; the new line writes the log only. No teleport, no fake result, no save data.
- Pre-mortem: (1) `lot-limit: load` again, a little over 15000 ms: the unsliced ep-venue walks, wait for that lane, do not raise the limit; (2) no job takes the slot in 10 s: the line says `slot=none` and the job fails, which is right; (3) `own-answer=no`: a real lost answer, our bug; (4) the feed op is refused as stale more often, so a lot stays loaded (section 26).
- Static review: `EpRaceRead` is pure and has one caller, `EvrStep`, after `RcAnswerOf`, behind `sEvrRaceTest && !ours` (default false, no ini key). The answer it prints is the one `EvrStep` goes on to use, and it is not changed. cloudinggates covers the text (2 cases) and the call site (1 shape mutant); the function has no core mutant of its own.
- Selftest reds of the first slot run (2026-12-22, tests only, no mod change): recloudtrigger pinned the old condition text `if (stepped && RtOurs(id))`; it now pins the `RecloudSlicedWalk` call of section 26, and two mutants (no slicing, our jobs left out) are killed. cloudedidentity compiled 71 mutants over one exe that had just run, with csc output thrown away. A held exe gives CS0016 there [verified by holding it open]; that this is what happened in the slot run is [inferred]. It now has a folder per process, a file per mutant, prints the csc error, and runs in 4 shards.
- Queue `save-matrix-recloud-slot-rerun12-1222`, correctness only, agent, asi and ini as rerun11.
