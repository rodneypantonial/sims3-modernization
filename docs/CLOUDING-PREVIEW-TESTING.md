# Clouding preview: what to test

Branch `preview/clouding-all-on`. What is on and off, how to build, and the full list of known issues: [the preview page](handoff/preview-clouding.md).

**Back up your `Saves` folder first** (`Documents\Electronic Arts\The Sims 3\Saves`). **Use a copy of a save for every test, above all for part 2.**

Clouding means: a lot far from your family and camera leaves memory, and comes back when it is needed. We want you to find problems. A failed test is a useful result. A fix pull request with the harness result is welcome (see `CONTRIBUTING.md`).

Clouding is **on by default** in this preview. You do not need to change a setting for part 1.
**No game run of exactly this build was made before the preview.** The switches and defaults below were read in the code. "Not run" means that the test entry itself says it was never run in the game.

## How to run a test

1. Install the preview. Build the test agent with `node tools/harness/build-agent.ts` and put `build/ts3agent.package` in `Mods\Packages`.
2. Start the game: `python tools/probe/ts3probe.py serve --launch`. Keep it running. Wait for the main menu.
3. Run a test: `node tools/harness/repro.ts run <id> --no-load`. The ids are in `tools/harness/repros.json`; `repro.ts list` shows them all.
4. Most tests here start a **new game** from the main menu, so they need no save. If a test loads a save (`Baseline-BP`, `Baseline-BP-Spring`), make one with that name first (`CONTRIBUTING.md`, "The same save") and leave out `--no-load`.

Notes:
- We read these commands in the harness. We did not try this exact manual order with this build.
- `cycle.ts --restart` installs the packages of your checkout. Do not use it if you want to test the preview files.
- Most queue files in `tools/harness/queues` name builds that are not public. Use the test id, not the queue. To make your own queue, start from the header of `queue.ts`.
- Allow about 10 to 30 minutes for one test (estimate). Our queues stop the long ones after 45 to 60 minutes.
- Some queue checks (log lines, script errors) do not run with `repro.ts` alone. Look in `ts3native.log` too.
- Steam 1.67 and the EA app 1.69 both have clouding, but one part differs: on EA, a lot that loaded only in part is not loaded a second time (`BesideSkip`). Houseboat pictures are Steam only. For EA, set the variables in "Harness EA mode" in `CONTRIBUTING.md`.

## Part 1: on by default (most important first)

| Feature and switches (all ON) | How to test | PASS looks like |
|---|---|---|
| **Saving with clouded lots.** All lots come back before a save. `kCloudedSaveComplete`, `kCloudedNoEmptyLot`, `kCloudedSavePageInFirst`, `kCloudedSeparateSave`, `kCloudedSaveQueue` | `clouded-savecomplete-sv`. By hand: play until lots are clouded, Save, Save As, load both. The `separate-save-*` tests are out of date: do not use them. | `status out=0` right after the save. The reload has every lot with its objects. |
| **Loading a save with clouded lots.** `kCloudedSaveLoad` | `clouded-saveload-sv` (entry says not run) | `saveload-roundtrip differs 0`, no household lot is held back. |
| **Returning to a clouded lot.** `kCloudedBorn`, `kCloudedRecloud`, `kCloudedRecloudAuto`, `kCloudedSlicedPageIn`, `kCloudedPreload`, `kCloudedCatchUp` | `recloud-sv` (not run), `clouded-preload-ring-sv`, `clouded-sweep-sv-smoke` | `census=equal`; sweep shows `FAIL 0`. By hand: same objects as before, plants and food are older. |
| **Trips and moves.** The trip waits until every lot is back. `kCloudedTravelHold`, `kCloudedTravelHoldTraveler` (NRaas Traveler) | `clouded-travelhome-sv` (its note says unverified). `travel-hold-roundtrip-bp` (unverified) loads a save named `Baseline-BP`. No such save: travel by hand, both ways. | Both trips start after the wait. You are home, in live mode, `status left 0`. |
| **Family switch** to a family whose home is clouded. `kCloudedPlayPick` | `family-switch-picker-loads-sv`, `family-switch-picker-yes-save-sv`, `family-switch-et-yes-sv` (all not run) | The new family is active and the house has the same number of objects. |
| **Sims elsewhere.** Sims of clouded homes are kept as records and come back. `kFarFirst`, `kFarSimAway`, `kCloudedDesimStub`, `kCloudedDesimReturn` | `clouded-desim-return-sv`, `farwalk-street-sv` | `ledger check same`, no Sim is lost or there twice, also after a reload. |
| **Damaged lot repair** from an older copy. `kCloudedLotRepair` | `clouded-lot-repair-older-sv`, `clouded-lot-repair-trip-sv`, `clouded-lot-repair-save-mid-sv` (all not run). Our queues for these set `PageCopy=0` under `[Clouded]`. | The save goes through after a full copy, the lot is repaired in the background, the reload has its objects. |

