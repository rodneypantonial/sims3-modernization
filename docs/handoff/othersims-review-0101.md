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

## Done after that (second agent)
- F3: `OsActOn` queues the lot, `OsActStep` (from `OsStep`) asks its Sims about 50 ms a step (`OsSliceCore.ActQueue`). Scan, carriers and household-queue map are built each step, so none is older than one tick.
  `OsMayClear` keeps its position in `OsMayState`; unfinished = lot stays. After a walk over several steps a push needs no household holder and a fresh ask; an exit keeps the one-tick recheck.
  The one-tick recheck before an exit is not sliced (`shortcut:` comment) [not measured]. Not tested by behaviour: the multi-step push path.
  Behaviour harness did not compile since F5 (PoliceCar, Posture.Container stubs added).
- F7: `OsDeathLeftover`: only after our own run made the death final and threw (`sOsDeathBroke`, session only), pass 2 or later, not exempt, no reaper on it, not in a slot, urn holds the description. One try.
  A save and load forgets it: the body then holds as before.

## SimRowsCore `Keys()` partial list: cannot happen, nothing changed
- `userdiag.cpp:756` `UdTextMsg` refuses only when `!g_udOn`; `g_udOn` is only ever set true (1042). `rowat` and the ask run back to back on the sim thread, no yield, so the channel cannot stop between them [inferred: only the sim thread sends].
- After a sent `rowat`, answer 0 means: no row at i, or `!g_plOpen || !g_rowReady` (`simrows.cpp` `RowLine`). `mReady` true means `rowload` answered 1; `g_rowReady` goes false only in another `rowload` (sent once per load), `g_plOpen` only in the `open` line of a world load, after `sRows.Quit()` [verified in code].
- `Get()`'s second ask is defensive only.

## Burglar hand-over sliced
- `OsSliceCore.HandOver` (moved from `OsVisitCore`): about 50 ms a pass, object leaves `StolenObjects` only after it, so the list (saved by EA) is the position. A destroyed object just leaves the list. `why=goods going over` until empty; police and burglar exit only after.
- Limits: a load between slices forgets `Verdict` (session), rolled again, the rest may go the other way; event 0x91 fires only if the last slice keeps. Between passes EA's own situation runs on and may end it first, as after a refusal [inferred].

## Left
- Mutant run of othersims, othersimsbehave: not run here (merger). othersims-core / simrows from merge/othersims-port-1231 @ 87eb31535f, run against a copy of these sources: both ok, no stale case (cores they compile: only `Leftover` added to the death core). Slicing and `Leftover` are covered by othersims-slice.

## Timer places (for CsBegin/CsEnd)
- Re-cloud work and handler: `OsStep` (CloudedOtherSims.cs, called from CloudedBorn.cs).
- Re-cloud work: `OsActStep` (CloudedOtherSims.cs, from `OsStep`); `OsPass` (same file). `OsActOn` only queues now.
- Per-Sim check: the `ActQueue.Tick` call in `OsActStep`; the `Walk` in `OsMayClear`; theft step and goods hand-over in `OsVisitSettle` (CloudedOtherSimsVisitors.cs, `OsSliceCore.Walk`, `OsSliceCore.HandOver`).

## Mummy and the player's sarcophagus (not changed)
`CloudedOtherSimsMummy.cs:117` skips `TombMummyCreate` while a mummy row waits. To follow "never stop a player action": let EA create the mummy, then after it repair: drop the waiting row and, if the old
`SimDescription` is a second mummy of this sarcophagus, remove it (never a household one). Cost: about half a day, plus a game repro (open a sarcophagus while its row waits). Risk: the old mummy's
identity is lost, unless the hook instead hands the stored description to EA's create path (not checked).

