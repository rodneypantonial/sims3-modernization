# Getting `idsrelease` out of the long re-cloud step (design, 2026-12-31)

Read only: nothing built, tested or run. Code read: `C:\ts3wt\clouding-join-1231` @ 9fb9bab60b, mods/ts3fixes/src.
R = CloudedRecloud.cs, I = CloudedIdentity.cs, U = CloudedIdentityUrn.cs, C = RecloudCore.cs. [V] = read in code or in a log, [I] = inferred.

## State of the build (branch feature/recloud-stampwalk-1231)
Base: feature/recloud-detach-1231 plus the one-batch hash c3cd46f98e. Both stamp switches stay off; nothing has run in game.

- **Step 1, done, always active.** `AcRunning` runs before the id release. No second `CiReattach` after `RkRegister`: both page-out drivers end in `finally { CiOutEnd(id); }`, which reattaches on that refusal, on begin fault -99 and on a throw. This corrects section 4 item 5. `tools/selftest/recloudstampwalk` runs seven refusals (gate, alarm, holder, keep ids, throw, begin -3, begin -99) and counts what is left released.
- **Step 2, done, only with a stamp switch.** The lookup map is filled in the slices. Objects and career locations met off the lot are asked again at the commit (every NPC key per object; a household key refuses). A re-walk that cannot finish is a doubt and runs the full walk.
- **Step 3, not built.** The self-check stays in the commit on decided commits 1, 9, 17. See below.
- **Step 4, done.** Laps `idswalk` and `idsstatic` before `idsrelease`; `detach` was there. The `recloud-stamp` line ends with `hash-ms= rewalk-ms= target-ms= targets= moved=`. Catch-up round (section 4 item 2) not built: it waits for the shadow run's `rewalk-ms`.

### Why the self-check was not moved
- `CiRelease` reads every career and urn again at the commit [V]. So a holder that the stamp misses is one that the catalogue does not know, or a household or unknown-scope one. `CiAttach` only knows `Career.mCareerLoc` [V], so nothing can put such a holder back.
- After the drop the holder points at a destroyed object. Putting it back needs a page-in of the lot and then a write into the field, list slot or dictionary slot that held it. During a save that would be a page-in in order to save, which the project rules out; writing null would lose a link that EA cannot find again [I].
- A sliced check that only logs would weaken the alarm: today a miss is found before the drop and the lot stays in.
- Possible way on: record holder object, field and object id per miss, page the lot in at once, then write the new object. A save that lands in between still needs an answer first.

### Shadow run must show
`cloudedrecloudstampshadow` on, several lots, one busy: `result=ok`, `missed=0` on every line, `hash-ms` + `rewalk-ms` + `target-ms` under about 40, no `result=doubt`, and the sizes of `changed=` and `targets=`.

### Pre-mortem
- The target list is large and `LotCurrent` is slow: `target-ms` shows it.
- A target whose holder let go of it still counts: it can only refuse more, and the retry walks afresh.
- The map and target list are kept in the slices only with a stamp switch on: watch `record-ms` and the walk's step times.

## Answer
- 97-99% of the lap is the second Sim walk. The release itself is 3-8 ms. [V]
- The replacement is already in the tree, switched off: the byte stamp (`cloudedrecloudstampdecide`). It hashes every node of the sliced walk again and walks only the changed ones.
- It needs four changes before it can decide (section 4), then a shadow run. Not proven in game: its only live run was bad (5 of its take-outs timed out).

## 1. What the lap covers
The lap runs from the end of `rhgate` (R:1989) to R:1999. It is `CiOutGate` (I:378) and nothing else of weight.

