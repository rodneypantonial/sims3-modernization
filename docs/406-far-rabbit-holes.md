# 406. Far rabbit holes: unloading rabbit holes the household does not use (design only, 2026-12-10)

Status: design, static only (Steam 1.67 decompile, NRaas source read-only). Nothing built or run. Base: `bugfix/clouded-careers-settle-1210` @2907eb1e1 (docs/370 §200, a rabbit hole is never out). Ledger docs/51 §783.

Rodney 12-10: on large worlds (about 200 rabbit holes on an 8192 world) the kept rabbit holes cost about 1000 objects and an inferred 10-60 MB, plus per-tick work, for places the household never visits. Why can this not be designed for Modernization now?

Short answer: in Modernization every `SimDescription` and every `Career` is in-process, and EA reads **every** `CareerLocation` of a career (not only the ones with workers) on global paths: the hire pick, the closest-school pick, job lists, field trips, opportunities. Those reads go through `CareerLocation.Owner` to the live rabbit-hole object (its proxy position). So a rabbit hole that carries a career location cannot leave the process and stay vanilla by construction, whatever its worker count. What can leave in Modernization: (1) rabbit holes that carry **no** career location and no household tie (a small, pack-dependent share: 0 on SV and BP), and (2) the **visual** part of every far rabbit hole (model, LODs, textures) while the script object stays. The full version (every rabbit hole whose workers are all far) needs Atlas' off-process Sim store.

## 1. What a rabbit hole is read through [verified unless marked]

- Locations are made by the rabbit hole: each career-bearing class adds `new CareerLocation(this, career)` to its `CareerLocations` dictionary in its startup (20 classes: Bookstore, BusinessAndJournalismRabbitHole, CityHall, DaySpa, Grocery, GypsyCaravan, Hideout, Hospital, Mausoleum, MilitaryBase, MovieSet, PoliceStation, Restaurant (Diner, Bistro), SchoolRabbitHole, ScienceLab, ServoBotArena, Stadium, StellarObservatory, Theatre, WorkPlaceBox). The `CareerLocation` constructor adds itself to the global `Career.Locations` (`Sims3.Gameplay.Careers/CareerLocation.cs:23-33`); `Dispose` removes it and repairs every worker (`CareerLocation.cs:47-86`). The dictionary is a saved field of the rabbit hole (`Sims3.Gameplay.Abstracts/RabbitHole.cs:4415`); `RabbitHole.OnLoad` runs each location's `OnLoadFixup` (`RabbitHole.cs:4699-4706`).
- Global readers that touch locations with no workers: `Career.FindClosestCareerLocation` picks a random location or measures the distance to `location.Owner.RabbitHoleProxy` of **every** location (`Career.cs:3534-3570`, read at 3560 and 3569; called by school assignment, Political, InfluenceSkill, cheats); `Career.ShowRandomJobs` and `ValidRabbitHoleCareers` (`Career.cs:3401-3470`) filter on `Locations.Count`; `Occupation` jobs with `JobDestinaitonType.RabbitHoleLot` choose among all rabbit holes by type (`Sims3.Gameplay.Careers/Occupation.cs:1225-1235`); `OpportunityManager` `WorldHasRabbitHoleType` (`Sims3.Gameplay.Opportunities/OpportunityManager.cs:4535`); `FakeMetaAutonomy` scans every community lot's rabbit holes for meta interactions (`Sims3.Gameplay.Services/FakeMetaAutonomy.cs:305`); field trips pick `IFieldTrippable` rabbit holes (Bistro, ScienceLab, ComboStadiumTheatre, Theatre, PoliceStation, Mausoleum). 16 `GetObjects<RabbitHole>()` sites and 9 `GetRabbitHolesOfType` types (CityHall 4, Theatre, Hospital, Grocery, Clothing, Bookstore 2 each, Stadium, School, Annex 1) in the 1.67 decompile.
- Household ties outside careers: a rabbit hole the household invested in is a `PropertyData.RabbitHole` keyed by object id and resolved with `ObjectFromId` (`Sims3.Gameplay.RealEstate/RealEstateManager.cs:244-264`); deeds are found by `GetObjects<IRabbitHolePartnershipDeed>` (`RealEstateManager.cs:178`).
- Career-free rabbit-hole classes (no `CareerLocation` made by the class): AdminstrationCenter, Annex, CollegeOfArts / Business / Science (University; `AcademicCareer` holds a direct rabbit-hole reference, docs/370 §200.2 rows 69-70), HoverTrainStation and Subway (transport; 4 and 11 type reads, route actions such as `GetInHoverTrainRouteAction`), ResortTower (BeachTower, ModernTower, SmallTower, SpanishTower), Arboretum, VaultOfAntiquity, Skydiving, EquestrianCenter (show venue for household competitions). Combos register locations through their children (§200.2 rows 1-3).

## 2. The 78-path matrix per candidate

Rows and needs as docs/370 §200.2. Verdicts: **safe** (the path never reads the unloaded rabbit hole), **trigger** (it reads it, and a page-in before the read at a safe tick keeps it vanilla), **unsafe** (it reads it at a time or in a way no trigger can precede, or the read set is every location). All verdicts [verified] from the matrix rows and §1 unless marked (i).