## Joined with the tests and queues (2027-01-01)
- dd320aa9a8 = ea74def088 + merge/othersims-port-1231 @b2d2e86dee. No conflicts, no file changed on both sides.
- 403b838234: 62 `// mutant:` lines in the 11 pure cores, NOT run (merger). Checks: `node tools/selftest/othersims-core/run.ts`; SimRowsCore and ItemIdCore: `simrows/run.ts`; DeathCore needs `othersims-core` and `othersims-slice` both (leftover rows).
- Same commit: 20 queue-level regexCases in 9 queues removed (no job log rule; includes the 4 that were open). `queueRegexGaps` over the 147 queues changed against master a71324fbe3: 0.
- ts3fixes compiles against Steam 1.67 (`game-copy/assemblies`). EA 1.69 NOT compiled: no `game-copy/assemblies-ea169` on this machine. Native not rebuilt.
- No gate, selftest-all or game run.

## Timer places for the Lenovo (CsBegin/CsEnd), mods/ts3fixes/src
- `OsStep` CloudedOtherSims.cs:201 (call: CloudedBorn.cs:3092); `OsActStep` :65; `OsPass` :230 (`OsActOn` :59 only queues).
- Per-Sim: the act queue tick inside `OsActStep`; `OsMayClear` walk CloudedOtherSims.cs:346; theft step CloudedOtherSimsVisitors.cs:255; goods hand-over :278 (both in `OsVisitSettle` :211).

## Second reviewer has not read
The pure cores (the 11 with new mutant lines and the other `CloudedOtherSims*Core.cs`), `SimRowsCore.cs`, `native/ts3native/simrows.cpp`, `CloudedScope*`.

## Selftests and dry-runs on the joined head
- 48 selftests ok, 0 fail (othersims*, simrows, visitorclear, recloud*, rhcloud, householdexempt, waitinglocals, festivalcloud, errortrapcloud, oldframes, cloud*, born*; `cloudwarm` has no run.ts). Not run: selftest-all, native selftest.
- `queue.ts --dry-run`, all 147 changed queues, after the fixes: green 0. Parse failures 3 -> 0 (resort-guests-1231-ea, retry-refs-1231-steam167, visit-home-rerun1-1231-ea: `agentPackage` `OPEN` is now `game-copy/ts3agent.package.OPEN`, still refused until armed).
- Preflight refused (116):
  - 110 only for builds not in this worktree (includes the 3 above). Repeat where the builds exist.
  - far-recover-body-1226-ea, far-recover-body-rerun1-1227-ea, far-recover-body-rerun2-1228-ea: "matches no format in the pinned build". The fixesPackage file is absent (main checkout too), so its rules cannot be checked. The log lines exist in FarTake.cs, FarReproChecks.cs, UnloadDesim.cs, CloudedSaveLoad.cs, Fixes.cs. No rule changed. Needs a rebuild or repin.
  - clouding-on-proof-1230-ea: rewind-spike.exe stale, also from the main checkout. Needs `tools\harness\rewind\build.cmd`.
  - proof-errortrap-1231-ea: mod set game-copy/mod-sets/proof-j5-1231-errortrap/set.json is missing, main checkout too (local set, docs/handoff/proof-errortrap-1231.md).
  - release-015-extra: sv-rvb-rel015 and sv-soak-rel015 get Rewind.Park, Offline, PoolPark = 1 (shipped 0), not in `iniDiffOk`. Passes the main checkout's queue.ts. Decide: "rewind": "off" or declare the three keys.
