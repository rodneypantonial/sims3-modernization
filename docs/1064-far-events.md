# 1064. Far events: every timed gathering runs, ends and shows up like a far Sim (2026-12-27)

Design only. Nothing built, nothing run. Base 955fc05bdd.

Rodney, 12-27: cloud all events too, end them while clouded, or show them when we view the event; computed on demand with
catch-up, like far Sims. Goals per event:

- (a) its lot can be clouded while the event runs
- (b) it can end while clouded, with EA's own outcome
- (c) viewed midway, the lot loads with its guests there, in a state that fits the moment
- (d) no per-tick cost while unseen

Marks: **V** = read in EA's decompiled code or our code for this doc, or marked V in `docs/handoff/event-crowds-1212.md` (then
"EC"). **I** = inferred, the lane confirms it first. EA line numbers are from the local decompile (Steam 1.67 scripts); each lane
checks EA 1.69.

## 1. Shared core

### 1.1 What EA already gives us

| Fact | Mark |
|---|---|
| A party is a `RootSituation` whose stages are timed by `AlwaysPersisted` alarms (`HouseParty.cs:145, 222, 285, 287`, `NpcParty.cs:64, 160`). A waiting party costs an alarm, not a tick, and is already in EA's save | V |
| Household party guests are descriptions until the invite stage, then `Instantiate(Parent.Lot)` in one loop (`HouseParty.cs:313`) | V |
| An NPC party brings its NPC guests only when a selectable Sim enters the host's lot (`NpcParty.WaitForSelectableGuestToArrive.OnSimLotChanged` starts `BringNpcGuests`). Nobody comes: EA has no guests there | V |
| `HostedSituation.OnParticipantDeleted`: a deleted host ends the party, a deleted guest leaves the list | V |
| Our NPC re-cloud cancel accepts only `VisitSituation` and `GoHereWithSituation` (`RecloudCore.NpcSituationOk`); any other situation is a reason to refuse | V |

So the smallest core does not simulate a party. It **holds EA's own object at a stage where it is only alarms, answers questions
about it with a pure function, and either lets EA continue (viewed) or applies EA's outcome once (ended unseen)**.

### 1.2 The record

`FevRec`: `Key, Kind, Lot, Host, Guests[], Start, End, Seed, Phase, Flags, Ea`. IDs are `ulong`, times are sim ticks, `Ea` is the
reference to EA's object (null for a festival, which EA has only as venue tuning and hours).

- Phases: `Planned`, `Held` (runs unseen, EA's object parked), `Staging` (being built for a viewer, lot still clouded), `Live` (EA runs it), `Ended`.
- `Seed` = hash(world, kind, lot, host, start). The same event gives the same answers before and after a load.
- `Guests` comes from EA's list where EA has one. Else it is drawn from the seed at the first question and kept in memory.

### 1.3 state(t)

`FevCore.StateAt(rec, t)` reads only the record, the tuning copy and t. It returns the phase, the number present, and per guest
`{here, activity, spot index}`:

- Arrival: start + a seeded offset within EA's arrival window. Leaving: end minus a seeded offset.
- Activity: a weighted seeded draw from the kind's table in 30 sim-minute slots, so two views in one slot agree.
- No accumulated values. Anything that adds up (party mood, tips) is an integral over [start, t] in closed form.

### 1.4 View: catch up, then show

**General rule, every far event (Rodney, 12-27):** "we build the event in slices and keep it clouded until event is ready to show up
complete and ready." No body and no event object is built until the player views the event. Then it is built in slices over several
ticks while the lot stays clouded, and it is shown in one step, complete, never half-built. Viewing includes what EA brings to a
household Sim (a prom date calling at home). An event that is already live for a household Sim (rules 2 and 3) is not clouded again;
the prom is the case where a household Sim attends and the NPCs still get no body (3.6).

No staging before the event's Start; an adapter that wants early arrival sets an earlier Start.

1. The existing ring and page-in path (docs/355, `CbPageIn`) says a lot is viewed. It asks `FevOnView` on every pass while the view
   lasts: true = building, keep the cloud; false = ready or no event. The record is `Staging` while it builds.
2. Each call does one slice. Compute state(now). Page in the lot under the cloud [I: possible; F0b confirms]. Build from the far records,
   host first, at most one Sim per frame, within `BudgetOk` / `TakeGoLive`, at most 20 guests per event (D6; EA's own list at a
   household party is not cut), at unseen spots inside the lot.
3. When every present guest is built: hand EA's object its next stage (objects such as arch and cake come with it), push each guest's
   activity as an ordinary interaction, set `Live`, lift the cloud. A pose that cannot be entered at once becomes "standing, then goes
   there". Only guests whose arrival time is later than now walk in afterwards (`EcSpot`, which `farroadpause` guards).

**Meanwhile** the player sees the cloud, as before the view. No progress display. Nothing is built while paused or in a mode without
sim work, so the cloud stays until play resumes.

**Look away during the build:** no more calls, so no more slices. EA's object is still parked and nobody was handed to it, so far-Sim
takes the built Sims back after the normal far dwell [I; needs no F9]. A new view continues with whoever still has a body.

**Event ends during the build:** `End` runs once, as unseen (1.6). The build stops, the built Sims are released to far-Sim under the
cloud, then the lot is shown without the event.

**Something cannot be built** (the cloud never stays for ever):
- A guest or object fails twice: skip it, log it. The event is complete without it. A household party's guest is never dropped: EA's
  own loop takes over (3.7).
- The host fails, or EA's next stage fails: lift the cloud, EA's normal path runs, a `farevents: EMPTY` line fails the repro.
- Ceiling: 30 real seconds of unpaused viewing [I; F0b measures build times]. Whatever is still missing then counts as failed, under
  the two rules above.
- If fewer than half could be built, fill from other idle NPCs through `eventcrowd`'s picker before the reveal, only for kinds with a
  public crowd. **A viewed running event is never shown empty.**

### 1.5 Leave again

After the normal far dwell, a `Live` event with no household Sim present goes back to `Held`: copy guest ids and activities, park
EA's stage, then let far-Sim take the bodies. A household-hosted party never goes back to `Held` (D2). EA would end the party when the host's body goes (1.1), so `FevTaking(id)` guards one
hook on `HostedSituation.OnParticipantDeleted`; when the bodies are back, `FevRebind` puts the new `Sim` references in EA's lists.
Until lane F9 exists, an event that was viewed once stays live to its end.

### 1.6 End while clouded

- EA's own persisted end alarm is the trigger when there is one. Else one shared due queue holds one alarm for the earliest end.
- `End(rec)` runs in one sim-thread call without a yield: check EA's object is still there and not exited, apply the outcome, exit
  EA's object, drop the record. A save cannot fall between these steps, so the outcome cannot be applied twice or be lost.
- Values that need a `Sim` (`BuffManager`) go into the far record's moodlet list that far-Sim already restores (`FarBuff`,
  `LoadBuffsFromTravel`) [I: accepts a new moodlet with a start time; F0 confirms]. Relationships are on descriptions and are set
  directly [I per call; many EA helpers take `Sim`].
