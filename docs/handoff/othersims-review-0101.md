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
- `queue.ts --dry-run`: run for all 147 non-archive queues changed against master a71324fbe3 (not-run list: none). Green: 0.
  - rc 1, parse (3): resort-guests-1231-ea, retry-refs-1231-steam167, visit-home-rerun1-1231-ea (`agentPackage` not a package path).
  - rc 2 (144): 119 print `preflight: FAIL`, 110 of them only `pin ... not reachable` (this worktree's game-copy lacks the builds). The others include missing harness saves (save guard), "ts3native.log require ... matches no format in the pinned build" (desim / far repro rules) and one old rewind-spike.exe. Not triaged one by one.
  - To do by the merger: repeat where the pinned builds exist. Logs: build/dry/, summary build/dry-summary.txt (not committed).
- Stray file from this session: C:/ts3wt/osp-fix-0101-mut.mjs (delete refused by the guard); safe to delete.