| Call | Work | Scales with |
|---|---|---|
| `CiLate` I:698, `new CiWalk(lot, true)` + `Step(long.MaxValue)` | reflection walk, depth 4, of every household, selected, unknown-scope and instantiated Sim (`Recheck` C:871) | those Sims and what hangs on them; not lot objects, not the whole heap |
| `CiStaticScan(lot, null)` I:411 | finishes a pending scan of an earlier drop, then pinned static fields | normally 0; a pending scan can be long |
| `CiRelease` I:349: `Refuse`, `CiCareersOf` | hit names; 4 jobs per Sim description | all Sims in town, cheap |
| `CiUrnsOf` U:230 | urns on the lot x Sims in world | urns; 0 in every measured commit |
| `CiUrnsRelease`, setting `mCareerLoc` to null | the only writes | released refs; 0 in every measured commit |

**The split already exists.** `CiCost("ciwalk")` prints each walk's time; the `steps=1` walk just before a commit line is the second walk. From the logs of the runs behind the seven laps, plus two laps of matrix-lot-compare-1230 [V]:

| Lot | Lap ms | Second walk ms | Rest ms | Nodes, 2nd / 1st walk |
|---|---|---|---|---|
| CBEAE20 | 502.6 | 494.6 | 8.0 | 36141 / 76717 |
| 11ED680 (160 objects) | 442.5 | 437.5 | 5.0 | 37825 / 78518 |
| 11ED680 | 400.1 | 396.2 | 3.9 | 39075 / 78743 |
| CBEAE40 (97 objects) | 324.0 | 318.9 | 5.1 | 37078 / 78469 |
| CBEAE40 | 314.0 | 310.9 | 3.1 | 40598 / 78552 |
| CBEAE40 | 339.5 | 335.0 | 4.5 | 37957 / 78647 |
| CBEAE40, compare run | 314.5 | 309.8 | 4.7 | 36821 / 78452 |
| CBEAE40, compare run | 339.8 | 337.1 | 2.7 | 39606 / 78547 |

- I did not find the log for the second CBEAE20 lap (342.3 ms).
- About 7.7-13.7 us per node, for about half the nodes of the first walk. Node count is the same on both lot sizes, so the lot does not drive it. 160 objects took longer per node than 97; cause unknown.
- None of these logs has a `recloud-stamp:` line, so the stamp was not part of these laps. That closes the open question in recloud-measure-1231.md.
- **Still unsplit:** the 3-8 ms rest. Marks if wanted: `idswalk` after `CiLate`, `idsstatic` after `CiStaticScan`, `idsrelease` for `CiRelease`. With the stamp also `hash`, `rewalk`, `targets`.

## 2. What repeats, and can it leave the step
- The second walk repeats part of the sliced walk (R:1928-1935, 137-249 steps). Reason: the sim runs between slices, so a Sim can gain a reference after its visit. The freeze holds the lot, not the Sims elsewhere.
- Already checked in the same step: lot census (`SameIds`), `RcStale`, set of Sim descriptions (`WalkStale`). None of them sees a field change inside a Sim.
- So walk in slices, and at the end prove that what was read is unchanged: hash all walked nodes again, compare, walk the changed ones. A new reference to a lot object must be written into some walked node, so that node's hash changes.
- **Broader than today in one way:** today's second walk skips offline NPC descriptions; the stamp checks every walked node.

What the check misses:
| Case | Status |
|---|---|
| Below depth 4, leaf-only fields, statics, native references | today's walk is equally blind [V] |
| Referenced object moves onto the lot, no Sim field changes | census catches lot objects. An object carried in an inventory may not be in the native census [I, not checked]. Change 3 closes this |
| `CareerLocation.Owner` moves onto the lot | same, change 3 |
| Household status of a description changed | caught, `StampSeedDoubt` (C:891) |
| Household path hidden behind an NPC path | handled by household roots first and `StampExpand` |
| Changed and changed back | harmless: the final state equals what was read |
| 64-bit hash collision | ignored |
| Unreadable or freed node | doubt, so the full walk runs |

Rejected: a write barrier (misses memcpy paths, page writer design section 3); a worker walk while the sim runs (scripts have no locks); only moving the second walk earlier (it would no longer prove anything).

