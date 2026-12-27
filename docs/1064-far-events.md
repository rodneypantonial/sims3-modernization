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
| Prom | `PromSituation` | Weekly draw (:527) / own stages | Buffs, dates, King and Queen, romance | Builds every teen, may page in homes EC | Bodies only when viewed | 45 / 30 |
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
- Prom: `PromSituation.sInstance`, persisted; most of it is inside a rabbit hole. EA builds every teen (:1032-1060) EC. New (Rodney 2026-12-27): no teen gets a body before the lot is viewed; on view the event is built in slices and
  stays clouded until ready. Unviewed teens get a seeded result on their descriptions. King and Queen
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

## 4. Rules

1. Household, selected and unknown-scope Sims are never teleported, faked or written by this feature (docs/1024). Test:
   `IsPlayerDesc` / `HouseholdExempt`, an exception counts as household.
2. An event is **live only** (`FevFlags.Hh`) as soon as such a Sim hosts it, is on its way, is there, performs or competes in it. The core
   asks again at every phase change and before `End`. An invited Sim who does not go does not make it live; that Sim gets EA's
   effect or none, never one of ours.
3. A live-only event's lot may be clouded only before the lead window. It never ends clouded.
4. No empty lot at a view (1.4 step 5). A refusal always falls back to "loaded, EA runs it".
5. EA's outcome only: when EA has no outcome for an unseen event, we apply none.
6. A Sim is at one place: the core claims host and guests in the far ownership table (docs/handoff/fs6-ownership-1204.md); a claimed
   Sim cannot be drawn for a second event or by `eventcrowd`.
7. Everything behind switches, default off until its repro passes.

### Decisions for Rodney
Answered 2026-12-27: D1 yes, D2 keep it live, D3 yes, D4 random seed, D5 bodies only when viewed, D6 at most 20. For every event the
bodies are built only when viewed, in slices, and the lot stays clouded until the event is complete and ready to show.
| # | Question | Recommended |
|---|---|---|
| D1 | EA shows no guests at an NPC party unless a household Sim comes. Show them for the camera too? | Yes, it is what "they show up" asks |
| D2 | The household hosts a party at a venue and all its Sims leave. May the lot be clouded? | No, live to the end |
| D3 | Two NPCs marry unseen and one is a relative of the household. Compute it? | Yes; the household relative gets a moodlet only if present |
| D4 | SimFest without a household contestant: seeded winner instead of acts played out? | Yes |
| D5 | Prom: NPC teens without a tie to the household are not built, only their result is stored? | Bodies only when viewed, as every event |
| D6 | Most guests on view, all events together | 20, as `eventcrowd` has now |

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
| F5 | NPC show, SimFest | `FarEventShow.cs` | `repros.json` | 10 | `farev-show-midway`, `farev-simfest-unseen` | **F0a**; docs/8605 branch merged | 85 / 55 |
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

## 6. Open for F0
- Far moodlet with a start time (1.6), and whether a `Held` `HouseParty` stage survives save and load with its alarm (1.7).
- Reveal delay: whether the page-in path can hold a lot hidden for up to 3 s.
- Whether `Situation` references to `Sim` can be replaced safely (1.5), F9 only.