`kFarHold` and `kFarSimRing` say `False` in the package, but `kFarFirst` turns both on. You do not need to change them.

## Part 2: off by default, please try these too

These can go wrong. **Only use a copy of your save, and test one switch at a time.** They stay off in the preview.

How to turn one on:
- **For one test run:** add `--set <name>=true`. The name is the switch in small letters without the `k`. Example: `node tools/harness/repro.ts run <id> --no-load --set farsimoccult=true`. It is only on for that game session. Part of the switches may be read at world load; then use a package.
- **For normal play:** `node tools/setup/build-fixes.ts --on kFarSimOccult` writes an extra package to `build/`. Use it in place of `ts3fixes.package`, never both. Build from the source of this preview.
- **`ts3native.ini`:** change the key under its section in `Game\Bin\ts3native.ini`, then restart the game.

Most useful result first:

| Setting | What it should do | Test and PASS | Known problems and risk |
|---|---|---|---|
| `kFarSimOccult` | Occult Sims and aliens can also become far Sims | `farsim-occult-roundtrip` (loads `Baseline-BP`): every result step passes | Off until a round trip passes. Entry says not run. A Sim may come back with different motives or moodlets. **Can harm Sims in a save.** |
| `RabbitHoleCloud=1` in `[Clouded]` | A lot with a rabbit hole can leave memory; the building and Sims inside stay | `recloud-rabbithole-sv`; `recloud-rabbithole-sv-off` is the control | Watch for Sims stuck inside work or school. Save risk unknown. |
| `CarrySaveArmed=1` in `[Clouded]` | A save writes held-back lots without loading them, so saving is faster | `clouded-carrysave-a-sv` | **Highest risk.** The safe stop in the middle of a save is not verified. **Can give a save with wrong or empty lots.** |
| `kCloudedHomesKeepOccupied` | A home stays loaded while a resident is there or waits to return | `clouded-desim-return-homeskeep-sv`: returned = removed | Entry says unverified. Uses more memory. |
| `kCloudedHomesAtLoad` | Empty homes can stay out from the start of a world | No own test: use `clouded-travelhome-sv`, then move a family into an empty house | No result known to us. Check that the house is complete after the move. |
| `kCloudedGenericProducers`, `kCloudedGenericDecay`, `kCloudedGenericProcesses` | More objects catch up on missed time (junk piles, terrariums, dishwashers and so on) | `clouded-catchup-generic-producers-sv`, `clouded-catchup-generic-decay-sv`, `clouded-catchup-generic-processes-sv` | Changes objects on lots of other families. Too much or too little catch-up is the likely fault. |
| `kTripPregnancyMerge`, and `kTripPregnancyMergeHh` for your own family | A pregnancy that began on a trip keeps its details at home | By hand: get pregnant on a trip, go home, check the baby | No test entry. **Changes Sim data in the save.** |
| `kFarObj`, `kFarObjLight`, `kFarObjLot`, `kFarObjApply`, `kFarObjFire` (in this order, each needs the ones before) | Quiet far lots use less time: their timers wait | `farobj-park-promote`, `farobj-park-save` (load `Baseline-BP-Spring`) | `farobj-park-save` **failed** in its last noted run: the timer count changed at a save. **Can lose or repeat timers in a save.** |
| `kAutoMoveLotPick`, and `kAutoMoveLotPickHh` for your own family | A Sim who moves out by itself does not pick a private, apartment or dorm lot | By hand: let a Sim move out, look at the new home | No accepted off/on result in our list. The move is saved. |
| `kWildLotSkip` | Wild horses, raccoons and deer skip a lot they could not reach | `wildhorselot-check`: `verdict: FIXED`. This only tests the decision. | Natural play result is missing. Low save risk (our view, not tested). |
| `kLotEntryPet`, `kHorseLotEntry` | A pet's failed door route does not spoil the route for everyone; horses go to the mailbox | `lotentrypet-check`, `horselotentry-check`: `verdict: FIXED` | Seen working in normal play, but no off/on check in the game. |
| `kSocialWorkerOnLot` | A social worker who is already on the lot starts the visit after a short wait | `bp-socialworker-onlot` only reads the state; wait for a natural case | Not tested in the game. The wait is a timer in the save. |
| `kCloudedTokenPrune` | Cleans old clouding notes from memory in long sessions | By hand: a session of some hours, then go back to clouded lots | No test entry. Look for missing or double objects. |
| `kCloudedVenueRunGate` | Another way to hold a Sim's action until a clouded venue is back | By hand: send Sims to clouded venues | A fallback only. No result known to us. |
| `kFarthestLotSorted` | Faster search for the farthest lot | By hand; needs a speed comparison | Not measured. Not part of clouding. |
| `kSaveCleanup`, `kSaveCleanupAggressive` | Removes old weak relations and empty records from a save | By hand: compare relations before and after | **Deletes data from the save on purpose.** The second one deletes more. Not part of clouding. |

