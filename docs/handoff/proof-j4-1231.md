# J4 proof: expansion worlds (2026-12-31)

Queue `tools/harness/queues/proof-j4-clouding-1231-ea.json`. NOT RUN. Pins clfinal1231d-ea169. New repros
`clouded-j4-horsejump-smoke` / `-ap`; the others are existing repros marked NOT RUN.

| job | switches | proof line(s) | est. min |
|---|---|---|---|
| j4-smoke | none (measurement) | findclass HorseJump n>0 | 8 |
| j4-destroygate | DestroyGate | native-defer ... src=ourdestroy | 12 |
| j4-spawngate | SpawnGate | spawngate check verify-clear / verify-block ok | 12 |
| j4-hbsail-ip | Houseboats, HbSail | mark units whole>0, plus the repro's hbsail steps | 15 |
| j4-special-ip | DiveSites, Beaches | special state kind=dive / beach | 15 |
| j4-tombs-egypt | Tombs, TombKeys, TombTreasure | tomb treasure replay | 18 |
| j4-timestatue-ol | TimeStatue, WorldTypes | born statue lots>0, pass served>0 | 15 |
| j4-horsejump-ap | HorseJump | jumps counted in game 1 and after page-in, roundtrip differs 0 | 12 |

Total about 107 min (estimate), above the 40 min target.

## Not proven by this queue
- kCloudedStoneCleanup (destroys objects): no two-stone save and no op makes a second stone. Next: a test-only op
  that clones the WeatherStone, save, reload, require `stonecleanup: destroyed`.
- kCloudedHbSailLive (needs `clouded-hbsail-live-*`, not queued).
- kCloudedTimePortal, Festivals, FutureReplays, NamedWarpTargets, ShellRecord, Spawners, Vacant, Ownables,
  KeepObjects, KeepGangways, KeepRoleSets, KeepVehicles: no job here requires a line of theirs. The plan's per-mark
  "rule-hit count" log line was not found in the base (only `mark world` / `mark blockers`).

## Open
- Line formats are read from code, not from a run.
- Tombs and time statue: "object there before, equal after" rests on the repro's own steps; no extra object census.
- Lots are born out at world load; no step enforces the 700 m camera distance.
- Horse jumps: equal jump count is not asserted (the dry run rejects a multi-line backreference). Compare the two
  `findclass HorseJump ... n=` values by hand.
- Check results: repro-wiring self-check ok, repro-order 0 unknown hits, fixes-require PASS. test-audit and dry run
  print 3 pending-ledger rows that are not from this branch.
