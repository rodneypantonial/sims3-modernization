# Handoff: liveness release gate (2026-12-12, context cap). Queue NOT ARMED, NOT DRY-RUN

Queue `tools/harness/queues/liveness-release-gate-1212.json`; facts in docs/1002. No liveness number from a game run exists.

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

## Limit
- Run vanilla twice first. Live total, near, street, venue (time averages): ON/vanilla >= 0.9, and the two vanilla runs must be
  within 10% of each other; otherwise the result is INCONCLUSIVE, not PASS.
- Arrivals and visits are counts. Seeing a 10% drop (one-sided 5%, 80% power, Poisson) needs about 1,240 events per arm, 20% about
  310, 50% about 50. Report the ratio with its event count; below 50 vanilla events it cannot pass or fail on its own.
- A run with 0 samples, or 0 arrivals in vanilla, is hollow. `liveness-ratio.ts` passes OFF = 0 and does not gate `actors`: read both by hand.

## Queue (order = value; 2 sim days, about 50 min per job [estimate, docs/1002])
1. BP van, cl, cl, van; 2. SV the same (about 6.7 h together); 3. `sw` (clouding off, our other switches on) BP, SV;
4. `farg` (far stack + G1-G3) BP, SV (about 3.3 h more).
- G1, G2 and G3 act on far-Sim records only. With `farfirst` off and `[Far] Surface=0` they do nothing, so a "clouding + G" arm would
  equal `cl`. `farg` therefore turns the far stack on; it does not show whether clouding alone needs them. None returns stub bodies.
- Judge with `liveness-ratio.ts --on <logs> --off <logs>` (job ids carry no on/off token).
- Cannot prove: parties, festivals, role and service Sims, cars, single venues, or a small drop in visits.

## Need searches and refusals
- Refusals on a loading lot: the sliced status line has `npc-refused=` (counter 6024). Freeze refusals: no counter checked.
- Need searches that skip a clouded lot (empty `Lot.Map`): no counter found; only a lower `venue` shows it.

## Gaps that need code
| Gap | Effort |
|---|---|
| Vanilla package (all switches off except livecensus) + native ini with patches off; both pins are placeholders | 30-60 min |
| Stub fix (trace done, design above; decision on clouded homes) | 1-2 h + one live job |
| Census package, read-only: live total per hour, bodies removed / returned, parties, festival and service Sims, cars, need-search skips | 1-2 h |
| `liveness-ratio.ts`: gate `actors`, hollow on OFF = 0, event counts | 20 min |

## Items for clouding-1219.json (bugfix/triage-states-1212; its format was not read)
Liveness gate: this queue PASS; stub return fixed (`desimreturn` gone= reads 0 for loaded homes); vanilla spread measured.

Left: real pins, the SV save name, dry run and `test-audit.ts`, docs/index.md line, PLAN.
