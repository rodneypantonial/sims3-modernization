# Handoff: liveness release gate (2026-12-12). Visible-world version designed, nothing of it built; no number from a game run exists

Old queue `tools/harness/queues/liveness-release-gate-1212.json` (superseded); facts in docs/1002. No liveness number from a game run exists.

## Unload stub (release question): traced 2026-12-12, static only. Verdict: YES, the live population can shrink
Shipping state: `kFarFirst` is off (`Instantiator.cs:735`), so the far gate is closed (`FarTake.cs:59`) and every removal is the stub's.
Paths are under `mods/ts3fixes/src`; EA members are named from the local decompiled copy. [v] = verified in code, [i] = inferred.

### 1. Where it removes, and whom
- [v] Body removal: `UdStart` / `UdFade` (`UnloadDesim.cs:154,178`), reached through `UdHandOff` from `ClearArea` and from `DsResumeTick`
  (`DesimSave.cs:194`: NPCs made for a save whose home is still out go away again).
- [v] `ClearArea` callers: the one-second live scan of born lots (`UdLive`, `UnloadDesim.cs:490`, from `CloudedBorn.cs:2348` and
  `CloudedHouseboats.cs:323`) and every re-cloud job (`CloudedRecloud.cs:1265`).
- [v] Re-cloud jobs the game starts by itself with default switches: the second mark pass, once per load when the household is known
  (`CloudedSecondMark.cs:195`), and the re-cloud after a save (`CloudedSaveAll.cs:118`); also docked houseboats (`CloudedHouseboatsLive.cs:130`).
  So removals are not limited to born lots. The earlier note here missed this.
- [v] The automatic trigger of 1212d never reaches it with a Sim on the lot: `RtNpcHold` stands before `ClearArea` (1212d `CloudedRecloud.cs:1462`).
- [v] Scope: household, selected, selectable and unknown-scope Sims never (`UdPlayer` -> `IsPlayerSim`, errors = household; `Classify` = keep;
  `UdFade` asks again). Role Sims, genies, imaginary friends, carried / carrying Sims and Sims in vehicles also keep the lot (`UdOdd`).
  Taken: every other NPC on the lot, or (re-cloud only) heading there.
- [v] `ClearArea` runs before `RcRouteClear` / `RcObjectsRefusal` (`CloudedRecloud.cs:1265-1267`): a lot refused there stays loaded, its Sims are already gone.

### 2. Ways back during play
| Path | Returns a removed resident? |
|---|---|
| Our page-in of the home | No [v]: no page-in code makes residents; `sUdRsLater` is filled only at load (`UnloadDesim.cs:385`, `DirectSave.cs:210`) and by a T4 record (`FarSimT4.cs:131`) |
| Game save | Partly [v]: `DsBeforeSave` makes every removed NPC with a home; `DsResumeTick` removes it again if unseen and its home is out. One whose home is loaded stays |
| Save load | Yes [v]: the Sim is in the file; `UdReinstate` for the rest. Not armed on a new game or in travel worlds (`ArmOn`) |
| Go home | No [v]: `Sim.MakeSimGoHome` needs a live Sim. `SimDescription.SendSimHome` does make one, but EA calls it only for moves, splits, adoption, robots and roles |
| Work | No [v]: `Career.RegularWorkDayGoToWorkHandle` does nothing when `CreatedSim` is null |
| School | No [v for the career base it uses, i for each School override]; only graduation (`School`, `Annex`) and prom (`PromSituation`) make the Sim |
| Scheduled / autonomous visits | No [v]: `VisitCommunityLot.Run` runs on a live actor; it makes Sims only for tourist households at a resort |
| Role | Only if EA picks this resident for a new role (`Role.StartRole`) [v] |
| Service | No for residents [i]: the service pool is EA's NPC household |
| Parties, phone, play date, opportunity, protest | Yes for the invited or picked Sim only (`HouseParty`, `NpcParty`, `Phone`, `PlayDateManager`) [v] |
| EA rebuild of missing residents | None (docs/324 §5.1, §5.3) [v]; `Household.PrepareToBecomeActiveHousehold` does it when the player switches to that household |
- Homeless NPCs: EA destroys and remakes them itself, so their removal is no loss against vanilla.