**Only for finding a cause**, not features: `farsimshadow` (calculates far Sims but does not use them; while it is on, the real far Sims stop), `kFarHoldShadow`, `kFarObjShadow`, `kFarObjLotShadow`, `kFarObjPulseProbe`, `kFarFo6Oracle`, `kCloudedPageInCost`, `kCloudedVisitorCensus`, `kCloudedSaveMergeMeasure`, `kCloudedPinUnderRe`, `kCloudedSaveRefuseShort` (refuses every save while a lot misses objects). Do not use `kCloudedUrnTestOps`: it breaks graves on purpose.

## Where a fix starts

Source is in `mods/ts3fixes/src`. Log lines are in `Game\Bin\ts3native.log`.

| Area | Files | Search the log for |
|---|---|---|
| Saving, repair | `CloudedSaveAll.cs`, `CloudedSaveGuard.cs`, `CloudedSeparateSave.cs` | `clouded-savecomplete:`, `save-guard: ERROR`, `cloudedsaveload: save retry` |
| Lots leave and return | `CloudedBorn.cs`, `CloudedRecloud.cs`, `CloudedRecloudTrigger.cs`, `CloudedCatchUp.cs`, `GenericCatchUp.cs` | `recloud-auto:`, `census=differs`, `clouded: native fault` |
| Trips | `CloudedTravelHold.cs`, `CloudedTravelHoldTraveler.cs` | `cloudedborn:` |
| Family switch, moving | `CloudedPlayPick.cs`, `CloudedMoveIn.cs`, `MoveFix.cs` | `cloudedborn: play pick` |
| Sims elsewhere | `DesimReturn.cs`, `UnloadDesim.cs`, `FarSimWho.cs`, `FarSimLive.cs`, `FarObj.cs` | `cloudedborn desimreturn`, `farsim` |
| Animals, social worker | `WildLotSkip.cs`, `EaBugs500.cs`, `EaBugs500b.cs`, `SwOnLot.cs` | script errors |

## Not in this preview: please do not test

- Saves that are never refused. In this build a save can still be refused or fail.
- Clouding a lot while other Sims are on it, and the new handling of lot visitors and NPC parties.
- The fix for cancelled actions when a lot clouds again.
- A shorter freeze when a lot clouds, and the fix for the festival lot freeze.

## Known issues

- Rarely you see "save was not written". Save again before you quit, and keep disk space free.
- A save can stay stuck; it can take 10 minutes before it ends.
- The game freezes for about 0.5 to 1 second when a big lot clouds, and about 2 seconds for a very big festival lot.

## What to report

Edition (Steam 1.67 or EA 1.69), the version line at the top of `ts3native.log`, the test id or your steps, PASS or FAIL, changed switches, `ts3native.log`, the harness output, and any crash report or `ScriptError` file. Remove your user name from paths. **We do not need your save file.**
