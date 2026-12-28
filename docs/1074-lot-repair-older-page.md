# 1074: repair a damaged clouded lot from an older page (step 6a, 2026-12-28)

Branch `feature/lot-repair-page-1228`. Selftests only, NOT RUN in game. Switch `kCloudedLotRepair` (ts3fixes, ON: clouding rule).

## Behaviour
1. A page-in refused with rc -4 notes the lot. The save-guard scan tries one repair per lot and session, never during a save.
2. Household lot, selected Sim on it, unknown lot, held urns: notice only, pages kept (`RepairGate`; judged in the scan and again
   before the switch).
3. Otherwise native op 26 is asked about the current page. Only "read whole and damaged" (-3) is passed over; unreadable or
   missing is not.
4. Op 26 then switches that one page-in to the newest good page below the row's generation. The row is never changed; any
   page-in or a world quit drops the switch.
5. Loaded: counter 9998, notice "restored from an older copy", not judged against the newest census. No older page: notice.
   A load from an older page never clears the bad mark, so the damaged page is never pruned [verified: ClBadProve guard].

## Limits
- An older page exists only when the lot was re-clouded at least twice with a save after an earlier re-cloud [verified: read
  in ClPruneRun / ClPageKept]. How often in real saves: not measured.
- Keep rows have no older page (their kept count belongs to the current page). Original-lot and library sources: not built.
- With the second page copy (`feature/lot-page-copy-1228`) this is the fallback after the copy. The queues set
  `Clouded.PageCopy=0` so the damaged newest page still reaches rc -4.

## Pre-mortem
- The older page lacks recent objects or a Sim's things: said in the notice, damaged page kept, household lots never automatic.
- A switch left armed makes another load read an old page: taken first thing by the next page-in, dropped at quit (selftest,
  mutant "the switch outlives its load").
- The older load clears the bad mark and the damaged page gets pruned: mutant "an older page clears the damaged mark".
- A transient read error is taken for damage: only the -3 verdict switches; missing, locked or other game or build is -4.
- A busy or not-ready refusal uses up the one try: `RepairRetry` puts it back.
- After a save the repaired lot's newer content is gone from the save: the bad mark keeps the damaged page on disk, and the
  game queue checks the copy-first path. In-game result unproven until the queues run.

## Static review
Read of the diff from 573ab5d52 against this design (2026-12-28, by the lane, not independent). Exemption is on both paths to
the switch; a gate that throws answers "keep"; no row write in native `ClSourceAsk`. Not reviewed: the merge with
`feature/lot-page-copy-1228`. Open: whether the kept bad mark blocks a later re-cloud of the repaired lot (docs/370 §248 says
a bad-marked lot is not re-clouded) [inferred].

## Tests
saveguard 438, sepsave 1001, 39 shape checks, native `clouded-test.h` source check and switch. Mutants listed in
docs/handoff/lot-repair-page-1228.md, not run. Queues `lot-repair-page-1228-{steam167,ea169}.json`, repro
`clouded-lot-repair-older-sv`.