### 3. How many
- Upper bound for Sunset Valley and Bridgeport: UNKNOWN. Each load's second pass can take every non-player resident who is at home in a home it feeds.
- Existing logs: 3,135 `ts3native` logs under `probe-out` scanned. Removals by the born scan (`refs=born`): 0. In the logs of the last 9 days that have
  removals (32), most distinct Sims in one run: Sunset Valley 5, Bridgeport 9, another world 10; all `refs=recloud`, mostly forced by the harness.
  These are short runs, so they are a lower bound. 2 runs show one Sim back, both through a load-time reinstate.
- What would show it: `clouded-desim: state fades=` (harness `desimstate`) gives removals only; no counter gives "still gone". The fix adds it.
- A cheap offline bound (not done): sum the residents of the lots in the `born-second-pass candidate` lines of one SV and one BP log.

### 4. Verdict
YES [v for the mechanism, not measured]. An ordinary resident who is removed stays gone until a save made while the home is loaded, a load,
or a chance EA invitation. Each load and each save can remove more; nothing in play puts them back on its own. Release blocker until the fix is in.

### 5. Fix design (not built)
Switch `kCloudedDesimReturn` (shortcut `clouddesimreturn`), default ON in the clouding line, needs `unloaddesim`.
1. Source = the existing claim set `sDs` (`DesimSave.cs`), not the moment of removal: the Sim is still fading then, `UdRsDecide` answers "has a Sim"
   and the list would drop it. In `UdReinstateLaterTick` (once a second) add each `sDs` entry with no Sim, not `DsDoomed`, no far record, no
   pending far take, with a home, not in the list yet. `DsBuilt` already ends the claim when anyone makes the Sim. `UdTick` must call the tick when
   `sDs` is not empty, also after a new game and in travel worlds.
2. Loaded home: `UdRsMake` at the entry point as today (an apartment: its door). Before it: the spot and lot unseen (a position test; `TownieUnseen` needs a Sim),
   at most one make per 3 sim frames, oldest first, no save in progress, `UdRsDecide` = yes (household, selected, unknown scope, away, dead, odd: never).
3. No fight with a re-cloud: wait while the home is the lot of `sRcJob`, in `sCb2Feed`, in the save-complete queue or `RcSlicing`; otherwise the
   "desim in flight (retry)" job meets the returned Sim again and loops. A refused or finished job releases the wait.
4. Clouded home: steps 1-3 leave the resident out while the home is out. That still lowers the live count against vanilla.
   DECISION NEEDED: (a) make it on the footpath beside the home (`DsMake` try 1, the home stays out), at most once per sim day [assumed value]; its own go-home then pages
   the home in through `GoHomeHook`, so less stays clouded; or (b) keep homes with a resident in loaded (no `DesimClear` lift in the second pass and the
   save-complete re-cloud) until far-Sim holds them. Recommended: (b) for 19 December: smaller, and it removes the main source; steps 1-3 cover the rest.
5. Counters (reserve in docs/registry.md first): removed, returned by us, returned by others (`DsBuilt`), still gone now, waiting for a clouded home, waiting because
   seen, failed makes. One line when they change, at most once per sim hour: `desimreturn: removed= back= other= gone= wait-home= wait-seen= failed=`.
   Invariant: removed = back + other + gone. `UdRsMake` logs `why=load` today: pass the reason.
6. Self-check in `tools/selftest/unloaddesim`: a pure core rule over (has Sim, fading, player, home out, re-cloud busy, seen, frames since last make); cases: fading entry is
   not lost, household and unknown never, rate limit, re-cloud wait, no duplicate entry.
7. One repro (SV, existing save): re-cloud one loaded community lot with at least one unseen visitor whose home is loaded (`recloud:0x..`), require `removed` >= 1, then within
   2 sim hours `gone=0` and that name live at home; switch off as control: `gone` stays >= 1. Forbid `household-touched`.
