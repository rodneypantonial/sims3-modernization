# release-matrix-alarmfix-1231 (test code only, NOT RUN)

Job `release-matrix-alarmcarry-ea`, repro `clouded-alarmcarry-reload-sv`, lot pinned to 0x0908001D21C2C960.

- After the first page-in a `RelicStoreRegister` is bought onto the pick: `OnStartup` arms the repeating, owner-less,
  AlwaysPersisted alarm `RelicRegister.DayPassed` on `AlarmManager.Global` [verified, EA 1.69 IL]. A `native_log` step
  requires `global=` above 0 on the page-out, else HOLLOW; the old `global|wide` step stays.
- Camera goes to (1700, 600), about 1270 m from the lot (about 849,1545, from an old `findclass` log), before each re-cloud.
- Last step `alarmcarry_check` (alarmcarry-check.ts): same count PASS; all lost or more FAIL; fewer but not zero HOLLOW
  (the log has no alarm names, so a one-time alarm that fell due cannot be told from a loss).

Not checked: nothing run in game; that the register is in the buy catalog (`type` + name hint `relic`), finds a spot on
the lot and is in the paged object set. Dry-run refuses only for Clouded.StaleRestore and Clouded.OlderPage.
