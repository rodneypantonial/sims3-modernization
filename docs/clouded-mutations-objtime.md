# Clouded lots: object- and lot-local time mutations, study and alarm carry (lane B, 2026-12-09, built, not run)

Temporary name; the merger assigns the number. Branch `feature/clouded-mutation-catchup-objtime-1209` sits on dev
`merge/clouded-cost-1208` @ 59dc10d06 (1208m). The requested base 736211c29 was not on the dev remote on 12-09. Nothing has run: no
game run was allowed while exact page-in/out is tested. Lane A (seasons, holidays, festivals, calendar sweeps, venue changes),
careers and rabbit holes (`feature/careers-park-all-1209`) and the de-sim reinstate (`feature/desim-reinstate-1209`) are other
lanes. Mutation sites: 603 found (alarm sites in lot-object classes). Covered on a born lot: 3 replayed, 52 fire once, 537 n/a. On
a re-clouded lot: 10 before this lane, 308 with the carry (298 carried + 10 re-armed by startup). Not covered: 60 Global sites
(F3) and 114 on other managers.

## 1. What exists (read 12-09, docs/370 §54, docs/376 GC-9)

| piece | covers | clock |
|---|---|---|
| `CxRun` born (`CbFinish` -> `CxCatchUp`) | the lot `AlarmManager` only: 15 allowed callbacks (`kCxAllow`: plant growth, fruit timeout and fade, food spoil, trash / shred / pumpkin / melted heap / wildflower ageing, honey, nectar) replayed in virtual time; spawner trigger and prune under `kCloudedSpawnerCatchUp`; any other lot-local alarm fires once under `kCloudedAlarmPark` (IL reach walk) | born clock `CbBornSince` (mark, or day 0 after 3:00 for a save list [inferred]) |
| `CxRecloud` (`RcFinish`) | the same `CxRun`, path=recloud | `RcLot.OutT`, the page-out clock (memory only) |
| `CloudedSpawnerSweep` S5/S6/S9/S21/S24 | cause-effect spawners, meteor draw, wildflower pick, pedestal stock, NPC party homes | at page-in |
| spawn gate | insects and gems cleared on cloud, no spawn until page-in | none |
| `CbCleanupReplay` (§43.6 G6) | the 3:00 `Lot.MagicallyCleanUp` | born clock |

Gaps in `CxRun` / `CxRecloud` [verified in code]: it never reads `AlarmManager.Global`; it never fires yielding or Sim-owned
alarms; on a re-clouded lot it only sees alarms the startup re-armed (see F1).

## 2. Static census (tools/clouded-mutation-census.ts, decompile Steam 1.67, method names only)

`node tools/clouded-mutation-census.ts --decomp <decompiled dir> [--csv out.csv]`, self-check PASS. It counts the `AddAlarm*` call sites in
lot-object classes (`Sims3.Gameplay.Objects.*`, store objects). The "set in" method is the direct enclosing method only, so
passive versus interaction is approximate [inferred].

- 603 sites in 267 classes. By manager: own lot 353, Global 113, other manager 137. By type: AlwaysPersisted 351, DeleteOnReset 130,
  NeverPersisted 121.
- Born lot: 537 sites only arm after a Sim acts (n/a on a born lot), 3 replayed by the allow list, 52 fire once if local (AlarmPark),
  11 restart at page-in (Global).
- **Re-clouded lot today: 298 sites LOST** (own-lot, persisted, set outside OnLoad / OnStartup / ImportContent), 60 dropped at
  their fire (Global, owner gone), 10 re-armed by startup, 121 n/a (NeverPersisted: a save drops them too), 114 on another manager.
- With the carry (F1 fix, built, not run): 298 carried, 60 still a gap (Global).
- Lost passive ones (set in OnCreation, so even an idle NPC lot has them): `Plant.EvaluatePlantGrowth`, `BeekeepingBox.ProduceHoney` /
  `UpdateState`, `JunkPile.RollForFillUp`, `ChickenCoopClassic.OnEggGoesPutrid`, `GardenStation.DoBonusGrowth` / `DoSprinklers`,
  `MinorPetTerrarium.OnIncreaseDirtiness`, `InsectJig` / `SeaLifeJig.onTimeOut`, `FairyGold.GoldHasExpiredCallback`,
  `VomitPile` / `LitterPile` ageing, `Coupon.OnExpired`, `Fire.BurstIntoFlame`, `Wildflower.OnBaseLifespanEnded`,
  `TrashcanOutside.RummageAlarmCallback`, `HotTubBase` / `HalfPipe` lights, `PvZSunFlower`, `TicketMachine`. Venue schedules
  (`Theatre`, `StellarObservatory`, `EquestrianCenter`, `MovieSet`, `ServoBotArena`) also fall in the rabbit-hole lane's overlap.
