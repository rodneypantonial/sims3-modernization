# Other-Sims rule review fixes (2027-01-01)

Branch `bugfix/othersims-review-0101` from 1d64ed9d02. No game run, gate or selftest-all. All switches involved stay off.

## Done
- F4 theft completion: `OsSliceCore.Walk`, 50 ms per call, `OsVisitSeen.Thefts` keeps the count. The next call comes from the next act pass of the lot, not from the next sim step [inferred: round period].
  A theft that left `Stealing` after some objects were taken now keeps them (`kKeeps`), no second roll.
- F5 police car: `OsCarUsed` (Parent or posture container) holds in `OsHeldWhy` (ask, act, `OsPoliceEnd`) and both burglar exits.
  `GameObject.Destroy` destroys objects in containment slots, `PoliceSituation.CleanUp` destroys the car [verified]; a seated Sim is such a slot child [inferred].
  Cost: an officer stuck in the car in `Leave` holds the lot until he is out.
- F6 butler: travel household counts as household. F1: PLAN.md row. F2: index line, three handoffs imported from 181bc45ea2.
- Test: `tools/selftest/othersims-slice/run.ts --mutate` (6 mutants). Compile: `build-fixes.ts` with `game-copy/assemblies`.

## Left
- F3, not started. Plan: `OsActOn` queues the lot; one driver (in `OsActOn` for the head, else `OsStep`) acts per tick until `OsSliceCore.kLimitUs`, keeping a done set per head lot; rebuild household test,
  carriers and `sOsQueued` once per tick (stale map could miss a new household interaction), not once per Sim. `OsMayClear` (`OsPass`, lines 239 and 254) needs the same: unfinished = lot stays;
  before acting on a multi-tick result, recheck in one tick that no household Sim holds the lot and ask each `go` Sim again. `OsDeathOn` and `OsBurglarOn` scan `GetObjects<Sim>` per Sim: cache per tick.
  `OsCarUsed` scans too.
- F7, not started. Do it outside the death core: exempt false, `d.Household == null`, passes >= 2, no scene on the Sim, and an `Urnstone` with `DeadSimsDescription == d` exists: run the `kGhost` and `kDestroy` steps
  on that urn. No urn: keep holding.
- The burglar hand-over loop (`OsVisitCore.HandOver`, up to 100 objects) is not sliced.

## Timer places (for CsBegin/CsEnd)
- Re-cloud work and handler: `OsStep` (CloudedOtherSims.cs:188, called from CloudedBorn.cs:3092).
- Re-cloud work: `OsActOn` (CloudedOtherSims.cs:58; from `OsPass` :240 and CloudedRecloudTrigger.cs:355).
- Per-Sim check: `OsAct` in the loop at CloudedOtherSims.cs:75; theft step in `OsVisitSettle` (CloudedOtherSimsVisitors.cs, `OsSliceCore.Walk`).

## Mummy and the player's sarcophagus (not changed)
`CloudedOtherSimsMummy.cs:117` skips `TombMummyCreate` while a mummy row waits. To follow "never stop a player action": let EA create the mummy, then after it repair: drop the waiting row and, if the old
`SimDescription` is a second mummy of this sarcophagus, remove it (never a household one). Cost: about half a day, plus a game repro (open a sarcophagus while its row waits). Risk: the old mummy's
identity is lost, unless the hook instead hands the stored description to EA's create path (not checked).