- `End` calls EA's method when it works without bodies. If not, the lane writes only the missing effect and lists it in its section.

### 1.7 Save and load

No mod data in saves. The save holds EA's own object in its own stage with its own alarms. After load the core scans
`Situation.sAllSituations`, the SimFest schedule and the festival hours once and makes the same records again (same seed). Without the
mod, EA's alarm fires and EA runs the event. During `Staging` a save first finishes the current guest; after a load the build starts again and skips Sims that have a body. While `Held` after a view, EA's
description lists stay filled; only the live-Sim lists are short, so the event is thinner without the mod, not broken.

### 1.8 Cost

Zero per tick: no broadcaster, no poll. Work happens at create, view, leave, end and load. `FevOnView` is a dictionary lookup by lot.

## 2. Table

Build and test times are wall-clock for one agent; "test" is game time for smoke plus off / on arms. All lanes also need the core.

| Event | EA class | Created by / ended by | Outcome touches | Breaks today when clouded | Own work beyond the core | Build / test |
|---|---|---|---|---|---|---|
| Player wedding party | `WeddingParty`, `WeddingCeremony` | Phone; social (`SocialCallback.cs:1750`) / last guest or time | Marriage, `MissedWedding`, parents' buffs, time off | Cannot be planned when the fiance has no body (`WeddingParty.cs:56`) V; arch and cake on a lot not loaded I | Fiance and guests kept or built; page-in before the invite | 40 min / 30 min |
| NPC wedding | `WeddingCeremony` | `ResortManager.cs:767` / ring exchange or impatience | Same, NPC side | Candidates need bodies V | Outcome on descriptions | 45 / 25 |
| Festival | none; venue tuning, `SeasonalLotMarker` | Season and hours | Nothing for an NPC I | Clouds only outside its window V (docs/370 §164) | Window rule, crowd before reveal | 45 / 40 |
| NPC party (10 kinds) | `NpcParty` + subclasses | Managers / hosts or guests left | Liking change on going home | Far hosts dropped by `RemoveInvalidHosts` (`npcpartyhost`); no guests for a camera view V | Guests on view | 45 / 30 |
| Player party (house, pool, feast, costume, teen, slumber, gift, keg, LAN ...) | `HouseParty` + subclasses | Phone / `AllGuestsHaveLeft` | Host and guest moodlets, liking, bonus | Burst of builds EC | Guests built one per frame before arrival | 30 / 25 |
| Bachelor party | `BachelorParty` | `Phone.cs:4651` | `BridalMonster`, `Groomzilla` | Needs `Host.Partner.CreatedSim` (:484) V | Fiance rule, shared with wedding | in wedding lane |
| Funeral | `Funeral : HouseParty` | `Phone.cs:4633` | Always neutral; topics only | `WhoDied` read from the lot at creation V | None beyond player party | in player lane |
| NPC show | `NPCShowManager`, `PerformerSituation` | Daily alarm 1:00 / "Show Ends" alarm | Pay and career of performer I | Wrong performer picked EC; stage not loaded I | Hold performer, stage on view | 40 / 25 |
| SimFest | `SimFestManager`, `Proprietor` | Daily schedule alarm / winner | Winner, trophy, money I | Proprietor and stage need bodies I | Seeded winner | 45 / 30 |
| DJ | `DoDjSituation`, booth | Service or club / alarm | Tips, skill I | Audience thin EC | Dance crowd | 25 / 20 |
| Gig | `Gig : Job` | Household career only / job timeout | XP, cash, missed-gig event | Audience only from live Sims (`Gig.cs:176`) V | Audience demand, page-in | 25 / 20 |
| Prom | `PromSituation` | Weekly draw (:527) / own stages | Buffs, dates, King and Queen, romance | Builds every teen, may page in homes EC | No NPC teen body unseen; candidates from descriptions | 45 / 30 |
| Graduation | `CollegeGraduation` | First graduate / own stages | `IGraduatedFromUniversity`, diploma | Acts on live Sims (:255) V | Procession on view | 35 / 25 |
| Sports game | `ProSports` | 18:00 for 3 h / career | Win and loss record, performance, pay | None in the lot: it is inside the stadium V | Fans outside on view | 20 / 15 |
| Autograph, vaccination, clinic, film promotion | own situations | Household career, max-duration alarm | Money, XP | Audience only from live Sims EC | Audience demand | with gig |
| Protest, field trip, trick-or-treat, lecture | own situations | Alarms, live Sims | Little for NPCs I | Thin or missing EC | One table each | 50 / 40 |
| NPC birthday | `AgeUpNpcSituation` | Age-up alarm I | Age change | A body or lot is needed I | Outcome through far age-up | with misc |

## 3. The events, worst gap first