- Classes with the most lost sites: Stadium 18, Theatre 15, BabyDragon 9, CrystalBall 9, BeekeepingBox 7, EatingContestStand 6,
  EquestrianCenter 6, StellarObservatory 6, Telescope 5, AppleBobbingContestTank 5, Annex 5, Fire 5, MeteorShower 5.

## 3. Findings, ranked by likelihood x visibility

| # | mutation | trigger | how EA finds it | paged-out / born lot sees | player-visible | status | fix direction |
|---|---|---|---|---|---|---|---|
| F1 | every persisted object alarm on a re-clouded lot | own-lot `AddAlarm*` outside startup | the timer on the lot `AlarmManager` | `GameObject.Dispose` -> `AlarmManager.OnDispose` clears it; the page-in runs PostLoad (OnLoad, OnStartup), never OnCreation, so it never comes back. The save after it lacks it too, so the loss is **permanent** | NPC / community gardens never grow again, beehives stop, coop eggs never rot, food never spoils, junk piles never refill, venue shows stop | verified (`Plant.OnCreation` only arms `mDailyEvaluatePlantGrowthAlarm`, `Plant.OnLoad/OnStartup` do not; `GameObject.Dispose` L3561-3565; `AlarmManager.OnDispose`) | **built, not run**: `kCloudedAlarmCarry` (below) |
| F2 | the same alarms, replayed from the page-out clock | F1 | `CxRecloud` | only startup-armed alarms are replayed: the I-729-1 "plausible" premise misses the 298 lost sites | as F1 | verified (code) | the carry puts them back before `CxRecloud`, keeping the time left from the page-out; allowed and once alarms then replay exactly from `OutT` |
| F3 | Global-manager alarms of lot objects | `AlarmManager.Global.AddAlarm(..., this)` (60 persisted sites: fades, `ChangingPainting`, VFX, `GameObject` fade-out) | the Global manager | not cleared by Dispose; dropped at its fire time (owner gone); never caught up | mostly cosmetic (a stuck fade or VFX state) | verified (Dispose clears the lot manager only) [impact inferred] | carry them too, removing the stale Global timer first; designed only |
| F4 | object state machines with persisted alarms started by a Sim (washer cycle, oven, `Annex` graduation, `FishTank` food VFX) | interaction | lot manager | re-cloud: lost (F1) | object stuck mid-cycle after a re-cloud | verified sites [state stuck inferred] | carried by F1 when the target is the owner or an object; component targets are skipped (counted) |
| F5 | fish tanks, coops, pet feeders, shop registers, fishing spots | startup or OnCreation alarms | lot manager | born: once (AlarmPark) at best; re-cloud: OnCreation ones lost (F1) | a full or dirty tank, no eggs, unchanged stock | verified alarms (docs/370 §54.1) | F1, then add the deterministic ones to `kCxAllow` after reading the callbacks |
| F6 | yielding alarms (`YieldRequired`) | interaction tasks | lot manager | never replayed or carried | none without a Sim on the lot [inferred] | verified (code skips) | none |
| F7 | spawners (fish, gems, metals, insects, seeds, shells) | `ObjectSpawner.OnStartup` | lot manager (re-armed by startup) | born and re-cloud: replayed under `kCloudedSpawnerCatchUp`; gate clears insects and gems | random-equal | verified (§54, §106) | covered |
| F8 | mail, bills, newspaper, NPC deliveries | global alarms and service situations | household | household lots never cloud | none | verified (§54.1) | none |
| F9 | Supernatural graves and urnstones (`Urnstone` 3 lost sites, `TombTrap` 4), time portal (`TimePortal` 3) | OnCreation or interaction alarms | lot manager | re-cloud: lost (F1); born: `CloudedTomb` / `CloudedUrn` / `CloudedTimePortal` replays | ghosts or traps idle after a re-cloud | sites verified [effect inferred] | F1, then check overlap with those replays (double fire is guarded by the startup check only) |
| F10 | puddles, burnt tiles, the lot fire manager | lot record | lot (not paged) | runs while out (§43.6 G6) | none | verified | covered |

