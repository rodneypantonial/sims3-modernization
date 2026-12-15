# Handoff clouding-1216 (Dalexlol branch refresh, 2026-12-16) - built, selftest-all running, NOT published

Branch `merge/clouding-1216` (worktree `.claude/worktrees/merge-clouding-1216`), from `integration/clouding-1215-steam` ef198c8075.
Decisions A-D and Rodney's 12-16 changes are logged in probe-out/queue/morning-decisions.md.

## Done (committed, local only past 0e1171870d: push to `dev` still to do)
- 4019f4046e #1091 far-occult, 7a6f53a74d #1092 load-now (no switch, always on).
- 26bac589dc far-Sim set ON in shipped defaults (11 tunings of tools/setup/far-on.json, `[Far] Surface=1`), faron selftest
  checks the shipped package; R6 twins classified per site (docs/271 §5): 19 EA-fix twins default ON, 9 realistic in
  `Fixes.sHhTooTwins` (HouseholdToo=1 only), 7 exempt. ts3native 0.36.366-cc1216.
- 70bab4e0fd `kFarSimOccultTypes` default 0x80000605 (Mummy, Vampire, Witch, PlantSim, aliens; Rodney "turn on is preferred").
- 3cc95ea807 comments: no private PR name in public files.
- Builds (worktree, not registered): native/ts3native/out-cc1216/ts3native.asi (native selftest ok), build/ts3fixes.package
  (refs game-copy/assemblies of the main checkout via TS3_REF_DIR).
- selftest-all --timing started on 3cc95ea807 (log: scratchpad of the 12-16 session, ssa.log); wait job `waitfor.ts --label ssa-1216`.
  If it died or the tree changed (this handoff file), rerun `node tools/selftest-all.ts --carry --timing --max-hours 3`.

## Next (in order)
1. Rewrite the 3 local commit messages without the `Claude-Session:` line (unpushed, so `git filter-branch -f --msg-filter
   "sed '/^Claude-Session:/d'" 0e1171870d..HEAD`; trees unchanged). User rule: last line exactly `Assisted with AI`.
2. Rule-review fixes (comment/doc only): Fixes.cs ShortcutOn case comments still say "off" for the 19 ON twins
   (e.g. lines ~2608, 2708, 2776, 2912); far.cpp header says Surface default 0; docs/index.md line of docs/2020 and docs/2020
   §3 text "default off" -> mask default; PLAN.md Next tasks: split autographfan / showstagerelease / sinkfree (EA-fix half ON),
   and a read-back queue for the 19 twins. Commit `📝 ...`, push to dev.
3. Preview commit on a branch `preview-src/clouding-1216` (merge branch + ts3native.ini `[Experimental] HouseholdToo=1`, the
   test branch only; master/public main keep 0). Then publish:
   `node tools/publish-public.ts sync --branch-only --branch preview/clouding-1216 --ref <that sha> --strip-extra tools/public-strip-preview.json --readme-notice <notice> --message-file <msg>`
   dry run first, read the strip count + guard scan, then `--yes` with `GH_TOKEN="$PERSONAL_GITHUB_TOKEN"`. Keep preview/clouding-1214.
4. Public main: do NOT push. pub main (3840738f7c, v0.3.5 #1130 + #1133) holds the v0.3.5/stack-map line incl. Dalexlol's merged
   PRs; the clouding line does not contain it (forked at 58bc891e3), so a tree sync would revert them = history diverged, the
   stop condition Rodney set. Report it; it waits for Redemptor's big merge (decision B).
5. Comment on public #1084 (only after the preview is pushed and green): branch + tip sha; ON: far-Sim set, #1091 (mask types),
   #1092, 19 EA-fix twins, HouseholdToo=1 on this branch for the realistic twins (exempt twins stay exempt); thanks; asks:
   bp-far-search-clouded first (queue far-search-1212.json job `bp-far-search-clouded`), then the clouded sweep on base + every
   EP world, repros (queue clouded-sweep-allworlds-1208x3.json has the job shape): clouded-sweep-sv, -tb, -bp, -ap, -ip, -ol
   (Into the Future, kept), -china, -france, -egypt (repro only, no job in that queue), -ss, -mf, -su. No Store worlds
   (rv/rvue, as, bb, dv, hs, ll, lp, mh, mv, rh, st). No SP ships a world.
6. Comment on dev PR #3 "For Redemptor:" as the brief says (R6 classification above; big-merge ask with the 3 design conflicts;
   aw28/29/32/33/34/keep-rotate/save-fix-texts lack gate records; R2/R3 unverified).
7. Worktree cleanup (junction-safe, `agent-merge.cjs finish`) after the push.