Effort: 1-2 h code and self-check, plus one live job (10-15 min).
Not checked: whether a born lot whose clearing is still in flight is paged straight back in by the same scan (`UdLive` then returns the must-load reason) [i: yes, without its resident].

## Visible-world gate (Rodney, 2026-12-12): DESIGN ONLY, NO CODE YET
"The liveness issue is only what the household sees or the camera sees." Only the visible world is judged; the live total in town is information.
Rodney also decided: far-Sim is ON in the 19 December release and G1 (venues), G2 (visits), G3 (parties) fill the visible world.
The old queue file is marked superseded: do not arm it.

### Vanilla arm: without our mod
Use the job key `ourMods: false` with `asi: "none"` (queue.ts moves ts3native and ts3fixes away, proves it, and puts them back). "Our mod with all switches off" does not
count as vanilla: our code still runs and it needs a special package. It is not needed either: ts3agent alone can take the census, in every arm alike [read in code]:
`sims_activity` (x, z, lot name, at_home, community, active_household, in_transit for every Sim object), `camera` without arguments (its target), `time` (minutes_total).
- `ourModsRefusals` refuses `run.profile.repro`, `iniBase`, ini and log rules: use `run.repro` in ALL arms. `fixesOn` is a profile key, so each arm needs its package variant.
- `livecensus` is not needed. It cannot judge this anyway: its `venue` counts every community lot in town.
- Without our mod EA's own crashes can end a vanilla run: that run is no data.

### Signs (NPCs only; household never counted)
| Sign | Phase | Count, at each poll |
|---|---|---|
| venue | household and camera at the venue | NPCs on that lot |
| street | camera on the street | NPCs within 60 m of the camera that are on no lot |
| near | all phases | NPCs within 60 m of the camera |
| guests | camera and household at home | NPCs on the home lot that do not live there (`at_home` false: the Bridgeport home can be an apartment lot) |
| arrivals | at home | count of new guests per stay; information unless there are enough |
Information only: live total, and in our arms the far Sims that went live per reason, beside the visible numbers: G1 = `wakeT4` + `wakeT3` (9202, 9203), G2 = `vWakes` (9207),
G3 = `host` (9210), with `player` 0 and `errors` 0. Source: the hourly `ts3fixes: liveness hour:` log line, or `Ts3Fixes.Fixes.LivenessStatus` through `reflect_call` at each phase end.
Go-lives for other reasons (the household or the camera comes near) are not in 9200-9231.
- A parked far Sim can keep its Sim object, so `sims_activity` may list a Sim nobody sees. Leave out `in_transit`; check in the first run whether a parked Sim is ever listed
  within 60 m. Until then the far arms may read too high.
- `sims_activity` stops at 400 Sims: an answer of 400 makes the run hollow.

### Limits
- Unit = one sim hour at one place: average the polls (every 5 s) inside it. More polls inside an hour add little, because the same Sims are still there.
- can-show = 2.49 x standard error of the ratio over those hours (one-sided 5 %, 80 % power). "Enough" = can-show <= 20 %.
- Per sign: hollow (no samples, household or camera not at the place, or vanilla 0); FAIL when ratio < 0.9, the drop is larger than can-show and both our runs lie below both vanilla runs;
  INCONCLUSIVE when the two vanilla runs differ by more than 10 %; PASS when there is enough and ratio >= 0.9; else "can only show a drop of N %".
- Run: PASS only when venue, street, near and guests all PASS. Any hollow, inconclusive or thin sign keeps it from PASS and is named.

