# Family switch always goes (2026-12-28, branch bugfix/family-switch-goes-1228, base a98043815)

Not run in game, no gate (selftest-all not run on this head). Pushed to dev. Behaviour table: docs/handoff/family-switch-1227.md. Exemption row: docs/1024 (FsPlaceOne).

## No null reaches ActivateSim (on our paths)
- EA 1.69 IL: `BinCommon.ActivateSim` returns a current member with a Sim that is not never-selectable, else null (tutorial path not
  reachable from a family switch [inferred]). `FsHasBody` is that test.
- Edit Town: `FsMayLeave` returns true for a household with a home lot only after `FsHasBody` or `FsBodyThere`; picker: `play()` runs
  only after `FsBodyThere` or `FsAfterThrow`. `cloudedborn` off: EA's code, unchanged.
- A destroyed Sim keeps `CreatedSim` until EA's Dispose and EA's prepare step sleeps (GS:14671) [verified, IL]. A body now means a
  live, unfading Sim; `FsSettle` ends the family's fades and waits 10 ticks at most; the `ActivateSim` hook (switches we let through
  only) checks again before EA's code. Past the ceiling, or with nobody placeable, EA's code still runs [inferred: not run in game].
- No repro job for "switch while the only member fades": `desim_save` fades by count, it cannot pick the family.

## Copy of the loaded save during a save
- The native save (0xAB1030: delete and copy of the save folder) is synchronous on the sim thread [docs/15, verified], and our copy
  (op 19) runs on that thread from a script task, so it reads the last completed save or the finished new one, never one mid-write.
- [SaveSlim]'s worker rewrites the folder after the save returns: `SwKeepNow` now waits for it (`SlimWait`).
- Left: a save that failed earlier can leave a partial folder; EA's `.backup` then holds the old save.

## Remaining refusals
- Nobody can be given a Sim: notification, current family stays. World quitting: drop. The player's No.

## SaveOwnCore.Out, running entry
No code change: docs/1070 "Known limits" accepts it.

## State 2026-12-29 (context cap)
- Fixed: CS0246 in CloudedFamilySwitch.cs (missing `using Sims3.Gameplay.Actors`), householdexempt site list.
- Passed: ts3fixes compile against 1.67 and 1.69 refs, playpick (40/40 mutants), switchdialog, householdexempt (135/135),
  saveown, saveaudit, native selftest and build (C:/ts3wt/family-switch-goes-1228-build).
- Left: selftest-all, build registration in builds.json, queues + dry-run, PLAN.md / fix ledger, gate-check.