- Preflight ok, exit 2 from test-audit V lines only (31), not fixed:
  - dialog-window (8): clouded-lot-visitors-1227, clouded-visited-lots-1228a-rerun11-20261231, clouded-visited-natural-1229, clouding-recskip-gates-rerun1-1224, clouded-visited-lots-1228b, clouded-visited-nohh-1229b, fsbempty-riders-1224, recloud-scripttask-rerun2-1227
  - dead-switch (29): clouded-visited-lots-1228a-rerun11-20261231, compaction-verify, clouding-recskip-count-rerun1-1224, clouding-recskip-gates-rerun1-1224, clouded-visited-lots-1228b, clouded-visited-nohh-1229b, farsim-live-act-packs-1218-bp-steam167, farsim-live-cars-1218-bp-steam167, farsim-live-yard-1218-bp-steam167, fsbempty-riders-1224, lot-page-copy-1228-steam167, lot-repair-page-1228-steam167, lot-repair-save-mid-1228-steam167, lostsim-census-smoke-1224, pet-recreate-rerun1-1223, pet-recreate-rerun2-1223, pet-recreate-rerun3-1223, pet-recreate-rerun4-1223, pet-recreate-rerun5-1223, pet-recreate-rerun9-1226, quit-sim-reset-1228-rerun1-1228, recloud-scripttask-rerun2-1227, quit-sim-reset-1228, quit-sim-reset-proof-1229, save-trip-hold-1222, spring-saves-one, recloud-boats-rerun1-1226, save-audit-1222, v037-alarm-cancel-steam-1225
  - count-zero (3): clouded-visited-lots-1228a-rerun11-20261231, recloud-scripttask-rerun2-1227, recloud-boats-rerun1-1226
  - shortcut-only (1): clouded-visited-lots-1228a-rerun11-20261231
  - save-name (5): compaction-verify, clouded-visited-nohh-1229b, quit-sim-reset-1228, quit-sim-reset-proof-1229, recloud-boats-rerun1-1226
  - fix-missing (9): clouding-recskip-count-rerun1-1224, clouding-recskip-gates-rerun1-1224, fsbempty-riders-1224, lostsim-census-smoke-1224, pet-recreate-rerun9-1226, recloud-scripttask-rerun2-1227, save-trip-hold-1222, recloud-boats-rerun1-1226, save-audit-1222
  - superseded (5): fsbempty-riders-1224, lostsim-census-smoke-1224, quit-sim-reset-1228-rerun1-1228, quit-sim-reset-proof-1229, save-audit-1222
  - wait-progress (1): lot-repair-save-mid-1228-steam167
- Missing harness saves: no dry-run fails on one. "ApexTest-Town.sims3 missing" is the save guard's hash note.
- Stray file from this session: C:/ts3wt/osp-fix-0101-mut.mjs (delete refused by the guard); safe to delete.

## Small review findings, 2027-01-01

- Reset: `OsReset` now also clears the role send-outs, the situation-scope maps and the pregnancy anchors, and world quit calls it
  (`CloudedBorn.cs` `CbWorldQuit`); before, only world load did.
- Time: one route deadline per step (`sOsUntil`, `OsSliceCore.kLimitUs`; a second budget only when the act step used the first).
  `OsMayClear` restarts from the first Sim each step on a fresh scan and keeps only route verdicts (`OsSliceCore.Memo`, keyed by
  route and queue). A walk that does not finish changes nothing on the lot, so every push and exit rests on one step's reads.
  `OsHouseholdHolds` and the second unsliced recheck are gone.
- `OsVhEmptyPolice` removed: `git log -S` shows no commit ever called it; police cars hold while used (`OsCarUsed`).
- Open: no timers (Lenovo adds them); no game run. [inferred] A new route with as many legs to the same point, queue unchanged,
  reads as the old one. The first scan of a step and `RtScan` itself are not under the deadline.

## Review FAIL of f944eb723e, fixed 2027-01-01

Supersedes the "Time" and the [inferred] route bullets above.

- Starvation: `OsSliceCore.LotWalk` (replaces `Memo`). Every step walks every Sim of a fresh scan; a step stops for time only
  after it worked out at least one new route verdict, so the scan and the cheap checks cannot starve it. After `kTries` = 40
  unfinished steps the lot is given up for this round (nothing done to it). A step's first far lot is always walked.
- Stale facts: the finishing step reads membership, household, scope, lot, uses, asks and the household anchors anew. A kept
  verdict is reused only while its sign matches: Hh, unknown scope, vehicle, route handle and segments (a replan keeps the
  handle), the driver's for a rider, and the queue.
