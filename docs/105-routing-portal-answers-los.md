# 105. Routing: portal answer table and the line-of-sight goal path (event 68)

Written 2026-10-18. Static only; the game, the probe server and the queues were not run. Goal (PLAN item 6, our own off-thread route search with no knowledge gaps): close the two design questions docs/92 left open. (1) How the search gets every portal answer without calling script while it runs: the exact inputs of each of the 12 decisions of docs/92 §5, every change that can flip them, and the cheapest correct scheme. (2) What `World_CanSeeObject` really does during goal building, whether its display-level change matters, and where that work must run.

Tools: Ghidra 12.1.4 headless decompiles on a private copy of the docs/89 project (`game-copy/ghidra-io-r`, copied from `ghidra-usf`, read-only runs); the docs/92 capstone listings of `0x789DD0` and `0xAC0570`; `game-copy/decompiled` (grep) and `tools/managed-callgraph.ts callers` (docs/78). Scratch stays in the session scratchpad (`io-r/`).

Tags as in AGENTS.md: **[verified]** = read in the disassembly, decompile or decompiled C# (address or file given); **[inferred]** = reasoning, to confirm with the docs/51 §39 rows.

## 1. Answer

- **Correction: goal building does not fire World event 68 [verified].** Both `Lot_SetDisplayLevel 0xAC0570` calls in `World_CanSeeObject 0x789DD0` (at `0x789EB5` and `0x78A218`) push four arguments `(level, 1, 1, 1)`. The fourth is a "quiet" flag: at `0xAC068B` it is tested and, when set, the function jumps to its epilogue `0xAC078B`, skipping the whole notify block (scene node refresh `Lot_UpdateObjectSceneNode`, `0xAB4B50`, the `0x41F76BB` message, `0x7920A0` = event 68, `0xCEF8B0`). docs/92 §1, §4, §5 row 12, I-92-1 and I-92-7 are wrong on this point, and so is the comment of the `0xAC0570` row in the symbols CSV (fires event 68 only when called without the quiet flag). The script `World.CanSeeObject` IC (`0x78F090`) calls the same function the same way, so script line-of-sight tests do not fire it either.
- **The display-level change is part of the answer, not a side effect [verified mechanism, meaning inferred].** `Lot_SetDisplayLevel` walks the lot's per-level shape table (`lot+0x378..+0x384`, count `lot+0x184 + 1`) and sets or clears bit `0x10000` of each level shape's flag word (`shape+0x2C`, through `0x686B30 -> 0x681F20`): set for levels up to the display level, clear above it. The line-of-sight ray (`PhysicsWorld_RayCastSegment 0x686FD0`, type `0x10`, last argument 1) adds `0x10000` to its collision mask. So with the camera showing a lower floor, upper-floor shapes are invisible to the ray; `World_CanSeeObject` raises the lot's display level to the target's level first (only when the target is higher than the current display level) and restores it after. Without the raise the test would see through upper floors.
- **Event 68 decision: keep radial line-of-sight goal building on the sim thread; no native port [inferred design].** The test reads the live physics world (loose quadtree, shapes, level-enable bits), the target's physics shape and lot component, and on the restore path calls the camera (`[0x11E9400]+0x14 -> +0x8C`, slot `+0x54`). It writes `lot+0x39C` and the level-shape bits, both read by picking and rendering. Goal building already runs on the sim thread in every planned design (docs/92 §8 item 5); for A10 (whole Replan-family ICs on the worker) a route whose destination set holds a radial destination and whose options have `ForcePhysicsBasedRaycast` stays synchronous. A native port would need a physics snapshot with level bits; the static count (§6.4: about 20 entry methods behind 8 route builders, two of them autonomous and frequent) does not pay for it.
- **Portal answers: answer natively, with one managed prologue per plan [inferred design].** Of the 12 decisions, the dispatcher (1) is replaced by a native evaluator that reproduces `Sim.OnPortalPathPlan` then the privacy handlers in order; 6 decisions read only Sim facts that a per-plan **Sim profile** carries (2, 3, 5, 8, 9, 10); the door rule (4) reads Sim facts plus door and lot fields that a **door mirror** and a **lot mirror** carry; 3 depend on the Sim's running interaction (6, 7, 11, plus the Store turnstile and VIP-room doors) and are answered in the same prologue for the lots the plan names. The prologue is a ts3fixes body patch of the four `ScriptCore.Route` plan methods (the only implementations, docs/103 §1), so it adds no native-to-managed transition. Search-time script calls: 0. Event 59 dispatches per plan: 0, versus 2-30 lazy ones today (docs/18 estimate) and about 20-100 for the eager per-plan table of docs/92 §8 (§5).
- **Mirror refresh needs few hooks**: `World.DoorLockStateChanged` (IC `0x788310`, already a natural chokepoint of every lock change), ts3fixes patches on the three door owner-list mutators, portal add/remove (docs/94 IC slot swaps), lot load/unload, and privacy situation start/end. Everything that changes often (posture, running interaction, age, traits, pregnancy, role, greeted lots, fire, venue hours) is read fresh in the prologue instead of hooked.
- **Guard and fallback** stay as docs/92 §8 and docs/103 §7: EA types and handler sets only; anything else (GoHere's handler, simler90 DLLs, MonoPatcher) runs today's path. A lot the search reaches that the prologue did not describe and that has a live privacy situation, box stall, horse jump, turnstile or VIP door falls back to the proxied event 59 call (A10's existing `Proxy` round trip).

## 2. What one portal answer is [verified]

`Portal_LockState 0x64F2C0` builds the native answer L0 first: locked if cost `>= 1e6`, else unlocked; locked if the Sim's AGS mask matches neither `+0x78` nor any variation (skipped when L0 is already locked); locked if the owner id is on the route's forbidden list. Then, if the portal owner's lot has `+0x8F` set, it **always** asks script, passing `initialLocked = (L0 == locked)`, the router's object id (`agent+8`), the portal owner id and the two rooms mapped through `0x6240C0` (swapped for the reverse direction). A script answer of 1/2/3 **replaces** L0 completely; 0 or > 3 clears `lot+0x8F` and keeps L0. The answer is stored per (owner id, room pair) with one byte per direction, for one `LotPortalSearch` call (docs/92 §3.2).

`Lot.OnPortalPathPlan` (`Lot.cs:4825`) makes one `PortalPlanEventArgs` with `Locked = initialLocked`, runs every handler of the invocation list on that same object (exceptions swallowed), and returns Locked (1) before Discouraged (3) before Unlocked (2); no handler gives `NoListeners`. Every lot adds `Sim.OnPortalPathPlan` at load (`Lot.cs:4031`); `PrivacySituation.RegisterCallbacks` adds its handler later and `CleanUp` removes it, so in vanilla the Sim handler always runs first. The `PortalPathPlan` add accessor calls `Route.SetPortalLockStatus(lot, true)` only for the first handler and the remove accessor `false` only for the last (`Lot.cs:1996-2017`).

`Sim.OnPortalPathPlan` (`Sim.cs:54341`), in order, on the shared args (S = the Sim, P = the portal object, rf/rt = rooms):

1. S is a tomb mummy: Locked = true.
2. S's assigned role is a `Proprietor` and P's lot is the role object's lot: Locked = false. This can unlock a portal that L0 locked (cost, AGS or forbidden list) [verified: plain assignment].
3. P is a `Door` (so not `NonAnimatedDoor`/`SecretDoor`, docs/103 §1): if Locked is already true, or the door's `IsAllowedThrough(rf, rt, S)` says restricted, Locked = true **and the door is added to `SimRoutingComponent.LockedDoorsDuringPlan`**. When Locked is already true, `IsAllowedThrough` is not called.
4. Firefighter pole, box stall, horse jump, elevator doors: restricted sets Locked (never clears it).
5. Diving board, only if not locked yet: Locked = toddler-or-below or visibly pregnant.
6. Ladder: Discouraged = elder or a ladder-avoiding trait.

Then each live `PrivacySituation` on the lot: if rt is the room of its `SyncTarget` (a Sim, read live: `SyncTarget.RoomId`) and the lot is the target's current lot, and S's current interaction (else transition interaction) passes the priority gate (autonomous with priority at most Privacy, or non-autonomous below UserDirected), Locked |= not `OtherSimCanIgnorePrivacy(S)` (8 overrides, docs/103 §3) (`PrivacySituation.cs:362`).

So the answer is a pure function of: L0 (native, per route), Sim facts, portal-object facts, lot facts, the Sim's current interaction, and the live privacy situations on the lot. It never depends on search progress (as docs/92 §5 said).

## 3. The 12 decisions: inputs and what flips them

Tier: **N** = native from the mirrors (§4.1, §4.2) and the Sim profile (§4.3); **P** = read fresh in the plan prologue (§4.3); **S** = evaluated in the prologue by calling the game's own C# for the lots the plan names (§4.4). "Flip" lists every state change found in the C# that can change the answer; for P/S inputs no hook is needed because they are read per plan.

| # | Decision | Exact inputs [verified, file] | What can flip it | Tier |
|---|---|---|---|---|
| 1 | Dispatcher | lot handler list (identity and order); `lot+0x8F` | handler add/remove (`Lot.PortalPathPlan` accessors; vanilla: lot load, privacy start/end); `SetPortalLockStatus` IC `0x74B490` | N (native evaluator), guard checks the list identity per lot in the prologue |
| 2 | Tomb mummy | `SimDescription.IsTombMummy` (`SimDescription.cs:2062`) | mummy creation (WA tombs) | P (profile bit) |
| 3 | Proprietor | `SimDescription.AssignedRole` is `Proprietor`, its `RoleGivingObject.LotCurrent`; P's `LotCurrent` | role assign/unassign: `AssignedRole` is a public field written at 5 sites, no setter to hook | P (profile: proprietor lot id) |
| 4a | Door (`CommonDoor.IsAllowedThrough`, `CommonDoor.cs:1149`) | lot hidden rooms (rf, rt); S's service type (fire, reaper, police, ... repoman ignore locks); S stray and not greeted on the lot (`Sim.IsGreetedOnLot`: home or real-estate lot, household greeted list, service/tourist per-Sim list); door one-way room `mOneWayDestinationRoomId` vs rt; S is a horse vs barn door / double gate / electronic gate + `CanLargeAnimalUse`; fire on lot (`Lot.IsFireOnLot`: fire manager or a Sim on fire) for barn doors or pets; S flag `IgnoreDoorLocks`; `mLockType` and `mLockOwner` (Anybody, Nobody, SelectedActor, SelectedHousehold, VIPRoom, Pets, OwnerList); owner list ids | lock changes: `SetLockTypeAndOwner -> OnLockChanged -> World.DoorLockStateChanged` (IC `0x788310`; also `RotatingWallDoor` calls it directly); owner list: `SetLockTypeOwnerList` (fills the list after the lock event), `AddToOwnerList`, `RemoveFromOwnerList`, `HouseholdSimChanged` (no lock event); hidden rooms: world-builder markers at load (`Lot.UpdateRoomMarkers`); greeted: `GreetSimOnLot`, `RemoveSimGreetedOnLot`, household changes; fire start/end; Sim service, flags, species, household: rare | N for Anybody, Nobody, Pets, SelectedActor, SelectedHousehold, OwnerList (door mirror + lot mirror + profile); S for VIPRoom (resort manager data) |
| 4b | `DoorSingleGender` override (`DoorSingleGender.cs:21`, does not call the base rule) | EP10 installed; lot is a resort and S is a resort worker or S's household owns the venue; S human and gender vs door gender; lot residential or **open venue** (`Lot.IsOpenVenue`: venue hours against `SimClock`) | venue hours (clock), real-estate purchase/sale, lot type | P (per named lot: open-venue and owned-venue bits; gender in profile) |
| 4c | `Turnstile` override (Store) | service type; carried child/pet and S each `SatisfiesAllLocks` (tickets, can buy tickets: funds) | ticket purchase, funds, posture | S |
| 5 | Firefighter pole (`FirefighterPole.cs:735`) | toddler-or-below; posture is `CarryingChildPosture` | age-up; posture change (frequent) | P |
| 6 | Box stall (`BoxStall.cs:3191`) | running interaction is an `IAllowUseOfGateInteraction` whose `TargetBoxStall()` is P | interaction start/end | P (profile: gate stall id, 0 if none) |
| 7 | Horse jump (`HorseJump.cs:1620`) | current interaction or its linked interaction is an `IHorseJumpInteraction` | interaction start/end, link set | P (profile bit) |
| 8 | Elevator doors (`ElevatorDoors.cs:1448`) | toddler-or-below, horse, wild animal; lot `HasVirtualResidentialSlots` (saved flag and residential); `CanTravelInElevator` (home lot, greeted, ...) | age-up; greeting; apartment flag at load | P (per named lot: elevator-allowed bit); N elsewhere only when the lot has no virtual residential slots |
| 9 | Diving board (`Sim.cs:54374`) | toddler-or-below; `IsVisuallyPregnant` (flag field) | age-up; pregnancy show | P |
| 10 | Ladder discourage (`Ladder.cs:453`) | elder; any of `kTraitsThatAvoidLadders` | age-up; trait add/remove | P |
| 11 | Privacy (`PrivacySituation.cs:362`) | target Sim's current room and lot; S's current or transition interaction, its `Autonomous` and priority; virtual `OtherSimCanIgnorePrivacy(S)` (postures, carried state, docs/103) | situation start/end (`RegisterCallbacks`/`CleanUp`), target Sim room change, S's interaction start/end/priority change, posture | S, only for lots with a live privacy situation |
| 12 | Line of sight in goal building | not a portal answer: see §6 | — | stays on the sim thread |

Notes [verified unless tagged]: `Sim.IsStray`, species, gender and `IsBonehilda` are `SimDescription` facts that change only with the Sim. `ToddlerOrBelow` and `Elder` read the age flags. Hidden rooms change only through world-builder markers when the lot loads or is rebuilt [inferred: no other writer of `mHiddenRooms` found]. `IsOpenVenue` makes the single-gender door rule time-dependent: the same Sim and door can flip at the venue's opening hour, so no per-(Sim, door) cache without a clock hook is correct for it.

## 4. The scheme

### 4.1 Door mirror (per script-relevant portal object)

**Corrected 2026-10-18 (§10.3):** the mirror is built lazily per named lot at START after invalidation, not when the portals are added, and a ts3fixes postfix on CommonDoor.ImportContent joins the refresh hooks; save load restores the lock fields by reflection with no event (§10.1).

Built when a portal object's portals are added (lot load, `Route.AddPortal` family, door slots; docs/92 §2.2) and refreshed by: `World.DoorLockStateChanged` (IC slot swap of `0x788310`, docs/94 §2.3 pattern), ts3fixes patches of `CommonDoor.AddToOwnerList`, `RemoveFromOwnerList` and `HouseholdSimChanged` (the `Patch` helper in `mods/ts3fixes/src/Fixes.cs`), the door's destroy (docs/76 object event lists). Fields: kind (`Door` subclass, `DoorSingleGender`, `Turnstile`, pole, stall, jump, elevator doors, diving board, ladder, other), lock type, lock owner SimDescription id and that owner's household id, owner id list, one-way room, barn/double-gate/electronic-gate flags and `CanLargeAnimalUse`, single-gender door gender. The refresh itself is one managed read of these fields on the sim thread inside the hooked call.

Gap closed by the order of events: `SetLockTypeOwnerList` fires the lock event before it fills the list; the owner-list patches refresh again after, so the mirror ends right. A SelectedHousehold door whose owner changes household is caught by `HouseholdSimChanged` only for the lot's own household [inferred]; to stay exact, the prologue re-reads the owner household for SelectedHousehold doors on the named lots (one field read per such door; player-set, rare).

### 4.2 Lot mirror

Per loaded lot: hidden room ids (at load and rebuild), apartment flag, lot type and commercial subtype, handler-list identity, and the set of live privacy situations (room of the target Sim is read per plan, not mirrored). Refresh: lot load/unload, ts3fixes patches of `PrivacySituation.RegisterCallbacks` and `CleanUp`. Handler-list identity is free: `Delegate.Combine`/`Remove` return a new delegate object on every add and remove [inferred for Mono 1.2.3; probe I-105-6], so the prologue compares one reference per named lot against the vanilla list it saw last.

### 4.3 Plan prologue and Sim profile (tier P)

A ts3fixes body patch of `ScriptCore.Route::Plan`, `Replan`, `PlanFromPoint`, `ReplanFromPosition` runs on the sim thread before the IC: it reads the route's follower Sim and writes a small fixed record into a buffer the native side reads (ts3native already shares state with ts3fixes; exact channel is a build choice). Contents:

- Sim: object id, SimDescription id, household id, home lot id, greeted lot ids (household list, or the per-Sim list for service and tourist households), real-estate lot ids, species/horse/pet/wild/human, gender, toddler-or-below, elder, tomb mummy, bonehilda, visibly pregnant, `IgnoreDoorLocks`, stray, service type, resort worker, proprietor lot id, ladder-trait bit, carrying-child bit, gate stall id, horse-jump bit, privacy-gate bit (the priority test of row 11).
- Named lots: the start lot, every destination's lot (destination set, docs/92 §6) and the lot of a given start point. Per named lot: fire on lot, open venue now, household owns the venue, elevator-allowed, handler-list identity.
- S-tier answers for the named lots (§4.4).

Cost: about 30 field reads and a few short list walks, in the interpreter, once per plan [inferred: comparable to one of today's event 59 dispatches, which also allocate].

### 4.4 Per-plan managed answers (tier S)

For each named lot, the prologue calls the game's own methods for the few objects whose answer needs live interaction or resort state: each live privacy situation (`OtherSimCanIgnorePrivacy(S)` plus the room/lot test, giving a locked-room set), each turnstile (`IsAllowedThrough` both ways), each VIPRoom-locked door, and `CanTravelInElevator` on apartment lots. Box stalls and horse jumps need no call (profile bits). In vanilla saves these objects are absent from most lots, so the usual S cost is zero calls [inferred].

### 4.5 Native evaluator (worker, during the search)

For portal P in direction (rf, rt) on lot L: compute L0 as today; if L has `+0x8F` clear, return L0 (no handlers: today's behaviour). Else apply §2's order with mirror, lot and profile data, then the privacy locked-room set if L has one. Record (door, locked) pairs where step 3 locked a door: the collect step adds exactly those doors to `LockedDoorsDuringPlan` on the sim thread (docs/93 E3). If L is not a named lot and its mirror lists any S-tier object or a live privacy situation, the evaluator returns "ask" and the job uses today's proxied event 59 call for that portal (or falls back to a sync plan).

`NoListeners` cannot happen under the guard (the Sim handler is always in the list); a lot whose list is empty fails the guard and runs today's path, which clears `+0x8F` natively as before.

### 4.6 Guard

As docs/92 §8 condition 2 and docs/103 §7: handler list per named lot is exactly {`Sim.OnPortalPathPlan`, `PrivacySituation.OnPortalPathPlan` x n} in that order; the Sim, its routing component, posture, and every portal object on the named lots have EA runtime types from EA-MVID assemblies; the event 59 delegate is EA's `LotManager.PortalLockedCallback`. The door mirror stores the runtime type, so the per-plan guard is one check per named lot, not per portal [inferred]. MonoPatcher present: always fallback.

### 4.7 Why not the other schemes

- **Eager per-plan table (docs/92 §8):** asks every portal of every touched lot in both directions through the full event path, per plan. Correct, but more calls than today (§5).
- **Per-(Sim, portal, direction) cache with invalidation:** needs hooks for posture, interaction, age, traits, greeting, role (a public field with no setter), fire and the clock (venue hours). Several have no single chokepoint; missing one gives a wrong answer that persists across plans. Reading those inputs per plan is cheaper than hooking them.
- **Lazy fill on first need:** only exists as a call during the search (today's proxy). Kept as the fallback for undescribed lots.

## 5. Script calls per plan

Portal counts per lot are not measured [inferred estimate]: a family house has about 5-15 doors and gates (one portal each, two directions), one or two staircases (helper portals, several per staircase), and sometimes a pool ladder; community lots 5-25 doors; Late Night apartment lots add elevator doors per floor. Event 59 is asked for every portal on a `+0x8F` lot, stairs included (the handler runs for all and only the type tests skip). Probe I-105-5 counts them.

| Scheme | Event 59 dispatches per plan | Other managed work per plan | Thread round trips while searching |
|---|---|---|---|
| Today (sync, lazy, cache per lot search) | 2-30 (docs/18 estimate: portals the search costs) | — | 0 (sync) or 2-30 (A10 proxy) |
| Eager table at submit (docs/92 §8) | about 20-50 per lot x 1-2 lots = 20-100 | — | 0 |
| Per-Sim cache with hooks | fill once per (Sim, lot) visit, then only after a hook | hooks on many setters | 0 |
| **This doc: native evaluator + prologue** | **0** | 1 prologue (about 30 reads); S-tier calls only for privacy, turnstile, VIP doors, apartment elevators on the named lots (0 on most lots) | 0, except "ask" on undescribed lots with S-tier objects |

At the 2026-10-18 night run's rate (`asyncStarted` +14,734 in 10 minutes, about 24 plans per second, docs/data/results/2026-10-18-queue-clean-night-2.md), replacing 2-30 dispatches per plan with one prologue removes roughly 50-700 managed dispatches and their `PortalPlanEventArgs` allocations per second of sim time [inferred: the dispatch count per plan is the docs/18 estimate].

## 6. Line of sight in goal building (the "event 68" path)

### 6.1 Where it runs [verified]

`Route_PlanCommon` calls `Route_GenerateDestinationCandidates 0x751FF0`, which calls each destination's slot `+0x10`; for a radial-range destination (vtable `0x100423C`) that is `0x75BE60 -> 0x75AFA0 -> GoalPoint_Validate 0x759B20`. There, when `RoutingOptions_Test(0x2000000)` (`ForcePhysicsBasedRaycast`) is set and the level/lot constraint check `0x74CB80` passes, it calls `World_CanSeeObject (eye, targetId, 0, ignoreList, &blocker)` with: eye = the candidate goal point raised by the destination's vertical offset (destination `+0x70`; C# `mfRayCastVerticalOffset`, 1.6 in most callers), target = destination `+0x50/+0x54` (C# `mTargetObject`), ignore list = the route's ignore-for-route list (`0x81C8D0`), see-through flag 0. Not visible rejects the point and, if the result has no blocker yet, records the blocking object's id there.

### 6.2 What it reads [verified]

`ObjectService_FindById` on the target, its physics component (`g_CompBit_Physics`, shape at `+8`, centre at shape `+0x10`) and lot component (lot id `+8/+0xC`, level `+0x18`, `0x7FFFFFFF` = none); `WorldManager_FindLotById` (through `0xC62D40`, which also checks the lot's type through slot `+0x40`) and the lot's display level `+0x39C`; then repeated `PhysicsWorld_RayCastSegment` calls from the eye to the target's centre. Each hit: the target's own id = visible; an id on the ignore list = restart the ray just past the hit; a shape with flag bit 2 and type `0x65BAD16` = a see-through test `0x789A80` (lot wall data `lot+0x290`, `Lot_WorldToLocal2D`, `0x788F20` twice), and if it passes the ray continues past the hit; anything else = blocked, with that shape's owner id as the blocker. The window/door-opening branch (`0xB12360`, `0xB08B20`, `0x784B50`) only runs with the see-through flag set, which goal building never passes.

### 6.3 What it writes [verified]

Only when the target's level is above the lot's current display level: `Lot_SetDisplayLevel(targetLevel, forced, 1, quiet)` before the rays and `(oldLevel, forced, 1, quiet)` after. Each call clamps the level to the lot's range (`+0x17C`, `+0x180`; `0xB95DF0` takes lock `0x106FB00` for a per-level test), writes `+0x39C`, and rewrites bit `0x10000` on every level shape (§1). The restore call (lower level) first calls the camera object's slot `+0x54` (`[0x11E9400]+0x14 -> +0x8C`, the camera path of docs/22) [verified call, purpose inferred: floor change refresh]. Quiet suppresses scene-node updates, the message and event 68. When the target is at or below the display level, the test is read-only.

### 6.4 How often (static) [verified sites, frequency inferred]

`ForcePhysicsBasedRaycast` is set at 10 sites in the script assemblies (one of them clears it again); all build a radial-range destination:

| Route builder | Reached from | Pack (inferred) | Frequency (inferred) |
|---|---|---|---|
| `ViewObjects.CreateRouteToObject` (via `ViewObjects.RouteToObject`) | `ViewObjects.Run` (view painting/sculpture), `TraitFunctions.CritiqueArt`, `Photography.TakePhotoOfObject`, `Reminisce`, `ScanWorkOfArt`, `MoonDial.CheckHoroscope`, `AntFarm.Watch`, `PetStone.Play`, `EyeOfHorus_Teleport`; directly `Trampoline.Play`, `InteriorDesigner.EvaluateRenovation`/`TakeMeasurements` | base and several EPs | **high**: viewing art is a common autonomous fun interaction |
| `PetSurfaceComponent.CatJumpHelper.RouteToForEntry` | cats jumping onto counters, tables and other surfaces | Pets | **high** in cat households |
| `PhotographableUtil.GetRouteForTakePhoto` | `AbstractArtObject`, `SoulpeaceStatue` photo routes | WA, Supernatural | low |
| `Aromainator.Meditate` (own copy of the view route) | meditate near the aromainator | store/EP object | low |
| `Windows.PlanRouteToExtinguish` (with `DoLineOfSightCheckUserOverride`) | window interactions in `Windows.cs` | Seasons | low |
| `TombTrap` `RouteToConeNearPoint` | trap escape | WA | low |
| `InventingSkill` detonate `RouteToTarget` (x2) | explosives | Ambitions | low |
| `Sim` celebrate `Run` (`RouteToDynamicObjectRadius(..., ForcePhysicsBasedRaycast)` when tuning routes to the target) | celebrate interactions | base | medium |

The level raise happens only when the player has cut the viewed lot below the target's floor [inferred: display level of lots not being viewed is their top level]. Probe I-105-3 counts both.

### 6.5 Decision

Keep the radial line-of-sight test where it is: in sim-thread goal building. For the snapshot search nothing changes (it starts after goal building). For A10, the submit-time rule is: destination set holds a radial-range destination **and** RouteOption bit `0x2000000` is set -> plan synchronously (or run goal building on the sim thread and only the search on the worker, the docs/92 §8 split). No event 68 handling is needed in either case. A native line-of-sight over our snapshot would need the physics loose quadtree, the level-enable bits as they would be after the raise, the see-through shape types and the lot wall data; not worth it for these plans.

## 7. Verified vs inferred

Verified: the quiet flag and the skipped notify block in `0xAC0570`; the four-argument pushes at both call sites; the level-shape bit writes and the ray's `0x10000` mask bit; what `World_CanSeeObject` reads and when it raises the level; the camera call on the restore; `GoalPoint_Validate`'s arguments; the 10 `ForcePhysicsBasedRaycast` sites and their callers; `Portal_LockState`'s L0 and always-ask behaviour; the dispatcher's shared args and result order; every handler's inputs in §3 with file and line; the lock-change, owner-list and privacy registration code paths.

Inferred: that the `0x10000` bit means "collides for masks that ask for it" (the ray's mask match was not decompiled); that level shapes are per-floor walls and floors; that the camera slot `+0x54` is a floor refresh; that unviewed lots sit at their top display level; portal counts per lot and every per-plan cost in §5; the handler-list identity check on Mono 1.2.3; the household-change gap of SelectedHousehold doors; pack attribution; frequency of each line-of-sight caller.

## 8. Ledger

Rows I-105-1 to I-105-8 in docs/51 §39.

## 9. Offline closure of I-105-2, I-105-6, I-105-7, I-105-8 (2026-10-18)

The four rows the live value probe could not measure (docs/108 §4). Offline only: no game run, no ts3native change. Two checks, both fail on any mismatch and both have a self-check:

- **Emulator** (docs/63): `tools/emu/specs/los_level_mask.py` runs the game's own `Lot_SetDisplayLevel 0xAC0570` and the physics leaf visitor `0x680F80` from the exe image on constructed lots, groups and shapes, against a Python model. Command (a worktree has no `game-copy/`): `TS3W_EXE=<main checkout>/game-copy/bin/TS3W.exe python tools/emu/run.py tools/emu/specs/los_level_mask.py`. Self-check: the spec's tally must show cases whose answer depends on the level bit (a model without the bit fails those), plus `run.py --self-check` for the harness.
- **Script side**: `node tools/portal-answer-check.ts` (reads the `tools/managed-callgraph.ts build` index of the game's script DLLs and mscorlib, per-method calls and field reads/writes; options `--index`, `--decompiled`). Each check is an exact expected set: a new writer, caller, override or callee fails it and prints the difference. `node tools/portal-answer-check.ts --self-check` runs the checks on a synthetic index, which must pass, and again with a planted extra writer, which must be caught.

| Item | Verdict | Check | Result (2026-10-18) |
|---|---|---|---|
| I-105-2 (raise matters) | **verified (emulator)**; one layout link inferred (below) | `los_level_mask.py` | 321/321 cases, visitor blocks 15/15, 152 cases where the level bit decides the answer |
| I-105-6 (delegate identity) | **verified (static: IL index + the game's mscorlib)** | `portal-answer-check.ts` I-105-6a-f | PASS |
| I-105-7 (evaluator = script) | **input half verified (static)**; equivalence **open** (needs the evaluator) | I-105-7a-f; shadow read below | PASS |
| I-105-8 (mirror refresh covers every change) | **verified (static)**, with one missed writer: `CommonDoor.ImportContent` | I-105-8a-e | PASS (the gap is part of the expected set) |

### 9.1 I-105-2: the raise changes the answer [verified, emulator]

- **The ray's mask rule** [verified, disassembly + emulator]: the line-of-sight type `0x10` maps to mask `0x8FFFF` (`Physics_MaskForType 0x686B40`, switch table `0x686B80`), and `PhysicsWorld_RayCastSegment 0x686FD0` ORs `0x10000` into it when its fifth argument is set (`0x6870AB`; `World_CanSeeObject` passes 1). The leaf visitor `0x680F80` skips a shape unless, for every group in its parent chain (shape `+0x50`, then group `+0x10`) and for the shape's own word `+0x34`, `(word & mask)` is greater than `(mask & 0xFFFF0000)` as unsigned numbers: every high mask bit present and at least one low bit. Only then come the bounding-sphere test (squared distance from the ray < shape `+0x30`), the shape's own ray test (vtable `+0x10`) and the nearest-hit update.
- **The writer** [verified, emulator]: `Lot_SetDisplayLevel` passes each per-level entry of the lot (deque `lot+0x378`/`+0x37C`, block map `+0x384`, count `+0x184 + 1`) to `PhysicsWorld_SetShapeLevelEnable 0x686B30 -> 0x681F20`, which sets bit `0x10000` of that group's word `+0x2C` for levels up to the display level (after clamping to `lot+0x17C`..`+0x180 + 1`, the `+1` when `lot+0x2AC` is empty) and clears it above. The camera path (`0x96B390`, `0xF20C20`) runs exactly when the new level is lower than the current one, so on the restore of a raise, never on the raise itself.
- **Result**: with the line-of-sight mask, a wall under a level group above the display level is invisible to the ray; after the raise to the target's level the same wall blocks it; with the plain mask the bit does not matter. Edge cases in the spec: upper-floor wall with the camera on the ground floor (visible without the raise, blocked with it), basements (minimum level -1), clamp above the top level, nearest hit among several walls, shapes without a parent or under the root group, own word without low bits, sphere miss, ray-test miss, non-positive distance, empty leaf. The restore puts every group word back.
- **Still inferred**: that a lot's wall and floor shapes of level k have level group k in their `+0x50` chain (the layout fits: the same `+0x2C` word and chain the visitor reads, the per-level entries passed to the writer are such groups; the writer of shape `+0x50` was not traced). Live check if ever needed: read `+0x50` of a wall shape the ray hits on an upper floor and compare with the lot's entry for that level.
- **Correction to §6.4**: docs/107 §5.2 (I-107-14) found that lots start at display level 0 and keep the last level set; the "unviewed lots sit at their top level" inference of §6.4 and §7 is wrong. So the raise runs for every target above the ground floor of a lot the camera never cut, more often than §6.4 assumed; the decision of §6.5 (keep the test on the sim thread) does not change. I-105-3 counts it.

### 9.2 I-105-6: the handler-list reference is a version of the handler set [verified, static]

- Only the two accessors write `Lot.mOnPortalPathPlanHandler`; the add accessor uses `Delegate.Combine`, the remove accessor `Delegate.Remove` (6a, 6b).
- In the game's mscorlib (MVID pinned, 6f): `Combine` with an empty list returns the added delegate itself (each `+=` site creates a new delegate object), and with two non-empty lists builds a new chain of clones of every node of both. `Remove` returns null when the result is empty, the same reference when the value is not in the list (the set is unchanged), and otherwise a new chain of clones. The chain link `MulticastDelegate.prev` is written only by the constructors and, on freshly cloned nodes, by `CombineImpl`, `RemoveImpl` and `GetInvocationList`, which all call `Clone` (6c, 6d); the target and method fields only by the constructors (`method_info` is a lazy cache, 6e). A published delegate object therefore never changes its handler set.
- So: **same reference implies the same handler set**, and every change of the set gives a different reference or null. The converse does not hold (remove and re-add the same handler gives a new reference with an equal set); that only causes one extra re-describe, never a wrong answer.
- Design condition [inferred]: the prologue keeps the last-seen list as a managed reference (a ts3fixes static) and compares with `ReferenceEquals`. A raw pointer kept only on the native side could match a freed and reused address, because Mono 1.2.3's collector does not move objects but does reuse their memory.
- Side finding [verified, IL]: the dispatcher `Lot.OnPortalPathPlan` calls `GetInvocationList` on every dispatch, which clones every handler node and allocates an array. Each of today's 2-30 event 59 dispatches per plan (§5) allocates n + 2 objects (n handlers, the array, the args), not only the args object.

### 9.3 I-105-7: inputs complete [verified, static]; equivalence open

- The direct calls of the three managed pieces equal the inputs of §2 and §3: `Sim.OnPortalPathPlan` 22 callees (rows 2-10), `PrivacySituation.OnPortalPathPlan` 13 (row 11), the dispatcher 5 (one args object, every handler, Locked before Discouraged) (7a-c). The door fields read directly by `CommonDoor.IsAllowedThrough` are the four of the door mirror (lock type, lock owner, one-way room, owner list) (7f).
- Virtual targets: 22 `IsAllowedThrough(int, int, Sim)` implementations in the DLLs (7d); the handler's virtual call on a door reaches `CommonDoor`, `DoorSingleGender`, `Turnstile`, `NonAnimatedDoor` and `SecretDoor` (`node tools/managed-callgraph.ts overrides` on the `CommonDoor` method; the last two fail the handler's `Door` type test, docs/103 §1), so rows 4a-4c are complete. `OtherSimCanIgnorePrivacy` has the base and 8 overrides (docs/103 §3) and `DiscourageSimFromUsing` only `Ladder` (7e). A new override or callee in a patch would fail the check.
- **Open**: that the native evaluator gives the same answer needs the evaluator, which is not built. Exact check once it exists (shadow mode, no behaviour change): in a ts3fixes patch of `Lot.OnPortalPathPlan`, after the vanilla body, evaluate natively with the same (Sim object id, portal object id, rooms from/to, initialLocked, lot id) and log every pair whose answer (1/2/3) differs, with the evaluator's input record; at plan end compare the plan's `LockedDoorsDuringPlan` additions with the evaluator's recorded (door, locked) pairs. Repro and expected result as I-105-7.

### 9.4 I-105-8: every door-mirror change [verified, static], one writer missed by §4.1

- Lock fields (8a): `mLockType` is written by `SetLockTypeAndOwner`, the constructor and **`CommonDoor.ImportContent`**; `mLockOwner` only by `SetLockTypeAndOwner`; the one-way room by `SetLockTypeAndOwner` and the constructor; the owner list field only by the constructor. `DoorSingleGender`'s gender and the `Turnstile` lock list are set only in their constructors.
- Owner list contents (8b, 8c): mutated only by `SetLockTypeOwnerList`, `AddToOwnerList`, `RemoveFromOwnerList` and `HouseholdSimChanged`. The lock interaction (`CommonDoor+LockDoor.Run`) reads the list for its picker and mutates only its own lists before calling `SetLockTypeOwnerList`; nothing calls the `OwnerList` getter, so no alias can change the list elsewhere.
- Lock event (8d, 8e): `World.DoorLockStateChanged` is called by `OnLockChanged` (reached from `SetLockTypeAndOwner`) and by `RotatingWallDoor` at move start and end (a refresh with no lock change: harmless). **`ImportContent` raises no event**: it reads the lock type from the import stream and only updates the visual state.
- Correction to §4.1: add a ts3fixes patch of `CommonDoor.ImportContent` (refresh after the original) to the refresh hooks, or have the prologue re-read the lock type of doors on the named lots. Whether the import runs after the door's portals are added is not known [inferred: possible for objects placed from a saved lot or the library]; the patch covers both orders.

### 9.5 Ledger

Rows I-105-9 to I-105-14 in docs/51 §50.

## 10. Door lock state outside the lock event: import, load and copy paths (I-105-14, 2026-10-18)

Static only, no game run. Sources: the decompiled script DLLs (Sims3GameplaySystems, Sims3GameplayObjects, Sims3StoreObjects, ScriptCore) and `node tools/managed-callgraph.ts callers` on the IL index. Refreshes §4.1 and §9.4 and answers I-105-14. Ledger rows in docs/51 §55.

### 10.1 Writers of door-mirror state that raise no lock event [verified, static unless tagged]

The §4.1 mirror fields are lock type, lock owner, owner list, one-way room, the `DoorSingleGender` gender, plus kind and type flags (fixed per class). §9.4 listed the IL field writers (`stfld`). Two kinds of writes do not show up there: element stores into an array held in a field, and reflection.

| Path | What it writes | Lock event | Matters for the mirror |
|---|---|---|---|
| `CommonDoor.ImportContent` (`CommonDoor.cs:1509`), reached through the chain of every door subclass (`Door`, `NonAnimatedDoor`, `ElectronicGate`, `RotatingWallDoor`, `SecretDoor`, ...) | `mLockType` only. It reads key `0x45A3586F` with default 3 (`Anybody`) and keeps the value when the enum defines it. `ExportContent` writes the key only for `Anybody`, `Nobody` and `VIPRoom`, so an imported door ends as `Nobody`, `VIPRoom` or `Anybody`: `SelectedActor`, `SelectedHousehold`, `Pets` and `OwnerList` locks come back as `Anybody`. Owner, owner list and one-way room are not in the stream, so a new object keeps its constructor values (null, empty, `36863`) | none: it only calls `UpdateLockVisualState` | **yes** |
| `ElectronicGate.ImportContent` | after the base chain, reads `mIsOpen`; an open gate calls `SetLockType(Anybody)` | open gate: yes (after the import write). Closed gate: none | the closed-gate case is the row above |
| `Turnstile.ImportContent` (Store) | replaces elements of `mLocks` with new `LockingSpecification` objects. These are array element stores, so I-105-8a ("`mLocks` only in constructors") holds for the field but not for its contents. The add-lock code of the turnstile interactions stores elements the same way | none | **no**: the turnstile is answered per plan (row 4c, tier S) and has no mirror field |
| **Save load** (`PersistReader`, ScriptCore) | every field of a `[Persistable]` class and its bases, through `FieldInfo.SetValue`. `GameObject` is `[Persistable]`, `PersistedClass` walks the base types, and none of the door lock fields is marked `[Persistable(false)]`, so `mLockType`, `mLockOwner`, `mOwnerList`, `mOneWayDestinationRoomId`, the gender and the turnstile locks come back this way [mechanism verified; that these exact fields are in the persisted set is inferred from the missing opt-out] | none | **yes**. The IL index sees no `stfld` for these writes, so I-105-8a cannot list them |
| World builder data (`CommonDoor.LoadWorldBuilderData`, world-builder load only) | `SetLockType(...)`, then `ResortManager.AddDoorToVIPRoom` for VIP doors | yes (through `SetLockTypeAndOwner`) | covered by the event |
| Script copy: `GameObject.Clone` -> `CloneScriptData` and `CloneObjects` -> `CloneScriptDataList` (export, then import into an object created at `Vector3.OutOfWorld`) | whatever `ImportContent` writes (the first row) | none | **no door reaches it** [inferred from the callers' types]: the callers are `TraitFunctions+SwipeSomething`, `Stove`, the books' and `SheetMusic`'s `CloneForOmniPlant`, `Potion+MixPotionIntoDrink`, `BunkBedContainer.Clone` and `GameplayMovingModel.PackFurniture`. `PackFurniture` filters with `Lot.CanObjBePackedOrSold`, which rejects build-category objects unless they override `PackForMovingOverride`, and no door class does. A clone also has no portals until it is placed |

Writes on portal objects that are not mirror inputs (for completeness, no action):

- `Door.ImportContent` reads `mIsNPCDoor`, picks up a velvet rope in containment slot 0 and calls `RecalculatePortalCost`, which only calls `Lot.RequestPrivacyUpdate`. `mIsNPCDoor` is read by the `EnterDoor` test and by the apartment door-to-virtual-resident assignment, not by `IsAllowedThrough`. I-105-11 lists the direct reads of `IsAllowedThrough`: the four mirror fields only.
- `NonAnimatedDoor` (auto-shut flag) and `SecretDoor` (discovered flags) import their own state; neither is ever asked by the door handler (it tests `is Door`, docs/103 §1).
- `Lot.ImportContent` imports the door list for virtual residents (`PostImportDoorFixup` fills `mDoorsToVirtualResidentDictionary`). The door handler does not read it.
- `Ladder.ImportContent` calls `AddPortals` and `ElevatorDoors.ImportContent` calls `RefreshPortal`. Both are native portal writes and go through the docs/94 E9/E10 IC slots.

### 10.2 I-105-14: can the import run after the door's portals exist?

**Verdict: yes for bin/library lot placement and Edit Town lot rotation [managed order verified; portal timing inferred]. Save load and travel arrival raise the same problem through the reflection restore of §10.1, not through `ImportContent`.**

- **Lot from the bin or library, Edit Town place and rotate.** Callers: `Bin.PlaceLot` (from `PickObjectTask.ProcessClick`) and `BinCommon.PlaceLotContents` (from `EditTownModel.PlaceLotContents`, `EditTownModel.RotateLotContents` and `PlayFlowModel.PlaceLotContents`) -> `DownloadContent.ImportLotContents`. That method first calls the native `DownloadContent_ImportLotContentsImpl 0x997540`. Only after the IC returns does it call `ImportManagedContent` -> `Lot.ImportContent`, which calls `ImportContent` on each lot object [verified, managed code and IL callers]. So every door already exists, is placed and has run its script `Init` when its lock type is written. The IC's static reach takes the routing world lock and fires world events synchronously (`docs/data/ic-safety.csv` row `DownloadContent_ImportLotContentsImpl`, verdict UNSAFE, `World_FireEvent`) [verified reach]. Door portals are made by the native door footprint `0x80CB40` from the `RoutingSlot_Door%i_Front/_Rear` slots when the lot's footprint level is rebuilt (docs/92 §2.2, docs/84 §4.1 F-A). That rebuild may run inside the IC or on the first later use [inferred]. In both cases, a mirror built when the portal is added would read the constructor default `Anybody`, or the value the object was created with, for a door saved as `Nobody` or `VIPRoom`.
- **Travel arrival.** The destination world loads from its save (the save load below). The travelling household comes in through `Bin.ImportHouseholdForTravel` -> `DownloadContent.ImportHouseholdContents` and `ImportInventory`: Sims, households and inventories, not lot doors. A door inside an inventory has no portals [inferred], so it is read correctly when it is placed.
- **Save load.** `ImportContent` is not used. The lock fields come back through `PersistReader` (§10.1) with no event. The lot's native portals come from the routing lot data (`RoutingWorld_LoadLotData 0x82CA10`, docs/92 §2.2), while the managed proxies are created later from the script host's pending list (docs/50 C3). So the portals most likely exist before the managed fields do [order inferred; the drain of the pending list is not traced]. A mirror built when the portals are added would then read an object that does not exist yet or still holds defaults.
- **Edit Town household move** moves households only. **Moving a lot** is a bin export followed by a bin place, which is the first bullet. **Moving with furniture** never packs doors (§10.1).

### 10.3 What the docs/94 snapshot must do

1. **Do not build the door mirror when the portals are added.** The native portal add (E9), the world-load epoch (docs/76 §2.2, events 5, 7, 9 and `0x0A`), lot added (`0x0D`) and the build/buy exit slots only mark the lot's door mirror invalid. The prologue at START (§4.3) builds the door mirror of each named lot that is invalid: one managed read of the §4.1 fields per door, on the sim thread. No plan starts while a synchronous import or load is still running, because both run on the sim thread and the plan's START is a later sim-thread call [inferred from docs/50 §1: every create path is on the sim thread]. So the lazy build sees the imported and restored values. This covers save load and travel without a new hook.
2. **Add one refresh hook: a ts3fixes postfix on `CommonDoor.ImportContent`** (the `Patch` helper in `mods/ts3fixes/src/Fixes.cs`). It refreshes that door's mirror entry, or marks its lot invalid, after the original body. It is needed because nothing proves that a bin placement or an Edit Town rotate bumps the epoch. Which world event ids the import IC fires is not traced, and the docs/76 Edit Town exit is only the managed `kExitInWorldSubState` fallback. Cost: one call per imported door, player-driven, rare. A postfix on `CommonDoor.ImportContent` also covers `ElectronicGate`'s closed case and every subclass, because they all chain to it.
3. **docs/76 covers only part of this.** Its epoch (world load, travel, build/buy exit) covers the reflection restore as long as the door mirror is built lazily (point 1). None of its hooks see managed field writes, and none is proven to fire for a bin lot import. Its object events (`0x21`, `0x0E`, `0x12`, docs/79) report position and parent changes, not lock fields.
4. **Turnstile, VIP and owner-household reads stay as in §4.4** (tier S per plan). The array writes in §10.1 need nothing.
5. **Check limit.** `tools/portal-answer-check.ts` I-105-8a sees only `stfld`. Reflection restores and array element stores are invisible to it. The shadow diff of I-105-8 (mirror vs script read at every plan) remains the live proof and should run with the repros of I-105-18.

Correction to §4.1: replace "Built when a portal object's portals are added" with the lazy per-lot build of point 1, and add the `ImportContent` postfix (point 2) to the refresh hooks.