| # | Path | (a) no workers, no household tie | (b) light record + triggers | (c) workers all far (Modernization) | (0) career-free, no tie |
|---|---|---|---|---|---|
| 1-3 | `OnStartup` / `OnLoad` / location ctor / combo pieces | unsafe: the location is born by the object; out at load = no location (the 1208s fault) | unsafe: a record registered by us is option (a) of §200.3, rejected | unsafe | safe: no location to make |
| 4-6 | `Dispose` -> `CareerLocation.Dispose` -> `RepairLocation`; combo dispose; zombie nuke | unsafe: removes the location from `Career.Locations` | unsafe | unsafe: repairs (moves) every far worker | safe (re-cloud of a career-free lot is the ordinary re-cloud) |
| 7-8 | `CareerLoc` setter, export / import owner id | safe | safe | safe | safe |
| 9-12 | `Career` / `CareerManager.OnLoadFixup`, `SimDescription.Fixup`, `Sim.OnCreation` | trigger: save/load order (the object must be in before the first fixup) | unsafe: fixups compare against `Owner.ObjectId` | unsafe: every far worker's description is fixed in-process at load | safe |
| 13-15 | `Household.ImportContent`, `FixUpCareersAndCareerLocations`, `RepairLocation` | trigger (Edit Town already pages every born lot in, §200 row 61-62) | unsafe | unsafe: build/buy exit repairs far workers | safe |
| 16-18 | `SetSimCareer`, `FixUpActiveCareers`, `CheckForValidSchool` | trigger: load order | unsafe | unsafe | safe |
| 19-21 | `AcquireOccupation`, `SetAttributesForNewJob`, `TransferBetweenCareerLocations` | unsafe: the pick runs over every location (any NPC hire, any time) | unsafe | unsafe | safe |
| 22-23 | `AssignJob` / `AssignSchool` -> `FindClosestCareerLocation` | unsafe: distance to every `Owner.RabbitHoleProxy` | unsafe: needs the engine object's position | unsafe | safe |
| 24-27 | `GetJobInRabbitHole`, job lists, story-progression `GetJob`, roommates | unsafe for NPC `GetJob` (random location); trigger for household UI | unsafe for NPC; trigger for household | unsafe | safe |
| 28-32 | age-up, `DoTransfer`, beg job back, opportunity Sims, PrivateEye | unsafe for 28 (school pick over all locations); safe 29-32 | unsafe for 28 | unsafe: 29-31 run for far workers on their alarms | safe |
| 33-35 | `LeaveJob` / `LeaveJobNow` / `LeaveAllJobs` | safe | safe (`Workers` only) | trigger: a far worker's death or world-builder death runs in-process; can defer to a safe tick (i) | safe |
| 36-39 | `FireSim` / `DemoteSim`, story `LeaveJob`, `Retire`, `InvalidateAllJobsOnLot` | safe | unsafe for 36 (needs RH) | unsafe: story progression fires far workers at its own tick | safe |
| 40-43 | `PromoteIfShould`, `PromoteSim`, `LevelUp`, `CheckForHolidayBonus` (unguarded `Owner`) | safe | unsafe for 43 | unsafe: 43 runs on the far worker's day alarm, NRE if out | safe |
| 44-46 | coworkers, boss, partners | safe | unsafe | unsafe: promotion / hire of another worker at the same location | safe |
| 47, 50-51 | work-day alarms, day bookkeeping, PTO | safe | safe except the fake-sick text (needs RH) | trigger: the alarm time is known; page in before it, but that is every work day of every far worker (no gain) | safe |
| 48-49, 52-53 | go-to-work handle, `StartWorking` / `FinishWorking`, work interaction | safe | unsafe | safe while the worker stays far; trigger at go-live (i) | safe |
| 54-55 | `WorkInRabbitHole`, route to entrance | safe | unsafe | trigger: go-live of a worker bound for the lot (destination rule) | safe; a visit pages in by the §56 destination rule |
| 56-57 | carpool | safe | unsafe | safe while far | safe |
| 58-59 | `ShouldPushOnSim`, exit routing, beepers | safe | unsafe | safe while far | safe |
| 60, 63 | `ActiveCareerLotID`, skill / XP careers | safe | safe | safe | safe |
| 61-62 | Firefighter / Stylist availability | safe | safe | safe | safe |
| 64-65 | ProSports game day, `Stadium.StartNewGame` | unsafe for Stadium (alarm owned by the object) | unsafe | unsafe | n/a (Stadium makes locations) |
| 66 | stadium search lights | cosmetic | cosmetic | cosmetic | n/a |
| 67-71 | school hours text, field trips, graduation, `AcademicCareer`, enrol | unsafe: field trips pick among all `IFieldTrippable` | unsafe | unsafe | safe once University and `IFieldTrippable` classes are excluded (all field-trip classes make locations) |
| 72-74 | career events, Criminal / Political events, opportunity targets | unsafe: opportunity target pick by type | unsafe | unsafe | trigger: household opportunity by rabbit-hole type (`OpportunityManager.cs:4535`); NPC side as any clouded object (docs/376 D2) |
| 75 | `Opportunity.CheckRequirement` object counts | as any clouded community lot | same | same | same |
| 76 | `WorkMapTag`, `Sim.CareerLocation` | safe | unsafe | safe (far Sims have no map tags) | safe |
| 77-78 | phone, teleporter, car, restaurant cost, rewards, Business, maintenance, debug | trigger: Business / invest (household tie) | unsafe | unsafe | trigger: invest / real estate UI (§3) |

Totals: (a) unsafe in 9 row groups (1-6, 19-28, 64-74): a rabbit hole with zero workers is still a candidate for every hire, school pick and field trip in the world. (b) is §200.3 option (a): `Owner` reads need the engine object (position, id, slots, §68.1 [inferred there]). (c) inherits all of (a) and adds the far workers' own alarms (29-31, 36, 40-46). **(0) is safe on all 78 rows**: no path in the matrix reads a rabbit hole without a location; it falls under the ordinary clouded community-lot contract (docs/376 D2, §56 destination rule) plus two household triggers.

### 2.1 The Modernization-safe subset

