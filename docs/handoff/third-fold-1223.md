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

## Leg 2 (2026-12-23), stopped at the token limit
Done: recloud-free self-check OK (the two red asserts expected the pre-merge order; the code was right); 8 queues' noMatch lines restored to `<user>/Documents` (queue.ts refused them); 9590 rows deduped. Merged and pushed: 2 fte-routewait, 3 far-take child/beeper, 4 farcost-names (commit "Third fold 4").
Judgement: route wait keeps RtCrossesOp; repros.json keeps the fold's newer festival/statue steps; docs/405 census section is now sec. 34.
Left, same rules: 5 savematrix-slot4-r12 @ 8d6ff5f946, log guard @ 35c68cc28b, paint harness fix @ 69be029a46; then dalexlol-proven (own agent).
Open: `registry.ts check` fails: 9618 (recloud-scripttask, not merged) overlaps far take 9617-9656; the scripttask lane needs new slots (decision: move its reservation). docs/51 duplicate numbers predate this leg. Lane worktrees not removed (`agent-merge.cjs finish` not run).

## Leg 3
registry: recloud-scripttask moved off far take's range. Branch bugfix/recloud-scripttask-refuse-1222 (lane worktree recloud-scripttask-1222, unmerged, not edited) still uses the old numbers in mods/ts3fixes/src/CloudedRecloud.cs:89-90, its handoff and queues; renumber before its merge: 9618 to 9657 (kRcTask), 9619 to 9658 (kRcTaskWalks), 9620 to 9659 (kRcTaskUsMax), 9621 to 9660 (kRcTaskUs). Its registry rows then resolve to ours.
Also inside far take's range and moved the same way (both branches unmerged, not edited, renumber before their merge): bugfix/lostsim-recreate-1222 9622-9629 to 9680-9687 (DesimSave.cs kDsRe = 9622, to 9680); bugfix/save-trip-hold-1222 9630-9632 to 9688-9690, 9633-9635 to 9691-9693, 9636-9638 to 9694-9696 (CloudedBornUrn.cs 9636/9637 literals and the branch's other constants in that range).
Merged in leg 3: 5 savematrix-slot4-r12 (d627e006a4; its docs/405 section is now sec. 35; queue match lines someone to user), 6 log guard (e9cd6245c0), 7 edittown-save-prompt / paint harness (d324af41ae).
Four far-take-teen-elder queues (someone to user): only the two `match` lines changed, rule and `noMatch` unchanged, no regexCases error in `queue.ts --dry-run`. The dry-runs still FAIL preflight because the pinned packages are not reachable from this worktree (game-copy); rerun3 has 6 fails against 4, the extra two not looked at.
Left: bugfix/dalexlol-proven-1222 @ 00ba27ac4b only (fresh agent). `git merge-tree` against d324af41ae shows 10 conflicted files: docs/1024, docs/51, docs/ai-usage.md, docs/data/registry-reservations.json, docs/index.md, docs/registry.md, ts3agent PatchHandlers.cs, ts3native.cpp, tools/harness/repros.json (keyed merge driver refuses: "ours" not in writer's format, 397574 lines vs 398599 expected; reformat before merging or check the text merge by key), hookbodies/allow.txt. Also review switch defaults that merge without conflict (KEEP OR RETURN in repo-root STATUS.md).
