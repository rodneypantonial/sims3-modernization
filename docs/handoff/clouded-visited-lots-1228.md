# Clouding lots with visitors: build design and handoff (2026-12-28)

Branch `feature/clouded-visited-lots-1228`, from 860a9669f0. Nothing built, no game run. This text was meant as section 8 of
docs/12387; the agent reached its context cap first. Move it there, and add its line to docs/index.md.

[V] = code read for this design, file:line at 860a9669f0. [agent] = from docs/12387 sections 0-6, read by a sub-agent. [I] = inferred.

## 1. Choice: variant V, "visitor leaves first"

Neither A nor B of docs/12387 is needed first. When the only thing that holds a far unseen lot is visitors on it, the existing
unload code removes them, and the lot clouds in a later round, empty.

- Today the lot is stopped twice: the scan makes an occupied lot wait (`CloudedRecloudTrigger.cs:263` [V]), and `RtNpcHold` never
  cancels a Sim that is "on the lot" (`:457` [V]). This also holds for townies that far-Sim could take.
- The removal exists: `UdHandOff` (`UnloadDesim.cs`): far take first, else EA cancel and fade [V].
- The return exists: far wake for taken Sims; `DrTick` (`DesimReturn.cs`) makes a faded Sim with a home at its home, once that home is
  loaded [V].
- It runs before the page-out job starts, so `CloudedRecloud.cs` and the other Lenovo files do not change.
- A (veto EA's animal picks) only avoids later page-ins. B only changes when far visitors appear. Both can come later.

Counter numbers (`visitor-count`, average) that change the NEXT step, not this one:
- `deer=` + `raccoon=` + `role=` over half of `held=`: do the role step (section 7).
- `scripted=` larger than `held=`: work on service situations.
- `horse=` + `stray=` of 1 or more, with many page-ins of the same lots: do A step 1.
- `held=` under 1: this variant is still right, but gains little.

## 2. Per kind

"Out" = no body, description kept. Nothing is simulated on the lot. We make no body on a lot that is out.

| Kind | Page-out | Lot out, page-in, view | Save, load |
|---|---|---|---|
| Townie guest, far-Sim eligible | far take | held by the far record; the near wake returns it, existing pacing | existing far flush |
| Townie, child, occult or off-duty service Sim, with a home | EA fade | `DrTick` makes it at home, at most one per second; never at the visited lot | `DsBeforeSave` makes it before EA writes [V, code comment] |
| Stray, wild horse | EA fade | EA's pool picks it again (hourly / 120 min) [agent] | no home: `DsDecide` answers odd, saved without a Sim [V]; normal EA state [agent] |
| Off-duty service Sim, no home | EA fade | the service makes it at the next call [agent] | as the row above |

Left out of version 1; the lot stays loaded as today:
- Role Sims, deer, raccoon, tourist, paparazzi, genie, imaginary friend: `UdNoReturn` forbids it [V]. Our save and return never remake
  them, and what the role manager does without a body is not known (docs/12387 section 6, 3).
- Service Sims on duty (babysitter, burglar, repo man, maid, repairman, police, firefighter): a running situation names them
  (`DhKeeps` [V]) and the script reason holds the lot. Removing them would break the situation [I].
- Unicorn: who arms its spawn alarm again is not known (docs/12387 section 6, 4).
- Vehicle driver, passenger, rider, carrier, carried Sim: `s.Parent` or carrier in `UdOdd` [V].
- Human with no home who is not a service Sim: nothing is known to bring it back.
- Household, selected and unknown scope; every Sim tied to them (pregnant, romance, guest, phone, opportunity; for the fade path any
  relationship at all, `RvTied`); hosts and guests of a running situation.

Player calls the Sim: with a home, the wake-first hooks (`clouddesimwake`, on) make it [V, switch comment]. Without a home, EA's own
call path makes it [I].

## 3. Code

New files `CloudedVisitorClear.cs` (partial `Fixes`) and `CloudedVisitorClearCore.cs` (pure rules). Switch `cloudedvisitorclear` /
`kCloudedVisitorClear`, default OFF until section 5 passes; add it beside `Fixes.cs:2611` and `Instantiator.cs:1202`. Needs
`RtOn() && UdOn() && UhOn() && DrOn()`.

1. `VcAsk(Sim, Lot, carriers)`: null = may leave, else the block reason. Order: `UdPlayer`; `UdOdd` (carried, role, tie, situation); not
   `TownieUnseen`; unicorn; a household Sim acts with it or shares its object (move those tests of `RtNcAsk` into a shared helper); far
   rule OK (`TgFarRule(s) == kTakeOk`) = leaves by far take; else `RvTied` blocks; else has a home (`DrReturnable`), or is a stray, wild
   horse or service Sim = leaves by fade; else block. Any throw = block.
2. `CloudedRecloudTrigger.cs:263`: `if (RtOccupied(lot) && !VcOnlyLeavers(lot))`. `VcOnlyLeavers`: every Sim on the lot passes `VcAsk`.
3. `:457`, before the `Nc` test: `!x.Hh`, "on the lot", cancel allowed and `VcAsk` null: `m.Vc.Add(s); continue;`. `Vc` is a new list in
   `RtMovers`, cleared at `:444`. At `:369` allow collecting when either switch is on; the old `Nc` branch still needs `RtNcOn()`.
4. The facts are read before `RtNpcHold`: after `:370` set `f.SimsOn = kNo` when `Vc` is not empty (as `:363` does for the counter). At
   `:383-384` add the `Vc` Sims to the excluded list, and enter that block when `Vc` is not empty.
5. `:405`: with `Vc` not empty and `warp` null, return `VcClearNow(lot, p)`. It scans every Sim again and asks every rule again, checks ALL
   before the first removal, sends the `Nc` cancels, then calls `UdHandOff(s, lot, "visitor")` for each. It sets `p.Cancelled` and returns
   "visitors leaving n=N (retry)". One lot per round, at most 20 Sims per lot. The next round finds the lot empty.
6. `ReasonCode` (`UnloadDesimCore.cs:683`): add "visitor" if an unknown reason is not accepted.
7. `:699`, beside `RtNcLotOut`: `VcLotOut(id)`.
8. Event lots: `VcOnlyLeavers` answers no when `FevHolds(lot)`. CHECK FIRST that this name exists on the branch.

The commit check `RtNpcHold(lot)` (`:419`) stays: cancel is false there [V], so a new visitor makes the job give the lot up.

No counter slots. Log lines (cap 200): `visitor-clear: switch=0|1` at world start; `visitor-clear: leave lot= sim= kind= via=far|fade`;
`visitor-clear: blocked lot= sim= why=`; `visitor-clear: lot-out lot= sims= far= fade=`; `visitor-clear: back sim= after-min= at=`.
`lot-out` is printed only when we removed a Sim from that lot AND `RcIsOut(id)` is true at that moment.

## 4. Failure cases

| Case | Guard |
|---|---|
| Sim comes in before its lot (object -7, doubles) | no body is made at the visited lot; at home only when it is loaded and its checks are done (`DrOne` [V]) |
| Double Sim | `DrOne` and `DsBuilt` end a claim when a body exists [V] |
| Sim removed, lot then refused | far take: `RefusalRelease` gives it back after 5 min [V]; faded: goes home |
| Same Sim walks back, lot in and out again | existing cooldown and out cap per lot; new: the same Sim is not cleared again for 60 real minutes, block "again" |
| Save during a fade | `DsBeforeSave` ends or remakes it; unreadable = `kRsUnsure`, existing path [V]. New: no removal while `DrHeld()` |
| Household starts something with the visitor | all rules are asked again in the step that removes |
| Items, reserved car | existing stash and `UdCarOff` [V] |

Nothing new is saved. A save made with the switch ON, loaded in v0.3.7 or without the mod: Sims with homes are in the file with a body;
pool animals and service Sims without a home have only their description ([V] for the rule, [I] for the loaded result; job 3 proves it).

## 5. Tests

Selftest `visitorclear`, one mutant per rule: household, unknown, role, tied, situation, seen, unicorn, no home, repeat block; "all or
nobody" (one blocked Sim among three: none removed); `lot-out` needs both conditions; switch off = the same answers as today.

New test-only op `visitorclear put <townie|child|horse|stray|role|hh>`: places that Sim on a LOADED far lot and prints the lot id.

Every job FAILS without a `visitor-clear: lot-out` line for a lot id that `put` printed. The word `carried` is never a pass condition.

| Job | Check | Minutes (estimate) |
|---|---|---|
| 1 smoke, Appaloosa Plains, Steam | townie, child, horse, stray on 4 lots: 4 `lot-out`; far and fade both over 0; page the lots in: no -7, no double | 15 |
| 2 control, same world | role, household and tied Sim on 3 lots: 0 `leave` lines for them, lots stay loaded; one horse lot must go out | 12 |
| 3 save matrix | lot-out, save, reload, second load, load without the mod: same description count, no doubles, urns and objects equal | 25 |
| 4 travel and town move | lot-out first, then trip and return | 20 |
| 5 EA 1.69 | job 1, and save and reload from job 3 | 25 |

## 6. Build order (Claude time, estimates)

1. Core rules, selftest, mutants: 30 min. 2. Trigger hooks and `VcClearNow`: 40 min. 3. Switch, log lines, test op: 25 min.
4. Queue and repros: 25 min. 5. Steam and EA builds, review: 30 min. Total about 2.5 h, then about 1.6 h of game jobs.

Cut order when time is short: job 4 joins the release travel test; then the fade path (far takes only: smallest and safest, but no animals
or service Sims). Never cut job 3.

## 7. After version 1

Role step: read `NPCAnimal.EndRole` and the role manager, then end the role by EA's path instead of a fade. Then A step 1, then B.

Requests to Lenovo: none. Tell them that `CloudedRecloudTrigger.cs` changes at the places in section 3.

Not checked: how EA's stray, horse and service pools make a body again after our fade ([agent] only; read this before building the fade
path); `FevHolds`; `ReasonCode`; the selftest harness for this area. No runs of this agent are alive.