- Step cost: `RtScan` + linear cheap checks + an ask per holder + route verdicts up to 50 ms, at least one (one route walk may
  run its `kSliceUs` minimum past the deadline). `RtScan` is not sliced: per Sim it reads no route and walks no references,
  parent links are capped at 8 (`RtMoversOf`, `RtLinkUp`); its milliseconds in a big town are [inferred], not measured.
- [inferred] A kept "does not hold" stays right while a Sim only advances along the same segments; an interaction changing its
  target in place does not change the queue sign.
- Mutants: core lines in `CloudedOtherSimsSliceCore.cs` (read by `othersims-slice/run.ts --mutate`), not run.
- Open: no timers; no game run. (`RtGate` and the give-up rule: see the next section.)

Pre-mortem: many routes changing every step give a lot up each round (stays loaded, logged "given up"); a very big town makes
every step cost its scan.

## Review FAIL of da9c3b9d63, fixed 2027-01-01

Supersedes the "Starvation" and "Step cost" bullets above.

- Give-up: `kTries` = 40 now counts only unfinished steps that asked no Sim for the first time (stale re-asks because a
  sign changed). With stable signs a lot is never given up, whatever the Sim count or scan cost: final answer in round 1,
  in at most one step per Sim that needs a verdict (selftest: 120 Sims, `until` past in every step, 1 round, 120 steps;
  the old core took 3 rounds without an answer).
- Verdict time: a step asks until `sOsUntil`, but at least `LotWalk.kMinUs` = 10 ms from its first ask.
- Idle Sims (not routing, no vehicle) get no verdict and no sign: `RtRouteTo` and `RtCrosses` both return false for them
  before any queue, driver or reference-walk read [verified in code].
- Worst case per step: `RtScan` + linear cheap checks (no time limit, not measured) + an ask per holder + verdicts to
  `max(sOsUntil, first ask + 10 ms)` + one verdict that started just before (its reference walk has 1 ms minimum).
- `RtGate` false no longer drops the round: position and verdicts stay, so a job of ours cannot send it back to lot 0. It
  is still dropped outside live mode and in Edit Town. `OsReset` clears it on world quit and load.
- Queue sign: now holds each interaction's target too. That an interaction changes its target in place is [inferred];
  other contents the reference walk reads (depth 5) can still change under the same sign [inferred].
- `householdexempt` failed on da9c3b9d63 (three pinned lines named `st.Household`): `sites.json` updated to the locals,
  which count one step's walk over every Sim.
- Tests: othersims-slice (23 mutants killed), othersimsbehave, othersims (61 mutations), householdexempt (135/135),
  othersims-off/-core/-mover, householdtoo, visitorcount ok; ts3fixes built (Steam 1.67), not registered. Not run:
  selftest-all, gate, game, EA 1.69 compile. `othersimsbehave --mutate`: 7 group 3 survivors, the same on da9c3b9d63.
- Open: signs that change in every step can still give a lot up each round, also when the re-asks alone fill the time
  so Sims behind them are not reached.

## Group 3 mutant survivors (2027-01-01)

All 7 `othersimsbehave --mutate` survivors were "not proven: anchor found 0 times": mutant anchors in `run.ts` still quoted
the code before the slice and police-car changes. No missing test, no equivalent mutant, no game bug. Anchors now quote
the current lines, mutations as before (the `kCloudedOtherSims` test the two step anchors carried is now in `OsActOn`):
14/14, 11/11, 11/11, 19/19, 8/8, 20/20 killed.

Queue sign: the interaction target is hashed with `RuntimeHelpers.GetHashCode` (reference hash), so no game override runs
on a destroyed object. After it: othersims-slice (also `--mutate`, 23), othersims, othersimsbehave (also `--mutate`),
householdexempt ok; ts3fixes built (Steam 1.67), not registered.
