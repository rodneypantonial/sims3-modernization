# Handoff: feature/folds-1212d (2026-12-12)

Forgotten finished features on top of merge/integration-1212d @99814c158. Worktree `.claude/worktrees/folds-1212d`. NOTHING is compiled and no selftest has run (quiet machine: no 0.36.348-int1212c game job was running). `game-copy` is not linked in the worktree yet. Not registered, not gated, not merged into 1212d.

## In (groups 1-9)
| Group | Source | State | Game check |
|---|---|---|---|
| 1 null lot = household | 3c6dbe31a | in | none for a null lot; keepkinds selftest (3 mutants) |
| 2 burnt tile | a44e868d0 | in, kBurntTileFloor True | `burnttile-blocker-hh` |
| 3 rhexitshareclear | 971adfe87, a6f7385f3, 5a15f44d3 | in, True; owresethiddenhhx False | none for rhexitshareclear (world switch; exempt row in fix-repro-check.ts); `owreset-hidden-room-hh` for owreset |
| 4 stack guard | 38d8cefb7, 373004e8c, 1340f0c56 (part), d2dbdebca | in, ini StackGuardKB=128 | `stackguard-forced` |
| 5 DxDiagCache | 7ddb05fa1, d06a4bfe4 | in, ini + code default 1; EA table row stays 0 (SKIP line) | queue dxdiag-cache-1204u, 3/3 PASS on m1204u, not rerun here |
| 6 EA rows | 0f656f794, bf6111bc3 | in, 78 rows, 82 zero rows left; no EA version string | EA smoke on an EA build of this set: missing |
| 7 Egypt test tools | cfcb60594, 77d003f8e, 8530dc41a, 069af1afc | in, without the EA queues and builds.json rows | `clouded-reslot-temple`, not run on this set |
| 8 detectors | 8cd819292, b3e31d83e | in, QtDiag=0, quit-esp line on | missing: a France job with ini `Clouded.QtDiag` 1; any world quit shows the quit line |
| 9 generic catch-up G1-G3 | d29c73536, 024ecfa41, 377595a52 | in, three switches False | `clouded-generic-g13-1212` is on dev/feature/generic-catchup-1212 and pins 1212b: repin, not folded |

- The subject of 279220484 says "both off". That is wrong: rhexitshareclear is ON (kRhExitShareClear True), only owresethiddenhhx is off. History is not rewritten; the fix-ledger row says it too.
- Line endings: Fixes.cs differs from merge/integration-1212d in 4 lines only. docs/873 had flipped to CRLF and is LF again (82 added lines).
- Ledger sections 844 (was 952), 845 (was 659) and 846 (was 842, generic catch-up) were reserved and written. Counters 9248-9250 are the source's reservation, no collision.
- Group 9 variant: `node tools/setup/build-fixes.ts --on <the -on list>,kCloudedGenericProducers,kCloudedGenericDecay,kCloudedGenericProcesses --name <name>`. The plain and the `-on` package keep them False.
- RegisterStackGuardRepro() sits inside RegisterAll() in SystemHandlers.cs (checked).

## Out
- Group 10 unpausewatch (77ab7490b, 5057a7b5b): over 45 minutes. docs/369 is taken by ea169-feature-parity-gap, counters 1952-1961 belong to clouded-born-mark-1204 here (the code uses 1952-1973), so both need renumbering in code, agent, docs and repros. 5057a7b5b also rewrites some Fixes.cs comment bytes: take only its added lines. The player-facing defaults are only proposed.

## householdexempt rows
Groups 2 and 3 need none: sweep.ts reads only Clouded*, FarSim*, UnloadDesim* and *Trip* files. `run.ts --list` (no compile) shows 7 UNLISTED sites that come from the base, not from these folds: CloudedBorn.cs:1443, CloudedFrozenPageOut.cs:788 and 789, CloudedRabbitHoleLive.cs:519, CloudedRecloudTrigger.cs:174, 262 and 340. sites.json also names CloudedStoneRecloud.cs, which is not in the base. The selftest is red until merge/integration-1212d fixes both.

## reflect_call N/A is HOLLOW
A reflect_call step without `mustMatch` and without `naOk` now fails HOLLOW when its answer starts with N/A. Found by a script over repros.json and the C# sources (method body plus helpers one call deep; deeper helpers are not seen): 22 check methods can answer N/A, 40 repros use them without a `mustMatch`. An N/A there was a silent PASS before. None of them is in the 19 queue files (69 jobs) that name 1212c or 1212d in the main checkout and all worktrees, so no `naOk` was added. Repros whose result can change:

- `Fixes.ApartmentLeaveCheck`: apartment-leave-farewell, apartment-leave-party, apartment-leave-household
- `Fixes.BalloonDepthCheck`: balloondepth-depth-limit
- `Fixes.BarCloseOrphanCheck`: barcloseorphan-check
- `Fixes.BookHandCheck`: book-hand-check, book-hand-check-off, book-hand-fix-check-off, book-hand-fix-check
- `Fixes.CookClickCheck`: cook-click-listener-leak
- `Fixes.DragonCurseRunCheck`: dragoncurserun-check
- `Fixes.FarCareerCheck`: farcareer-bp, farrhl1-sv, farrhl1-holiday-sv
- `Fixes.FarSimT4Check`: farsim-fs16-placeholder, farsim-fs16-level, farsim-fs16-save, farsim-fs16-household
- `Fixes.FollowVehCheck`: follower-vehicle-deleted
- `Fixes.FrontDoorNullCheck`: frontdoornull-check
- `Fixes.HiddenRoomCheck`: hidden-room-trap, hidden-room-spawn, stairflow-ladderfp, standwait-landing-crowd, ladderfoot-force, ladderfoot-force-down, bar-hidden-room-trap
- `Fixes.HiddenSafeSpotCheck`: bar-hidden-room-trap, owreset-hidden-room
- `Fixes.HsGradKeepCheck`: hs-grad-keep-check
- `Fixes.LineSwitchCheck`: lineswitch-force, lineswitch-force-defaults, lineswitch-search-race
- `Fixes.MegaphoneRunCheck`: megaphonerun-check
- `Fixes.PartyFixCheck`: party-outcome-motive
- `Fixes.ShuffleboardCheck`: shuffleboard-broadcast-leak
- `Fixes.SimbotWorldCheck`: simbot-world
- `Fixes.SplashRoofCheck`: splash-roof-puddle
- `Fixes.UnseenTpCheck`: unseen-tp-goal-closed
- `Fixes.VenueIntensityCheck`: venueintensity-check
- `Fixes.VirtualHomeWalkCheck`: vhomewalk-check

## Open
1. When a 0.36.348-int1212c job runs: link game-copy with the repo's tool, compile native, ts3fixes and agent at low priority, then run burnttilefloor, routefailflagfix, keepkinds, householdexempt, cloudedcensus, fixes-require / queue.ts self-checks, ea-ini.ts self-check, release dogfood self-check, check-live-map (927 hooks, ok) and the native selftest (TestInterpStackGuard, TestDxDiagCache).
2. Repin and run the game checks marked missing or not run above.
3. Group 10 as its own lane.

## Traps
- Fixes.cs has mixed CRLF / LF in the repo. `sed -i` and a normal re-add rewrite all 4770 lines. Edit it as bytes.
- After each cherry-pick: run `node tools/static/check-live-map.ts`, and look for companion commits (compile fix, agent names, repro command) on the source branch.

Running processes of this agent: none.

Assisted with AI
