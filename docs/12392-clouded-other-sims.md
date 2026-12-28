# 12392. Clouded lots: the other Sims (role, service, unicorn, vehicle, rider, homeless, tied)

2026-12-28, branch `feature/clouded-other-sims-1228` (from `65a8bec6a`, the visitor counter). **Design only: no product
code, no build, no game run.** Builders work from section 9. For the clouding release (planned 01-02).

Markers: [verified] = line read by me in this session; [agent] = line read by a read-only static agent in this session
(EA 1.69 IL, `game-copy/il-ea169`), not re-read by me; [inferred] = not read. Paths without a folder are in
`mods/ts3fixes/src`. New inferences: section 11 (to be copied into docs/51 by the first builder; no ledger number is
reserved yet).

## 0. Rule and scope

Rodney's rule (2026-12-28): a lot with household Sims on it is never clouded. Every other Sim must be cloudable: it may
not keep a far, unseen lot loaded. Selected Sims and Sims of unknown scope count as household.

The Alienware builds the first part (townies, children and occults with a home, strays, wild horses, off-duty service
Sims) on `feature/clouded-visited-lots-1228`: switch `kCloudedVisitorClear`, per-Sim question `VcAsk(Sim, Lot, carriers)`,
files `CloudedVisitorClear.cs`, `CloudedVisitorClearCore.cs`, `CloudedRecloudTrigger.cs`. That branch is not pushed, so
nothing here is read from it.

This document covers the types it leaves out:

1. Role Sims (shop staff, tourists, paparazzi), deer and raccoons, genies.
2. Service Sims on duty.
3. Unicorns, vehicle drivers and passengers, riders and carriers, homeless townies.
4. Non-household Sims tied to the household (relationship, pregnancy, romance, phone, opportunity).

What holds a lot today, for every type [verified]: `RtNpcHold` (`CloudedRecloudTrigger.cs:435-457`) refuses the lot while
any Sim stands on it (`s.LotCurrent == lot`), uses an object on it, or routes to it. It has no type test. The unload
fade never fades role Sims, genies and imaginary friends (`UdNoReturn`, `UnloadDesim.cs:54-63`), and a Sim a running
situation names keeps its body (`DhKeeps`, `DesimRefs.cs:374`). So each of the types above holds its lot for as long as
it stands there.

## 1. The clouding household test (shared, package S; Rodney 2026-12-28)

`Fixes.IsPlayerSim` (`PlayerSims.cs:28-37` [verified]) is true for: null or destroyed Sim, no description, the selected
Sim, any selectable Sim, a description with **no household**, **no active household**, the active household, and any read
that throws (`PlayerScopeCore.cs:8-18` [verified]). It is not changed. Teleports, faked results and save-data changes
outside clouding keep it.

For the clouding question only ("may this Sim keep a far, unseen lot loaded, and may it leave") a narrower predicate is
added. The Alienware's `VcAsk` types may call it.

### 1.1 Signature (exact)

New files `CloudedScope.cs` (game reads) and `CloudedScopeCore.cs` (pure, selftested). Prefix `Cq` (free: no `Cq*`
method exists in `mods/ts3fixes/src` [verified by grep for `Cs`; the builder greps `Cq` before the first line]).

```csharp
public static partial class Fixes
{
    // true = household scope for the clouding question. why = CloudScopeCore.Name(code), never null.
    // Sim thread only. No allocation when the answer is "active household" or "other household".
    internal static bool CqHousehold(Sim s, out string why);
    // the same for a Sim without a body (page-in, save); body may be null
    internal static bool CqHouseholdDesc(SimDescription d, out string why);
    // forget the "was household" memo: called at world load and world unload only
    internal static void CqReset();
}

public static class CloudScopeCore
{
    // household answers (0..10), then the two non-household answers
    public const int kGone = 0, kThrew = 1, kNotLive = 2, kNoActive = 3, kSelected = 4, kNoDesc = 5, kActiveHh = 6,
                     kWasHh = 7, kKin = 8, kLinked = 9, kRecord = 10, kOtherHh = 11, kNoHh = 12;
    public static int Decide(bool gone, bool live, bool activeNull, bool selected, bool descNull, bool hhNull,
                             bool sameHh, bool wasHh, bool kin, bool linked, bool record);
    public static bool Household(int code);   // code <= kRecord
    public static string Name(int code);      // "gone", "threw", "not-live", "no-active", "selected", "no-desc",
                                              // "active-hh", "was-hh", "kin", "linked", "record", "other-hh", "no-hh"
}
```

