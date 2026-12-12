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
- selftest-all on the final tree NOT done: a game job (france-identity-keep-roundtrip-ea) started, so the run was stopped
  (no heavy compiling during a job). Last full run (tree before the ReachAssist gate / swap-stack-audit fix): 550 PASS,
  3 FAIL, 6 SKIP. Fixed since: swap-stack-audit (gate passes alone), reachassist 117/117 after the gate. Still failing, code
  and imports unchanged from master: tools/selftest-lock.ts ("foreign checkout" case) and tools/harness/idle-watchdog.ts
  ("next day" resume case): environment / date, not the merge; check on master. Rerun when no job runs:
  `TS3_REF_DIR=<repo>/game-copy/assemblies-ea169 node tools/selftest-all.ts`.
- The worktree has a game-copy junction (made by the selftests): remove only with `node tools/worktree-clean.ts <path> --yes`.
- Steam 1.67 build of the set (Alienware) and release queues: version read-back `^ts3native 0\.36\.350-v035rc1 ` and its
  regexCases; old v0.3.4 queues still pin 0.36.338-rc1211b (expected).
- README "Latest release" line not touched (release wrap-up step).
- Rodney's calls: the nine `kWish*Hh` ON (lane B: in-game off BROKEN / on FIXED), weakest lane A ONs (tendskip,
  windowreachmemo, turnrealwalk, petidle*, hudselectkeep), readyowndone ON with a native part not run in game.

## Commands
`git -C .claude/worktrees/release-v035 log --oneline 58bc891e3..HEAD`; push with the PERSONAL_GITHUB_TOKEN credential helper.
