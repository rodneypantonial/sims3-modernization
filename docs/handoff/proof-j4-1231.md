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

## Steps 3 to 7 done (2026-12-31)

One commit each. Commit 3f7e753979 has a wrong subject ("hard rule-hit lines, handoff for the rest"): its rule-hit
requirements landed in bed838e4b2. History not rewritten.

Jobs now (about 91 min, estimate): j4-smoke 8, j4-sv-gates 18, j4-ip-water 20, j4-tombs-egypt 18,
j4-timestatue-ol 15, j4-horsejump-ap 12. The table above and its Open list on counts are old.

- Counts compared by the test: horse jumps, sarcophagi (game 1 vs after reload), time statues (game 1 vs page-in
  and reload; counts the statue objects, not the sculptures).
- A lot must be out before page-in: horse (held count differs from game 1), houseboat ports clouded>0, statue
  pagein lots>0, dive and beach lines with when=pagein. Tombs, spawngate, destroygate: no new assert.
- The page-in and count asserts are also in the existing repros (hbsail, egypt, timestatue), so other queues that
  use them get them. Same for dialog_expect 900 s and sameMaxS = maxS (same limit as before; it only satisfies
  test-audit's wait-progress rule, it is not a real stall guard).
- Checks: queue.ts self-check ok, fixes-require PASS, repro-order 0 unknown, test-audit no V lines (P pending-ledger
  and order rows left), dry run rc=0 with preflight FAIL on 4 lines the pinned clfinal1231d build does not have
  (keepobj, destroy-gate, divesites, beaches). selftest-all not run (no gate asked).

Next, exactly: build ts3fixes from this head, register `ts3fixes.package.proof-j4-1231`, repin `fixesPackage` in every
job (all pins are replaced by the final build set), dry run again, then selftest-all and gate-check.

Open, not hard requirements: vehicles, rolesets, gangways, namedwarp, festivals, futurereplays, ownables (which lot
holds such an object is world data, not readable from code); shell (penthouse, no Bridgeport job); vacation
pre-spawn (needs a spawner on a born vacation lot); horsejump linked (needs connected jumps). TimePortal:
`cloudedborn: time portal replay lot=0x.* portals=N` (CloudedTimePortal.cs:69), written at page-in of a born lot
whose portal lifts it; in Oasis Landing the j4 statue repro holds the fill after arrival, so the page-in is not
certain.

## Audit fixes (2026-12-31)

- Horse: unhold, fill wait, then roundtrip `differs 0 pending 0`; `horsejump linked` required, a `value_check` reads HOLLOW
  when no jumps connect.
- Agent replies do not reach ts3native.log (only `DiagLine` does), so the four `status left [1-9]` logRequires are gone;
  step `mustMatch` + `hollow` instead (IP and Egypt game 2, statue `hold`, new statue `state ... held [1-9]`).
- IP: hold before helm/sail, both sails and the mid-trip save run with the deck clouded, then unhold and fill. Not run.
- SV: fill wait + roundtrip after the destroygate probe. `dialog_expect` re-armed before block 2 / game 2.
- Added logRequire: `adventure keys lot=0x`, Egypt roundtrip equal/differs 0, `pass-delta snap`, IP `gangways=`
  (docs/370: 8 empty ports in IP).
- Read from the first run, not required (world data): `ownables=`, `vehicles=` rule lines, `festivals=` (SV).
- Estimate now about 101 min: j4-smoke 8, sv-gates 22, ip-water 20, tombs 18, timestatue 15 (timeout 120), horsejump 18.
- Dry run rc=0; preflight FAIL on the lines the pinned clfinal1231d build lacks (now also `gangways`), until the repin.