### 3.1 Weddings
- **Player wedding, bachelor party.** Never faked. The far fiance of a household Sim keeps a body, or `CreatedSim == null` checks
  make the plan impossible (`WeddingParty.cs:56`, `BachelorParty.cs:484`) V. One predicate for this exists as a plan in event-crowds
  §5 item 10; F1 first checks whether it was built since. The lot may be clouded until 2 sim hours before the guests are invited
  (lead x game speed, as in docs/398), then stays loaded to the end. Guests are built one per frame before the invite stage.
  Arch, cake and seats must be there before the first guest.
- **Stages** V: `WaitForGuests` I, `GatherRound`, `ExchangeRings` (forces the social), `AfterCeremony`, `HaveWeddingCake`, or
  `WeddingCanceled` after impatience (docs/563).
- **NPC wedding** (resort V; NPC pairs marrying on their own I). Unseen end: married, wedding name and household as EA does it.
  Use EA's relationship change to spouse: `LongTermRelationship.cs:1021-1047` calls `Genealogy.Marry` for descriptions V (whether it
  covers every effect of the ring callback at `SocialCallback.cs:1501` is I). Parents who are guests get EA's buff V. An NPC relative of the household may marry unseen (D3: yes); a household relative gets the
  moodlet only if present. No random
  cancel: EA's cancel comes from impatience or a jilt, and neither has a chance we may invent.
- View midway: before the rings, pair at the arch, guests seated; after, cake stage. **The ring moment is never skipped into view:** if a viewer
  arrives within 10 sim minutes of it, stage `GatherRound` and let EA run the exchange.

### 3.2 Festival
Built: page-out outside the window, replay on page-in (docs/370 §164, docs/398), crowd on a loaded lot (`EventCrowd.cs`). Missing:
- (a) `FlRefusal` refuses the whole open window. New rule: refuse only while viewed, a household Sim is there or coming, or the 3:00
  season kick is pending.
- (b) Nothing to pay out for NPCs I. At close the record drops; the lights alarm belongs to the marker and the replay already sets it.
- (c) `eventcrowd` brings one Sim per real second after the lot is loaded, so a midway view starts empty. The core asks
  `EcResidents` and the target for the count, and builds the whole group (at most 20) before reveal. `EcTick` then only replaces leavers.
- (d) `EcTick` skips lots that the core holds.
- A household Sim at the festival (tickets, contests, pictures) means live.

### 3.3 NPC party
EA's result is always `kGoodParty` (`NpcParty.GetPartyOutcome`) V, and the liking change is applied when a Sim goes home (`OnSimGoingHome`) V.
- Unseen to the end: EA itself had no guests, so there is no outcome to apply. Exit EA's object. No invented friendships.
- Viewed with the camera only: EA shows a host alone. For goal (c) the core starts `BringNpcGuests` on view, with
  `npcpartyhost` waking the host. That is more than EA does (D1: yes).
- An invited household Sim on its way: live from that moment.
- `kCloudedNpcParty` already pages the home in for bonfire and keg; it becomes "page in when viewed" for unseen parties. Food, fire
  and keg objects are created on `OnHappening`, so they appear with the view.

Built (F3, `FarEventNpcParty.cs`, `farevnpcparty`, not run in game): `StageLive` is never null ("Not-held live events" below), so "Exit EA's object" above is not done: EA runs and ends the party. On a view of a started party whose guests EA has not brought, the core builds them behind the clouded lot and the adapter then calls `BringNpcGuests`. Household, selected and unknown-scope guests are never in that call. Smoke: `tools/harness/queues/far-events-npcparty-smoke-1227.json`. All of this is read in code [verified]; game behaviour is not run [inferred].

### 3.4 SimFest and NPC show
- Schedule: `SimFestManager` static and persisted V; `NPCShowManager` alarms are `NeverPersisted` and set again at startup V.
- `NPCShowManager` can pick a description without a body (:250) and build it on the target lot (:269) V. A held show keeps only the
  description. F5 builds without `performerjobs` and `simfestcrowd`; without them it keeps two EA behaviours: a small SimFest audience number, and a townie with a job may be drawn as performer.
- SimFest unseen, no household contestant: winner = draw from a fixed seed (1.2, D4) weighted by performer level, the inputs of
  `Proprietor.DetermineSimFestWinner` (:833) [weights I]. Clear with `ClearSimFestData` V. Viewed midway: earlier acts are done, act n runs.
- `showstagerelease` (docs/973) must run on every exit, or the stage stays "in progress".

### 3.5 Gig, DJ, autograph, vaccination, clinic, film promotion
- Gigs and career sessions are household jobs: never faked, their pay stays EA's (`ModifyXPAndCash` V). The core only pages the lot in before
  `kHoursBeforeGigToPullAudience` and turns the missing number in `Lot.RouteRandomNPCSimsHere` into `eventcrowd` demand (event-crowds E5). One
  hook serves gig, SimFest, DJ, film and vaccination EC.
- NPC DJ: the club's crowd is a venue target like a festival. Unseen end: nothing but the service exit I.

### 3.6 Prom and graduation
- **Prom: no body for an NPC teen while unseen (D5).** `PromSituation.sInstance`, persisted; most of it is inside a rabbit hole. EA builds
  every teen (:1029-1069) and reads the new Sim with no test V. What needs attendees:
  - Random events (King, Queen, fight, kiss, ditch, moodlets) run only for a **selectable** Sim inside (`GoToProm.Update`,
    `ExecuteEventForActor`) V. No NPC is ever King or Queen and no NPC gets a moodlet, so there is nothing to compute for them.
  - Pictures are taken only for a selectable actor (:186-216) V; the picture shows the date's body.
  - The one use of NPC attendees: a household teen with no date draws a kiss or new romance from the teens inside
    (`GetDateOrRandomRomanticInterestForSim`, :867) V. It filters and weights on descriptions, and the writes take descriptions V;
    that they work with no body is I.
