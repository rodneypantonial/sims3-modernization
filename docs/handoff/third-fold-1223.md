# Third clouding fold handoff (merge/third-fold-1223)

Rodney 2026-12-23: 'We fold everything for it before releasing' (0.4.0-experimental, clouding and far-sim). No cuts: far-take with child and beeper goes in.

Base merge/second-fold-1223 @ 466ddb78bd (another agent lands it; do not touch it). Worktree .claude/worktrees/merge-third-fold-1223.

## Done
1. bugfix/claims-tied-fix-1223, head e1cac88129 (b6ce69256 + gate doc, save matrix queue, csc-shim retry). Merged with `-X renormalize` (without it, false whole-file conflicts). Its game rerun at Lenovo is still owed. Far-take must not ship without it.

Judgement in conflicts:
- RcRouteClear: kept the second fold's rules (RtFeedScan, keepnear tied/situation lines), as docs/handoff/clouding-fold-1221.md already decided. RtCrossesOp kept beside RtFeedScan, used only by the route wait.
- FarSimT4 wake loop: claims-tied body inside the fold's per-id try/catch.
- recloud-free.ts: community-lot NPC cancel first, then the single-lot "ask again".
- registry.md: agent-merge printed COLLISION 9590 (two rows for the same reservation); recheck with registry.ts and drop one.
- docs/416: the branch's 8b is kept as 8b-alt.

## Still to merge, in order (`git merge --no-ff -X renormalize`, one commit each)
2. dev/bugfix/fte-routewait-1222 @ f1dfced203
3. dev/feature/far-take-child-beeper-build-1222 @ a9de7c9329 (contains teen/elder c736968bc; PR #3 7971871373: check tools/harness/repros.json by hand)
4. Save fix fhalarm 153a6b8f7: already in the base, nothing to do.
5. dev/bugfix/farcost-names-1223 @ e90c63b73d; dev/bugfix/savematrix-slot4-r12-1222 @ 8d6ff5f946; bugfix/log-guard-false-refusals-1223 @ 35c68cc28b; bugfix/edittown-save-prompt-1222 @ 69be029a46
6. bugfix/dalexlol-proven-1222 @ 00ba27ac4b (contains merge/v036-into-fold-1222 f0175da676; 453 commits, 463 files: give it a fresh agent). KEEP OR RETURN in STATUS.md: unproven Dalexlol and save-data switches OFF, kBasementGreetHh OFF.
7. duet/second-fold-mutants-1223: not on dev, skipped.
Not to merge: lostsim-recreate-1222, lostsim-petregex-1223, repairlostsim-on-1223, save-trip-hold-1222, project-logo-1223, clear-npc-gametest-1222.

## Checks owed (second fold's full selftest ran meanwhile)
No compile, selftest-all, gate-check, mutants, game run. Only brace counts and `node --check`.
`node tools/harness/recloud-free.ts --self-check` FAILS on the merged asserts (test lines at about 274): fix first.
Then recloud, recloudtrigger, householdexempt selftests, ts3fixes build.

## Also open
List of clouding/far-sim switches still OFF at the final head (for the all-ON build): not started.
