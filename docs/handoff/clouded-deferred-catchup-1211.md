# Handoff: clouded deferred catch-up (2026-12-11, WIP, NOT built, NOT selftested)

Branch `feature/clouded-deferred-catchup-1211` off dev `feature/far-clouding-1208z-1211` (92fdc5a17). The first agent stopped at its context cap.

## Answers (docs/418 §8 open item; copy into docs/418 §4 as a new §4.1)
- (a) Save-load deferred (CL_SLDEF) lots do run `CxCatchUp`: CbPageIn's csl path adds the check like any page-in (CloudedBorn.cs CbPageIn, rc 0/-21),
  and CbFinish calls CbDayReplay + CxCatchUp (CloudedBorn.cs, the "§54: then the objects' own missed alarms" line) [verified].
- (b) Their T0 was WRONG: CbBornSince gives `3 * tph` (day 0, 3:00) on a save load because sCbBornT0 is set only for a new game
  (CbWorldLoaded `n > 0 && GameStates.IsNewGame`) or a mark [verified]. The day replay and season step used the same clock. The save clock
  is SimClock.CurrentTicks at EndLoadObjects: DeferMatch requires it to equal the staged save's clock (CloudedSaveLoad.cs EndLoadHook) [verified].
  A save manifest's world-file born lots keep day 0 (their state is the world file's), so T0 is per lot, not global.
- (c) Their alarms exist while deferred (AlarmManager.Read restores the saved absolute times, AlarmManager.cs:907-941) but held objects have no
  proxy, and AlarmManager.Simulate REMOVES a due timer whose callback target has no proxy without calling it, repeating ones too
  (AlarmManager.cs:565-568) [verified]. Plant growth is set only in Plant.OnCreation (Plant.cs:2915) [verified], so a plant on a lot deferred past
  5:00 never grew again; spoil, honey, nectar alarms the same [inferred per class, same rule]. No overdue fire at page-in for dropped alarms;
  surviving ones were replayed with LeftH from now against the day-0 T0 (early, extra steps).
- (d) Re-cloud (docs/416): objects are disposed at page-out (alarms end, AlarmManager.OnDispose); kCloudedAlarmCarry restores them with the
  page-out time left and CxRecloud replays from RcLot.OutT; non-replayed ones keep their time (EA's one late fire, not replayed): no gap with
  AlarmCarry ON [verified in our code, CloudedAlarmCarry.cs header, CloudedRecloud RcFinish]. Without AlarmCarry, OnCreation alarms are lost
  (known, that switch is the fix). New-game born lots: objects made at page-in, alarms fresh at virtual 0, T0 = load / mark clock: no gap.
  NPC homes deferred by far-sim (op-4 rows, `cloudedsaveloadnpc`, feature/far-sim-takeover-1211 handoff) ride the same CslHold / CbPageIn
  csl path, so the same two gaps and the same fix apply once both branches merge [inferred: their rows are CslDeferred rows]. Held residents'
  (Sim) alarms are not touched here (global manager, Sim targets skipped).

## Fix as written (uncompiled)
- CloudedCore.cs: `CslAlarmLeftH(vH, periodH, dtH)` (real time left at restore so CatchUpFirst puts the first fire at the saved virtual time;
  whole-day alarms keep the saved hour, others count vH from now; never < 0 so EA's one late fire never adds a step) and `CatchUpT0(cslT0, bornT0, tph)`.
- CloudedSaveLoad.cs: CslHold calls `CslAlarmPark(tables)` (parks every lot-manager timer whose callback target is a held non-Sim object
  +438000 h, records saved ticks / period / lot / deferred); `CslAlarmBack(id, lot, model)` (CbFinish, before day replay + catch-up),
  `CslAlarmBackRaw(all, why)` (CslFinish leftovers; save snapshot safety net), `CslT0Note/Peek/Take`, `CslAlarmReset` (CbWorldQuit).
- CloudedBorn.cs: CbPageIn `if (csl) CslT0Note(id);`; CbFinish `CslAlarmBack(...)` before the catch-up line; CbWorldQuit `CslAlarmReset()`.
- CloudedCatchUp.cs: CxCatchUp uses `CatchUpT0(CslT0Take(id), sCbBornT0, tph)`; CloudedDayReplay.cs: CbDayReplay(lot, id) passes CslT0Peek(id).
- CloudedSaveBarrier.cs SbSnapshot: CslAlarmBackRaw(true, ...) first.
- Double count choice: suppress EA's overdue fire by construction (nothing restored is overdue; the replay makes all N steps, CxEnd moves
  survivors to vanilla's next). Catch-up off or out of scope: restore at the saved time, EA's single late fire, no replay.
- No new switch: rides cloudedsaveload (default off). Decision for Rodney if a sub-switch is wanted.

## Left to do
1. Build ts3fixes (low priority), fix compile errors (check `Predicate<CslAl>` with C# 5, `AlarmHandle` cast, `CbDiag` / `DiagLine` reach).
2. Selftest: new `tools/selftest/csldeferredcatchup/` (compile CloudedCore.cs, reuse the FakeAlarm RunFake pattern from
   tools/selftest/cloudedcensus/CloudedCensusTest.cs): plant daily vH 9 h, dt 24N -> N fires at 9, 33, ...; spoil one-shot chain vH 8 / 8 h, dt 8N -> N;
   honey 5 h repeat; leftH >= 0 always; CatchUpT0 picks the save clock over day 0. Mutants: drop the ceil wrap, return vH - dtH (raw), drop
   the vH < 0 clamp, CatchUpT0 ignoring cslT0. Source pins: park in CslHold, back before CxCatchUp in CbFinish, note in CbPageIn, save-snapshot net.
3. Run cloudedcensus + cloudedtimestatue selftests (they pin the CbFinish line; the inserted line precedes it, should still pass).
4. Queue (dry-run only, do NOT arm): save, load with cloudedsaveload, wait 2+ sim days, page one deferred lot in (`cloudedsaveload: pageone`),
   expect lines `cloudedsaveload: alarms parked`, `alarms back lot=... model=yes`, catch-up `Plant.EvaluatePlantGrowth` fire count = days.
5. docs/418 §4.1 (answers above), docs/51 entries, docs/370 §10.2 note, PLAN.md, registry builds.json, gate-check.

Edge: a whole-day alarm due exactly at the save clock replays from the next day (CatchUpFirst maps 0 to a full period): one step short, logged as known.