**Set M** = rabbit holes for which all of these hold at the mark (control game, same save and mods; the list is valid only for its exact save):
1. `CareerLocations.Count == 0` read at runtime on the object and on every combo child (not by class name: NRaas Careers' `OmniCareer` / `CareersBooter` can add locations to any rabbit hole, `game-copy/nraas-src/NRaasCareer/CareerSpace/Booters/CareersBooter.cs`).
2. Not transport (Subway, HoverTrainStation), not University (AdminstrationCenter, Annex, CollegeOf*), not a show venue (`ShowVenue` and subclasses, incl. EquestrianCenter), not `IFieldTrippable`.
3. No household tie: not in any household's `RealEstateManager` (`PropertyData.RabbitHole`, combo children included), no deed object pointing at it, not the target of an active household opportunity.
4. Not on the household's lot or the selected Sim's current or destination lot (existing clouded rules).

Kinds left: ResortTower family, Arboretum, VaultOfAntiquity, Skydiving, career-free CC rabbit holes. Share [inferred from the 1208 static coverage kinds, `docs/data/clouded-static-coverage-1208.csv`]: **SV 0**, **BP 0** (BP's only career-free kind is Subway, excluded as transport; Baseline-BP has 29 rabbit holes, docs/505). The gain is on Island Paradise, World Adventures and CC-heavy large worlds only.

### 2.2 Set V: visual drop for every far rabbit hole (Modernization, no career risk) [inferred, needs RE]

The script object, its `CareerLocations`, proxy, slots and doors stay (all 78 rows vanilla, as the keep tier). What leaves: the rabbit hole's model, LOD and texture resources, the way the clouded lot imposter (memory: clouded visual = lot imposters, veto at 0xAE6080) already stands in for the lot. Open RE: whether a hidden-model rabbit hole (docs/384 hidden flags Model+Footprint) releases its model resources or only stops drawing; whether `RabbitHoleProxy` routing slots need the model's bone data. If the model is the bulk of the bytes (§4 decides), Set V is the larger Modernization win and needs no career analysis.

## 3. Page-in triggers

All triggers queue a page-in and return; the page-in runs at the next safe sim tick, never inside a native event or a lot-update callback (12-10 nested-flush crash; pattern `kCloudedArrivalDefer`, docs/370 §203, and `kCloudedNativeEventDefer`, docs/405, ledger §782, branch `bugfix/clouded-native-event-defer-1210`). A household read that must equal vanilla waits for the page-in (the interaction or UI opens one tick later); an NPC read takes the clouded answer (docs/376 D2).

| Trigger | Set M (Modernization) | Hook (managed, ts3fixes) | Atlas (career rabbit holes) |
|---|---|---|---|
| Household job search: newspaper, computer, phone | none needed: Set M holds no locations | — | `Career.ShowRandomJobs` (`Career.cs:3401/3406`), `ValidRabbitHoleCareers` (3465): page in every out rabbit hole whose career passes the filter, then run; household-scoped only |
| Household visit, go to work / class | visit: §56 destination rule (existing `VnDest` path, deferred) | existing | go-to-work handle (row 48) and the commute window: page in at the handle, before `RouteNearEntranceAndEnterRabbitHole` |
| Click / interaction on the rabbit hole (invest, buyout, get job) | interaction flush (docs/370 §114) | existing | same |
| Real estate UI | page in Set M before `RealEstateModel` enumerates (`Sims3.Gameplay.UI/RealEstateModel.cs:163`); the dialog opens a tick later | new, household UI | same |
| Household opportunity by rabbit-hole type | page in Set M before `OpportunityManager` checks `WorldHasRabbitHoleType` for a household Sim | new | same |
| New hire, story-progression hiring, promotion / work-day alarms | none: no location | — | the far model hires off-process by location id; a far worker going live at or bound for the rabbit hole pages it in before go-live (exact go-live path) |
| Far worker goes live | n/a | — | go-live checks the career's location: out -> page in first, go-live waits (non-household, seen-NPC 2 s ceiling) |
| Save / load order | Set M rows are ordinary born rows (no fixup reads them) | ts3native `ClStaysIn` narrowed (§5) | the rabbit hole of any in-process career must be in before EA's first career fixup: native load (reason 13 kept for rows with an in-process worker), far careers are off-process and are not fixed in-process |

## 4. Atlas full version: what changes

With far `SimDescription`s off-process (memory: ts3wrap store = Atlas work), a rabbit hole may unload when it has no in-process worker, student or member and no household tie. Versus Modernization:
1. Rows 9-18, 29-53, 56-59, 76 for far workers do not run in-process (their careers live in the far model); the in-process rows see only live Sims.
2. Unload uses EA's own `RabbitHole.Dispose` -> `CareerLocation.Dispose` (no in-process workers, so `RepairLocation` touches nobody) and page-in uses EA's own startup / `OnLoad`: `Career.Locations` holds exactly the in-process locations. The far model keeps its own location table (career, rabbit-hole id, lot, position) for hires and plausibility.
3. Global in-process readers (rows 19-28, 67-74) then see fewer locations. Household-scoped calls get the §3 Atlas triggers (job search, school pick at a household age-up, household opportunities); live NPC calls take the smaller set (plausible, not accurate: memory far-sim-plausible-not-accurate).
4. Overwatch `CleanupCareers` (load-up, reads `Locations` / `Workers`, `game-copy/nraas-src/NRaasOverwatch/OverwatchSpace/Loadup/CleanupCareers.cs`) and StoryProgression hiring must run against the in-process set without leaving jobs: needs a compat check (§6).
5. Reason 13 narrows to "a row with an in-process worker or a household tie".

## 5. Build sketch for Set M (Modernization) and effort

- Mark (`CbProxyRecord` / `CloudedCareersSettleCore.ProxyAllowed`): split the `"rabbit hole"` pin into career-bearing (unchanged: keep row or pinned) and Set M (ordinary community-lot row), by the four rules of §2.1. Pure predicate next to `ProxyAllowed`, with selftest cases per rule and mutants.
- ts3native `ClStaysIn`: a row flag `kPxRhCareerFree` set by the mark; reason 13 does not apply to it. Old lists (no flag) keep reason 13.
- Live scan: if a Set M rabbit hole shows a `CareerLocation` after page-in (a mod added one), pin it for the session and log `rhfar: gained-location`.
- Triggers: real estate UI and household opportunity (two hooks, deferred), the rest exist.
- Effort: about 1-2 hours of agent build (predicate, flag, two hooks, selftests), plus one correctness game run per pack world that has Set M kinds (Isla Paradiso, a WA world); SV / BP runs would show 0 rows. Set V: 1-2 hours of static RE first (model resource lifetime), build only if §4 measurement shows the model is most of the bytes.

## 6. Cost model and measurement (Bridgeport)

Per kept rabbit hole: the keep tier keeps the rabbit hole and its linked objects: SV 15 objects for 14 lots, BP 59 for 12 lots (docs/370 §200.3) [verified there], so 1-5 objects per rabbit hole; Rodney's 1000 objects for 200 = 5 each.

Measurement (one job, no timing queue; tools exist):
1. Bytes: on Baseline-BP, born game with `KeepObjects=1`, at the steady point: `tools/memory/mono-census.py --state A` (managed objects by class), `ea-heap-prof.py --out A` (EA heap by vtable), `mem-census.py --state A` (owners incl. texture/model allocations). Then the harness op that pages in one rabbit-hole lot's keep remainder, and a diagnostic op (new, test-only) that hides the rabbit hole's model (Set V probe); repeat the three tools with `--diff`. Run each tool twice (README: concurrent reads shift small counts).
2. Per-tick: alarms owned by rabbit holes (day / night light states and the daily random chance per rabbit hole, `RabbitHole.cs:4731-4750`; ProSports, school and career alarms are per career, not per building) counted with `docs/data/alarm-callback-census.csv` owners; meta autonomy per rabbit hole (`AddPublicMetaObject`, `MetaAutonomyManager.UpdateForMetaObject`, `FakeMetaAutonomy` scan) timed with the loop-cost counters (LC lane); counter slots reserved through `tools/registry.ts` at build time.
3. Projection [inferred, to be replaced by step 1]: 0.05-0.3 MB per rabbit hole (object plus non-shared model data; textures mostly shared by kind), so 50 / 200 / 500 rabbit holes = 2.5-15 / 10-60 / 25-150 MB; per tick about 3 alarms per day and one meta-autonomy object each, under 0.1 ms/s for 200 (i). Set M gets that only for its share (0 on SV / BP); Set V gets the model share of it for every far rabbit hole; Atlas gets all of it for every rabbit hole with no in-process worker.

## 7. Risks

- **NRaas StoryProgression**: hiring and school (`NRaasStoryProgression/.../Scenarios/Careers/FindJobScenario.cs`, `CareerHiredBaseScenario.cs`, `NRaasStoryProgressionCareer/.../AssignSchoolScenario.cs`, `CoworkerBaseScenario.cs`, `NewBossScenario.cs`) read locations and workers: not affected by Set M (no locations), affected in Atlas. Money (`NRaasStoryProgressionMoney/.../PurchaseDeedsScenario.cs`, `CollectDeedsScenario.cs`, `PurchaseVenueEx.cs`) enumerates rabbit holes for NPC investments: a clouded Set M rabbit hole is missing for an NPC purchase (non-household, docs/376 D2); an NPC-owned one is a household tie (rule 3) and never clouds.
- **NRaas Overwatch**: `CleanupCareers` (load-up) reads `Locations` / `Workers`; not affected by Set M; Atlas must keep the in-process set consistent before it runs. `DropInvalidVactionHomes` reads rabbit holes (resort / vacation homes): check against the ResortTower kinds before Set M includes them (i).
- **NRaas Careers** `OmniCareer`: locations on any rabbit hole; rule 1 reads the live dictionary, and the live scan pins a rabbit hole that gains one.
- **EP careers in rabbit-hole-like objects**: Into the Future `WorkPlaceBox` (a `RabbitHole`, makes locations: career-bearing, kept), Showtime venues (`ShowVenue`: excluded), University (`AcademicCareer` direct references: excluded), Ambitions / Late Night active careers on their own lots (rows 60-63: not rabbit holes, the active-career pin stays), Island Paradise resorts are household lots, not `ResortTower` rabbit holes (i).
- **Native event re-entry**: every new trigger is deferred (§3); no page-in inside `Lot.Add/RemoveObjectFromLot` or a UI callback stack that holds a native lock.
- **Household rule**: Set M excludes every household tie; triggers are household-scoped and make household reads equal vanilla; NPC reads follow the clouded contract. `[Experimental] HouseholdToo` does not apply (page-outs are not realistic-only sites).

## 8. Detach / reattach: far Sims' careers run by the far-Sim state machine (design only, 2026-12-10, `design/far-rh-detach-1210`)

Rodney 12-10: a far Sim's job is run by the far-Sim state machine (hours, performance, pay, promotion and demotion closed-form, plausible not accurate). While far, the Sim is detached from its rabbit hole; at page-in or go-live it is attached back through EA's own paths. A far Sim never loses its job. Static only (Steam 1.67 decompile, `game-copy/decompiled/Sims3GameplaySystems`), nothing built or run. Ledger docs/51 §784.

Short answer: detach and reattach work with EA's own fields and methods, and the save stays vanilla. Two levels are needed: L1 (logic: alarms and carpool off, the far model runs the job) for every far Sim, and L2 (location: out of `Workers`, a stand-in `CareerLocation` with no owner) only when the rabbit hole itself unloads. Detach alone does not remove the blocker of §2: the global readers still need the in-process locations, and option (i) below answers them for the household and lets NPC reads see the smaller in-process set. The gain on SV and BP is small (§8.6): the keep tier already keeps only the rabbit hole and its linked objects (1-5 objects each, §6). The design fits Modernization (all in-process), but it pays off on 200-rabbit-hole large worlds, that is Atlas.

### 8.1 What EA holds per job [verified unless marked]

| Holder | Where | Saved | Notes |
|---|---|---|---|
| `Career.mCareerLoc` (the bound `CareerLocation`) | `Sims3.Gameplay.Careers/Career.cs:1342-1343` | no (`Persistable(false)`) | the `CareerLoc` setter writes the owner id as well (`Career.cs:1690-1708`); a null or ownerless value **clears** the id |
| `Career.mCareerLocOwnerGuid` (rabbit-hole object id) | `Career.cs:1345` | yes | the only saved link; `Career.OnLoadFixup` binds by it (`Career.cs:2675-2699`) |
| `CareerLocation.Workers` | `CareerLocation.cs` (class), saved inside the rabbit hole's `CareerLocations` (`RabbitHole.cs:4415`) | with the rabbit hole | `Career.OnLoadFixup` re-adds the Sim if missing (`Career.cs:2686-2689`), so a stale or empty saved list heals at load |
| `Boss`, `FormerBoss`, `Coworkers` (descriptions) | `Occupation.cs:109-113` | yes | `CheckBoss` keeps any valid boss and only picks a new one when the boss is gone or invalid (`Career.cs:4498-4519`); `SetCoworkersAndBoss` = `CheckWorkers` + `CheckCoworkers` + `CheckBoss` (`Career.cs:4697-4702`) |
| work-day alarms (go-to-work, two hours before, start, end; hour after, fast walk, run) | `Occupation.cs:147-156`, `Career.cs:1396-1402` | no (`NeverPersisted`, `Occupation.cs:3364`) | made by `OnSetupWorkDayAlarms` (`Career.cs:4283`, protected), called from `Career.OnLoadFixup` (`Career.cs:2716-2719`); removed by public `Cleanup` (`Career.cs:2731-2740` -> `Occupation.CleanUpAlarmHandles`, `Occupation.cs:3333-3344`) |
| other per-career alarms: hunger solver, demotion, skipping-work check | `Career.cs:1406-1430` | no | (i) who arms and clears them not traced; L1 must clear them too or prove them harmless for a description with no Sim |
| carpool | `Occupation.cs:158`, `ScheduleCarpool` / `RemoveCarpool` (`Occupation.cs:3971`, `4028`, public) | no | `Career.OnStartup` schedules it, `OnDispose` removes it (`Career.cs:2221-2234`) |
| task event listener, work anniversary alarm | `Occupation.OnLoadFixup` (`Occupation.cs:2159-2193`) | no | event-driven by the owner Sim (none while far); keep |
| `CareerManager.Occupation` / `OccupationAsCareer` / `School` | `CareerManager` | yes | the `Career` object stays in the description all the time: it **is** the far state (level, branch, performance, days off, hire date) |

Rule: the far model writes level and performance into the EA `Career` fields directly (level changes through EA's own promote / demote methods, rows 40-42, which need no rabbit hole), so the saved description is always a normal employed Sim. No parallel record of the job exists, only of the location (§8.2 L2).

### 8.2 Detach

**L1, logic (every far Sim with a job or school)**, at the far transition, at a safe tick:
1. `Career.Cleanup()` (public): removes the seven work-day alarms; plus the hunger-solver / demotion / skipping-work alarms (i, §8.7).
2. `RemoveCarpool()` (public).
3. Keep: `CareerLoc`, the owner id, `Workers` membership, `Boss`, `Coworkers`, task listener, work anniversary.
Effect: no EA alarm path (rows 29-31, 40-43, 47-53, 56-59) runs for the far Sim; EA readers that look at the location (coworkers and boss of live Sims, the household's boss, job lists, StoryProgression) still see the far Sim as a worker exactly as vanilla. A far Sim whose rabbit hole stays in (household workplace, any live worker) only ever gets L1.

**L2, location (only when the rabbit hole is about to unload, §8.4 preconditions)**, in the same safe tick, before the lot's page-out:
1. Per out location, one **stand-in `CareerLocation`** (EA's parameterless constructor; not in `Career.Locations`; `Owner` null; `Career` = the career; `Workers` = the far workers moved over) kept in an in-process registry with: career guid, old rabbit-hole object id, lot id, rabbit-hole class, proxy position, combo parent id.
2. For each far worker: remove it from the live location's `Workers`, add it to the stand-in's `Workers`, and point `mCareerLoc` at the stand-in by a **field write** (the setter would clear the saved id; same technique as the existing `CloudedIdentity` release, `mods/ts3fixes/src/CloudedIdentity.cs:300-325`).
3. Then the page-out runs EA's `RabbitHole.Dispose` -> `CareerLocation.Dispose`, which removes the location from `Career.Locations` and repairs only Sims still in its `Workers` (`CareerLocation.cs:47-90`): nobody.

Why a stand-in and not null: `CareerManager.FixUpCareersAndCareerLocations` runs at **every** build/buy exit (`Sims3.Gameplay.Core/LotManager.cs:1514`) and Edit Town exit (`EditTownModel.cs:1343`) over **every** household (`CareerManager.cs:620-650`): a career with a null `CareerLoc` gets `RepairLocation` (moved, or `LeaveJob(kDebug)` when its career has no location: job lost), a child or teen with a null school location gets `LeaveJob` + `AssignSchool`. A non-null stand-in skips both (`Career.cs:2754-2758`, `CareerManager.cs:644`). `LeaveJob` on a stand-in is safe: it null-checks `Owner` and walks the stand-in's `Workers` for coworker and boss clean-up (`Career.cs:3665-3700`). This also corrects ledger I-660-58b (null is not safe while a build/buy exit can run).

Readers that still see a detached far Sim (stand-in, `Owner` null): any path that walks every description's career and reads `CareerLoc.Owner`. 55 `CareerLoc.Owner` reads in 26 EA files and 33 location / owner reads in the NRaas sources; most need an instantiated Sim (no far Sim has one) or an alarm (off by L1). The rest must be listed before a build (§8.7, open).

### 8.3 Reattach at page-in or go-live

Order (the deferred pattern of §3, `kCloudedArrivalDefer` / `kCloudedNativeEventDefer`): the trigger queues the rabbit-hole lot's page-in and returns; the page-in runs at the next safe tick and EA's own startup / `OnLoad` makes the locations again (`CareerLocation` ctor adds to `Career.Locations`, `CareerLocation.cs:23-28`); reattach runs in the tick after the page-in finished; the go-live or the household action runs after that (non-household go-live waits under the seen-NPC 2 s ceiling).

Per stand-in, all workers together:
1. Find the live location: the rabbit hole whose object id equals the saved owner id, location by career guid (the binding `Career.OnLoadFixup` makes; the existing `CiAttach` does exactly this, `CloudedIdentity.cs:596-614`); if the id changed at page-in (i, docs/370 §65.2), the rabbit hole of the recorded class on the recorded lot.
2. Phase A, every worker: off the stand-in, into the live `Workers`, `CareerLoc` through the **setter** (writes the current owner id).
3. Phase B, every worker: `SetCoworkersAndBoss` (protected, by reflection), so `CheckBoss` sees all coworkers already back and keeps every still-valid boss; a boss or coworker who died or moved is replaced by EA's own pick (`ChooseBoss`, `CheckCoworkers`).
4. L1 off, per worker that goes live or whose lot is back: `OnSetupWorkDayAlarms(false)` (reflection; the step `Career.OnLoadFixup` runs, `Career.cs:2716-2719`; it computes the next alarms from the clock, so the schedule is as of now), then `ScheduleCarpool(false)` under the `Career.OnStartup` condition (`Career.cs:2221-2228`). A far worker whose shift is running at go-live stays far until the far model ends the shift (EA shows an at-work Sim as nobody too); a forced go-live mid-shift ends the shift in the far model first (pay pro rata), so EA sees a Sim not at work.
5. Level and performance need no step: the far model already wrote them into the EA fields.

**Rabbit hole gone** (CC removed, world edited): EA's own rule. Set `mCareerLoc` null (field write) and call the public `Career.RepairLocation` (`Career.cs:2754-2787`): the boss's location, else the location with the fewest workers, through `AcquireOccupation`, which for the same career is a location transfer that keeps the level (`CareerManager.cs:575-583` -> `TransferBetweenCareerLocations`, `Career.cs:2789`). Its one job-loss branch (no location of the career anywhere) is closed by the guard: if `Career.Locations` has no location of the career, page one in first (closest by the registry's position); if none can come in, the stand-in stays (detached, employed) and `rhfar: no-location` is logged. School: same with `School.RepairLocation`.

### 8.4 The remaining blocker: EA reads all locations

A rabbit hole may unload (L2) only when: all its workers and students are far (non-household, not selected, scope known), no live Sim is inside or bound for it, no household tie (§2.1 rule 3), not on the household's or selected Sim's lot or destination, not transport, not University, not a show venue, and no pending page-in trigger. Then `Career.Locations` lacks its locations.

| | (i) registry for household reads, NPC reads see the in-process set | (ii) one location per career stays in, the rest unload |
|---|---|---|
| What answers the global reads | EA readers see only in-process locations. The registry (§8.2) answers the household-scoped readers, which page the needed rabbit holes in first (deferred) and then run EA's own code: job search UI (`ShowRandomJobs`, `ValidRabbitHoleCareers`, `Career.cs:3401-3470`), household hire / transfer at an out rabbit hole (page in + reattach its far workers before `AcquireOccupation`, so the household Sim's coworkers and boss equal vanilla), household school pick (`FindClosestCareerLocation`, `Career.cs:3534-3570`, at age-up / move-in / import: school rabbit holes never unload while the household has a toddler, child or teen), field trips (`IFieldTrippable` never unload under the same condition), household opportunities by type (`OpportunityManager.cs:4535`), real estate (`RealEstateModel.cs:163`) | the same EA readers see at least one location of every career, so no career has an empty location list (no hidden career, no `Locations[0]` fallback, no repair `LeaveJob`); household readers get the same page-in triggers as (i), because the closest / random pick over a subset is not vanilla |
| Live NPCs | a career whose locations are all out is not offered to live NPCs (EA hire, `GetJob`, NRaas StoryProgression), and closest / random picks run over the subset: plausible, not accurate (memory far-sim-plausible-not-accurate); far NPCs are hired by the far model | picks over the subset, every career offered |
| Household rule (results equal vanilla) | equal for every EA household reader in the trigger list; a mod path that reads `Career.Locations` for a household Sim (NRaas Careers job UI, NRaas StoryProgression acting on a household member) sees the subset: **not equal** unless each is found and triggered | same as (i): the triggers are the same; smaller exposure only because fewer rabbit holes are out |
| Share that unloads (§8.6) | most career rabbit holes not used by the household | only the extra locations of careers with two or more (SV: Culinary at Diner and Bistro) |
| Verdict | the version that delivers the goal; household-equal for EA paths, open for mod paths | safe but almost no gain on SV / BP; keep its floor as an option switch for worlds where NPC hiring matters |

Both rate the same against the household rule for EA paths, both need the same trigger hooks; (i) unloads far more. Recommended: (i), with the mod-path census (§8.7) as the gate.

### 8.5 Save and load

- No mod data in the save: the `Career` object is the far state, its saved owner id is never touched by the field writes, the stand-in and the alarms are not saved (`Persistable(false)`, `NeverPersisted`). A detached far Sim saves as a normal employed Sim with no step of ours. Nothing is reattached before save.
- The out rabbit hole's lot is written by the clouded save path like any out lot (born state); its `Workers` list may be empty or stale in the file, which EA heals at load (`Career.cs:2686-2689`). Open (i): that the clouded save path writes an out rabbit-hole lot at all (every rabbit hole is in under §200 today).
- Load: the careers-settle lesson stands: every rabbit hole loads whole at EA's lot load (ts3native reason 13) before the first career fixup, so `Career.OnLoadFixup` binds every job by id and re-arms its alarms as vanilla. NRaas Overwatch `CleanupCareers` (load-up) sees a vanilla set. Only after load, at a safe tick after the load-up mods ran, L1 then L2 run and the eligible rabbit holes page out. Cost: the rabbit holes load at every load, as now; the saving is after load only.
- Clean up our damage on load: a save made by an older build with a stand-in has nothing to clean (the stand-in is never saved).

### 8.6 What fraction unloads on SV and BP

SV has 14 rabbit-hole lots, BP 14 (plus Subway stations, career-free, transport, excluded) (`docs/data/clouded-holders-matrix-1206.csv`, lot kind "rabbit hole") [verified count of lots]. Combo children and objects per lot are not in that census.

- (ii): only careers with two or more locations: SV Culinary (Diner and Bistro both make the Culinary location through `Restaurant.cs:283`), so about 1 of 14; BP about 1-2 of 14 (Diner plus the combo restaurant) (i).
- (i): all career rabbit holes minus the household's workplaces and school, the field-trip and school rabbit holes when the household has school-age members, the rabbit holes with a live worker, the invested ones and the household's lot / destination: SV about 10-12 of 14 for a household without children, 5-8 with (i); BP similar of 14 (i).
- Bytes: the keep tier already keeps only the rabbit hole and its linked objects: SV 15 objects for 14 lots, BP 59 for 12 (docs/370 §200.3), so (i) saves about 10-15 objects on SV and about 40-50 on BP, plus one meta-autonomy object and about 3 alarms per day per rabbit hole (§6, (i)). On a 200-rabbit-hole world that is about 1000 objects (Rodney's figure). The far-Sim side (L1) saves the far workers' work-day alarms (7 per far worker, plus carpool) whether or not any rabbit hole unloads.

### 8.7 Modernization or Atlas, build list, effort, risks

Scope: everything is in-process (the `Career` objects, the stand-ins, the registry, the triggers), so it can ship in Modernization; memory ts3wrap-store-atlas-work covers only an off-process store, which this does not need. It needs the far-Sim state machine's career step (Dalexlol's far-Sim, FX lane) to own work hours, pay and level for far Sims. In Atlas the far careers live off-process and L2 needs no stand-in (§4); the same triggers and registry apply. Recommended order: L1 with the far-Sim career step in Modernization (it removes per-far-worker alarms, value on every world); L2 + (i) built behind a default-off switch and judged on a large world (Atlas ladder), because SV / BP gain is 10-50 objects.

Modernization build list:
1. `FarCareer` core (pure, selftest + mutants): detach eligibility (L1 / L2 preconditions of §8.4, household / selected / unknown scope never), reattach order (phase A / B), gone-rabbit-hole rule, registry record.
2. ts3fixes: L1 detach / re-arm (`Cleanup`, `RemoveCarpool`, reflection for `OnSetupWorkDayAlarms`, `SetCoworkersAndBoss`); L2 stand-in, field write, registry; reattach after page-in; extend `CloudedIdentity` (`CiRelease` / `CiAttach`) instead of a second release path.
3. Triggers (deferred): household job search, household hire / transfer at an out rabbit hole, school / field-trip keep rule, household opportunity, real estate (§3 rows; two exist).
4. Far-Sim hook: go-live of a far worker bound for an out rabbit hole waits for page-in + reattach; mid-shift go-live ends the shift in the far model.
5. Post-load pass: L1 then L2 at a safe tick after load-up mods; no load-path change (reason 13 stays).
6. Census (static, before the build): every `CareerLoc.Owner` / `Career.Locations` read (55 EA sites in 26 files, 33 NRaas hits) classified: needs a Sim / needs an alarm / walks all descriptions / household-scoped. The last two classes become guards or triggers; an unclassifiable NRaas path keeps its rabbit holes in.
7. Harness op `rhfar` (detach / unload / reattach counts, `no-location`, gained-location) and a save-reload job.

Effort: census 1-2 hours; build 1-7 about 4-6 hours of agent build with selftests; game runs: SV and BP correctness (detach, build/buy exit with stand-ins, household job search, save-reload), then one large world on the Atlas ladder.

Risks:
- Mod paths (NRaas StoryProgression `FindJobScenario` / `CareerHiredBaseScenario` / coworker and boss scenarios, Overwatch, NRaas Careers `OmniCareer`) reading `Owner` of a stand-in (null): NRE inside the mod, or a fire / transfer of a far Sim. Census gate (item 6); until classified, a far Sim that NRaas StoryProgression acts on is reattached first (or its rabbit hole stays in).
- Story-progression firing / retiring a detached far Sim (rows 36-39) bypasses the far model: route it to the far model or reattach first.
- Object id after page-in (i): the reattach falls back to lot + class + career; a CC rabbit hole that changes class or lot falls to EA's repair rule.
- Uncleared per-career alarms (hunger solver, demotion, skipping work) on a far Sim (i): list before build.
- Household rule for mod readers in (i): not equal unless each is triggered (§8.4).

### 8.8 Career step built: L1 detach, closed-form far career, reattach at go-live (2026-12-10, `feature/far-career-step-1210`, built, NOT RUN)

Rodney 12-10: Dalexlol has no career work, we build the far-Sim career step. PR #977 (far stack, imported into the 1208v base as e4e77ddca) has no career model: its docs/355 §8.2 lists `FarWork` / `FarSchool` as **not built** and instead guards every EA level-change entry (FS-8 `FhsLevel` on `PromoteIfShould` / `DemoteSim` / `XpBasedCareer.LevelUp`, wake first) and wakes a held Sim at every due alarm owned by its description (Hook A), which includes the work-day alarms: without this step an FS-16 far Sim with a job is rebuilt every work day. The step plugs into that stack without editing its files (adapter: `FcFarSet` / `FcHeld` read the FS-16 table `sFt4Desc`, `FcPlayer` uses the FX-1 `FxDescScope`).

| Part | As built | Basis |
|---|---|---|
| Who | FS-16 T4 record (description held, no Sim), scope `Other` (`FxDescScope`; household, selected, unknown never; `IsPlayerDesc` too; HouseholdToo not read), `Career` with a level and a `CareerLoc`, `mIsAtWork` false. Medical / LawEnforcement, elders, teens and younger never reach T4 (FS-16 rules). School: not handled (no child is T4) | `FarCareer.cs`; `FarSimT4.cs:61` [verified] |
| L1 detach | the seven work-day alarms are removed as `Career.Cleanup` does (`Occupation.CleanUpAlarmHandles` + the three `Career` handles), **not** through the virtual `Cleanup`: Business, Education, Journalism and ProSports overrides also remove alarms the reattach could not re-arm. Carpool: none to remove (EA schedules one only for a selectable Sim, `Occupation.cs:3975`). Kept: `CareerLoc`, owner id, `Workers`, boss, coworkers, demotion alarm (description-owned, armed only when a demotion is imminent; Hook A wakes as before), ProSports game-day alarms (same) | decompiled `Career.cs:2731-2740`, overrides read [verified] |
| Far model | once a sim hour, on a change of the far set and on a go-live: every scheduled shift (`DaysOfWeekToWork`, `StartTime`, `DayLength` of the current level) that starts after the detach and has ended is worked. Pay = `PayPerHourOrStipend x SalaryMultiplier x DayLength` (EA's `FinishWorking` formula, `Career.cs:3146-3156`) through EA's `PayOwnerSim` (household funds, no Sim needed: the retirement-pay precedent, docs/349 §2.2). Performance: seeded draw per shift in [-6, +12] (mean +3, `FarCareerCore.U(id, day)`), written into `Career.mPerformance`; >= 100 queues a promotion (performance 0, as EA's `SetLevel`), <= -100 a demotion, never below level 1 (EA's `DemoteSim` fires at level 1). No holidays, sick days, vacations: plausible, not exact | `FarCareerCore.cs` |
| Level | queued as `Pending` while far: EA's level setters must not run on a description with no Sim (docs/349 C-b, `Music.SetLevel`), and FS-8 wakes a held owner at each level-change entry. Applied at reattach through EA's `PromoteSim` / `DemoteSim` once the Sim exists (EA's own branch pick, promotion bonus, outfit, alarms) | docs/349 §2.3 [verified there] |
| Reattach | go-live: the post-hook of EA's `SimDescription.Instantiate(Vector3, ...)` (UnloadDesim.cs `PosHook`, every overload ends there) asks for a pass in the next frame, after FS-16 forgot the record (a level change inside FS-16's rebuild would re-enter its wake). The pass: settle to now (a running shift ends pro rata, no performance step), apply `Pending`, write the model's performance back, then EA's `OnSetupWorkDayAlarms(false)` as `Career.OnLoadFixup` does (`Career.cs:2716-2719`), only with a `CareerLoc`. Also on: player scope (no pay, alarms back), FS-16 released the record without a Sim (alarms back on the description: vanilla FS-16 state), kill switch. A changed job or a gone description drops the record | §8.3 step 4 |
| Save | nothing of ours: the `Career` object is the far state, the removed alarms are `NeverPersisted`, records are runtime only (world change: `UdReset` -> `FcReset`; EA re-arms at load). A pending level change is lost if the game quits while the Sim is far (counted at reattach only) | §8.5 |
| Switch | `farcareer` (`kFarCareer`, default **ON** with the clouding fold, Rodney 12-10); inert unless `farsimt4` (FS-16, default off) and `cloudedborn` (its tick runs in `CbStep`) are on; `farcareer 0` = kill switch: the next pass reattaches every record | `Instantiator.cs`, `Fixes.cs` |
| Counters | 6207-6218 (docs/registry.md): detached, settles, shifts, pay, promotes / demotes applied, reattached, re-armed, refused player, pending lost, must-be-0, errors. Log: `ts3fixes: farcareer: detach / reattach / drop`, first 60 lines | |
| Tests | `tools/selftest/farcareer/run.ts`: 45 rule checks (thresholds, headroom, pay over one / four weeks, open and closed shifts, overnight shifts, hourly settles = one settle, reattach record = sum of settles), 17 source-shape pins (pause gate included); `--mutate` 18/18 killed; `--cov` 21/21 decisions both ways | |
| Queue | `tools/harness/queues/far-career-step-1210.json` (one BP job, repro `farcareer-bp`: the far take of `clouded-desimfar-bp`, then detach, 4 sim days through the closed form by back-dating the record, go-live by camera, reattach checked, household untouched). Correctness only, dry-run, NOT STARTED. Hollow when the far NPC has no job | |

Hollow guard (12-10): the harness `pick` skips household, selectable and unknown-scope Sims and fails with `farcareer: no employed far NPC` when no detached far NPC has a job; queue dry-run clean, not started.

Not built here: L2 (stand-in `CareerLocation`, rabbit-hole unload), the §8.4 triggers, the mod-path census (§8.7 items 2-6). Open:
- Plausibility tuning (drift [-6, +12] per shift, about one promotion in 33 shifts) is [inferred] (ledger §788); vanilla NPC performance never moves (`Career.UpdatePerformance` returns for an NPC, `Career.cs:4907`), vanilla NPC promotions come from story progression.
- EA or NRaas story progression promoting / firing a far Sim still goes through FS-8's wake first (the Sim is rebuilt, then the reattach runs in the next frame): the model's `Pending` is applied on top. Rare; a merge rule can come with the census.
- A forced go-live during a shift: EA's re-armed alarms start from the next work day; the running shift is paid pro rata by the model.