### 1.2 Order of the conditions (first hit decides)

| # | Condition (read) | Answer | Code |
|---|---|---|---|
| 1 | `s == null` or `s.HasBeenDestroyed` | household | `gone` |
| 2 | any read below throws | household; the lot is asked again next round | `threw` |
| 3 | `!GameStates.IsLiveState` (Edit Town, CAS, build/buy from Edit Town, travel, load) | household | `not-live` |
| 4 | `Household.ActiveHousehold == null` (load, family switch, no selected Sim) | household | `no-active` |
| 5 | `s == PlumbBob.SelectedActor` or `s.IsSelectable` | household | `selected` |
| 6 | `s.SimDescription == null` | household | `no-desc` |
| 7 | `d.Household == active`, or `d.Household == GameStates.TravelHousehold` | household; the id is put in the memo with the active household | `active-hh` |
| 8 | `d.Household != null` (another household) | **not household**; the id leaves the memo | `other-hh` |
| 9 | no household, and the memo holds the id for the current active household | household | `was-hh` |
| 10 | no household, and a parent, child, sibling, spouse or partner (`d.Genealogy`, `d.Partner`) is in the active household | household | `kin` |
| 11 | no household, and `HhLinkedNpc(s, s.InteractionQueue's running interaction)` (`PlayerSims.cs:58` [verified]: its interaction is linked to a household Sim's, or it shares a situation with one) | household | `linked` |
| 12 | no household, dead (`d.IsDead` or `d.DeathStyle != None`), and its grave's `Urnstone.mOriginalHouseholdId` is the player's by the born-urn rule (`BuOwnId`, `CloudedBornUrn.cs:466-471` [verified]: 0, the active, travel or NPC household, or a played household) or the grave is `PlayerMoveable`, or no grave is found | household | `record` |
| 13 | no household, none of 9-12 | **not household** | `no-hh` |

Row 7 uses the plain `Household.ActiveHousehold`, not `DsActive()` (`DesimSave.cs:600`, which remembers the household
while no Sim is selected): with no selected Sim the answer must stay "household" (row 4).

The memo: `Dictionary<ulong, Household>` (description id to the active household it was seen in), memory only, filled by
row 7, emptied by `CqReset`, an entry dropped by row 8. `was-hh` holds only while the stored household is the current
active one, so after a family switch the old family's entries decide nothing. Nothing of it is saved. After a load the
memo is empty; rows 10-12 are the links that survive a load.

`CqHouseholdDesc` runs rows 2-4 and 6-13 with `d.CreatedSim` for row 5 and row 11 (no body: row 11 is false).

### 1.3 Log line

One line per Sim and change of answer, not per ask (a `Dictionary<ulong, byte>` of the last code; at most 32 lines per
real minute, then a count):

`cloudscope: sim=<description id hex> name=<name> household=<0|1> why=<Name(code)> lot=<lot id hex or 0>`

Regex for queues: `^cloudscope: sim=[0-9A-F]+ name=.* household=[01] why=(gone|threw|not-live|no-active|selected|no-desc|active-hh|was-hh|kin|linked|record|other-hh|no-hh) lot=[0-9A-F]+$`.
Switch for the line: `kCloudedScopeLog` (diagnostic, default OFF). The predicate itself has no switch: it is only called
by code that is behind `kCloudedOtherSims` (section 2) or `kCloudedVisitorClear`.

### 1.4 How a Sim of the player can readably have no household, and what keeps it

| Case | When the description has no household | Kept by |
|---|---|---|
| Death | EA removes the description from the household while the ghost body and the reaper sequence still run [inferred]; afterwards the body is destroyed | `was-hh` in this session; after a load `record` (grave with the household's id) or `kin` |
| Urn ghost of a Sim that died in the household, haunting at night | always (dead, no household) | `record`; an urn on the home lot is also covered by the home rule |
| Birth | between `Genetics.MakeBaby` and `Household.Add` [inferred: same call, no yield]; no body yet | `kin` (the parent); a body exists only after the add |
| Adoption (child, pet from the pool or a stray) | between leaving the pool or NPC household and the add [inferred: same call] | `linked` (the adoption interaction or the social worker's situation names a household Sim); `kin` after the add |
| Moving in or out, marriage, kicked out, household split | between `Remove` and `Add` [inferred: same call]; a Sim moved out by the phone gets its new household in the same call | `was-hh` until it readably has another household, then `other-hh` (correct: it left) |
| Travel (trip, university, future) | the travellers are the active household in the other world; at home only records remain; during both loads there is no active household | `not-live`, `no-active`; `TravelHousehold` in row 7 |
| Boarding school | the child keeps its household, its body is removed [inferred] | no body: it holds no lot; the description answer is `active-hh` |
| Edit Town | no live state; a household moved to the bin loses its bodies | `not-live` |
| Family switch | no selected Sim for some frames | `no-active`; the new family then decides |
| A Sim that is created for the household (SimBot, imaginary friend made real, plant Sim, clone, freed genie, resurrected ghost) | until the add | `linked` (the making interaction belongs to a household Sim); always beside a household Sim, so the lot rule holds the lot too |
| A read fails half way | - | `threw` |

Second line of defence for every row: "not household" never means "delete". A household-less Sim then gets the homeless
rule (section 6.4), which lets only a Sim leave that is alive, has no items, is in no situation and is returnable.

### 1.5 Tests (selftest `tools/selftest/cloudscope/run.ts`, pure core; one case per row of 1.2 and 1.4)

Each must fail when its row is removed (mutants named in the core): `gone`, `threw`, `not-live`, `no-active`, `selected`,
`no-desc`, `active-hh` fills the memo, `other-hh` empties it, `was-hh` true only for the same active household,
`was-hh` false after `CqReset`, `kin` for each of the five relations, `linked`, `record` for id 0 / active / travel /
played / `PlayerMoveable` / no grave, `no-hh`. Order tests: `no-active` wins over `other-hh`; `selected` wins over
`other-hh` (a selectable guest Sim); `other-hh` wins over `kin` (a married-out child is not household). A source check:
`CloudedScope.cs` contains no call of `IsPlayerSim` except through `HhLinkedNpc`, and `PlayerSims.cs` is unchanged
(hash of the file in the selftest).

Game test: agent command `cloudscope <sim id>` prints the line of 1.3 (test-only); repro `cloudscope-cases` kills a
household Sim on a far lot (cheat death), checks `why=was-hh` for the ghost, saves, loads, checks `why=record`.

## 2. Shared mechanism (package S)

### 2.1 What exists and why it does not fit these types

The unload fade (`UdStart` / `UdFade`, `UnloadDesim.cs:171-222` [verified]) removes an unseen NPC's body with EA's
reset plus `FadeOut(false, true)`, notes it in `DsRec` (memory only, `DesimSave.cs:29-30` [agent]), and our return makes
the body again at the home entry (`DesimReturn.cs`), before a save (`DsMake`, `DesimSave.cs:472` [agent]) and at load
(`UdReinstate`, `UnloadDesim.cs:518`). That return needs a home lot (`DrReturnable`, `DesimReturn.cs:68-72` [verified])
and refuses role Sims, genies and imaginary friends (`DrDecide`, `DesimReturn.cs:57-63` [verified]). The types of this
document are exactly the Sims this path refuses (`UdOdd`, `UnloadDesim.cs:43-49` [verified]: carried, carrying, role,
genie, opportunity tie, household tie, situation).

So the rule for all types here: **the Sim leaves by EA's own exit for its type, and EA's own manager for that type
brings a body back. We keep no record that a save must carry.** Where EA has no manager that brings the Sim back and
our return cannot (no home), the type is held (the lot stays loaded) until a later release.

### 2.2 One question per Sim

New files `CloudedOtherSims.cs` (game side, prefix `Os`) and `CloudedOtherSimsCore.cs` (pure). Exact signatures:

```csharp
public static class OtherSimsCore
{
    // types (one rule, one log name, one hold-back name each)
    public const int kNotMine = 0, kStaff = 1, kTourist = 2, kPaparazzi = 3, kDeer = 4, kRaccoon = 5, kGenie = 6,
                     kService = 7, kUnicorn = 8, kVehicle = 9, kRider = 10, kCarrier = 11, kHomeless = 12, kTied = 13;
    public const int kTypes = 14;
    public static string TypeName(int type);   // "none", "staff", "tourist", "paparazzi", "deer", "raccoon", "genie",
                                               // "service", "unicorn", "vehicle", "rider", "carrier", "homeless", "tied"
    // acts
    public const int kHold = 0, kLeave = 1, kPass = 2;   // kPass: not one of these types, the caller's own rule decides
    // first matching type wins, in this order: tied, service, genie, deer, raccoon, unicorn, paparazzi, tourist, staff,
    // rider, carrier, vehicle, homeless, none
    public static int Type(bool tied, bool onDuty, bool genie, bool deer, bool raccoon, bool unicorn, bool paparazzi,
                           bool tourist, bool role, bool rides, bool carries, bool inVehicle, bool homeless);
    // the lot level: every holder must leave or pass, else nobody is asked to leave
    public static bool LotMayClear(int holders, int hold, int household);
    public static bool HeldBack(int type, string holdList);   // kCloudedOtherSimsHold, comma separated type names
}

public static partial class Fixes
{
    internal struct OsAnswer { public int Type; public int Act; public string Why; }
    // read-only. Household scope (CqHousehold) is asked first: such a Sim answers kHold, why "household:<code name>".
    internal static OsAnswer OsAsk(Sim s, Lot lot, Dictionary<Sim, bool> carriers);
    // starts the exit of the type; false = could not start (the lot stays, logged as act=failed). Never called for kHold.
    internal static bool OsLeave(Sim s, Lot lot, OsAnswer a);
    // per-type rules, each in its package's own file; S ships them as stubs that answer kHold "not built"
    internal static OsAnswer OsRoleAsk(Sim s, Lot lot, int type);        internal static bool OsRoleLeave(Sim s, Lot lot, int type);
    internal static OsAnswer OsServiceAsk(Sim s, Lot lot);               internal static bool OsServiceLeave(Sim s, Lot lot);
    internal static OsAnswer OsMoverAsk(Sim s, Lot lot, int type, Dictionary<Sim, bool> carriers);
    internal static bool OsMoverLeave(Sim s, Lot lot, int type);
    internal static OsAnswer OsTiedAsk(Sim s, Lot lot);                  internal static bool OsTiedLeave(Sim s, Lot lot);
}
```

`carriers` is the map the unload already builds (Sims that carry or are ridden by another, `UdOdd`); the Alienware's
`VcAsk(Sim, Lot, carriers)` has the same three arguments, so at the fold `VcAsk` calls `OsAsk` for a Sim it does not
handle and acts on `Act` (one line in `CloudedVisitorClear.cs`, written by its owner).

Stubs: package S declares the eight per-type methods as `static partial` hooks in `CloudedOtherSims.cs` with a default
body in `CloudedOtherSimsStubs.cs`; each type package deletes its two stub methods from that file in its own commit (the
only shared-file edit, one hunk per package, no overlap).

### 2.3 The pass (until the fold)

`OsStep`, on the existing clouding tick, modelled on the visitor counter's read-only pass (`RvLot`,
`CloudedVisitorCount.cs:103-150` [verified]): for every loaded lot that is far and unseen by the trigger's own tests
(`RecloudTriggerCore.Far`, `RtSeen`, not pinned, not far-exempt) it lists the holders with the holder tests of
`RtNpcHold`. Then:

1. Any holder with `CqHousehold` true: the lot is left alone (Rodney's rule, first half).
2. Each other holder is asked `OsAsk`. Any `kHold`: nobody on this lot is asked to leave (no visit is ended for nothing).
   `kPass` holders count as hold in this pass (they are the Alienware's; at the fold `VcAsk` owns the lot decision and
   this pass is switched off by `kCloudedVisitorClear`).
3. All `kLeave`: `OsLeave` for each, at most `kCloudedOtherSimsPerRound` (4) Sims per round, one lot per round.
4. The pass never clouds a lot. The trigger clouds it in a later round, when `RtNpcHold` finds nobody
   (a fading body is still a Sim on the lot [verified: `RtNpcHold` skips only destroyed Sims]). A lot one of our exits
   started on is also named in `sOsLeaving` (lot id to round number) and `OsLeavingHolds(lotId)` returns true for the
   round of the exit and the next one; the trigger's owner adds that call at the fold. This is the "never page out in the
   round of the fade" rule twice: once by the body, once by the round number.
5. A started exit that has not removed the body after `kCloudedOtherSimsLeaveMin` (30 sim-minutes) is logged
   `act=failed why=timeout` and the Sim's type is held for the rest of the session on that lot. Nothing is forced.

Time bound: `RecloudTriggerCore.kSliceUs` per tick, as the counter. Seen Sims never leave by fade: every type rule
answers `kHold "seen"` when `!TownieUnseen(s, null)`.

### 2.4 Switches and the log line

| Switch | Default | Meaning |
|---|---|---|
| `kCloudedOtherSims` (`cloudedothersims`) | OFF until game proof, then ON (clouding feature) | on: `OsAsk` answers by type; off: every Sim of these types answers `kHold "off"`, which is today's behaviour |
| `kCloudedOtherSimsHold` | `"genie,service,vehicle,rider,carrier,homeless"` (the types with verdict NOT SAFE in sections 3-6; the final list is in section 8) | comma list of type names that answer `kHold "held back"`; one bad type is held back alone by adding its name |
| `kCloudedOtherSimsOwnPass` | OFF | the pass of 2.3 (test driver until the fold) |
| `kCloudedScopeLog` | OFF | section 1.3 |

One line per decision that changes, plus one per exit and return:

`other-sims: type=<TypeName> sim=<name> id=<hex> lot=<hex> act=<hold|leave|left|back|failed|pass> why=<text without newline>`

Queue regex: `^other-sims: type=(none|staff|tourist|paparazzi|deer|raccoon|genie|service|unicorn|vehicle|rider|carrier|homeless|tied) sim=.* id=[0-9A-F]+ lot=[0-9A-F]+ act=(hold|leave|left|back|failed|pass) why=.*$`.
A forbidden line for every queue: `other-sims: .* why=household-touched` (written if `OsLeave` is ever reached with a
household-scope Sim; `OsLeave` asks `CqHousehold` again and refuses).

### 2.5 Requirements, and where each is met

| Requirement | Met by |
|---|---|
| Household, selected, unknown scope exempt | `CqHousehold` in `OsAsk` and again in `OsLeave`; throw = household |
| No lost Sims, jobs, relationships, pregnancies, items, services | per type, sections 3-6; a type that cannot prove it answers `kHold` |
| No doubles | no body is made by us; EA's managers make it and they test `CreatedSim` (per type) |
| No Sim placed on a lot that is not loaded | we place nobody; EA's makers place off screen beside a lot and walk in, which pages the lot in through the existing arrival hooks (`CloudedArrive.cs`, `CloudedVenues.cs:319-337`) |
| No mod data in saves | no record; `sOsLeaving` and the failure memo are memory only |
| Never page in to save | nothing here pages in; a save sees role, pool and service Sims without bodies, which EA writes itself every night |
| Player actions never refused or made to wait | no dialog, no refusal; a player who goes to the lot pages it in as today, and the type's EA manager refills it |
| No value of our types in a frame that sleeps | `OsAsk` / `OsLeave` run on our tick, start EA interactions or alarms and return; no hook of ours wraps an EA method that yields |
| One rule and one log line per type | 2.2, 2.4 |

## 3. Type group 1: role Sims, deer and raccoons, genies (package R)

### 3.1 EA facts (EA 1.69, `Sims3GameplaySystems.il`, line numbers of the dump; all [agent] unless marked)

| Fact | Lines |
|---|---|
| `Role.mSim` is the description; `SimInRole` is `mSim.CreatedSim` | 655405, 655506 |
| `StartRole` (alarm): returns at once while `mIsActive` is true; with no body it makes one (`Instantiate` at `SelectRandomLotForNPCMoveIn`) | 656404, 656427-656436 |
| Base `EndRole`: clears `mIsActive`, restores motives and outfit; no go-home, no destroy | 656625-656695 |
| `RoleManager` pass (every 120 sim-minutes about): **in role hours a role without a body is removed** (`RemoveSimFromRole`) unless a start is pending; outside role hours the role is kept when `IsSimGood` and the giver is null or `InWorld` | 2621384-2621408, 2622019-2622111 |
| `RemoveSimFromRole`: `EndRole`, alarms off, `AssignedRole` null, role outfits removed, giver's `CurrentRole` null, role dropped; no career, household or description change in its own code | 656704-656737 |
| Refill skips descriptions that have a role; a kept role is counted, so no double | 2623108, 2621412-2621443 |
| `OnLoadFixUp` strips a role whose giver id or product version is invalid; the base restore passes `SimInRole` (may be null) to `giver.AddRoleGivingInteraction` | 656341-656389 (throw on null: [inferred], not read) |
| Deer, raccoon (`NPCAnimal`): `EndRole` sends home, then `FadeOut`; start makes a body and picks a new lot; `IsSimGood` is always true; load guards null | 1778210-1778259, 1778684-1778695, 1778275, 1778661 |
| Paparazzi: start, end and load guard a null body | 2434496, 2434773, 2434471 |
| Tourist: an inactive role is "not good" and is removed at any hour | 2276626-2276640 |
| Pianist: `EndRole` passes a null Sim to the giver | 2278138-2278142 |
| Explorer: `SimulateRole` guards null | 2276747 |
| Genie: the description of a lamp genie is in `GenieLamp.mGenieDescription`; the lamp timer queues `ReturnToLamp`; with no body the timer only clears its alarm; `PlayReturnToLamp` has no null check | 2665918, 2666311-2666337, 2666228-2666250 |

Not read by anyone: `Sim.Destroy` against `AssignedRole`, the giver's add/remove interaction code, `InWorld` of a giver on
a clouded lot, role-hours tuning, other role subclasses (bouncer, proprietor, mascot, special merchant, ...), the rest of
the lamp code, `OnFreedFromLamp`.

Ours [verified]: role-giver lots stay loaded (docs/370 §43.5, read in docs/12387 0.5), so staff at work never hold a
lot that could cloud. `ScRoleTick` (`StrayCap.cs:240-274`) already ends a deer or raccoon role over the cap with
`role.RemoveSimFromRole()` and refuses household scope and a busy player (`IsPlayerSim(s) || ScPlayerBusy(s)`).

### 3.2 Rules

| Type | What holds the lot today | Rule | How it leaves | Kept, and where | How it comes back |
|---|---|---|---|---|---|
| `deer`, `raccoon` | body on the lot (`RtNpcHold`); never faded (`UdNoReturn`: `AssignedRole`) | leave when unseen and `!ScPlayerBusy(s)` | `role.RemoveSimFromRole()`: EA's `EndRole` sends it home and fades it (the same call `ScRoleTick` makes) | description in the pet pool (EA) | EA's role refill gives a pool animal a new role, a new body and a new lot |
| `staff`, `paparazzi`, `tourist` = explorer only (`RoleExplorer`), and every role type not named in this table | body on a lot that is not its giver's lot | leave only **outside role hours** (`!role.IsActive`), unseen, next role start at least 60 sim-minutes away, giver null or `InWorld`, every inventory item is an initial object (6.4) | EA fade only: `SetObjectToReset()` then `FadeOut(false, true)` (the two calls of `UdFade`), with no `DsNote` (our return refuses role Sims) | description, household, home, role, job: untouched | EA's `StartRole` alarm makes the body at the next role start; a Sim with a loaded home is also made by nothing else, so until then it has no body |
| the same in role hours | body | **hold** `why=role hours` | - | - | - |
| `tourist` (WA tourist role), pianist | body | **hold** `why=role type` (EA removes the role of a body-less tourist at any hour; the pianist's end passes null to its giver) | - | - | - |
| `genie`, lamp genie (no household) | body | household scope: `CqHousehold` row 12b below; the lot is held | - | - | - |
| `genie`, free genie with a household and a home | body; our return refuses `IsGenie` (`DesimReturn.cs:62`) | **hold** `why=genie` in this release | - | - | - |

Added to section 1.2 as row 12b (package S builds it): no household and `d.IsGenie` = household, code `record`. A lamp
genie belongs to whoever holds the lamp, we cannot read who cheaply, and unknown scope counts as household.

Why not "fade the body, keep the role" for deer and raccoons (the open point from the Alienware): in role hours EA's own
manager pass removes a role without a body within 120 sim-minutes (2621384-2621408), and a body destroyed while
`mIsActive` is true blocks `StartRole` until `EndRole` has run (656404). The end state is the same as
`RemoveSimFromRole` and the way there has one more broken state. So the role is ended the EA way.

Why not `RemoveSimFromRole` for staff and paparazzi: the role is the job. The refill may pick another Sim, and whether it
makes a new description each time was not read; that could grow the town's population on every clouding.

### 3.3 Save, load, second load, load without the mod

- Deer, raccoon: after the exit the save holds a pool description without a role and without a body. That is EA's own
  state between two roles. Nothing of ours is in the save. Same with or without the mod, first or second load.
- Staff, paparazzi, explorer outside role hours: the save holds a role Sim without a body and an inactive role. EA's
  manager keeps such a role outside role hours (see table) and `StartRole` makes the body. Load: `OnLoadFixUp` base
  restore passes a null `SimInRole` to the giver [agent]; **whether that throws is not read**. This is the gate for
  this row: the builder reads 656381-656389 and the giver's method first. If it can throw, the row becomes "hold" for
  roles with a giver and stays "leave" for roles without one (paparazzi guards null, 2434471).
- No record of ours exists, so a load without the mod sees the same save.

### 3.4 Failure cases

| Case | Result |
|---|---|
| Role start fires while the off-hours fade runs | prevented by the 60 sim-minute margin; if it still happens EA removes the role in role hours (staff loses the job): counted `other-sims: ... act=failed why=role lost` by a check one manager pass later (`d.AssignedRole == null`) |
| The refill sends the new deer to the same far lot | the lot pages in through the arrival hook and is held again; bounded by one exit per lot and round. `wildlotskip` (docs/646) and design A step 1 of docs/12387 are the pick-side cures, not built here |
| Deer is the household's target (being watched, fed, hunted for a photo) | `ScPlayerBusy` and the `tied` rule (6) hold it; seen animals never leave |
| `RemoveSimFromRole` throws | caught, `act=failed`, nothing else done; the body and role are as EA left them |
| A role Sim is also a resident of the far lot | it leaves by the fade; the home may cloud; `StartRole` places it at a random lot and it walks to work. It gets no body at its home before the next role start: accepted, noted for Rodney (8) |

### 3.5 Static tests that must fail without the fix (selftest `tools/selftest/othersims-role/run.ts`)

Pure core `OtherSimsCore.RoleAct(type, inHours, minutesToStart, giverNull, giverInWorld, onlyInitialItems, seen, busy)`:
deer and raccoon leave only unseen and not busy; staff leaves only outside hours, margin 60, giver ok, no items;
59 minutes holds; tourist and pianist always hold; genie always holds. Mutants: each condition removed. Source checks:
`CloudedOtherSimsRole.cs` calls `RemoveSimFromRole` only inside the deer/raccoon branch (regex on the file);
it never calls `DsNote`, `UdFade` or `Instantiate`.

### 3.6 Game test

Existing agent commands where they exist (`cloudedborn farstate`, the visitor counter line); new test-only command
`othersims ask <sim id>` (prints the `other-sims:` line without acting) and `othersims lot <lot id>` (runs the pass for one
lot). Repro `othersims-deer` (Appaloosa Plains): wait for `visitor-count` `deer=` or `raccoon=` above 0 on a held lot,
turn the pass on, expect `act=leave` then `act=left`, the lot clouded at least one round later, pool count unchanged
(`straycap` census line), `scriptErrorsMax: 0`, household save untouched. Repro `othersims-role-night` (Bridgeport):
paparazzi or bartender on a far lot outside hours; expect `act=left`, then after the next role start
`AssignedRole` unchanged and a body (`act=back`). Save, load, second load in both; one load in the no-mod Bin state.

### 3.7 Verdict

| Type | Verdict |
|---|---|
| deer, raccoon | **SAFE FOR THIS RELEASE**: EA's own end-of-role path, already used by `straycap`; EA keeps the description and refills |
| staff, paparazzi, explorer outside role hours | **SAFE after one read** (3.3: the null-body load restore); otherwise only roles without a giver |
| the same in role hours | **NOT SAFE**: held. EA removes a role without a body in role hours. Cure (later): a hook on the manager pass that treats our Sims as "start pending", plus a forced `EndRole`; about 2 h of build and its own proof |
| tourist, pianist | **NOT SAFE**: held (role removed at any hour; null passed to the giver) |
| lamp genie | not a case: household scope |
| free genie with a home | **NOT SAFE in this package**: held. One-line cure belongs to the Alienware's occult rule (let `DrDecide` return genies that have a household); needs proof that a re-made genie keeps its occult state |