- Smallest design: with `farevschool` on, a prefix replaces `PushAllNpcTeensToLocationOneShot` and builds nobody (this also drops the
  docs/1056 path that builds held teens for the prom). A second hook adds the eligible NPC teens' descriptions (teen, not at boarding
  school) to the candidate pool of :867; without it a household teen would lose that result.
- Household teens: EA's events, draws and weights, nothing computed by us (rule 1). A household teen's date is still built and sent to
  the home by EA (`OnPushDatesToActiveHousehold`, :694) V. Attending does not build the NPC crowd.
- Viewed (camera on the school lot before the end): the NPC teens are built in slices and pushed to `GoToProm` as EA does.
- Graduation: one `CollegeGraduation` at the graduation rabbit hole (:119, :129) V. A household graduate or invited relative = live. Unseen NPC
  graduates: moodlet into the far record, diploma I. View midway: gowns on, throw or celebrate outside.

### 3.7 Player party and funeral
Household hosts, so nothing is faked. **Never clouded, also after the household's Sims have left (D2, "Keep it live").** `GetPartyOutcome` divides the summed guest mood by the number of guests and adds celebrity and bonus points V;
a guest who fails to build would change the score, so the core never drops one: it retries, then hands it back to EA's loop. Lot
rules as for the player wedding. Funeral: `WhoDied` is read at creation V, so the lot must be loaded when it is planned if it was the death lot [inferred, not checked in code].

### 3.8 Sports and the rest
- Sports: result is per player inside the career V; far career already owns NPC work. Only fans at the stadium entrance around 18:00 and 21:00.
- Protest: needs an organizer with a body EC; hold as Planned, build on view. `CloudedGapsA2.cs` already has a protest check.
- Field trip, trick-or-treat: built from live Sims EC; household child = live. Unseen NPC children: no outcome I.
- Lecture: classmates only if live EC; build on view.
- NPC birthday: goes through far age-up, no gathering unless viewed I.

**Seen in a file list, not read:** `OrientationSituation`, `ForeignVisitorsSituation`, `MascotIntroSituation`,
`ScienceActivationGatheringSituation`, `UFOInvasionSituation`, `BarBrawlSituation`, `WelcomeWagonSituation`, `HoldAuditionSituation`,
`BandInstrumentSituation`, `TournamentManagement` (martial arts, chess), store-world events. Until read they count as "live only":
their lot is not clouded while they run, as today.

## 4. Rules

1. Household, selected and unknown-scope Sims are never teleported, faked or written by this feature (docs/1024). Test:
   `IsPlayerDesc` / `HouseholdExempt`, an exception counts as household.
2. An event is **live only** (`FevFlags.Hh`) as soon as such a Sim hosts it, is on its way, is there, performs or competes in it. The core
   asks again at every phase change and before `End`. An invited Sim who does not go does not make it live; that Sim gets EA's
   effect or none, never one of ours.
3. A live-only event's lot may be clouded only before the lead window. It never ends clouded. A household-hosted party's lot is never
   clouded while the party runs (D2).
4. No empty lot at a view (1.4 step 5). A refusal always falls back to "loaded, EA runs it".
5. EA's outcome only: when EA has no outcome for an unseen event, we apply none.
6. A Sim is at one place: the core claims host and guests in the far ownership table (docs/handoff/fs6-ownership-1204.md); a claimed
   Sim cannot be drawn for a second event or by `eventcrowd`.
7. Everything behind switches, default off until its repro passes.

### Rodney's decisions (2026-12-27)
| # | Question | Decision |
|---|---|---|
| D1 | NPC party, only the camera views the lot: show guests? | Yes |
| D2 | Party hosted by the household, its Sims leave: may the lot be clouded? | No, "Keep it live" |
| D3 | An NPC relative of the household marries while nobody watches | Yes |
| D4 | SimFest unseen | Winner by a fixed random seed |
| D5 | Prom: NPC teens | No body while unseen; built in slices over several ticks only when the player looks at or sees the event. General rule, 1.4 |
| D6 | Most guests | 20 per event |

**D6 reading (2026-12-27):** the stricter one holds: 20 guests over all events together, as `eventcrowd` does now (`FevBook.Room`); this wins over any per-event reading above.

**Built in F0b (FarEvent.cs), Rodney 12-27: the lot stays clouded until the event is complete; an event that does not hold up is fixed, not kept live.**
- A failed place is tried twice. A guest's place then goes to the next Sim of the eventcrowd picker (never household, selected, unknown or claimed; parked Sims are skipped).
- Leads are the host and the host's partner when listed as a guest (a lane whose honoree is someone else makes it `Host`). A lead is never replaced.
- Withdrawn (`farevents: WITHDRAWN lot= kind= why= sim=`): a lead that cannot be built (`lead-not-built`, `lead-elsewhere`, `lead-no-sim`, `lead-threw`), a guest with no filler (`no-filler-*`), no D6 room for a lead, the 30 s crash guard (`ceiling`). The event is not shown and not resumed; the far record stays, a new view tries again, and it ends far at its end. A household Sim getting involved gives it to EA (rule 2).
- Look-away (camera not near the lot): claims released, build paused, lot stays clouded, bodies stay hidden. End during the build: `End` once, lot shows without the event.
- `Hold` is retried for Planned records every 2 s of unpaused play (after load, after a view ends, after a household Sim leaves).
- Part 4: the hidden bit is set again every frame while staging. Guests are built at the lot centre (no `FrbAt`) and placed with EA's safe spot at the reveal; one that ends off the lot goes back to the centre (`off-lot=`). Toddlers and babies are not staged away from home. Far moodlets land on every body path (`DsBuilt`, needs the unload de-sim hooks). `FevAdapter.View(r)` is called every 2 s while the camera is at a started event on a loaded lot (idempotent; loaded lots are not staged, the adapter decides how guests appear). `Viewed` is set only when the camera is near. `Resume` runs in the frame of the reveal. A build cannot page the lot in: the clouded row is gone before the freeze, so `BeforeEnter` returns early (read in code).
- Forced load with places open (save, travel, edge wait, mode change): nothing waits for the build. A household Sim at the edge of a lot parked for a held stage releases it in the next unpaused frame (`FevStaging` is false while `SpiWaitState` > 0; before 2026-12-28 it waited up to the 5 s edge cap) [read in our code, not run in game]. The build goes on in slices with our bodies hidden and they show together when complete; a shown lot is staged the same way (load with the camera on it, floor and unit views, held sweep). A save unhides our bodies before the write (`FevBeforeSave`, `CloudedSaveBarrier.cs` `SbRunOnce`); they are hidden again after it. EA save kinds pass `LoadSaveManager.SaveGame` or `SaveTravel`, both hooked in `ApplyCloudedBorn` whether clouding is on or off (`CloudedBorn.cs:412-413`, `Fixes.cs:629`); if either hook fails, far events stay off [read in our code; that no EA writer bypasses both is from docs/412, inferred here]. Bodies of a build that is not shown stay hidden until far-Sim takes them. Unproven until a smoke: the order of hold, load and EA's own stage at a world load (`farevents: order` lines).
- Not built: leave again for running events (F9). Views without the sliced page-in still only `Resume`.