## 3. What must stay in the last step
1. Hash compare, re-walk of changed nodes, target check: a proof counts only if no sim code runs between it and the release.
2. `CiStaticScan` for pinned fields: same reason.
3. `CiCareersOf` and `CiUrnsOf`: they re-read the holders and collect exactly the objects that are written.
4. The writes: a released reference on a lot that then stays in must not be visible to any sim step or save.

Items 2-4 are the 3-8 ms rest. The first pass of a pending static scan can move out: call `CiFlushScan`'s work in 5 ms slices before the walk; keep the call at I:413 as the backstop.

## 4. Recommended change
Base: join + the one-batch hash of `bugfix/recloud-measure-1231` (c3cd46f98e, not in the join) + `recloud-detach-1231`.

1. **Build the re-walk map during the slices** (I:554-560). `Again` now fills a dictionary with every walked entry (about 78k) inside the commit. Replace the list `all` by that dictionary, filled in `Node`. My guess is 20-50 ms saved [I]. When nothing changed, skip the re-walk object.
2. **One catch-up round in slices** after the first walk (R:1935, same `yield return false` loop): hash all, list the changed nodes, read them again in 5 ms slices, and store each new hash in the step that re-read the node. The commit then sees about one step of changes, not 140-250 steps.
   - A node not reached yet keeps its old hash, so it still counts as changed. Stopping early is safe.
   - Build this only if the shadow run shows a re-walk over about 20 ms.
3. **Target check.** During the walk keep each distinct game object or `CareerLocation` that was tested and was *not* on the lot, with its key and household flag. At the commit run the `CiStep` test again on that list. A hit joins `Hits`; a household or unknown-scope holder refuses. Print the count: unknown today.
4. **The self-check must not freeze the player.** With decide on, commits 1, 9, 17... still run the full walk (`sRcStampDecided++ % 8`, I:712), so the first re-cloud of each session keeps its 300-500 ms. Keep that in test builds; in release run the full walk only on doubt. This gives up an ongoing alarm, so it needs the shadow evidence below and Rodney's OK.
5. **Order.** Move `AcRunning` (R:2000) before `RcStage("ids-release")` (R:1990). It only refuses, and its comment "nothing is written or taken yet" is wrong after `CiOutGate`. Add `CiReattach(id)` to the `RkRegister` refusal (R:2025), which has none.

`CiRelease` is unchanged: same refusals, still all-or-nothing.

### Invariants
- A record's hash is taken in the step that read the node.
- No yield between the final hash and `OutBegin`.
- Doubt (unreadable node, new Sim to check, household change, hash call failed, exception) = today's full walk, never a pass.
- A hit from any round is kept. That can only refuse more.
- Household rule: holders that are household, selected or unknown scope still refuse. `CiPlayer` answers true on an exception; keep that.

### No dangling reference in a save
- A lot goes out only if every holder found is in the catalogue and every catalogue holder was re-read in the same step.
- A missed holder is the one way to get a dangling reference. Hence: the shadow run must show `missed=0`, and the after-drop static scan stays.
- Released references live in memory (`sCiOut`) under EA's own id field, so nothing new is written to a save.

### Undo and interrupts
| When | Action |
|---|---|
| Save, trip, lot entry or quit during walk or catch-up | drop the walk object. Nothing was changed, the lot stays in |
| Final check finds a holder or refuses | nothing released yet; refused, retry as today |
| Refusal after `CiRelease` (`RkRegister`, `OutBegin`, later failures) | `CiReattach(id)` in the same step. It returns void and can leave refs open (logged); see the page writer notes |
| Save, trip or entry after `CiRelease` | cannot land before the write: same step. Afterwards the detach branch's flush applies |

### Fit with the page writer
Walk and catch-up run beside its slices P1-P3. The final hash joins its final check (P6) as one batch with the record hashes. Order there: check, release, confirm, swap. The `PwPage` work does not need to wait for this change.

