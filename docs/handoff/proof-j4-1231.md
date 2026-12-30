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

## Continuation 2026-12-31 (stopped on the context cap)

Done: proof-lines 3319d80fcf merged; step 2 hard lines in the queue: SV destroygate job `rules` vacant, keepobj,
destroy-gate deferred; Egypt rules tombs, treasure, adventure keys marked keys>0; IP special rules divesites, beaches.

**Queue must not run yet:** pinned ts3fixes (clfinal1231d, commit b8db855108) lacks the merged `rules` and
`destroy-gate` lines, so those jobs would FAIL.

Next, in order:
1. Build ts3fixes from this head, register `ts3fixes.package.proof-j4-1231`, repin `fixesPackage` in every job.
2. Steps 3-6: `node probe-out/proof-j4-1231-edit.cjs 3` (then 4, 5, 6), one commit each. Script is untracked, in
   this worktree only. **Fix first:** it rewrites `tools/harness/repros.json` with JSON.stringify, which is not the
   file's layout (large diff); change `out()` to splice only the edited repro blocks.
   3: smoke status check gets `until` (90 s, hollow). 4: horse `keep jumps` and `n={{jumps}}`; Sarcophagus count
   game 1 vs after reload; time statue verify steps 25/30 hard. 5: held horse count must differ from game 1;
   dive/beach lines require `when=pagein`. 6: IP special job folds into hbsail; SV spawngate + destroygate become
   one repro `clouded-j4-sv-gates` (only id/run/logRequire/regexCases differ today). About 91 min.
3. Step 7: `test-audit.ts --at write` violations, repro-wiring `--self-check`, repro-order-check, fixes-require,
   queue.ts self-check, dry run (background, `timeout 600`). None run after the merge.

Open, not hard requirements: vehicles, rolesets, gangways, namedwarp, festivals, futurereplays, ownables (which lot
holds such an object is world data, not readable from code); shell (penthouse, no Bridgeport job); vacation
pre-spawn (needs a spawner on a born vacation lot); horsejump linked (needs connected jumps). TimePortal:
`cloudedborn: time portal replay lot=0x.* portals=N` (CloudedTimePortal.cs:69), written at page-in of a born lot
whose portal lifts it; in Oasis Landing the j4 statue repro holds the fill after arrival, so the page-in is not
certain.
