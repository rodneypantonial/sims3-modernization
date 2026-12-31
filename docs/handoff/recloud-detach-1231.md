# Re-cloud: detach in its own step (recloud-commit-stall-1228 step 3)

Branch feature/recloud-detach-1231 from merge/clouding-join-1231 @ 9fb9bab60b. Not run in game, not pushed, no gate.

## Switch
`cloudedrecloudgapdetach` (`kCloudedRecloudGapDetach`), default off. On, and only for a sliced drop: the commit step ends after the
page row and the slice record; `RcSliceDetach` runs as the first drop step. Off: it runs in the commit as before.

## Gap rules
- Save, travel, arrival, lot entry, page-in: all go through `RcSliceFlush` -> `RcSliceTick`, which runs the pending detach first.
- World quit: unchanged docs/370 section 205 behaviour (the drop is cancelled, detach included). Save-and-quit saves first, so it
  flushes. Nothing of a quit world is kept.
- After the gap the lot's native object ids (as a set) and the kept items (destroyed, unslotted, inventory layout) are compared
  with the commit's. A difference throws before anything is detached or destroyed: `RcDropThrew` books the lot out with every
  standing object left in place, and the page-in brings only what is missing. So an added object stays, a destroyed one comes back
  from the row, a moved kept item is not emptied out of its container. It also sets `sRcDamaged` and the job answers FAIL, as any
  thrown drop does.
- [inferred] that the native page-in skips ids already standing (the existing `RcDropThrew` contract). No test covers a real difference.

## Tests
- tools/selftest/recloud: `GapDiff` cases and 3 mutations; source checks for the save, arrival, flush and detach-first wiring
  (text checks, not a run of the flush).
- tools/selftest/recloud/run.ts rc=0, 262 of 262 mutations caught. tools/setup/build-fixes.ts compiles.
- Queue dry-run: parses; 4 pin FAILs only (the `<build>` placeholders).

## Game run (not started)
Queue tools/harness/queues/recloud-gap-detach-1231-ea.json (about 15 min), repro recloud-gap-detach-sv. Replace `<build>` in the
four pins with the final build. Harness op `recloud-gaphold` holds the detach step so the save lands in the gap.
Not covered in game: arrival, travel and quit in the gap, an object added or destroyed in the gap.

## Left
Run the queue; before release decide whether a difference should set `sRcDamaged`; the sim-step detach time (27-71 ms) is logged
only as `recloud-detach: us=` when the switch is on.