### Tests and mutants
Suites `recloud` and `cloudedidentity`. One test per row; the mutant must fail it.
| Test | Mutant |
|---|---|
| node changed between slices is walked again | `StampChanged` returns empty |
| node changed after its catch-up is found at the commit | new hash stored without re-reading the node |
| catch-up stopped halfway still reports the rest | all records refreshed at the start of the round |
| target moves onto the lot, no byte change: hit | target check skipped |
| same with a household holder: refused | household flag dropped from the target list |
| unreadable node: full walk | status ignored |
| map built in slices equals the map built at once | first entry kept instead of last |
| `AcRunning` refusal leaves nothing released | old order restored |
| `RkRegister` refusal re-attaches | `CiReattach` removed |

### Live order
1. Smoke with shadow on: a `recloud-stamp: ... result=ok` line must appear and no walk step may take seconds. The 12-30 run had steps of 4.3-5.2 s and 5 `frozen-timeout`; the source fix (GC header first) is in the join but has not run in game.
2. Shadow on several lots, a busy one included: `missed=0`, `stamp-ms` under 40, read `changed=`.
3. Decide against release arms. A miss turns the stamp off for the session (exists).

## 5. Expected time [I]
| Part | Now | After |
|---|---|---|
| Second walk | 310-495 ms [V] | 0 |
| Hash of about 78k nodes | - | 5-25 (offline 5-7 for 37-38k nodes; never measured in game) |
| Re-walk of changed nodes, at 8-14 us each | - | 1-15 (1000 changed = 8-14 ms) |
| Target check, Sim loop, arrays | - | 2-10 |
| Release | 3-8 [V] | 3-8 |
| **`idsrelease`** | **314-503 [V]** | **about 10-60** |

The step falls from 628-1176 ms to about 350-750 ms. EA's native write, seed and fingerprint remain. With doubt the step costs today's time plus the hash.
If the in-game hash is over about 60 ms, the design still wins but the page writer's 50 ms goal does not hold.

## Not checked
- How many nodes change per step, and how many targets there are. Both decide changes 2 and 3.
- Whether the native census lists carried objects.
- Hash cost of the record step inside each slice.
- Refusals after `CiOutGate` beyond the two above, and whether it can run twice: left to `pw-wp5-open-questions-1231.md`, which did not exist yet.

## State after merging feature/recloud-detach-1231 (2026-12-31 21:05 PHT)
- Merged head e42e022649. Suites run by hand on the merged tree, all rc 0: `cloudedalarmcarry`, `frozenpageout`, `recloudstampwalk`, `keepkinds`, `recloud` (full, with its mutations).
- Not run: selftest-all stamp, gate-check, any game run. The switches stay off.
- Next: the lane selftest and gate, then the shadow run (section "Shadow run must show").