## Handoff, agent 2 (2026-12-28): part A done, parts B and C not started

Done: the current code compiles against the game (`node tools/setup/build-fixes.ts`, env `TS3_REF_DIR` = main checkout
`game-copy/assemblies`; refs-resolve-check skipped without a local game-copy). One fix: `kCloudedVisitorClear` False in
TUNING_XML. VcMethod / sVcMethods / VcAsk signature unchanged. Package not registered. `visitorclear` selftest OK.

Household test: one call site, `VcPlayer` in CloudedVisitorClear.cs (IsPlayerSim today, swap there when the Lenovo's narrower
predicate lands; do not write our own). The scan filter `!x.Hh` in CloudedRecloudTrigger.cs (RtScan's own household
answer) runs before it, so the swap must check that line too.
IsPlayerSim answers yes for a description with `Household == null`. Strays, wild horses and service Sims normally have a
household object (inferred, not run); any without one is blocked. Report such types, do not work around it.

Part B, notes from this agent's reading (nothing written):
- `VcReset` is called by `RtReset`. Add `UdOn()` to `VcOn`.
- Fade: a second VcMethod (`VcFadeTake`, log via=fade). Remove = false if `!sCbSaveHooked`, else `UdStart(s, lot)` (cancel + UdFade,
  held by UdTick) and return `s.HasBeenDestroyed || sUdFading.ContainsKey(s)`. A fading Sim then answers `again`, so the lot waits.
- `VcOwn` puts `d.CreatedByService != null` into `odd`; that must become the service fade rule.
- Core.Ask: replace kFadeNotBuilt by kFade (stray/horse/service with pool rule OK, or townie with `DrReturnable` whom the
  far rule refuses); `RvTied` blocks; homeless with items (`s.Inventory.FindAll<IGameObject>(false)`) or carrying
  (`GetObjectInRightHand()`, `CarryStateMachine`) blocks.
- Pool rule: `d.IsStray`; `WildHorses.IsWildHorse(d)` and not `GameUtils.IsOnVacation()`; service: `DsHome(d) == null`, in a pool
  of `Services.AllServices` (`IsSimDescriptionInPool`), no service `IsServiceAssigned(d)`. Proposed whitelist of ServiceType:
  Maid, PizzaDelivery, Babysitter, Repairman, Burglar, Police, Repoman, Firefighter (all else blocked).
- Refuse picks: in `BEp4WhHook.FindHook` and `ScGateHook.StrayHook` (both patched unconditionally), gated by
  `ShortcutOn("cloudedvisitorclear")`, not by straycap. Log `visitor-clear: pick-refused` (capped).
- Log `switch=` from VcOn on change. `back`: keep sim id -> (description, old body), check from VcLotOut's caller.

Still left after B and C: test op `visitorclear put`, queues, docs/12387 move, index line, merge of the six clouding fixes,
selftest-all, gate. No runs of this agent are alive.

