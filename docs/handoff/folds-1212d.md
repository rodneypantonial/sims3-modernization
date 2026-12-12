# Handoff: feature/folds-1212d (2026-12-12)

Forgotten finished features on top of merge/integration-1212d @99814c158. Worktree `.claude/worktrees/folds-1212d`. NOTHING is compiled and no selftest has run (quiet machine). `game-copy` is not linked in the worktree yet.

## In (groups 1-4)
| Group | Source | State | Game check |
|---|---|---|---|
| 1 null lot = household | 3c6dbe31a | in | none for a null lot; keepkinds selftest (3 mutants) |
| 2 burnt tile | a44e868d0 | in, kBurntTileFloor True | `burnttile-blocker-hh` |
| 3 rhexitshareclear | 971adfe87, a6f7385f3 | in, True; owresethiddenhhx False | none for rhexitshareclear; `owreset-hidden-room-hh` for owreset |
| 4 stack guard | 38d8cefb7, 373004e8c, 1340f0c56 (part), d2dbdebca | in, ini StackGuardKB=128 | `stackguard-forced` |

- Group 2: `MopUnreachable.MuClosest` now calls `BtWithhold(Actor, LotManager.GetLot(lotId), l)`. The old `BtLearned` is gone, and it also left tiles out for household Sims.
- Group 3: the commit itself does not compile (`hh` unknown in HiddenSafeSpot run mode); the group 4 commit fixes it.
- Ledger sections 844 (was 952) and 845 (was 659) were reserved and written.
- kOwResetHidden was already True and covers household Sims; docs/552 §13 has the decision.

## Open
1. Check that the `RegisterStackGuardRepro()` line in SystemHandlers.cs sits inside the register method (placed by script).
2. Companions not folded: 5a15f44d3 (PatchHandlers names list and default chain for owresethiddenhhx / rhexitshareclear, and the fix-repro-check.ts reason line), and from 1340f0c56 the gameplay-preconditions.csv row and the docs/873 text. The lightIni change in queue.ts was skipped: the ini has 128.
3. `tools/harness/fixes-require.ts`: a reflect_call answer N/A is now HOLLOW without `naOk`. Check the live queues for steps where N/A is fine before the merge.
4. `householdexempt/sites.json`: no rows added for new HouseholdExempt / IsPlayerSim lines of groups 2 and 3. Run that selftest first.
5. Groups 5-10 not started: 7ddb05fa1 + d06a4bfe4 (ini DxDiagCache=1, EA 0), 0f656f794 + bf6111bc3 (no EA version string), cfcb60594 77d003f8e 8530dc41a 069af1afc, 8cd819292 + b3e31d83e (QtDiag 0, 1 in the France test variant), dev/feature/generic-catchup-1212 G1-G3 (d29c73536, 024ecfa41, 377595a52; off in -on, own variant), 77ab7490b + 5057a7b5b.
6. When a 0.36.348-int1212c job runs: link game-copy, compile native, ts3fixes and agent at low priority, then run burnttilefloor, routefailflagfix, keepkinds, householdexempt and the native selftest (TestInterpStackGuard).

## Traps
- Fixes.cs has mixed CRLF / LF in the repo. `sed -i` and a normal re-add rewrite all 4770 lines. Edit it as bytes; if it happens, `git reset HEAD~1 -- <file>` before `git add`.
- After each cherry-pick: run `node tools/static/check-live-map.ts`, and look for companion commits (compile fix, agent names, repro command) on the source branch.
- builds.json in 7ddb05fa1 is a whole-file rewrite: keep ours.

Helper scripts (session scratchpad, folder `folds`): addonly.cjs (3-way for added lines), addr.cjs (ts3addr rows by key with recount), repros3.cjs (repros.json by id), sites3.cjs, renum.cjs (ledger section), ci.cjs (commit with fix-ledger row), push.sh.

Running processes of this agent: none.

Assisted with AI