Pre-mortem:
- An NPC host often has a body elsewhere at view time: the event is withdrawn (`lead-elsewhere`). Watch `withdrawn=` in the smoke.
- Far-Sim may never take a released, hidden body: it stays hidden until the lot shows, then is unhidden.
- A save or travel during a build does not withdraw it: the build goes on afterwards. Nothing of ours is saved, so after a load EA's parked stage runs on by itself unless it is parked again.
- A withdrawn event whose `End` refuses is dropped as ended with a MISSING line; EA's parked object stays.
- A filler has its own arrival time, so it may stand without a pose.

### Cut-off builds, claims and the Hold contract (items A, B; 2026-12-27)

- **Claims (B):** `FevClaim` / `FevHoldLot` take an optional event key (signatures unchanged). Each key keeps its own end per Sim and per lot: held while any key's end is ahead, so the later end wins. A renewal keeps the later end (key 0 overwrites only its own). `until` 0 releases only that key's entry; an unreleased one runs out by time. The first live claim of a started or staging event owns the Sim, else the first live claim: another event does not build it (`claimed`), a future event never blocks a running one, and ownership goes back when the running one releases. An adapter that claims for a future event passes `from` = `r.Start` to `FevClaim`.
- **Forced load, mode change, save during a build (A):** nothing is withdrawn or unhidden for good; see part 4 above. **Withdraw or end during a build:** when the lot shows, bodies this build created stay hidden and are queued; in live, unpaused frames they are given back with `FxTakeForUnload`, one a frame, 5 s apart per Sim, camera or not. A body a running build wants waits, hidden, and is taken over. A claimed body is unhidden and dropped from the queue, as is one that is household or selected by then. After 10 refusals, or with far takes off (`unloaddesimfar`, [Far] Surface=1), it is unhidden and stays an ordinary Sim. Household, selected and Sims that were already there are never queued or taken. The queue is memory only: after a reload saved bodies stay ordinary Sims.
- **After a load:** records are rebuilt in the world-load-finished handler and `Hold` is called there [inferred: no EA alarm ticks before that handler returns]. A started event on a loaded lot away from the camera is held too, never resumed live; its lot stays loaded, so it is built again only after a re-cloud and page-in, else it ends far. Not held: an event the camera is at during the load (EA runs it with whatever Sims the save has).
- **Hold contract for adapters:** return true only when EA can no longer run the event by itself (no EA alarm, situation or party tick starts, advances or ends it), also in a save made now and loaded again, until `Resume` or `End`. Return false when EA was not stopped, and write nothing then. Idempotent: it is called again after every load. The core counts a false once per record (`not-held`, log `farevents: HOLD-FAILED`). The core cannot check a true: an adapter that writes nothing (NPC party sets `StageLive`, so `Hold` is never called) must return false.
- `Parked(r)`: true = EA saved our parked state for this event. When the core will not hold such a record (household involved, over, shown lot outside a load) it calls `Resume`.
- A held EA object may end on its own (`Alive` false: record dropped, claims released) or advance when a selectable Sim enters; `Resume` must accept a stage EA already advanced.
- `FevRelease(sim, key)` needs the key the claim was made with (`r.Key`). A claimed Sim also keeps its body through a lot unload (`UdOdd`) until the claim ends.
- Known limit: a lane switched off before the load has no adapter registered, so an object its `Hold` parked stays parked. No adapter on this branch parks anything; the first one that does must add the switched-off cleanup (`Scan`, `Parked`, `Resume`).

### Not-held live events: staged on view (2026-12-27)

For an event EA must run itself (NPC party F3, prom F7, orientation F11). Behind `farevents` and the lane switch, default off. Not game tested.