### Tour (the same places and hours in every arm), one job = 16 sim hours
08-10 street, 10-12 venue A, 12-14 venue B, 14-16 street, 16-20 at home (visiting hours), 20-24 venue C (night). One start hour by `clock_hour`, then one sim hour that is not counted.
The selected Sim goes with `sim_visit_lot {lot:"lot:<id>", autonomous:false}`; measure only once it stands on the lot (hollow if it does not arrive). EA wants more Sims on a lot where the
player's Sim is, so the household must really be there, not only the camera. Stay a whole hour at each place: a camera that jumps around loads the town and hides the fault.
Places are NOT chosen. EA's hours per venue type are in the XML resource `Venues` (MetaAutonomyManager.cs:284; columns DesiredSimCountWhenPlayerControlledSimIsHere, HourOpen), not yet extracted.
Street spot: a fixed point between two busy community lots, as numbers in the repro. The tour hours above are assumed until that table is read.

### Queue, in this order (Bridgeport; placeholder pins for 1212d)
van-1 (no mod), main-1, van-2, main-2, then fo-1, hk-1, sw-1.
| Arm | State |
|---|---|
| main | clouding on, homes clouded (`kCloudedRecloudHomes`, `kCloudedDesimReturn` on, `kCloudedHomesKeepOccupied` off), far-Sim on with G1-G3 (`farsimfloor`, `farsimvisitt4`, `npcpartyhost`; exact far names: PLACEHOLDER, follow the far-Sim plan for 1212d) |
| fo | as main, far-Sim off: shows what far-Sim brings |
| hk | as main, `kCloudedHomesKeepOccupied` on: the fallback |
| sw | clouding and far-Sim off, our other switches on |
- Minutes [estimate]: the old plan's rate is about 56 s per sim hour, so 16 sim hours = 15 min, plus about 6 min load and settling = 21 min per job (was 50). First four jobs 1.4 h (was 3.3 h), all seven 2.5 h.
- What it can show [assumes 40 % spread from hour to hour; the vanilla runs give the real value]: two runs per arm show a drop of about 25 % in `near`, 35 % in `venue`, 50 % in `street` and
  `guests`. 20 % needs about 50 counted hours per arm and sign, 10 % about 200. So four jobs find a clearly emptier world, not a 10 % one, and will usually end "can only show".
  To get near 20 %: add van / main pairs of the same queue.
- Sunset Valley: no Baseline-SV save is in the Saves folder today (Baseline-BP and Baseline-BP-Spring are). Make it first, then the same seven jobs.
- Cannot show: parties (G3 is too rare), festivals, role and service Sims, cars, other venues.

### To build (test tooling only), in this order
1. `tools/harness/live-tour.ts`: harness-side step `live_tour` of repro.ts (wire it like `npc_ledger`, add it to `LOCAL_OPS` in reach-check.ts). One JSON line per poll or per sim hour into the job log.
2. `liveness-ratio.ts`: read those lines, limits above, exit codes PASS 0, FAIL 1, anything else 3; today it passes OFF = 0. Self-check cases and `// mutant:` markers for each limit.
3. Repro `world-liveness-sv` and the tour args of `world-liveness-bp` in repros.json. 4. The new queue, dry run when the machine is free.
Estimate 1-2 h, then one smoke job.

## Need searches and refusals
- Refusals on a loading lot: the sliced status line has `npc-refused=` (counter 6024). Freeze refusals: no counter checked.
- Need searches that skip a clouded lot (empty `Lot.Map`): no counter found; only a lower `venue` shows it.

## Items for clouding-1219.json (format of bugfix/triage-states-1212)
Replace the "missing" entry of the liveness jobs by this item once the queue exists; `build` stays null (open, so --expect fails) until the pins are fixed:
```json
{ "queue": "liveness-visible-1212", "jobs": ["lvv-bp-van-1", "lvv-bp-main-1", "lvv-bp-van-2", "lvv-bp-main-2", "lvv-bp-fo-1", "lvv-bp-hk-1", "lvv-bp-sw-1"], "build": null }
```
- A vanilla job has no asi or ts3fixes to match, so `--expect` can never call it met as it is now: that needs a rule there or its own item with a waiver.
- A job PASS only means that the run measured something. The ratio verdict is a separate command: keep "liveness-ratio.ts PASS on the four jobs" in `missing` until it is read.
- The stub return is judged by its own queue (bugfix/desim-return-1212), not here.
