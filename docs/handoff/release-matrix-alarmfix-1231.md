# release-matrix-alarmfix-1231 (test code only, NOT RUN)

Job `release-matrix-alarmcarry-ea`, repro `clouded-alarmcarry-reload-sv`, lot pinned to 0x0908001D21C2C960.

- After the first page-in a `Sprinkler` is bought onto the pick, then `TryStartLTRAlarm` is called on it by
  `reflect_call`: repeating, AlwaysPersisted alarm `Sprinkler.UpdateLTR` on `AlarmManager.Global`.
  Sprinkler is no IRoleGiver (the earlier RelicStoreRegister was one, so the lot could not re-cloud). In EA code only
  the PlayWithSprinkler interaction's `Run` calls `TryStartLTRAlarm`, so load and page-in do not arm it again
  [verified, EA 1.69 IL]. That it is in the buy catalog is [inferred]: `sprinklerbasement` made one from the product list
  (docs run s2431), which does not check `ShowInCatalog`.
- Both `catchupcarry` checks require `Sprinkler.UpdateLTR:1` in `mechanisms=` (missing or `:2` and up: FAIL).
- Camera goes to (1700, 600), about 1270 m from the lot, before each re-cloud.
- Last step `alarmcarry_check`: same Global count PASS; all lost FAIL; fewer or more HOLLOW.
- A refused `buy_object` with `hollow` text reads HOLLOW (`stepFailText`, fixes-require.ts).

Not checked: nothing run in game; that the sprinkler finds a spot on the lot, is in the paged object set, and that
`UpdateLTR` with no Sims playing stays armed over the clock jumps.
Queue dry-run refuses (all three jobs, as before): ini lacks Clouded.StaleRestore and Clouded.OlderPage.