- **Interface:** one member, `bool? FevAdapter.StageLive(FevRec r)`. null (default) = holdable, the Hold contract above applies. true or false = EA runs it: the core never calls `Hold`, `Resume` or `End` and logs no `HOLD-FAILED`. true = the guests may be built now.
- **View:** with the camera at a started event, the clouded lot stays parked while `r.Guests` (those `StateAt` says are there) are built hidden, one a frame, under the D6 20 cap, claimed with `r.Key`; the lot is held. Then all show, and `View(r)` and `Pose` run in that frame. A lot already loaded is staged the same way, but it is visible while building.
- **Household companion:** on a lot shown for a household Sim, a walked-in NPC linked to it or in its situation (`HhLinkedNpc`, unknown = linked) is unhidden in the same frame, not held until the stage ends.
- **Show anyway** (`farevents: shown early why=`, counter `early=`): 10 s unpaused deadline, error. Also end of event, switch off and look-away, which free claims and places too. A household or selected Sim on the lot or heading there shows the lot at once, and the build goes on with the new bodies hidden until complete or the deadline (`FevStage.Hh`); household Sims are never moved, hidden or given back.
- **Failed guest:** retried once, then left out. No filler, no withdraw. A guest with a body elsewhere is left to EA.
- **Release:** claims end at the event end; claims and places are freed when EA dropped the event, the lot is clouded again, the switch goes off and at world quit. After a load the book is empty; a Sim that already has a body is not built again. Nothing new is saved.
- **Guests on the way:** an NPC host or guest who walks in while the lot is parked gets the footprints back (`SpiFootprints`, models stay hidden), walks in hidden (`FevWalkIn`) and is unhidden at the reveal or on every other exit; nothing sleeps and the lot does not show early. Household and selected Sims and Sims of unknown scope keep the old path (the lot shows).
- **Failed guest (decided):** retried once, then left out with one log line; its claim is released. It never blocks the reveal.
- **Priority:** while an event is staged, held or running on a lot (`FevOwnsLot`), the liveness floor and visit venue (`LgVenue`), `eventcrowd`, the far scene, the far yard scene and far walkers skip that lot (`ownskips=` in `farevents-status`). Sims already on it stay; no household effect. The core filler only replaces a failed non-lead place one for one.
- **Camera:** at the end of the page-in the camera counts as near inside the camera's own page-in ring (`CldCamNearM`, 250 m or more with raised lot detail). A lot paged in for another reason (preload ring at 310 m, fill, floor, household) shows first and is staged visible when the camera comes. Hiding that needs the page-set part (`RecloudCore.cs`, `CloudedPreload.cs`): keep a lot with a due `StageLive` event out of those sets until the camera is in the ring. Not done.
- Unproven: EA 1.69, how EA's event code reacts to a parked lot (not read).

### Third review (part 10, 2026-12-27)

- `FevBook.Drop` releases the record's host and guest claims (every drop site).
- The held sweep runs the household check for a second event while the lot has a stage; that event is then resumed while the lot is still clouded for the first one (at most the 30 s build).
- `Table()` goes through `FevTableOf` (a throw gives no table). `FevShownStep` tries one lot at a time; a record left Staging with no stage goes back to Held.
- A failed unhide keeps the body in `sFevStuck` (`stuck=` in `farevents-status`), retried every frame and before a save. A failed hide keeps it owned by its stage.
- No load-time cleanup for a body saved hidden (unhide still throwing at the save): on load nothing tells our hidden bit from EA's own, and we keep no sidecar. Whether the bit is saved at all is inferred.
- Open: a view of a clouded lot can stage a held event before its start (`FevBook.Stageable` tests only the end; the earliest start wins).

### Second review (part 9, 2026-12-27)

- One stage a lot: a second event stays Held and is taken when the first stage ends (held sweep, or `FevFinishShown`).
- `FevUnhide` never throws and runs before a body leaves our tracking (reveal, give-back, keep, error path, before save).
- No `Hold` while ts3native is not live (`CbLive`); a parked EA object is resumed. Gated at park time, not at load: the native may register later than the hooks.
- The 20 cap counts hidden bodies of other events still waiting for a take. A body a running build wants stays hidden and is taken over, not unhidden by its claim.
- Look-away on a shown lot: a Sim that walked off is not pulled back at the reveal. Still so: hidden bodies act on autonomy meanwhile, a filler may take the place of one that left (one more visible than planned), far-Sim may take a released one.
- Unit tests cover the book and `OnBack`; the game-side rules are source rules in `tools/selftest/farevents/run.ts` with `// mutant:` markers, not run in game.
- Package variants -f and -g were built with `--tag`, which adds a `<!-- build <tag> -->` line to the tuning XML: their `tuningDigest` differs from -b to -e with no tunable change (all 1824 values equal between -e and -f).

## 5. Build order: lanes for several agents

Each lane fits one agent of about 100k tokens, has its own worktree and its own queue file. Build times: about 7 h of agent work in total,
about 2.5 h elapsed with four agents; game runs about 5 h on one machine, one after another.

### 5.1 F0, the core (alone, first)
**F0a, 20-30 min: commit the interface.** Files `FarEventCore.cs` (no game types), `FarEvent.cs` (`Fixes` partial, prefix `Fev`), and one stub per
event lane. **F0b, 60-80 min:** the bodies, selftest `tools/selftest/farevents`, status op, load scan.

F0a adds all switches, registrations and stubs at once. So event lanes do not touch `Fixes.cs`, `Instantiator.cs`, `build-fixes.ts`,
`PatchHandlers.cs` or `CheckLiveMap.cs` at all.

<!-- docs-code: ok -->
```csharp
// FarEventCore.cs
enum FevKind  { Festival, NpcParty, PlayerParty, Wedding, NpcShow, SimFest, Dj, Gig, Prom, Graduation, Sports, Misc }
enum FevPhase { Planned, Held, Staging, Live, Ended }
[Flags] enum FevFlags { None = 0, Hh = 1, Viewed = 2, PublicCrowd = 4 }
struct FevGuest { public ulong Id; public bool Here; public int Activity; public int Spot; }
struct FevState { public FevPhase Phase; public int Present; public FevGuest[] Guests; }
class  FevRec   { public ulong Key, Lot, Host, Seed; public ulong[] Guests; public long Start, End; public FevKind Kind; public FevPhase Phase; public FevFlags Flags; }
static class FevCore {
    static ulong Seed(ulong world, FevKind k, ulong lot, ulong host, long start);
    static FevState StateAt(FevRec r, FevTable t, long now);          // pure
    static bool MayHold(FevRec r, long now, long leadTicks);          // rules 2 and 3
}
class FevTable { public int ArriveMin, LeaveMin; public int[] Activity, Weight; }   // one per kind

// FarEvent.cs
abstract class FevAdapter {
    public abstract FevKind Kind { get; }
    public abstract string Switch { get; }
    public abstract void Hooks();                                     // Patch(...) calls, once
    public abstract void Scan(List<FevRec> into);                     // after load and at the daily check
    public abstract object EaObject(FevRec r);                        // null = EA has ended it
    public abstract FevTable Table(FevRec r);
    public abstract bool Hold(FevRec r);                              // park EA's stage; false = stay live
    public abstract bool Resume(FevRec r, FevState s);                // host is built, EA continues
    public abstract void Pose(FevRec r, Sim s, FevGuest g);           // push one interaction
    public abstract bool End(FevRec r);                               // EA's outcome once; no yield
}
static bool   FevOn(FevKind k);
static void   FevAdd(FevRec r);                                       // idempotent on Key
static void   FevDrop(ulong key);
static bool   FevHolds(ulong lot);                                    // asked by re-cloud and EcTick
static bool   FevOnView(ulong lot);                                   // true = staging, delay the reveal
static bool   FevHh(FevRec r);
static bool   FevTaking(ulong simId);
static bool   FevMoodlet(ulong simId, BuffNames b, Origin o, long at); // far record; false = Sim is live or household
static string FevStatus();                                            // op farevents-status
```

