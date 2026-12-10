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