Part B built (2026-12-28, f57b5e431a, ts3fixes.package.clouded-visited-lots-1228, switch OFF, not run in game): animal pick
refusal, fade path (all 8 service classes kept), switch= and back lines, visitorclear mutants. Left: test op `visitorclear put`,
queues, docs/12387 move, index line, six clouding fixes merge, selftest-all, gate. Open: a townie whom the far rule refuses
still blocks (the earlier note's fade fallback for it was not in the brief); the scan filter `!x.Hh` (CloudedRecloudTrigger.cs)
runs before VcPlayer, so the Lenovo's shared predicate goes in at both places; `back` is only looked at when a lot goes out.

## Handoff, agent 3 (2026-12-28): task 1 done, 3-6 not started (context cap)

Task 1 (b5482956cf): a townie the far rule refuses now fades (VcFadeable) when it has a home, no relationship with the household
and is not carrying. Covered: age / occult, pet, timed buff, near a viewer. visitorclear OK, 46 mutants killed.
Kept (lot stays): unknown scope (counts as household); role or on-duty service (Lenovo); tie (opportunity, pregnant, guest, romance,
phone, any relationship: Lenovo's tied Sims); no home (homeless townies, Lenovo); situation or free will off for all, growing up,
dead / ghost, medical / law career the far record refuses (pager alarm dies with the body), carrying, items with no family inventory
(all unsafe). Open: the fade releases the townie's home bed ownership (UdKeepState, same as today's de-sim), timed moodlets may be lost
(inferred, not run).

The six clouding fixes are NOT carried by this lane: they come in through the Lenovo's release build. The WIP cherry-pick of
0386f60a08 was removed (local backup ref backup/visited-lots-18085bce4f).

FindHook sleep claim (allow.txt:364): our code in it (WhLists, VcRefusePick: ShortcutOn, HpClouded, DiagLine) shows no Sleep or yield in
the lines read; EA callees (FindOrig = EA FindGoodLot, gnome test, GetSims, HasTrait, RandomUtil) not read in decompiled code. Still [inferred].

Not done: test op `visitorclear put`, queues (Steam + EA), test-audit, dry run, docs/12387 move, index line, PLAN.md, package rebuild /
register / repin (registered package is older than b5482956cf), recloudtrigger / straycap / hookbodies / unloaddesim selftests.
No runs of this agent are alive.

## Handoff, agent 4 (2026-12-28): copy removed; bed and moodlet fixes designed, no code changed (context cap)

Done: cherry-pick dropped (head was 18085bce4f). No source edit, nothing built or tested by this agent.

Beds. [V] UdKeepState (UnloadDesim.cs:373) calls Bed.RelinquishOwnership and remembers nothing; UdFade, FarTake, FarGroup,
FarScene and FarSimT4 all pass through it. [V] DesimSave.cs DsBedsOff / DsBedsBack already record and give back (used only for
short bodies). Plan:
- UdKeepState: replace line 373 by `if (beds) DsBedsOff(s);` (log through UdLog, not "short beds"). Update
  householdexempt/sites.json line 321 and the clearnpc check run.ts:36 that reads the old line.
- sDsBeds: store (bed ObjectGuid, BedData.Area), resolve with GameObject.GetObject<Bed>. Not resolvable (home out): keep it.
- Give back only if the part's Owner is null, sim.Bed is null or that bed, and Household.LotHome == bed.LotCurrent. Set
  Owner, Sim.Bed and HouseholdSimsChanged directly: [V] BedMultiPart.ClaimOwnership also releases the partner's beds.
- Call DsBedsBack also in PosHook next to UdRestore (`!had && !sDsStrict.Holds(this)`; today only DsAccept calls it), and in
  UdUndo and ScnUndo.
- Save: DsBeforeSave builds the body before the write, so the owner is saved ([V] code comment, not run). Left open: home lot
  out at save time = owner not in the file; do not add save data.

Timed moodlets. [V] FarBuff.cs header: Sim.Dispose drops every moodlet (EA body not re-read here). Only the far take carries
them (FbTake, gated by farsimbuffs; FbForget). UdFade calls neither, so the fade LOSES them ([I] from code, not run). Plan:
- Split FbTake: ungated reader for UdFade into a new dictionary sVcBuffs (not sFbHeld, which belongs to far records); FbBack
  it in PosHook and DsAccept when a new body exists; drop it in UdUndo; clear it in UdReset. DsBeforeSave then saves them.
- VcFadeable: refuse when FbClass(s) is kOther or kEnd (cannot be carried, FarBuffCore.cs). Untimed moodlets stay lost.
- Selftests: visitorclear cases and mutants, plus farsimbuffs, clearnpc, householdexempt, unloaddesim.

Task 4 (reservations, key or invite, date or party, outfit, needs): not looked at. No runs of this agent are alive.

## Handoff, agent 5 (2026-12-28): beds built; moodlets not started

Beds: DsBedsOff now records bed guid + part area for every body removal (fade, far takes, short body); DsBedsGive sets the owner
directly on the new body (PosHook, DsAccept, fade undo, scene undo, tick). Another owner, gone bed or moved Sim = nothing.
Home lot out on return = record waits, the tick gives it back once the lot is in. Not run in the game.

Remaining:
- Records are memory only. A save builds every body first, so the owner is in the file, except when the home lot is out at save
  time: then the file holds no owner and a reload cannot restore it (needs a sidecar record).
- Timed moodlets across the fade: not started (plan in the agent 4 section).
- Before this change: released v0.3.7 has the fade bed loss only behind kCloudedDesimStub (default off) and no far takes;
  master 1168df4853 has fade and far take with kCloudedDesimStub and kUnloadDesimFar default on.
- clearnpc: two multi-line mutants ('a repair without a copy goes on', 'beds not given back') survive in this CRLF worktree
  (source read without CRLF normalising); 68/70. The first is untouched by this work.

## Handoff, agent 7 (2026-12-28): selftest fix and moodlets done, bed sidecar not built (context limit)

- clearnpc: the two surviving mutants never applied (CRLF checkout, `\n` in the mutant text). The test now reads sources with LF; 70/70.
- Moodlets (b6503bc8bb): UdFade reads the plain timed ones (`FbOne == kCarry`) into `sFbFade`, not gated by `farsimbuffs`; put back in
  PosHook and DsAccept (so before a save writes a rebuilt body). Visitor fade refused (`VcFadeable`) for: class with OnTimeout or
  OnRemoval override; OnAddition or OnPostAddition override; instance OnTimeOutUpdated or Dispose override; auto-solve; endless
  (over 100000 min); unreadable. Other UdFade callers still lose those, as before. Untimed: lost, as before.
  Not carried over a reload: a fade with no home (stray, wild horse, service): no Sim in the save. Not checked: FarGroup take.
  Selftests farsimbuffs (9 fade mutants), visitorclear (47), clearnpc (70), unloaddesim, householdexempt OK; compiled; no game run.
- Bed owner with the home lot out at save time: NOT built. Design, on the existing per-save file of native/ts3native/played.cpp (no
  Lenovo file is needed):
  - played.cpp: comment lines `# bed <simdesc> <bed object id> <part area number>` plus `# bednhd <mark>`, as `# own` / `# ownnhd`
    (stale or edited save = list ignored). Lines `played: bedput ...`, `bedis <simdesc>`; op 6 answers one bit, so bed id and area are
    read back bit by bit (as FarSidecar.cs reads its seed). Older ts3native answers 0 = harmless.
  - Save: beside HmSave (CloudedBorn.cs, after a save that returned true) send every `sDsBeds` record whose home lot is out.
  - Load: after DsReset and `played: open`, ask per NPC description without a Sim; fill `sDsBeds` with Back = false, so the existing
    PosHook / DsBedsGive rules apply (bed gone, taken or Sim moved = nothing). DsBedRec keys parts by area name today.
  - Never refuse or delay a save on it. Needs a native build and test cases for missing, old and damaged lines.
No runs of this agent are alive.

## Handoff, agent 8 (2026-12-28): bed owner record and `visitorclear put` built (docs/12387 section 8)

Tested: ts3fixes package compiles; ts3native.asi builds, native selftest ok (played-test.h has the new cases); selftests
visitorclear (57 mutants killed), householdexempt, unloaddesim, clearnpc, farsimbuffs, hookbodies OK. Native mutants NOT run or
annotated for the new played.cpp lines. No game run, no selftest-all, packages not registered.
Both records are gated by `cloudedvisitorclear`; far takes and EA-fade records from other switches are not saved with it off.
Left: swap VcPlayer for Lenovo's CqHousehold, OsLeavingHolds / OsTiedAsk, Steam and EA queues, package register, selftest-all,
gate, docs index line, PLAN.md.

## Handoff, agent 9 (2026-12-28): Lenovo S + M merged, VcAsk rewired (context cap)

- Merged dev feature/clouded-other-sims-1228 and -m-1228. Conflicts: Instantiator.cs and build-fixes.ts TUNING_XML, both sides' tunables kept.
- VcPlayer = CqHousehold. VcAsk: OsLeavingHolds first; ties = OsTiedAsk (romance gone); VcOdd = UdOdd without ties (DhKeeps kept);
  townie fade no longer asks RvTied (pool fade still does). No-household Sims: "no-household", lot stays (UdFade / far take refuse IsPlayerSim),
  so strays / wild horses without a household stay until those paths take CqHousehold.
- Selftests: visitorclear (61 mutants), othersims, othersims-mover OK. householdexempt FAILS: sites.json needs the two new
  CloudedVisitorClear.cs lines (VcPlayer, no-household) in place of the old VcPlayer one, plus CloudedOtherSimsTied.cs:
  list `OsQueuedOnHousehold`'s IsPlayerSim line and drop S's stub pin (M replaced it).
- Left: that sites.json fix; bed records saved only with cloudedvisitorclear on (DsBedSave and DsBedsRead in CloudedVisitorClear.cs gate on
  it; records come from UdKeepState / DsBedsOff callers: unload de-sim, far take, FarGroup, FarScene, farsimt4) + native mutants for
  played.cpp; stray / wild horse hook vs EA's role-start lot pick; 1.69 compile; native build.
  Not wired: OsAsk / OsLeave from VcAsk (Lenovo's request), OsLeavingHolds in the trigger commit check. No runs of this agent are alive.

## Handoff, agent 10 (2026-12-28): context cap, one step done

- Done: the trigger commit check (`RtNpcHold(Lot)`, CloudedRecloudTrigger.cs) asks `OsLeavingHolds` first. Not compiled or tested.
- Open, rule break: a household-less Sim still keeps the lot (`CloudedVisitorClear.cs` VcAsk: `UdPlayer(s) ? Core.kNoHh`). Read so far:
  the far take cannot take it (no home, `FxDescScope` unknown); the fade can, but `UdFade`, `DhScrub` (returns without scrubbing) and
  `DsNote` all ask `UdPlayer`, so each needs the caller's CqHousehold answer (overload; other callers unchanged). Rebuild: only an EA
  holder of the SimDescription counts. `Service.mPool` holds descriptions (check `VcService`, which already asks the pool); `PetPool`
  holds ids only [inferred: a household-less pet is then lost], so keep the hold for those and log why. Not verified: whether such a
  description survives a save.
- Not started: OsAsk / OsLeave wiring from VcAsk, the RvTied review (where the relationship record survives the fade is not checked),
  sites.json (householdexempt still FAILS), selftests and mutants. Then agent 9's list. No runs of this agent are alive.

## Handoff, agent 11 (2026-12-28): household-less Sims keep the hold

- A Sim with no household still holds the lot, every kind (log: `why=no-household`). The rule "only household Sims keep a lot" is not
  met for them. Reason [verified in decompile, no game run]: `SimDescription.OnWorldLoadFinished` disposes a loaded description with
  `Household == null` and `DeathStyle == None` (travelling ids excepted), and `Service.RemoveInvalidSimDescriptionsFromPoolOnWorldLoad`
  drops it from a service pool. So no holder can be shown to keep it over a save and reload, service Sims included. EA does this with or
  without our fade. No UdFade / DhScrub / DsNote overload was added.
- Open for Rodney: since EA deletes such a Sim at the next load anyway, let it leave by the fade? That would lose only what the session
  could still rebuild.
- Tested: package compiles; householdexempt (sites.json fixed, 136/136 mutants) and visitorclear (61/61) OK. The trigger change of
  agent 10 is compiled by this build, not run. No runs of this agent are alive.

## Handoff, agent 12 (2026-12-28): other-type exits wired, household-less Sims leave (WIP, context cap)

- `VcAsk`: asks `OsAsk` first; a leave answer goes out by `OsLeave` (only the unicorn today). A type that is not ready holds
  (`why=type-not-ready` or `tied`). Household == null and not ours: `VcOwn` -> `Core.AskNoHh`, then `UdFade(s, VcPlayer(s))`;
  `DhScrub` / `DsNote` overloads take the answer; the post-dispose scrub and the save's fade end ask it too.
- Held household-less Sims: in use (odd, tie, situation, ride), seen, carried or inventory items, or something still holds the
  description (service job or pool, pet pool, role, dead or ghost). Reason [verified in decompile]: `SimDescription.Instantiate`
  reads `Household.IsAlienHousehold` after creating the body, so it throws for Household == null: no holder can rebuild it.
- Which real Sims are household-less in play: NOT established. `Sim.OnStartup` moves service Sims to `NpcHousehold` [verified];
  dead descriptions can be household-less until the urn's GhostSpawn [from CqCode's comment]; others are leftovers [inferred].
- Tested: visitorclear OK (compiles the pure rules only). The full package was NOT compiled. desimrefs FAILS 3 shape checks and
  householdexempt 6 sites: both are the changed lines (`UdFade` / `DhScrub` overloads), check and update the strings / sites.json.
- To do: package compile; those two tests; new visitorclear cases for `AskNoHh` with mutants (leaves; selected and linked stay via
  `VcPlayer`; situation; type not ready) and the `SHAPES` rows; othersims, othersims-mover. No runs of this agent are alive.

## Handoff, agent 13 (2026-12-28): WIP compiles, the listed selftests pass

- Fixed: the fade scrub treated the household-less Sim it was removing as household, so interaction entries naming it stayed
  (`sDhSelf` in DesimRefs.cs). The save's fade end now skips a selected Sim on the household-less path (DesimSave.cs); it does
  not ask CqHousehold again, unlike what agent 12 wrote.
- Passed: package compile; visitorclear (77 mutants), desimrefs (34/34), householdexempt (136/136), othersims (15),
  othersims-mover (42), unloaddesim (--mutate), clearnpc (70/70), farsimbuffs (9/9).
- Open: a household-less Sim of a not-ready type leaves by the fade (the household-less branch comes before the type-not-ready
  hold, since OsType gets the no-household flag); only household Sims of such a type keep the lot. Confirm this is wanted.
- Not done: played.cpp, 1.69 compile, moodlets, queues, selftest-all, gate, any game run. No runs of this agent are alive.

## Handoff, agent 14 (2026-12-28): bed gate and save fade end done; untimed moodlets open (context cap)

- Done: `DsBedsOn` gate (7903d4df54); `DsNoHhOurs` at the save's fade end (b3e8b2569a); native mutant lines in played.cpp.
- Not run: the played.cpp mutants (run-mutants is denied outside the merger). Not compiled: 1.69 (no
  `game-copy/assemblies-ea169` on this PC). ts3native.asi built, native selftest ok (not registered, sha256 55998adb...).
- Open (step 3): untimed moodlets are lost in a fade (FarBuff.cs:97 skips `TimeoutCount <= 0`; `FarBuffCore.One` answers kNone).
  Settled by reading only, nothing changed. Next: list which untimed buffs a neighbour can hold that EA does not re-add by
  itself (traits, motives and weather re-add their own [inferred]), then either carry them like `FbRec` with no end time or
  refuse the fade for them in `VcFadeable`. The player would see such a moodlet missing when the neighbour is next shown.
- No runs of this agent are alive.

## Handoff, agent 15 (2026-12-28): untimed moodlets carried by allowlist

- Before: `FarBuff.cs` skipped every `TimeoutCount <= 0` moodlet, so the fade and the far take lost all untimed ones.
- Now carried, same records as timed (`FarBuffCore.CarryEndless`): StylinPermanent, WishHappiness, WishForLargeFamily, CleanSheets
  [verified in decompile: no other adder by name; ended never, at the next sleep, or at the next baby]. StylinPermanent's class has an
  OnAddition (removes Stylin, harmless), so the plain-class filter is not applied to the allowlist.
- Not carried, about 175 untimed rows of EA's table (read from the NRaas copy of the Buffs XML, so base data [inferred current]):
  motive states (hunger, sleep, bladder, hygiene, fun, social, stress, pet needs), temperature and weather, room and surroundings,
  SimUpdate proximity and mood states, object or posture bound (bed, hot tub, TV, stereo, fireplace, toys), manager or occult bound
  (pregnancy, midlife, punishment, horses and foals, fairy, werewolf, witch), lot bound (SnuckIn, SweetVenueParty), potion side
  state (Enlightened), and names with no adder or remover in code (Delighted, TotallyMellow, PurrfectlyManicured, ...): ender unknown.
- An untimed one gone from the live body at a later fade is dropped from the older record. A save reload of a faded Sim with no home
  loses them, as the timed ones do (memory only, existing shortcut).
- Far take: only with `farsimbuffs` on (as timed). Fade: always (as timed). Refusal rule unchanged.
- Tested: farsimbuffs (143/143, 9 fade mutants; 2 new core mutants killed by hand), visitorclear (82), desimrefs (35/35),
  householdexempt (136/136), package compile with the 1.67 references. Not run: 1.69 compile, game, queues, selftest-all, gate.
  No runs of this agent are alive.

## Handoff, agent 16 (2026-12-28): game queue NOT written, only read and designed (context cap)

No code, queue, repro or package was changed. Everything below is from reading code unless marked [inferred].

Reuse:
- `tools/harness/queues/clouded-lot-visitors-1227.json` with repros `visitor-count-ap` / `visitor-count-bp` (repros.json): new game twice
  (the second is born clouded), first family, 32 min idle. This is the start for all four jobs; switches go on by the `patches` step with a
  `mustMatch` read-back. Its asi, ini and agent package are `follow-up-fold-1224`; that asi has no bed lines (played.cpp).
- `VcOn` needs `RtOn`, `UhOn`, `DrOn`, `UdOn` and `cloudedvisitorclear`. Require the log line `visitor-clear: switch=True`: it proves all five.
- Test ops of `CloudedBornCheck`: `visitorclear put <townie|child|horse|stray|role>`, `recloud-auto:now`, `recloud-auto:status` (`hh-out=`
  must be 0), `recloud-auto:sum`, `savedups`, `npc-digest-mark` / `-check`.

Missing test ops (put them in a new `CloudedVisitorCheck.cs`, dispatched at CloudedBorn.cs:2966, read only except the test moodlet):
1. `visitorclear mark`, after `put`: remember by SimDescriptionId the description, the household id, the old body, relationships
   (`Relationship.GetRelationships(d)`: other id and liking), beds (walk of `DsBedsOff`, DesimSave.cs:587, without the release) and
   moodlets. Add one carried timed moodlet and one from `FarBuffCore.CarryEndless`, so that the comparison is never empty.
   `put` must pick a Sim that owns a bed and has a relationship, or answer REFUSED: otherwise those two checks are hollow.
2. `visitorclear check`: same description, a NEW body, one body only, then every remembered part equal; prints `body=same` when no fade
   happened, and that fails the job. Natural expiry of other moodlets is not a loss: compare the two added ones and list the rest.
3. `visitorclear census`: one line per lot except the world lot, `visitor-census: lot= name= state=out|kept reason=`, then a total line
   `lots= out= kept= no-reason=`. Reason, in this order: `FarLotExempt` = household; held; near; seen; NPC home gate; else the last
   answer for that lot (`sVcBlocked` name, `sRtLast` pre-refusal, job answer); else waiting for idle time, cooldown, live time or out cap.
   `RecloudTriggerCore.SkipCause` has the first part. The trigger keeps answers per reason, not per lot (`sRtSum`), so a small map
   lot -> last answer is needed in `RtSumAdd`. `sVcBlocked` is not cleared when the visitor walks off: check that the Sim is still there.
   Fail only when `no-reason` is over 0 or no lot is out. queue.ts prints one REPORT line per job for `visitor-count`; copy that for the total.

Jobs (caps are estimates):
| Job | Steps after the common start | Not hollow because | Cap |
|---|---|---|---|
| 1 smoke | put townie, mark, `now` until out, page that lot in, wait for the Sim, check | `leave lot=` and `lot-out lot=` for the lot id that `put` printed, `body=new` | 45 min |
| 2 household control | send the selected Sim to a far lot by an ordinary visit, camera back, `now` for 10 rounds; at the same time a put lot | the put lot goes out, the household lot is in the census as kept, reason household | 45 min |
| 3 save and reload | job 1 up to lot-out, npc-digest-mark, save, reload, npc-digest-check, savedups, check | `lot-out` before the save, `saved` line, no refusal line | 60 min |
| 4 census | Bridgeport, 32 min idle, census | at least one lot out and samples of the trigger (`scans=`) over 0 | 75 min |
- Job 2: the visiting Sim is moved by its own interaction, never by a teleport. Which agent step does this was not looked up.
- Job 3: the marks live in memory; whether they outlive a reload in the same process is not checked (`npc-digest` relies on it).
  Homeless faded Sims may lose carried moodlets: job 3 uses a townie with a home, so this cannot fail it.
- The townie leaves by the far take or by the fade; print `via=` and do not require one. For "the fade happened", job 1 also needs a Sim
  that must fade (`put child` [inferred: the far rule refuses age]) and `via=fade`.

Package: the registered `ts3fixes.package.clouded-visited-lots-1228` (f57b5e431a) is older than this head and has none of the later work.
Needed: a new ts3fixes package and a ts3native.asi of the head that has the ops above, registered under new names, with the matching ini
from native/ts3native. Build with `node tools/setup/build-fixes.ts` and `TS3_REF_DIR` = main checkout `game-copy/assemblies`; not the Bin folder.

Next: ops, compile, householdexempt/sites.json for new household questions, visitorclear selftest, repros, queue, test-audit, dry run, build.
No runs of this agent are alive.

## Handoff, agent 17 (2026-12-28): the `visitorclear` test ops are built, no game run yet

All go through `reflect_call Ts3Fixes.Fixes.CloudedBornCheck` with one string. Every line below also goes to the log.
Code: `CloudedVisitorCheck.cs`, pure rules in `CloudedVisitorCheckCore.cs`. Selftest `tools/selftest/visitorclear/run.ts`: OK, 123 mutants killed.
The package compiles against the 1.67 assemblies. `refs-resolve-check` was skipped (it needs `game-copy` in the worktree). Nothing was registered. No counter slot was needed.

| Op | Lines |
|---|---|
| `visitorclear put <townie\|child\|horse\|stray\|role>` | `visitorclear put: townie sim=<name> lot=0x<16 hex>`; per refused candidate (first 10 per reason) `visitorclear put: skip sim=<name> why=<home-is-target\|home-lot-out\|no-bed\|no-relationship>`; nobody left: `visitorclear put: REFUSED no NPC of kind townie skipped home-lot-out=12 no-bed=30` |
| `visitorclear mark` | `visitorclear mark: sim=<name> id=<n> beds=1 relationships=4 moodlets=2 (memory only)`, or `visitorclear mark: REFUSED <reason>` |
| `visitorclear check` | per item `visitorclear check: <identity\|body\|bed\|relationship\|moodlet> <match\|differs\|missing\|expired> <detail>`; last `visitorclear check: OK marks=1 loads-since-mark=0 identities=1 beds=1 relationships=4 moodlets=2 bad=0`, or the same with `FAIL`; without a mark `visitorclear check: FAIL no marks (memory only: ...)` |
| `visitorclear census` | per lot `visitor-census: lot=0x<16 hex> name="<name>" state=clouded`, or `... state=kept reason=<reason>`; last `visitor-census: OK lots=90 clouded=60 born=55 kept=30 no-reason=0` |

The names and numbers above are examples, not measurements.

- `mark` works on the Sim of the last `put`. It adds one plain timed moodlet (2880 min) and `WishHappiness` (or `CleanSheets`), and refuses a Sim that is
  household scope. Several put and mark pairs are kept; `check` compares all of them.
- `check` fails when no bed, relationship or moodlet was compared, when the body is the same one (`body=same`, the Sim never left), or when there are two bodies.
  Page the Sim's home lot in first, else its beds are `missing (home lot is out ...)`. Tolerances: liking 5, moodlet 60 min [inferred]; both values are printed.
- Marks and a reload: memory only, never in a save. They are plain statics that no world quit or load clears, as for `npc-digest-mark`, so they should
  survive a save and reload in the same process [inferred, not run]. `loads-since-mark=1` or more in the `check` line is the proof; a lost mark gives
  `FAIL no marks`. A process restart always loses them. After a reload the body line says `body=reloaded`, which does not prove that the Sim left:
  require `leave lot=` and `lot-out lot=` before the save.
- Pets (not human: `put horse`, `put stray`) need no bed and no home lot loaded. A pet with a relationship is preferred; if no candidate has
  one, `put` takes one and ends its line with `identity-only`. `put role` and `put child` still need a bed and a relationship.
- `check` judges each mark: a human fails without a compared bed, relationship and moodlet; a pet passes on identity and body plus whatever it has.
  Per mark: `visitorclear check: compared id=<n> identity=1 beds=n/a (pet) relationships=n/a (pet has none) moodlets=2`. The last line prints
  `beds=n/a (pet)` when only pets were marked.
- A clouded home hides its beds, so in a town that was born clouded many candidates are `home-lot-out`. If all are, page a home in before `put`.
- `census` reasons: the last scan's `household`, `home-off`, `held`, `near`, `view`, `occupied:<blocker>`, `home-gate`, `unreadable`, `wait` (idle time, cooldown,
  live time or hourly cap, not told apart) or `ready`. For `wait` and `ready` the last refusal of that lot is shown instead: `refused:<reason>`. That refusal
  can be old: its Sim may have left. `FAIL` = a lot without a reason (no scan yet), or no lot clouded. The record holds at most 1024 lots and is cleared at world load and quit.