Switches, all default off: `farevents` (master, `kFarEvents`), `farevwedding`, `farevfestival`, `farevnpcparty`, `farevplayerparty`, `farevshow`,
`farevcrowd` (gig, SimFest audience, DJ, career sessions), `farevschool` (prom, graduation), `farevmisc`, `farevrecloud`.

Slots: reserve one block of 100 with `node tools/registry.ts reserve fixes 100` in F0a and split it: F0 20, each other lane 10. Each lane
builds under its branch name as version, with its own `builds.json` row; only the merger changes the master build set.

**F0a built (branch feature/far-events-core-1227).** Differences from the text above, for lane agents:
- Slots (reserved in five blocks, no free block of 100 or 65 was left): F0 9463-9482 (F9 included), F1 9483, F2 9493, F3 9503, F4 9766,
  F5 9776, F6 9786, F7 9796, F8 9420, ten each.
- Each stub holds `Fev<Lane>Register(List<FevAdapter>)`: add one `FevAdapter` subclass per `FevKind`. `ApplyFarEvents` calls `Hooks()` only
  when `farevents` and the lane switch are on at load; hooks must still ask `FevOn(kind)` at run time.
- `FevTable.Minute` (ticks in one sim minute) is new; the adapter's `Table()` sets it.
- `FevCore.Seed`, `StateAt` and `MayHold` are implemented (selftest `tools/selftest/farevents`); everything in `FarEvent.cs` is a stub until F0b.
- Added after review, with docs/1067 F0c (the code in `FarEvent.cs` / `FarEventCore.cs` wins over the block above): `FevRec.Sub` and `Ea`; adapters are
  matched by (Kind, `Sub`), `Sub` -1 = all, a duplicate is refused with a MISSING line; virtuals `Alive` (override when EA has no object), `HhInvolved`,
  `Reset` (world quit), `Rebind`; `FevKind` + `Brawl, Invasion, Orientation, Science, Jam, Visit`; switches `farevtrouble`, `farevgather`, `farevguests`;
  `FevCore.Roll`; a bad `FevTable` no longer throws.
- Added for the docs/1067 lanes: `FevKind.Alien`; switches `farevnight`, `farevfuture`, `farevhold`; virtual `PagedIn`; stubs `FevClaim`,
  `FevRelease`, `FevHoldLot` (bodies F0b); stub files `FarEventNight/Future/Holds/Resort.cs`. F13c-F13e have no `FevKind`: their `ApplyFev*`
  runs when its switch is on. The unicorn is `Alien` with `Sub` 1.
- Slots: F10 9430, F11 9440, F12 9450, F13b 6320, F13c 6330, F13d 6393 (ten each), F13e 6403-6407.
- `FevRebind` has no caller: lane F9 adds it in `FarEventRecloud.cs`, from the hook that sees a taken Sim's body again (§1.5).
- D1-D6 are the constants `kD1...` to `kD6...` in `FarEventCore.cs`, set to Rodney's decisions (§4).

### 5.2 Lanes

| Lane | Event | Own file | Shared files, one entry each | Slots | Repro | Depends on | Build / game |
|---|---|---|---|---|---|---|---|
| F1 | Wedding test, then player and NPC wedding, bachelor | `FarEventWedding.cs` | `repros.json` | 10 | `farev-wedding-player`, `-npc-unseen`, `-npc-midway` | Test: nothing. Code: **F0a** | 85 min / 55 min |
| F2 | Festival | `FarEventFestival.cs` | `repros.json`; `CloudedFestivalLots.cs` (`FlRefusal`), `EventCrowd.cs` (`EcTick`) | 10 | `farev-festival-midway`, `-close-unseen` | **F0a**; farparty and farroadpause merged | 45 / 40 |
| F3 | NPC party | `FarEventNpcParty.cs` | `repros.json`; `CloudedSpawnerSweep.cs` (`SwPartyPage`) | 10 | `farev-npcparty-midway`, `-unseen` | **F0a** | 45 / 30 |
| F4 | Player party, funeral | `FarEventPlayerParty.cs` | `repros.json` | 10 | `farev-party-hh`, `farev-funeral` | **F0a** | 30 / 25 |
| F5 | NPC show, SimFest | `FarEventShow.cs` | `repros.json` | 10 | `farev-show-midway`, `farev-simfest-unseen` | **F0a** | 85 / 55 |
| F6 | Gig, DJ, career sessions | `FarEventCrowdJobs.cs` | `repros.json` | 10 | `farev-gig-audience`, `farev-dj` | **F0a**; F2 merged first (demand in `EventCrowd.cs`) | 45 / 40 |
| F7 | Prom, graduation | `FarEventSchool.cs` | `repros.json` | 10 | `farev-prom`, `farev-graduation` | **F0a** | 80 / 55 |
| F8 | Sports, protest, field trip, trick-or-treat, lecture, NPC birthday; read the unread classes | `FarEventMisc.cs` | `repros.json` | 10 | `farev-protest`, `farev-sports` | **F0a** | 75 / 55 |
| F9 | Leave again and re-cloud (1.5) | `FarEventRecloud.cs` | `RecloudCore.cs` (`NpcSituationOk`), `repros.json` | in F0's | `farev-recloud-midway` | F0b, F1 and F3 passed | 60 / 30 |

