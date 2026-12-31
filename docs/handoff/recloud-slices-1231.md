# recloud-slices-1231 handoff (2026-12-31, stopped at the context cap)

Branch `feature/recloud-slices-1231`, base `feature/recloud-rest-1231` @ 3e036b00cc. Not pushed, not gated, NOT RUN in game.

## Done: statics scan in slices (fedb7a836a)

- `RecloudCore.FieldScan.Step(asms, keep, clock, deadline)`: stops after the unit that passes the deadline, resumes on the next
  call, publishes the list only when every assembly is scanned. A changed assembly count or a throw starts over. `Get` runs it to
  the end, so the commit and the other two scanners behave as before.
- `RcOutIter` runs it in 5 ms steps (`RecloudCore.kSliceBudgetUs`) before the page set. It reads no lot state.
- Switch `cloudedrecloudstaticsslice` (`Instantiator.kCloudedRecloudStaticsSlice`, on; 0 = one step).
- Longest single unit: one assembly's `GetTypes` [inferred, not measured].
- `tools/selftest/recloud/run.ts`: rc=0, 560 checks, mutants included (three new: changed set, half scan, throw).

## Not checked

- ts3fixes NOT compiled for EA 1.69 or Steam 1.67 since the change. Do this first (`tools/setup/build-fixes.ts`, 300 s timeout).
- Other suites that pin `RcOutIter` source were not run (recloudtrigger, frozenpageout, hbsail, cloudedspawngate). Run
  `node tools/selftest-all.ts` on the head.
- `cloudedrecloudstaticsslice` is not in the read-back name list of `mods/ts3agent/src/plugin/Handlers/PatchHandlers.cs` (line 153).
- No docs/index, PLAN or ledger rows.

## Not started: page set in slices

Port from `bugfix/recloud-pageset-slice-1227`. 5eb0d165c7 itself only moves test pins; the code is in 0b1cafdec4, 6d1070b71d and
2c52251e45. Product diff: `git diff 0b1cafdec4~1 0fcc62e313 -- mods/ts3fixes/src` (329 lines). Its handoff:
`git show 0fcc62e313:docs/handoff/recloud-pageset-slice-1227.md`.

- Take: `RcPage`, `RcPageNode`, iterator `RcPageSet`, `RcPageJudge` / `RcPageRules`, `RcPageRecheck`, `RcHolds`, and in
  `RecloudCore` `Linked`, `ClassifyLinked`, `RecheckWalk`, `PageDiff`, `PageLines`, with their tests and mutants.
- Leave: `RcPlantKeys` and the `ep` / `c[kEvrSlices]` commit marks (another lane's). Here the sliced path is `stepped`.
- The recheck goes in the final `stepped` step of `RcOutIter`, beside the `walkstale` check, before `FpoGlobalRelease`, with no
  yield up to the native write. A difference refuses the commit (retry).
- `ClassifyLinked` changes which ids `kinds` holds. Check its readers here: `RcSeed` (a missing id is read as household),
  `RcTaskWalk`, `SmmPageOut`.
- The recheck still reads the parent of every world object in one step. Its cost here is not measured; it may be the longest
  piece left and may pass 50 ms.
- Open from the old lane (docs/416 sec. 12 there): a busy lot may refuse every round; backoff unchecked.
- New switch next to the statics one, on; 0 = `RcPageSet` with an unlimited budget and no recheck.