Overlap with lane A: `SpringDanceFloor.CheckForLastDayOfSpring`, festival and seasonal objects (the alarm loss is F1, the calendar
meaning is lane A's), `MeteorShower` (5 lost sites; the draw is S6).

## 4. Built, not run, default off: `kCloudedAlarmCarry`

- Files: `mods/ts3fixes/src/CloudedAlarmCarry.cs`, `CloudedAlarmCarryCore.cs`. Hooks in `CloudedRecloud.cs`: `AcCapture` in RcOut just
  before the drop, `AcApply` in RcFinish just before `CxRecloud`, `AcWorldReset` at world load and quit. Tunable in `Instantiator.cs`
  and the TUNING_XML of `build-fixes.ts`.
- Rule: carry exactly what a save + load keeps (AlwaysPersisted, not yielding, not cleared, non-Sim owner in the page vector). At
  page-in it re-inserts the timer under its own handle (`InternalAddAlarm`, so the object's saved handle field stays valid), with
  owner and target remapped by object id. A startup that armed the same callback on the same owner wins, so nothing fires twice.
  Replayed alarms get `ticks + (now - OutT)`, so `CxRun` replays them from the page-out moment. The rest keep their own time:
  a past one fires once at the next simulate, EA's own late fire. Memory only, nothing in the save.
- Household / selected / unknown: the active household's lot and no active household capture nothing; Sim owners and Sim targets are
  never captured.
- Counters 6085-6089 reserved (`fixes-6085`): captured, restored, skipped because the startup armed it, owner gone, target skipped.
  Lines: `clouded-alarmcarry: out lot=0x... timers=N captured=M` and `clouded-alarmcarry: in lot=0x... captured restored startup
  owner-gone target-skip replayed mechanisms=...`.
- Build `ts3fixes.clouded-alarmcarry-1209` (Steam, `--on kCloudedBorn,kCloudedVacant,kCloudedVenues,kCloudedDesimStub,kCloudedRecloud,
  kCloudedCatchUp,kCloudedAlarmCarry`), registered in builds.json. The EA 1.69 package is not built: the merger rebuilds the EA set.
- Harness: op `catchuprecloud` re-clouds the catch-up pick; op `catchupcarry` reads back the last carry line. Repros
  `clouded-alarmcarry-sv` and `clouded-alarmcarry-st` (Sunlit Tides) run as follows: mark, pick a lot with plants, page it in,
  re-cloud it, jump two days, page it in again, then require `restored>0 ... Plant.EvaluatePlantGrowth:N` and `dead=0 weeds=0`.
  regexCases are in the repros. Queues: `clouded-alarmcarry-1209.json` (Steam SV correctness) and
  `clouded-alarmcarry-store-1209-ea.json` (EA, Sunlit Tides; pin the EA package first). NOT ARMED; there is no timing queue
  because the point is correctness.
  EA queue repinned 12-09 to set `clouded-1208l-ea169-sp-ac` (= `clouded-1208l-ea169-sp`, only ts3fixes rebuilt with the carry and
  `kCloudedAlarmCarry` on; asi / ini / agent bytes equal) and judged on EXACTNESS only: per re-clouded lot `owner-gone=0`,
  `target-skip=0`, no `threw`, no `off-or-scope` (so restored + startup = captured), `recloud in ... census=equal` and a hard
  `idsrefs` step (differs 0, dangling 0). `clouded-alarmcarry-st` no longer requires `Plant.EvaluatePlantGrowth` or
  `dead=0 weeds=0` (plant state is a soft info step). The Steam SV repro keeps the growth bar.
  `tools/selftest/cloudedalarmcarry` passes 21 cases plus source-order checks.
- Risks: the restored timer object is built by reflection on EA's private `Timer` (the same fields `CxRun` already reads). Owner ids
  must survive the page-in (`owner-gone` > 0 would show they do not). Callbacks that reach a Sim fire late at page-in, as a late
  save load would.

## 5. Next

1. Run `clouded-alarmcarry-1209.json` once exact page-in/out testing allows a game run. Rerun with kCloudedAlarmCarry off as the
   A arm (expect `clouded-alarmcarry: none` and frozen stages).
2. F3 Global carry. Read the F5 callbacks and add the deterministic ones to `kCxAllow`.
3. Ledger rows I-OBJT-1..3 are in docs/51 (ids at merge).
