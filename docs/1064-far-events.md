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

- Phases: `Planned`, `Held` (runs unseen, EA's object parked), `Staging` (being built for a viewer), `Live` (EA runs it), `Ended`.
- `Seed` = hash(world, kind, lot, host, start). The same event gives the same answers before and after a load.
- `Guests` comes from EA's list where EA has one. Else it is drawn from the seed at the first question and kept in memory.

### 1.3 state(t)

`FevCore.StateAt(rec, t)` reads only the record, the tuning copy and t. It returns the phase, the number present, and per guest
`{here, activity, spot index}`:

- Arrival: start + a seeded offset within EA's arrival window. Leaving: end minus a seeded offset.
- Activity: a weighted seeded draw from the kind's table in 30 sim-minute slots, so two views in one slot agree.
- No accumulated values. Anything that adds up (party mood, tips) is an integral over [start, t] in closed form.

### 1.4 View: catch up, then show

1. The existing ring and page-in path (docs/355, `CbPageIn`) says a lot is about to be viewed. The core is asked once: `FevOnView`.
2. Compute state(now). Page in the lot. Build present guests from their far records, host first, one per frame at most, within
   `BudgetOk` / `TakeGoLive`, at unseen spots inside the lot, **before** the lot is revealed.
3. Hand EA's object its next stage, so EA runs the rest. Push each guest's activity as an ordinary interaction. A pose that cannot
   be entered at once becomes "standing, then goes there", never a snapped pose in view.
4. Reveal gate: host plus min(4, present) are there, or 3 real seconds passed. The rest arrives on foot from the road
   (`EcSpot`, which `farroadpause` guards).
5. If fewer than half could be built, fill from other idle NPCs through `eventcrowd`'s picker, only for kinds with a public crowd.
   **A viewed running event is never shown empty.** If even the host fails, the lot stays loaded, EA's normal path runs, and a
   `farevents: EMPTY` line fails the repro.

### 1.5 Leave again

After the normal far dwell, a `Live` event with no household Sim present goes back to `Held`: copy guest ids and activities, park
EA's stage, then let far-Sim take the bodies. EA would end the party when the host's body goes (1.1), so `FevTaking(id)` guards one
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
mod, EA's alarm fires and EA runs the event. During `Staging` a save first finishes the current guest. While `Held` after a view, EA's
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
| Prom | `PromSituation` | Weekly draw (:527) / own stages | Buffs, dates, King and Queen, romance | Builds every teen, may page in homes EC | Only visible or tied teens | 45 / 30 |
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
  covers every effect of the ring callback at `SocialCallback.cs:1501` is I). Parents who are guests get EA's buff V. No random
  cancel: EA's cancel comes from impatience or a jilt, and neither has a chance we may invent.
- View midway: before the rings, pair at the arch, guests seated; after, cake stage. **The ring moment is never skipped into view:** if a viewer
  arrives within 10 sim minutes of it, stage `GatherRound` and let EA run the exchange.

### 3.2 Festival
Built: page-out outside the window, replay on page-in (docs/370 §164, docs/398), crowd on a loaded lot (`EventCrowd.cs`). Missing:
- (a) `FlRefusal` refuses the whole open window. New rule: refuse only while viewed, a household Sim is there or coming, or the 3:00
  season kick is pending.
- (b) Nothing to pay out for NPCs I. At close the record drops; the lights alarm belongs to the marker and the replay already sets it.
- (c) `eventcrowd` brings one Sim per real second after the lot is loaded, so a midway view starts empty. The core asks
  `EcResidents` and the target for the count, and builds the first group before reveal. `EcTick` then only tops up.
- (d) `EcTick` skips lots that the core holds.
- A household Sim at the festival (tickets, contests, pictures) means live.

### 3.3 NPC party
EA's result is always `kGoodParty` (`NpcParty.GetPartyOutcome`) V, and the liking change is applied when a Sim goes home (`OnSimGoingHome`) V.
- Unseen to the end: EA itself had no guests, so there is no outcome to apply. Exit EA's object. No invented friendships.
- Viewed with the camera only: EA shows a host alone. For goal (c) the core starts `BringNpcGuests` on view, with
  `npcpartyhost` waking the host. That is more than EA does (decision D1).
- An invited household Sim on its way: live from that moment.
- `kCloudedNpcParty` already pages the home in for bonfire and keg; it becomes "page in when viewed" for unseen parties. Food, fire
  and keg objects are created on `OnHappening`, so they appear with the view.

### 3.4 SimFest and NPC show
- Schedule: `SimFestManager` static and persisted V; `NPCShowManager` alarms are `NeverPersisted` and set again at startup V.
- `NPCShowManager` can pick a description without a body (:250) and build it on the target lot (:269) V. A held show keeps only the
  description. `performerjobs` and `simfestcrowd` (docs/8605, other branch) must merge first: they fix who is picked and who watches.
- SimFest unseen, no household contestant: winner = seeded draw weighted by performer level, the inputs of
  `Proprietor.DetermineSimFestWinner` (:833) [weights I]. Clear with `ClearSimFestData` V. Viewed midway: earlier acts are done, act n runs.
- `showstagerelease` (docs/973) must run on every exit, or the stage stays "in progress".

### 3.5 Gig, DJ, autograph, vaccination, clinic, film promotion
- Gigs and career sessions are household jobs: never faked, their pay stays EA's (`ModifyXPAndCash` V). The core only pages the lot in before
  `kHoursBeforeGigToPullAudience` and turns the missing number in `Lot.RouteRandomNPCSimsHere` into `eventcrowd` demand (event-crowds E5). One
  hook serves gig, SimFest, DJ, film and vaccination EC.
- NPC DJ: the club's crowd is a venue target like a festival. Unseen end: nothing but the service exit I.

### 3.6 Prom and graduation
- Prom: `PromSituation.sInstance`, persisted; most of it is inside a rabbit hole. EA builds every teen (:1032-1060) EC. New: build only teens who
  are visible, dates or friends of a household teen, or household. Other teens get a seeded result on their descriptions. King and Queen
  come from EA's weighted draw (:747, :896 [which draw is which: I]). With a household teen inside, EA's text events stay EA's.
- Graduation: one `CollegeGraduation` at the graduation rabbit hole (:119, :129) V. A household graduate or invited relative = live. Unseen NPC
  graduates: moodlet into the far record, diploma I. View midway: gowns on, throw or celebrate outside.

### 3.7 Player party and funeral
Household hosts, so nothing is faked. `GetPartyOutcome` divides the summed guest mood by the number of guests and adds celebrity and bonus points V;
a guest who fails to build would change the score, so the core never drops one: it retries, then hands it back to EA's loop. Lot
rules as for the player wedding. Funeral: `WhoDied` is read at creation V, so the lot must be loaded when it is planned if it was the death lot.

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
