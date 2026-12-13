# v0.3.5 contributor release assembly (branch `release/v035`, base dev master 58bc891e3)

Written 2026-12-12 on the EA laptop. Offline only: no game run. No tag, no GitHub release, nothing public.

## Done
- `import/v035-a` (1ec5f5239) merged clean (c897081e2); `import/v035-b` (2b16c193e) merged (8f5b2a6df), conflicts resolved by hand,
  both sides kept: Fixes.cs Apply list + counter comments, `kCounterSlots` 9530; CheckLiveMap cases; ForcedReproHandlers
  (social_jig + put_in_front comment); repros.json (lane B's 19 entries added before the sweep-* block, semantic merge);
  PLAN.md, PatchHandlers names (union, 1364), registry rows (agent-merge). Registry: dropped the 1988-1991 / 1994-1999
  reservation rows #1040 copied from the public registry (they collide with UnseenOutfitDefer 1981-1999; no code uses them).
- Decision 1 (5c4645d2e): #1003 FireReach.cs / FireClip.cs reverted to 58bc891e3 (diff empty): fireclip = v0.3.4 path.
  docs/629 restored (the import had dropped master's EA RC paragraph) + cut note; repro `reachprop-fire` removed;
  `reachplay-siblings` expectations updated; #1003 results file updated.
- Same rule for reachuse2 (58bc7107b, rule review finding): ReachAssist `RaDoors` gates the door openings and ring places
  of the near step to reachdoor scope for reachuse2's tasks (fire/food/kitchen/carry); new ring tasks always get them.
- Decision 2 (e2c9fcf88): #1021 own commits (6ac9ba8ac..pr/1021) applied; windowreachmemo moved onto the shared memo,
  WindowReachMemoCore.cs + its selftest removed, repros reachmemo-fire / reachmemo-fire-npc added; reachmemofire(hh) OFF.
  Results: docs/data/results/2026-12-12-import-v035-1021.md.
- Decision 3 (8d2206d3f): CHANGELOG v0.3.5 + PLAYERS lines from both lanes. Version `0.36.350-v035rc1` (highest seen on dev
  refs: 0.36.348-int1212cea1).
- proven-fixes: reachdoor, wishdateroothh, wishpetgatehh in the excluded block (self-check failed after lane B's flip).
- swap-stack-audit.csv: lane A's table + lane B's 24 new rows + 4 row updates (lane B's copy had 122 duplicate rows and the
  stale W86TimerHook.RemoveHook row).
- EA asi (ea-build.bat) + native selftest ok; ts3fixes + ts3agent built against game-copy/assemblies-ea169; EA set
  `earc-v035-1212` in game-copy/earc-v035-1212/ and builds.json (4 rows, `builds.ts check` OK each).
- Mutants: no `// mutant:` marker line changed in the merge (only lane docs), so none run.

## Left / next
- selftest-all on the final tree NOT done: run it when no game job runs:
  `TS3_REF_DIR=<repo>/game-copy/assemblies-ea169 node tools/selftest-all.ts` (expected 3 SKIP without the call-graph index).
  Run of 2026-12-13 at df9b4e0d1: 553 PASS, 4 FAIL, 2 SKIP. The four, fixed in a79e5cfbb, each passes alone since:
  - selftest-lock: test fixture only. TEMP is an 8.3 path here, git answers with the long one.
  - offload-override-scan: needs the call-graph index, which is not on the EA laptop; SKIP like its two neighbours now. With an
    index built in a temp folder (1.67 and EA 1.69 assemblies) it passes, and offload3-closure and uselist-writers pass (1.67).
  - track: the test wanted TS3W.exe, TS3_EXE is Sims3Launcher.exe here.
  - idle-watchdog: two causes. The resume scenario mixed the real clock with a fixed one (fails from 2026-12-12 12:04Z on). Behind
    it the fixtures used TS3W.exe; the deadlock sweep did too, a real harness fault on the EA app (a chain that runs the game
    without queue.ts could count as a waiter). Both use GAME_EXE now. No player file is touched.
- Release gate (`gate-check.ts --branch release/v035 --base dev/master --no-stamp`, 2026-12-13 at 87fe3f41f): FAIL. Open rows:
  - selftest: no full stamp for the final tree (above).
  - mutation: no record on the EA laptop for 15 *Core.cs files of the import, and for fix-repro-check.ts, pet-idle-clips.ts,
    build-fixes.ts, swap-stack-audit.ts. None has `// mutant:` markers. Find the records on the other machine or add markers.
  - queues: 8 older queues (seven rc-v034-*, wishcontent-1207) name test packages that are not on the EA laptop.
  - mutant-left: an open journal in worktree desim-dead-refs-fix-1213 (another lane).
- No release queue pins 0.36.350-v035rc1 yet.
- The worktree has a game-copy junction (made by the selftests): remove only with `node tools/worktree-clean.ts <path> --yes`.
- Steam 1.67 build of the set (Alienware) and release queues: version read-back `^ts3native 0\.36\.350-v035rc1 ` and its
  regexCases; old v0.3.4 queues still pin 0.36.338-rc1211b (expected).
- README "Latest release" line not touched (release wrap-up step).
- Rodney's calls: the nine `kWish*Hh` ON (lane B: in-game off BROKEN / on FIXED), weakest lane A ONs (tendskip,
  windowreachmemo, turnrealwalk, petidle*, hudselectkeep), readyowndone ON with a native part not run in game.

## Commands
`git -C .claude/worktrees/release-v035 log --oneline 58bc891e3..HEAD`; push with the PERSONAL_GITHUB_TOKEN credential helper.