- Household control job: agent step `sim_visit_lot {sim, lot, how?: "visit", autonomous?: false}` (`ReproHandlers.cs`) queues the game's own VisitLot /
  VisitCommunityLot, no teleport. `lot` = `home`, `far`, `farhome`, `visitable`, `lot:<id>` or a name.

Next: repros and queue from the job table of agent 16, build and register the package and asi, `householdexempt` selftest (two rows were added to
`sites.json`, that test was not run), selftest-all, gate. No runs of this agent are alive.

## Handoff, agent 18 (2026-12-28): pet rule, builds registered

- Selftests: visitorclear OK (134 mutants killed), householdexempt OK (136/136). One stale `sites.json` row (the old recloud skip tally call, class read) was removed.
- Registered from a0304a4b43, lineage `clouded-lot-visitors`, files in the main checkout's `game-copy`: `ts3fixes.package.clouded-visited-lots-1228b`
  (sha256 e948f10cf4ab...), `ts3native.asi.clouded-visited-lots-1228b` (d63406b13890...), `ts3native.ini.clouded-visited-lots-1228b` (e9359450c16e...).
  They replace `ts3fixes.package.clouded-visited-lots-1228`. The asi's version string is still `0.36.376-followfold1224b`: tell it apart by sha256.
  Agent package: still `follow-up-fold-1224`.