**Can start as soon as F0a is committed:** F1, F3, F4, F7, F8. F2 and F5 can too, once the named branch is merged. F6 waits for F2, F9 for
F0b + F1 + F3. All live runs wait for F0b. With four agents: F0, then F1 + F2 + F3 + F4, then F5 + F6 + F7 + F8, then F9.

`repros.json` is the only file every lane touches: append at the end, the merger resolves.

### 5.3 First test: the wedding (F1, before any core code)
Shows what breaks today, so F1 knows what to fix. Fixed save, fiance and at least 4 of 8 guests far or removed (else HOLLOW), venue clouded.
1. Plan the wedding by phone, start in 6 sim hours, camera away. Arms: clouding and far off / on.
2. At start + 1 h read: planned, lot loaded, arch present, guests there. Exchange the rings.
3. Read at the end: both married, `MissedWedding` absent, liking changes, party outcome, no errors.

Pass: same marriage and outcome as the off arm, guests >= 0.75 x off arm, no Sim built in view. Later repros use one shape: **midway** (tour the
camera there halfway; first frame has host + 4), **unseen** (never look; compare the end state with EA's), **save** (save and load while held, outcome once).

### 5.4 Overlap
- `farroadpause` (docs/1063, branch `bugfix/farroad-bus-rerun1-1227`) changes the road-spot search that `EcSpot` and 1.4 step 4 use. Reuse, do not add a search.
- `farparty-spot` (branch `bugfix/farparty-spot-repro-1227`) is a repro, no mod code: it is the crowd-in-view test F2 must keep green.
- Lenovo's files: STATUS names its far-Sim fix `ba7dbaf63`; that commit is not in this repository copy, so its file list is unknown here. The coordinator checks F2 (`EventCrowd.cs`, `CloudedFestivalLots.cs`), F3
  (`CloudedSpawnerSweep.cs`) and F9 (`RecloudCore.cs`) against it before those lanes start.
- PRs #1706 and #1751 are named in the task; I found no description of them in the docs searched. #1706 appears only in a commit about
  renamed celebrity checks (docs/9201), so F5 and F6 check both first.

## Lane: StageLive lots held out of the page sets (`fev-stagelive-preload-1227`, 2026-12-28)

Changes (no new switch, acts only with the far-events kind on): `FevPageHold` keeps a lot with a due, Planned StageLive event out of
the preload ring (`PlScan`), the background fill, the page-in seam's request pick and a queued preload in `SpiStep`, until the camera
is in the ring or a household or selected Sim is there or routing there. Must-loads, save and Edit Town page-ins do not ask it.
Details: `docs/handoff/fev-stagelive-preload-1227.md`.

Pre-mortem:
- The lot stays clouded for the whole event while nobody looks: bounded by the record's end.
- A cancelled event or a throwing `Alive` must not hold a lot: the hold asks `FevAlive(x, false)`; unreadable state lets the lot page in.
- A dropped queued entry could pin a ring cap slot: `PlDropRequested` removes the ring member too.
- The harness op `recloud-fill` on a held lot: its queued entry is dropped and `sRcFillLot` stays set, so the poll answers
  `fill waiting` until the camera comes or the world resets. Harness only; a smoke must not use that op on an event lot.
- The `FevAlive` read and the queue drop have no behaviour test.

Static review (2026-12-28, diff `ca75e091f...e3e9cba21` under `mods/` read, with the `SpiWant` queue writers, `FevComing`, `FevHh`,
`FevSeen` and `Stageable`): no player-facing fault found. The one side effect is the harness op above. Not run here: selftests, game.

## Lane: fevnpc join (`fev-join-1228`, 2026-12-28)

Joins the hook frame fix (`fevnpc-hookframe-1228`, to eef542f1b), `fev-stagewait-1228` (554c88143) and `fev-stagelive-preload-1227`
(ec375cde9), then 4144ac94d. No new switch, no default changed. NOT RUN in game.

Changes of 4144ac94d: `FevNpcBring` neither calls EA's bring nor sets `Tried` while `CheckYieldingContext` reads true; a held stage
already shown is withdrawn on look-away, so its hidden NPC bodies are given back; the load-look smoke job requires `fevnpc: brought=N`.

Pre-mortem:
- `Simulator.YieldingDisabled` does not make `CheckYieldingContext(false)` read false [inferred that it does]: no guests are ever
  brought and the line is logged on each try. Both smoke jobs forbid `yieldctx=1` and the load-look job requires a bring.
- A bring that waits keeps one of our frames on the stack and the game refuses to save: the reason for the check above.
- A withdrawn shown stage must be rebuilt on the next look: the record stays, only the stage goes. Not tested in game.
- With eventcrowd ON, a lane build without `FarRoadAsk` can stall on a road: that job is in its own queue for the merged build.

Static review (2026-12-28): review findings on the hook frame (297ffb468..712138711) are fixed one per commit with source rules in
the farevents selftest: `FevRec` local out of the waiting hook frame, one bring per party, no bring while a household or
unknown-scope guest is invited, bring only while EA waits for a guest, ForcePlaceSim hook removed. 4144ac94d `mods/` diff read: the
`Built` count now rises only when the bring runs; the household filter in front of the bring is unchanged. `refs-resolve-check`
against the EA 1.69 assemblies: 0 unresolved. Not run here: selftests, mutants, game.

## 6. Open for F0
- Far moodlet with a start time (1.6), and whether a `Held` `HouseParty` stage survives save and load with its alarm (1.7).
- Reveal delay: whether the page-in path can hold a lot hidden for up to 3 s.
- Whether `Situation` references to `Sim` can be replaced safely (1.5), F9 only.
