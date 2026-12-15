# Handoff clouding-1216 (Dalexlol branch refresh, 2026-12-16) - WIP, NOT built, NOT gated, NOT published

Branch `merge/clouding-1216` (worktree `.claude/worktrees/merge-clouding-1216`), from `integration/clouding-1215-steam` ef198c8075.

## Done (committed)
- 4019f4046e: public PR #1091 (far-occult-1213) imported three-way; conflict resolutions in the commit body. Also removes conflict markers that ef198c8075 carried in docs/index.md (duet ensure-unbound / recloud-unresolved folds).
- 7a6f53a74d: public PR #1092 (clouded-born-ensure-dup) imported; docs/370 section renumbered 230 -> 236.
- WIP commit: `Fixes.SwDefault` turns 35 realistic household twins on when `[Experimental] HouseholdToo=1` (R6 gated instead of default ON). Twin list classified from R6 commit texts only, not verified per site in code. basementgreethh and reachprophh do not exist on this lineage.

## Not done
1. Far-Sim ON defaults (kFarFirst=true, [Far] Surface=1, dependents per docs/410 S6; Instantiator.cs + build-fixes.ts tuning XML + ts3native ini; release-defaults-check must agree; version read-backs).
2. Build ts3native + ts3fixes, selftest-all --timing, native selftest, gate-check --full-timing on the fold head, rule review.
3. Public sync of `preview/clouding-1214` (strip list + scan), comments on #1084 and dev PR #3.

## Blocked (needs a decision or a dedicated fold, Lenovo per usage rule)
- v0.3.5 / stack-map lineage (dev/feature/stack-map-next-1215, release/v035-final-7, redemptor/release-flow-1215, rcbase-regex*, stack-map-hooks-3, household-on-1215) forked from clouding at 58bc891e3: 40 conflicted files, ~95 hunks after agent-merge.cjs; design choices: gotoworkstale built twice (add/add in GoToWorkStaleTest.cs and run.ts), ts3fixes counter slot collisions 6029-6040 vs 6036-6039 and 9256-9299 vs 9283-9285, publish-public.ts / public-strip*.json diverged on both lines (8 hunks), repro.ts one 424/308/345-line hunk. Merge attempted and aborted.
- Duet / Redemptor clouding branches (aw28, aw29, aw32, aw33, aw34, keep-rotate, save-fix-texts): gate-check FAILs (aw33 tried: no mutation records, no PLAN / fix-ledger, no builds.json row). Need the lane gate here before folding.
- Dalexlol PRs to main (#1085, #1090, #1114-#1128, #1137, #1131-#1147) sit on the public main (v0.3.5) lineage: import with ts3-contributor-pr after the lineage fold.
- No `origin` remote exists (only `dev` and `pub`); "origin main" needs Rodney to say which (pub main is updated only by the release flow).
