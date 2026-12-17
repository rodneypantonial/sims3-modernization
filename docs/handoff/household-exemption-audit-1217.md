# Handoff: household-exemption-audit-1217 (2026-12-17)

Branch `bugfix/household-exemption-audit-1217` (worktree `.claude/worktrees/household-exemption-audit-1217`). Brief: Rodney
2026-12-17 rule change (docs/1024 §1, ADR 0011). Stopped at the context cap; a fresh agent finishes.

## Done
- Step 0: obsolete memory file deleted, links repointed to `household-exemptions-narrowed`.
- Commit 1 (pushed): rule text in CLAUDE.md, AGENTS.md, ts3-rule-reviewer, ts3-lane-builder, HOW-WE-BUILD, ADR 0011
  (0006 superseded), docs/1024 §1, index, PLAN. Reserved: doc-1024, ledger docs/51 §854 (not written yet).
- Classification (read-only agents, raw TSVs in `docs/data/hh-audit-1217/`; columns file:line, class, mechanism,
  switch, reason, edit). Brief used: `brief.md` there. Done so far: REMOVE 197, KEEP-teleport 81, KEEP-fake 25,
  KEEP-save 47, NA 511, TEST 21 (rows, several lines per row possible). Rows marked `ask:` need a decision or stay KEEP.

## Not classified yet
- `group2a.txt`, `group2b.txt` (56 files, FridgeShare.cs..NpcPop.cs; partial rows in `class2done.tsv`).
- `group4d.txt` (13 files, UserDiag..WildLotSkip; an agent was running on it, output would be scratchpad `class4d.tsv`,
  likely lost: rerun).

## Design point found by every group [verified by 4 agents]
`UfWhyBody` (`mods/ts3fixes/src/UnseenFallback.cs:244`) returns kHousehold for every player Sim and feeds both
teleport paths (KEEP) and cut/deadline/skip paths (REMOVE). Add a `UfWhyCut` variant without the household line and
switch only REMOVE callers (UnseenFallback.cs:1087/1206 kdWhy, UnseenFallbackSites.cs:120 skip list, UnseenThrottle.cs:192,
AutLive.cs:542/554/1326/1394/1535, native via `userdiag.cpp:745` / `ts3native.cpp:6298`, `plandeadline.cpp:108`).
Native `unseen.cpp:844` (`AnxHousehold`) needs the same. `BirthRoute.cs:349` shares `SimUnseen` and must get its own
`!IsPlayerSim` (teleport) when UnseenThrottle.cs:75 drops the exemption.

## Next steps
1. Classify the three missing groups (same brief, ~110k cap per agent).
2. Builder agent(s): apply REMOVE edits (tests first: TEST rows, `tools/selftest/hhaudit`, `tools/selftest/unseenfb/UnseenFbTest.cs:402`,
   `StuckJobs83.cs:97/:210`), keep the shared predicates, version bumps + read-back regexes + regexCases, mutants on changed code.
   ~12 REMOVE rows need no code (their `*hh` switch already defaults ON) - list only.
3. docs/1024 §2 inventory table from the TSVs (file:line, class, reason), docs/51 §854, PLAN line.
4. Dalexlol (`dalexlol.tsv`): 35 FLIP-ON candidates, all static bar, never run. Flip only clear EA bug / crash fixes:
   strongest is `[EaCrashFixes] LotLevelPastEnd` (ts3native.ini:2900, eafix.cpp:532; forced repro + 0/3 vs 2/4 storm).
   Managed ones: Instantiator.cs default + tools/setup/build-fixes.ts tuning + `tools/harness/sets/proven-fixes.txt` exclusion.
   Attribution partly by switch name in commit messages: recheck.
5. selftest-all, native selftest, gate-check, push to dev. No merge.

## Live runs
None of mine besides possibly the g4d classifier (read-only, writes scratchpad only).