## Merger stop (2026-12-31 about 23:05 PHT, context limit)
Done: merge of 9953e8b654 (5403dcd900), recloud suite rc 0 (262/262 mutants), household site 47b421c33e (householdexempt run rc 1: 135/135 mutants killed, but 5 unlisted or changed
scope sites in CloudedIdentity.cs, log C:\ts3wt\_selftest-logs\hh-stampwalk-1231.log; from the stamp changes, needs review), pushed to dev.
Builds NOT finished: `C:\ts3wt\_selftest-logs\stampwalk-build.sh` stopped at the Steam `build.cmd` on the selftest timing assert selftest.cpp:1924 (busy PC).
`native/ts3native/out-gap-steam/ts3native.asi` was built before the selftest. To go on: replace the `cmd //c ... build.cmd` line with nothing and run the script
(EA asi with /DTS3A_TABLE, inis, ts3fixes and ts3agent per edition into game-copy/*.recloud-gap-detach-1231-{ea169,steam167}). Rerun the native selftest once.
Left: `builds.ts add` rows (lineage, commit) in docs/data/builds.json; queue pins `<build>`, `gateBranch` and `pinReason` to feature/recloud-stampwalk-1231; dry run; test-audit.ts;
then gate via detach.ts (rules: memory lanes/main-session-rules.md; also needs PLAN.md, fix-ledger rows, design doc pre-mortem, gameplay-preconditions.csv row for recloud_gap).

## Second builder stop (2026-12-31, context cap)
- householdexempt rc 0 (135/135 mutants) at 8523607f70, pushed. Five rows: stamp changes only, no exemption changed. Log hh-stampwalk-1231b.log.
- The "timers run before AcCapture" fix of the tasklots lane (045e6b1619) is NOT needed here: this branch and feature/recloud-detach-1231 hold
  50ae1b616e (`RcSliceTimers` = AcCapture + FpoGlobalRehold in the commit step, before the gap). cloudedalarmcarry, frozenpageout and
  recloudstampwalk rc 0 and check that order. No source change under mods/ or native/, so the recloud suite was not rerun.
- Build: `stampwalk-build.sh` (unchanged, build.cmd line included) started on 8523607f70; log `C:\ts3wt\_selftest-logs\stampwalk-build-b.log`,
  asi/selftest log `recloud-gap-detach-1231-steam-asi.log` in the worktree root. Check its rc before anything else.
- selftest.cpp:1924 asserts that the cap fired at a deadline read: wall call index >= 4 and index % 4 is 0 or 1 (BudgetStep reads every
  4th cost call, deadline counted from job start). [inferred, not verified] a stall over 200 ms before the 4th call would fail it.
  If it fails again, print g_fbWallAt in a scratch copy; do not loosen the assert.
- Left: builds.json rows; in tools/harness/queues/recloud-gap-detach-1231-ea.json replace the four `<build>` pins per job, set
  `gateBranch` and both `pinReason` to feature/recloud-stampwalk-1231; dry run; test-audit.ts; PLAN.md, fix ledger, pre-mortem,
  gameplay-preconditions row for recloud_gap; gate.
- Build result: Steam asi built and native selftest ok (1924 passed this time). Script then stopped at the EA step:
  `cmd //c $N-ea.cmd` is "not recognized" (needs a path, e.g. `cmd //c ".\\$N-ea.cmd"`). EA asi, inis, ts3fixes, ts3agent not built.

## Third builder stop (2026-12-31, context cap): timer order
- Before the gap nothing ran or released a lot timer ahead of `AcCapture` (it sat in the commit step). But that order was still wrong: with
  `kCloudedAlarmCarryAll` (default true) `AcScan` removes Global timers at capture, and `RcGapCancel` drops the record, so a cancelled gap
  lost them on a lot that stays in [read in code, not run in game].
- Fixed with the tasklots order (045e6b1619, that part only): the gap only holds the Global timers (`FpoGlobalRehold`), `RcSliceDetach`
  releases, captures and holds again after the compare. Supersedes "NOT needed here" above and fix 1 in recloud-detach-1231.md.
- Tests follow the new order (`gap.ts`, `GapStub.cs`, `cloudedalarmcarry`, `frozenpageout`, `recloud`): the old commit-step capture now fails
  `cloudedalarmcarry`. rc 0: recloud, cloudedalarmcarry, frozenpageout; recloudstampwalk, keepkinds, householdexempt on the same source.
- Managed source changed: ts3fixes builds older than this commit are void. The Steam asi (no native change) stays.
- Build: `bash C:/ts3wt/_selftest-logs/stampwalk-build.sh` (now: EA asi, inis, ts3fixes, ts3agent; Steam asi line removed, EA step path fixed). Not started.
- Left after it: builds.json rows, queue pins + `gateBranch` + `pinReason`, dry run, test-audit.ts, PLAN.md, fix ledger, pre-mortem,
  gameplay-preconditions row for recloud_gap, gate via detach.ts.

## Paper stop (2026-12-31, context cap)
- Reruns: recloudstampwalk rc 0, keepkinds rc 0; householdexempt and the build were still running: `C:\ts3wt\_selftest-logs\sw-householdexempt.log`, `stampwalk-build.log` (the background shell prints both rc).
- Done: queue pins set to `recloud-gap-detach-1231-ea169` (files may not exist until the build ends), gateBranch, pinReason, agentPackage; job 2 now requires `global=[1-9]` and forbids `global=0` on the take-out after the cancel (a before/after count compare would need an agent change under mods/, not made). Fix ledger, PLAN row, pre-mortem and static review (docs/12391), gameplay-preconditions row.
- The build script does not copy the agent: `cp build/ea169/ts3agent.package game-copy/ts3agent.package.recloud-gap-detach-1231-ea169` (same for steam167; check the output name in `recloud-gap-detach-1231-*-agent.log`).
- Left: that copy, builds.json rows (`node tools/builds.ts add <file> --name <kind>.recloud-gap-detach-1231-ea169|steam167 --commit 21300558ad --lineage <l>`; Steam asi exists), `node tools/harness/queue.ts` dry run of the queue, `node tools/harness/test-audit.ts`, then `node tools/harness/detach.ts --out C:/ts3wt/_selftest-logs/sw-gate.log -- node C:/Users/RPantonial/IdeaProjects/sims-3-modernization/tools/harness/gate-check.ts --branch feature/recloud-stampwalk-1231 --json`.

## Mechanical steps done (2026-12-31)
- 8 rows `*.recloud-gap-detach-1231-{ea169,steam167}` in builds.json (commit 21300558ad; lineage recloud-gap-detach[-ea169]). Both agent packages copied.
- Worktree game-copy was a real directory: files moved to the main game-copy, directory renamed to `C:\ts3wt\_aside-game-copy-fold4-1231` (holds copies of the game assemblies; delete by hand), junction created.
- Queue dry run rc 0 after removing two regexCases in `recloud-gap-destroy-sv` that no step asserted. test-audit --at write rc 0.
- Gap-cancel check is job `recloud-gap-destroy-sv-ea-1231`: HOLLOW when the gap never opened; Global timers only checked as non-zero after the cancel, not compared with the count before (no command returns one lot's timer count; needs an agent change under mods/).

## Review findings on the gap detach (2027-01-01, context cap): judged, NOT fixed yet
Source: Duet's review, PR #3 comment 8259214361, of d6ced54257. No code was changed. The gate for d6ced54257 was stopped, because findings 1 and 2 need a
source change. The registered `recloud-gap-detach-1231-*` ts3fixes builds are out of date once that change lands.
All verdicts come from reading the code; nothing was built or run.

1. CONFIRMED, loses timers. `RcSliceStep` runs `RcSliceGapStep` (CloudedRecloud.cs:3459) before `FpoDropGate` (3462), and `RcSliceDetach` compares only ids
   and the kept layout. Sequence: commit of an NPC lot, the lot becomes the active household's home (or no active household) in the gap, the detach passes,
   `AcCapture` stops at `AcScopeOk` (CloudedAlarmCarry.cs:195) with captured=0, the destroys run, the timers go with the objects. A flush in the gap takes the same path.
   Which game action flips the scope in that one step was not looked up.
2. CONFIRMED, loses timers. The page is written before the gap and `AcCapture` runs after it. In between, `AlarmManager.Global` simulates. Not held there:
   Global timers added after the last `FpoGlobalHold` (1812, 1820), owner-less timers whose anchor is a paged object (CloudedFrozenPageOut.cs:606 skips them,
   `CloudedAlarmCarryCore.Mine` captures them), and every Global timer when the op was not stepped (state 0, so `FpoGlobalRehold` does nothing).
   Sequence: a one-time timer fires in the gap, its effect is not in the page, the timer is not in the capture. A repeating timer loses that tick.
   Lot timers: skipped while frozen, except on an exempt lot (`FpoSkip`), so fix 1 covers them unless the scope flips back within the gap.
3. PARTLY CONFIRMED, no timer lost. A throw in `RcGapCancel` after `CloudedIc.Done` (2166) reaches the catch at 3473 or 2422, and `RcDropThrew` books out a lot that is in.
   Possible sources there: `RcDropTokensIdle`, `CiUrnsGone`, `FpoRelease`; most of their bodies catch by themselves, no concrete throw was found.
   A throw before `Done` leaves the row, so booking it out is right and `sCiOut` still has the references; that they reach a save as null is not shown.
4. UNCLEAR. A partial `FpoGlobalShift` does leave timers a day off (catches at 659, 667 and 678; `FpoGlobalHold` has the same gap: a throw at 614 leaves pushed handles
   out of `sFpoHeld`). But EA 1.69 `UpdateAlarmTime` is TryGetValue, Clone, Clear, `PriorityQueue.Add` and a dictionary set: no throw seen on a normal
   path. `PriorityQueue.Add` and Steam 1.67 were not read.

Fix design (one shared path, `RcSliceDetach`, which the step and every flush use):
- Scope: in the `gap` branch, before the compare, `FarLotExempt(s.Lot) || !AcScopeOk(s.Lot)` gives diff "household" and `RcGapCancel`. Not the freeze cap: that one still drops.
- Timers: `AcStamp(lot, vector)` in CloudedAlarmCarry.cs = handle, due ticks and callback of each timer `AcCapture` would take, from the lot manager and Global. Share the
  "mine" test with `AcScan`, do not copy it. Take it at the commit after `FpoGlobalRehold` (into `sl.GapTimers`), take it again in the gap branch BEFORE
  `RcSliceTimers` releases the hold, and cancel on any difference. Carry off: an empty stamp. Stamp fails at the commit: no gap, detach in that step as at
  switch 0. Stamp fails at the detach: cancel. No second hold is needed, a fired timer cancels and the lot stays in with the effect applied.
- `RcGapCancel`: guard `CiUrnsBack` and `CiReattach` one by one (log, count as lost, so the answer is a FAIL), always reach `Done`, set `GapIn` right after it, `FpoRelease` in a finally.
  Both catches (3473, 2422) skip `RcDropThrew` when `s.GapIn`.
- Finding 4, if taken: keep the pushed ticks per handle and move each handle to a wanted offset (hold K, release 0, end dt, day handle 0), with a try per handle.
- `RcSliceDetach` callers: commit (2110, no gap), `RcSliceGapStep`, `RcSliceTick`. `RcSliceFlush` callers already handle a cancel (`GapIn`, returns false).

Tests: `gap.ts` + `GapStub.cs` (stub needs `FarLotExempt`, `AcScopeOk`, `AcStamp`; cases: scope flip in the step and in a flush, timer fired, stamp unreadable, throw after `Done`),
each with a mutant; `AcStamp` itself in `cloudedalarmcarry`. `recloud/run.ts:58-62`, `frozenpageout/run.ts:144-146` and `cloudedalarmcarry/run.ts:31-34` pin these lines by regex.
Left: the fix, those tests, suites recloud, cloudedalarmcarry, frozenpageout and householdexempt, compile EA 1.69 and Steam 1.67, docs/12391 pre-mortem, fix ledger,
PLAN.md, push, one PR #3 answer (first line "## From the Lenovo, for Duet (re 8259214361)"; not posted yet), then new build rows, queue pins and a new gate.

## Gap detach fixes (2027-01-01): e15588b39b, e7409324c3
- Finding 1 fixed: `RcSliceDetach` asks `FarLotExempt` / `AcScopeOk` again after the gap and cancels. `AcCapture` throws when it refuses (`AcRefusal`), so no
  destroy follows; the commit asks `AcRefusal` in the step of the write, before the ids are released. This last part also applies with `cloudedrecloudgapdetach` at 0:
  a lot whose capture would be refused now stays loaded there too, before it went out without its timers. A lot with no alarm manager counts as "no timers".
- Finding 2 fixed: `AcStamp` (every live timer of the paged set, lot manager and Global, any persistence) at the commit and again before the detach; `RecloudCore.TimerDiff`
  cancels on any difference. A cancel answers "recloud refused ... (retry)", the refusal path the triggers already limit (`StoneRecloudRetryUs`, 8 tries, for the stone step;
  the other triggers' limits were not read).
- Finding 3 fixed: `RcGapCancel` always ends the row and releases the hold; both catches book nothing out once `GapIn` is set. Such a throw answers FAIL.
- Finding 4 not taken.
- Not measured: the cost in play of the two stamps (each about one capture walk over the Global timers; `recloud-detach ... us=` shows the second), and how often a timer cancels a gap.
- Left: docs/12391 pre-mortem, fix ledger, PLAN.md, PR #3 answer, new build rows, queue pins, new gate. The registered `recloud-gap-detach-1231-*` builds are out of date.
- Suites after the fixes: cloudedalarmcarry PASS; recloud: gap part ok, 39/39 mutants, the whole suite hit the 600 s limit (no FAIL verdict, NOT rerun yet: rerun it alone with more time);
  frozenpageout and householdexempt after their pins were moved to the new lines: both PASS. EA 1.69 and Steam 1.67 compile.

## Save matrix stop (2027-01-01, context cap): nothing added yet
Done: read only. No file under tools/, mods/ or native/ changed; PR #3 comments after 8260523066 NOT read; builds, pins, dry run, audit, gate NOT done.
Plan for the job (worked out, not applied):
- Extend repros `recloud-gap-detach-sv` and `recloud-gap-destroy-sv`, before their final `set_speed pause`: `load_save` (`Recloud-GapDetach.sims3` /
  `Recloud-GapDestroy.sims3`, `reload: true`, until in_world + load_file + LiveModeState); `patches` cloudedrecloudauto=false, cloudedrecloudgapdetach=true and
  read back `unlisted.cloudedrecloudgapdetach`; speed normal; `recloud-in:`, `recloud:` on lot 0x7D6F001A00D62480; `game_state` until `log_match`
  `recloud-detach: lot=<L> gap=1 [\s\S]*clouded-alarmcarry: out lot=<L> [^\n]* global=[1-9]` (whole-run log; add its regexCases); `recloud-in:`.
  The destroy repro is the "waiting to retry" case (its save cancels the gap). Timers are checked as above 0, not compared with the count before.
- A first try is `C:\ts3wt\_selftest-logs\detach-0101-repros.py`: its JSON round-trip assert failed (repros.json layout differs from json.dumps), nothing written. Insert as text instead.
- Third job in queue recloud-gap-detach-1231-ea.json, save-matrix style (copy smoke-savematrix-recloud-stamp-ea-1230-r1 in recloud-commit-savematrix-rerun1-1230-ea.json):
  `saveMatrix: {fixes: "shipped"}`, `run.matrix: ["--recloud-first","--cases","reload","--script-on","cloudedrecloudgapdetach"]`, save Baseline-BP-Spring,
  this lane's ea169 pins; drop the rcm1230 version line; require `recloud-detach: lot=0x[0-9A-F]+ gap=1`. save-matrix reads the switch back itself.
- Then: `node tools/harness/repro.ts --self-check`, queue dry run, test-audit.ts; rebuild (registered `recloud-gap-detach-1231-*` builds are older than e7409324c3), new builds.json rows and pins; gate.

## Gate reds on ae64d3c3fb fixed (2027-01-01)
No mod source changed: all reds were tests or data tables behind the code.
- alarmcarryshell: a refused capture throws (e15588b39b). Asserts and 11 mutants follow it. 242/242 killed.
- cloudedmasterpush, resortstaff: wiring pins follow the move of the index and mark into RcSliceDetach.
- farevents: UdTied is multi-line now; the pin requires the claim as its first statement.
- recloudstampwalk: AcRefusal stub. cloudeds2, cloudedtimestatue: FevPageHold on the fill line (as 77b9bd2df5).
- swap-stack-audit.csv and gameplay-preconditions.csv: rows taken from 292cb3b27a. repros.json: 12 entries moved above the sweep-* block
  (join2 at 292cb3b27a still has 2 after it).
- saved-hook-names, visitorclear: SLOW. No full gate run; it runs on the join2 set.
- recloud suite rerun alone on 6edf8bbc97: rc 0, 262/262 mutants, 52/52 wiring (replaces the "NOT rerun yet" line).