- `refs-resolve-check`: `build-fixes.ts` skips it when the worktree has no `game-copy`. Run by hand with `--game <main>/game-copy/assemblies`: 0 findings.
- Left: repros and queue (agent 16's job table), dry run, selftest-all, gate. No game run. No runs of this agent are alive.

## Handoff, agent 19 (2026-12-28): queue A written, queue B not started (context cap)

- Queue A: `tools/harness/queues/clouded-visited-lots-1228a.json`, repros `visited-lots-townie-sv`, `visited-lots-child-sv`, `visited-lots-census-bp`, all
  written by a generator that has since been removed (stale): edit the JSON by hand. Dry run exit 0. No game run.
- The smoke is two jobs because one `check` covers all marks and two Sims can have homes far apart. The child job requires `via=fade`; that a
  child cannot be far-taken is [inferred]. The townie job accepts any `via=`.
- Both smoke jobs use the first game of Sunset Valley, where every lot is loaded, so no page-in is needed before `put`. Before `check` the camera goes
  to the Sim's home and the job waits until that home is loaded.
- Lot and Sim ids as text (a JSON number loses digits), then `keep`: `reflect_call` on `Ts3Fixes.Fixes.sVcPut[0].Key.ToString` (visited lot),
  `sVcMarks[0].Key.ToString` (Sim), `sVcMarks[0].Value.Home.ToString` (home) [read in the agent source, not run].
- The census fails when the trigger took no lot out (`outs=`, born lots do not count), when no visitor left a lot, or when a lot has no reason.
- This worktree's repro.ts has no `keepOpen`, `keepLoad` or `keepStore`: that import fault cannot hit a run started from here.

Queue B, to add to the same generator:
1. Household control: `sim_visit_lot {sim: active, lot: far, autonomous: false}` (`"queued":true`), wait for the arrival, keep that lot's id as text
   (`@sim.LotCurrent.LotId.ToString`), camera home, then `put townie` and the smoke steps up to the lot-out line. Then `RcIsOut` of the household lot is
   false, and `visitorclear census` followed by a `log_match` on the household lot with `state=kept reason=household`. The census prints the lot
   id in hex and the kept id is decimal: put the lot id in both forms in the repro (fixed Sunset Valley lot, as `gen/recloud-auto-visits-1212.mjs` does).
2. Save and reload: smoke townie up to the lot-out line, `npc-digest-mark`, `save_game`, `main_menu`, `load_save`, camera to the home, wait until it is
   loaded, `npc-digest-check`, `check` with `loads-since-mark=1`. Not looked up: the exact text of the save refusal line for `logForbid`.
Selftest-all and the gate were not run (a game chain was running). No runs of this agent are alive.

## Handoff, agent 20 (2026-12-28): queue B written, queue A handed to a chain

- Queue A: in the census job `visitorclear census` now runs before `recloud-auto:status`, so a missed `outs=` no longer loses the per-lot table. Nothing else changed.
- Queue B: `tools/harness/queues/clouded-visited-lots-1228b.json`, same generator, not run in game and not queued. Dry run, test-audit and regex cases OK.
  1. `cvl-household-1228` (60 min): the selected Sim visits the suburban park 0x090800218A79BDF0, a townie is put on another far lot. That lot must go
     out; the park must be loaded with `kept reason=household`; the Sim's lot is read before and after the census.
  2. `cvl-reload-1228` (75 min): lot out, pause, save as `Repro-VLots` (old file deleted first), reload, marks read (`FAIL no marks` fails), npc digest,
     then `check` OK with `loads-since-mark=1`. A `save refused` line fails the job. It does not read the lost-Sim list.
- Unproven: the selected Sim stays on the park up to 25 min; marks outlive a reload; exactly one load is counted per reload [inferred: one reset call,
  in RcWorldLoaded]; the npc digest is equal with a visited lot out.
- Chain `cvl-a-1228` (queue A) is to be started after this commit, behind `trip-save-hold-1228`. While it waits or runs, change nothing in this worktree:
  its jobs read repros.json from disk.
- Left: queue B run, selftest-all, gate.

## Handoff 2026-12-29: fixes combined, package NOT rebuilt

Done (source + tests): merged bugfix/visitorclear-bed-1228 and bugfix/cvl-census-1228; `VcMeet` gives a bedded NPC without
relationships one with another NPC; `visitorclear mark` answers REFUSED when a human has no bed, relationship or moodlet;
sCbMsPar kept across world quit (two-load check + mutants); save-matrix `--script-on` reads `unlisted`; the on-matrix job
forbids `visitor-clear: switch-lost` (new line: own switch was on, effective switch now off); docs/415 resort selftest
strings brought up to cc649b8a2e (it failed on the lane head). Ran OK: cloudedcensus, visitorclear (134 mutants), save-matrix --self-check.

Open, in order:
1. Build ts3fixes from the commit, register (builds.json), repin queues 1228a, 1228b, clouded-lot-visitors-1227.json. Native unchanged.
   Until then queue B's switch-lost forbid cannot fire (old package).
2. Dry-run both queues. 3. selftest-all, rule review, gate. 4. Queue A as cvl-a-1228-r2, then queue B.

## Handoff, agent 16 (2026-12-28): compile fixed; package not registered, queues not repinned (context cap)

Done: 0195a1052a fixes the compile break in 1ded127723 (`CloudedVisitorCheck.cs` had no `Core` alias), lists the new
household test line in sites.json and the visitorclear shapes. visitorclear OK (135 mutants), householdexempt OK (136/136).
Package compiles (refs check 0 unresolved). Native unchanged since a0304a4b43: keep asi and ini 1228b.

Checked: `put` / `mark` steps have `mustMatch`, so `REFUSED no NPC` / `REFUSED nothing to compare` FAIL the job. The new DLL
holds `visitor-clear: switch-lost` and queue B has its regexCase. Dry runs: none.

FOUND, fix before any run: queue A jobs require `visitor-clear: switch=True`, but 1228b has kCloudedVisitorClear False and no
repro step or job key turns it on (queue A's failed run shows 0 such lines). Queue B household and reload jobs require
it too. clv jobs require `visitor-count:` lines and `kCloudedVisitorCensus` is also False in the package: check the same.
Fix, not loosening any check: a test-only variant, `build-fixes.ts --on kCloudedVisitorClear` (census: `--on
kCloudedVisitorCensus`), registered as `ts3fixes.package.clouded-visited-lots-1228c-<variant>`, pinned by the jobs that
require the switch. The default 1228c stays on cvl-savematrix-bp (switch OFF) and cvl-savematrix-on-bp (`--script-on`).

Next: build from HEAD (`TS3_REF_DIR` = main checkout game-copy/assemblies, `--tag clouded-visited-lots-1228c`), copy to
game-copy, `builds.ts add --commit <head>`, repin the three queues (check what `add` auto-repins), dry-run, push, then
ts3-rule-reviewer on 6a5b95e738..HEAD. No runs of this agent are alive.

## Handoff, agent 21 (2026-12-29): switches settled, 1228c built and pinned

- `cloudedvisitorclear`: no repro set it (only the save matrix, `--script-on`). Now a `patches` step plus `reflect_call Fixes.VcOn` = `true`
  in all five visited-lots repros (again after the reload). It takes effect at run time (`ShortcutOn` in `VcOn`), so no variant package.
- `cloudedvisitorcount`: already set by the `visitor-count-*` repros (`patches`), read every pass. `cloudedothersims`: no job needs it;
  read from `Instantiator` directly, so `patches` cannot set it.
- Agent 16's "variant package" plan is dropped. Set `clouded-visited-lots-1228c` (package from 45bcefd4de; asi and ini same files as 1228b)
  is pinned by the three queues; dry runs exit 0.
- The generator `gen/visited-lots-1228.mjs` was removed (behind the committed repros and queues): edit the JSON by hand.
- Open: selftest-all, gate, chain cvl-a-1228-r2. Dry run prints J (two HOLLOW rows of the last chain, caused by the switch being off).

## 12-29: audit fixes (queues 1228a/1228b)
Done, committed: timeoutS 120 on put/mark/check/census; put skips lots with Sims (test op only, VcPut is reached only from CloudedBornCheck "visitorclear put"); pause before put, normal after autonomy off; queue B ON job has recloudAuto, `--visitor-first` (save-matrix.ts) and requires leave + lot-out; ON reload check gets --script-on; queue.ts refuses `--script-on cloudedvisitorclear` without recloudAuto; leave/lot-out have their own log cap. save-matrix and queue --self-check OK.
Open, in order:
1. Build ts3fixes from committed source as clouded-visited-lots-1228d, register, repin clouded-visited-lots-1228a/1228b.json and clouded-lot-visitors-1227.json (all still on 1228c, which lacks the put skip and the log cap).
2. Dry-run the three queues.
3. Affected selftests with mutants (queue.ts, save-matrix.ts new mutant lines; VisitorClear); not run.
4. One ts3-rule-reviewer on e2b8783609..HEAD.
5. Then selftest-all, gate, chain cvl-a-1228-r2 (townie, child, census; household, reload, OFF matrix, ON matrix).
No runs of this session are alive.

## cvl r3 (chain cvl-a-1228-r3, build 72f9b9a7d7): 3 FAIL, b not run

- Census: RtHomesOn got "previous request still pending" right after the RtOn poll was met (the game answers only in gaps). Fixed on
  bugfix/cvl-r3-1229: census steps RtHomesOn, patches, VcOn, set_speed now poll like RtOn. No census numbers exist yet.
  Why the second Bridgeport game is so slow is not proven (about 2 s "would cut sync route" lines in ts3native.log).
- Townie and child: NOT fixed; a rerun will fail the same way. The put Sim leaves the far lot before the lot re-clouds (366 s in
  townie): Fiona McIrish was seen on lot 0x6C11001BE6105FC0, Mortimer Goth was faded and rebuilt on lot 0x6C11001BCDB063E0
  ("far-fallback why=age-career"). autonomy off does not hold them. So visitor-clear never meets the put Sim and step 20
  (log_match) is "none". In the child job the feature ran for another visitor: leave sim=Wild Horse via=fade, lot-out taken=1.
- Plan: the test must keep the put Sim on the lot until visitor-clear takes it. Option A: test op "visitorclear stay"
  (CloudedVisitorClear.cs) that puts sVcPutSim back while the lot is not out, polled by step 19 (needs a package rebuild; check
  that a moved Sim's route does not refuse the lot). Option B: find out whether recloud-auto runs while paused and pause after
  the put. Keep the log_match bound to the put Sim. Then rerun queues clouded-visited-lots-1228a, then 1228b.

## Handoff 2026-12-29: test op for the visitor written, NOT COMPILED; repros, queues and package not changed yet

Branch bugfix/cvl-r3-1229. Old text above that blames only "the Sim walked off" is incomplete. Read from the r3 logs:
- Townie: the first "now" scan did ask the put lot (it is ranked first, farthest first) and refused it: "a planned route crosses the lot:
  Vita Alto" (the played household). The next start on that lot was at idle-s=160. By then Fiona was on lot 0x6C11001BE6105FC0.
- Child: the home lot (Goth Manor) re-clouded and the unload de-sim faded Mortimer there and rebuilt him. Not a visitor-clear take.
- Several NPCs were refused why=far-rule, type-not-ready or seen, so a put Sim that visitor clear can never take is also possible.

Chosen: put + mark + new op "visitorclear hold" (CloudedVisitorCheck.cs). A test task empties the queue of the put Sim each tick and puts it
back on the lot; it never removes it. "visitorclear held" answers taken (visitor clear's own sVcCleared entry), LOST <why>, or
on-lot why=<visitor clear's own answer>. VcAsk reads the queue only to block (VcActs, RtNcShares), so an empty queue cannot make it skip the Sim.
"Follow any visitor" was not taken: bed, relationships and moodlets must be marked before the take, and the child job needs a child.

Next, in order:
1. Compile (tools/setup/build-fixes.ts, TS3_REF_DIR = main checkout game-copy/assemblies, --tag clouded-visited-lots-1229a). Check sites.json and
   the visitorclear and householdexempt self-checks: the new op has a VcPlayer site. Register, repin 1228a, 1228b, clouded-lot-visitors-1227.
2. Repros townie, child, household, reload, after mark and autonomy off, before set_speed normal: step "visitorclear hold", mustMatch
   "^visitorclear hold: sim=". After "recloud-auto:now": poll "visitorclear held" every 10 s until "^visitorclear held: (taken|LOST)", maxS 900,
   then a separate step with mustMatch "^visitorclear held: taken" (quick FAIL with its own text). Keep the RcIsOut wait and the log_match unchanged.
   save-matrix.ts --visitor-first has the same walk-off risk: same two calls after its put (it needs a mark first).
3. Park the played household so its route does not block the lot: autonomy sim=household enabled=false before the put. In the household repro
   first check that it does not disturb the visit of the selected Sim.
4. VcPut: before the move, skip a candidate whose VcAsk is neither may nor seen (skip reason = Core.Name). Check that mark's moodlets do not
   turn the answer into far-rule (VcFadeable, FarBuffCore.Refuse).
5. Not checked: does the unload de-sim of the home lot also take a resident who is held elsewhere (UdStart callers)? If yes, held says LOST.
6. Follow the later steps (camera to the lot, home loaded, check). NOT done here. Note: check accepts any new body, also one rebuilt by the
   home-lot de-sim, so the log_match bound to this Sim and lot must stay.
7. Census: undecided. It uses a second Bridgeport game only because lots are born clouded after game 1 wrote the skip list (steps 3 to 7).
   Queue option clearUserDirs deletes that list before each job. Proposal: one new game, switches on from the start, census after the idle time;
   born=0 is then expected and must be reported as such. If born numbers are needed, use a saved Bridgeport start instead. Own queue, run last.
8. test-audit.ts on the queues, dry runs exit 0.

## Handoff 2026-12-29 (2): hold op compiled, repros and queues on package 1229a, NOT RUN

- Replaces "NOT COMPILED" above. `visitorclear hold`/`held` compile; all changes in CloudedVisitorCheck.cs are test ops, no product path changed.
- put skips a Sim visitor clear can never take (`never-taken:<why>`); hold refuses `far-rule` and an earlier take.
- Home lot clouding while its Sim is held elsewhere: not taken [verified, read: UnloadDesimCore.Classify answers kIgnore when the Sim is neither on the lot nor heading there]. r3's Mortimer had walked home.
- Repros townie, child, household, reload and `save-matrix.ts --visitor-first`: household autonomy off, hold, then held polled until taken or LOST.
- Census job removed from queue 1228a (own queue, branch bugfix/cvl-census-1229).
- Build set `clouded-visited-lots-1229a` (package new, ts3native asi/ini same bytes as 1228d); 1228a, 1228b, clouded-lot-visitors-1227 point at it.
- Checked: visitorclear, householdexempt, reprostep, visitorcount, save-matrix, repro-loop, repro-order-check, ts3a-raw-addr self-checks pass; three queue dry runs exit 0; test-audit `--at write` exit 0.
- Open: test-audit J line on 1228a (last chain 2 hollow rows), for ts3-test-auditor before it runs. No selftest-all, no gate-check.
- Unproven: that hold keeps the Sim put in game; that visitor clear takes it in time; every step after the take (far place, lot out and back, one body, bed, relationships, moodlets).

## Slow reply after go-live (bugfix/cvl-slow-reply-1229, 2026-12-29)

- Cause seen: switch read-back got no reply in the 8 s step default about 20 s after live mode; the game still presented frames. The visited-lots and visited repro steps now set `timeoutS: 60`.
- The longer wait is only the reply wait: a dead or frozen game still fails the step after at most 60 s. `repro.ts` and `profile-world.ts` print `SLOW REPLY <cmd>: <s> s` for any reply over 8 s, so a slowdown stays visible.
- Rerun queue: `tools/harness/queues/clouded-visited-lots-1228a-rerun1-20261229.json` (not run).

## Gate for the rerun (cvl-slow-reply-1229)

The 1229b/1229c pins had no passing gate stamp. `ts3fixes.package.cvl-slow-reply-1229` is a lane head build with the same source digest and tunables as `clouded-visited-lots-1229c` (the queue keeps its 1229b/1229c pins); rerun1 now names this branch in `gateBranch`.
