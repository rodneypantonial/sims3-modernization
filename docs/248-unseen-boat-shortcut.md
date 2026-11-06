# Unseen boat trips (switch `unseenboat`)

Built 2026-11-06, static only, never run in game. Branch `feature/unseen-boat-teleport`. Tags: [verified] read in the decompiled scripts or the repo, [inferred] not proven, [measured] from a run.

## 1. Problem

docs/247: after `GetInBoatRouteAction` fades the Sim in, `DoRoute` calls `ReplanFromPoint` synchronously on the sim thread; plan time is 92% of those runs, 245 runs >= 100 ms, 37.4 s on IP in one run, worst 341 ms, same on Baseline [measured, docs/247]. The replan is sync because the release ini has `[RouteAsync] Kinds=0, ForeignKinds=0`.

What the replan is for [verified]: the Sim's route was planned as a Sim. `GetInBoatRouteAction` picks a boat (`GetBoatForGetInBoatRouteAction`: owned, reserved or chosen boat, else `GetNpcBoat`, else `Vehicle.CreateTaxiBoat`), places it, puts the Sim in as driver, sets the boat as follower and returns `ContinueAndPopPathAndReplan`. The replan makes the same route again with the boat's routing profile. On arrival `BoatScriptAdaptor.PostRoute` runs `boat.OnRouteFinished`, which gets everybody out and parks or releases the boat.

## 2. Design (Rodney, 2026-11-06, by purpose, unseen only)

| Trip | What happens |
|------|--------------|
| Transport: the water must be crossed, the boat is only the way there | No get-in, no boat. The Sim waits for the travel time where it stands, is placed at the goal, plans the last metres |
| Goal on a houseboat lot | The same wait, then EA's `Houseboat.PlaceSimAtEntrance`, then the route options off as `Houseboat.cs` does after that call |
| Anything else | Exact path |

An earlier build of this branch replanned from a water point near the landing and held the boat frozen. It still spawned the boat and did the get-in, and it was dropped for this design before any run.

### How the trip is classified

`UbCore.Trip` plus `UbGate`, before any plan, from the route and its goal:

- Transport needs proof: `Route.GetOption2(EnablePlanningAsBoat)`, no `BeginAsCar` / `BeginAsBoat` (`UfCarOrBoat`), goal on another land component (`UfSameComponent` -1, the game's flood colours through ts3native codes 11-13). Same colour: a walk, not ours, D handles it. Unknown colour: exact, `unseenboat_rj_unknown`.
- Houseboat: the goal's `Lot.IsHouseboatLot()`, docked or not. The goal lot is not the Sim's own current lot.
- A route that would swim across instead of taking a boat cannot be told apart without the plan. It counts as transport too: nobody sees which it would have been [inferred: harmless].

### What keeps the exact path

| Rule | Check | Counter |
|------|-------|---------|
| Trip under 40 m, a plan inside a plan, not the Sim's own task | `UbTrip` | none |
| Route ends as a boat or in deep water, start indoors or swimming, caller does not follow the route, task may not yield | `EndAsBoat`, `DestinationMustBeInDeepWater`, `UfOutdoorGround(start)`, `UfFollows`, `MayYield` | `rj_route` |
| Pet, under teen, group or passenger, riding, carrying or carried, a social | `UfPreSim(sim, false)` | `rj_sim` |
| Interaction needs the boat or the water | `UbCore.Denied`: the finish list plus Boat, Waterski, Surf, Sail, Fish, Scuba | `rj_sim` |
| Sim or goal in view | `UfWhy`, `TownieUnseen`, `UfGoalUnseen` | `released_seen` |
| An owned, reserved or chosen boat exists: it must end up at the goal | `sim.GetOwnedAndUsableBoat(...)` non-null or `disallowedOnlyTemporary` | `rj_owned` |
| Goal on the active household's lot, apartment, shell, moving-houseboat rule, resort, dive lot, a lock, indoors, raised, in the water | `UfRelaxedLotWhy`, `UfOutdoorGround(dest)` | `rj_goal` |
| Goal lot private with no SafeSpot verdict, or the verdict says no | `UfVerdict`; a community lot or the street passes without one | `rj_goal` |
| Goal not routable and no spot within 8 m | `IsPointRoutable`, `UfNearGoal` | `no_spot` |

A goal in the water (water destination of Rodney's table) is on this list: placing a Sim in water needs a swim posture and no tested path does that. Open question for Rodney, see §7.

Sims already on a boat never reach this code: the Sim is the route's follower only before the get-in, and `UfHeld` refuses riders. Passengers likewise: a group is refused, and a Sim driven by another Sim has no plan of its own.

### Failure behaviour

Nothing moves before the end of the wait, so every failure is the exact plan from where the Sim stands, late by at most the wait:

- Seen, moved, killed, exit reason, interaction ended, not live: `UfHold` returns false, the exact plan runs. The Sim is where it was, which is the correct state.
- `PlaceSimAtEntrance` or the routable recheck fails: exact plan, `no_spot`.
- A gate throws: exact plan, `rj_route`. Nothing around the wait swallows exceptions, so a task reset passes through as in D.
- After placing, the plan is the normal one from the goal; a transport placement enters `sUrPlaced`, so D's repair check runs when the Sim is seen and plans again.

## 3. Gate and saved stacks

The brief's hard rule is no swap on a method that can yield or sit on a saved stack. `UnseenBoat.cs` adds no `Patch`. The call is the first thing in `RouteBackoffHook.PlanBackoff`, under the existing `Route.Plan` hook. `tools/swap-stack-audit.ts` passes.

Why that spot and not `UfPre`, `UfPlanBody` or `UfPlan`: D's hold sleeps inside those, so a save can hold their frames, and a build that changes a hook-side body refuses such a frame once (docs/242). `PlanBackoff` is not on D's hold stack, and every refusal of D falls through to it. It only yields in async plans, and every release ini has `Kinds=0`. So those three keep their IL and this update refuses nothing there [verified: `git diff` empty for `UnseenFallback.cs`, stack read in the source].

The wait itself sleeps in the Sim's own task like D's `UfHold`, the same function. A save during it holds frames of `UbGo`, `UbTrip`, `PlanBackoff` and the hook: same class as D, and removing the mod resets that Sim once, same limit as docs/242. No state goes into saves.

`UbTrip` clears unseenfbplan's cut mark across the wait and sets it again after, or a marked plan would never reach the wait [inferred: the mark is only read by the plan; verify run shows `unseenfbplan` cuts still count].

The plan stays in `PlanBackoff`'s frame, so the trip adds no frames above it (issue #92).

### Reuse of the car path

`UfCarOrBoat` and D (`UfPre`) refuse boats for a reason that does not apply here: D wants a land proof, `same < 0` is its rejection 338. What is reused: `UfCarOrBoat`, `UfHold`, the ghost start and end, `UfPreSim`, `UfRelaxedLotWhy`, `UfOutdoorGround`, `UfVerdict`, `UfNearGoal`, `PlaceSim`, `sUrPlaced`. What differs: the proof is inverted (colours must differ), no group moves, `UfPreSim` non-relaxed, the owned-boat rule, the houseboat branch, and it runs after D refused rather than inside it. It does not depend on `unseenroute` or `unseenfbpre`.

## 4. Boat kinds

[verified decompiled] `Boat : Vehicle, IBoat`: BoatTaxi (water taxi), BoatSpeedBoat, BoatSpeedFishingBoat, BoatRowBoat, BoatSailBoat, BoatWaterScooter (jet ski), BoatPaddleBoat, WindSurfboard. `Houseboat : GameObject, IBoat` is not a `Boat`. No gondola class exists.

| Kind | How it behaves here |
|------|---------------------|
| Water taxi (BoatTaxi), NPC boats from `GetNpcBoat` | Transport: skipped, no boat is made |
| Owned speedboat, sailboat, rowboat, jet ski, paddleboat, windsurfboard | Exact (`rj_owned`): it must end up at the goal |
| Houseboat as goal | Teleport onto it |
| Houseboat moving under its own route, a Sim leaving a houseboat | Exact: not this route; the start colour is unknown from a houseboat lot |
| Paddleboat agents (`PaddleBoatBody`, every tick) | Untouched |

Skipping the taxi means `GetNpcBoat`'s boats are not used for this trip; nothing depends on that [inferred].

## 5. Counters

`[836-849]`, agent `unseenboat_*`: `gate`, `seen`, `unseen` (replans after a get-in, with the switch on or off: the real unseen share, the 89-99% of docs/247 is locomotion updates), `shortcuts`, `no_spot`, `rj_route`, `rj_sim`, `houseboat` (subset of shortcuts), `rj_owned`, `candidates` (trips classified as transport or houseboat), `released_seen`, `rj_goal`, `max_hold_min`, `rj_unknown`.

## 6. Existing fixes

NRaas: GoHere `mAllowBoatRouting` turns boat routing off; `RoutingComponentEx.DoRoute` still calls `ReplanFromPoint`; ErrorTrap has deref classes only. None covers this. Web search: docs/24, 2026-11-06 entry.

## 7. Not verified, game run needed

Queue `tools/harness/queues/verify-shortcut-boat.json` (IP): smoke, natural verify (`unseenboat_shortcuts>=5`, then `verify-shortcut.ts --name unseenboat`), both orders of `--ab unseenboat` for route bars R1-R6 (`gate2-report.ts`), forced repro `ip-unseen-boat-loop`.

- [inferred] How many real trips classify: `candidates` and `rj_*` will show it. If owned boats dominate on IP, `rj_owned` says so and Rodney decides.
- [verified] `SimRoutingComponent` sets `EnablePlanningAsBoat` by default for a child or older, or when a boat is given; several callers clear it. Not yet observed live on the routes docs/247 logged.
- [inferred] The flood colours put islands in different components on IP, and a goal on an island has a known colour.
- [inferred] `PlaceSimAtEntrance` is enough for a Sim on foot: EA uses it for a Sim beside the houseboat and after a boat get-out.
- [inferred] A waiting Sim on the shore shows nothing: same as D's hold.
- Open for Rodney: goals in the water stay exact.
