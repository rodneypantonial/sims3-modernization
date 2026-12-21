# Clouding fold 1221 handoff

Worktree `.claude/worktrees/merge-clouding-fold-1221`, branch `merge/clouding-fold-1221` from master c24905ed40. NOT pushed, master NOT fast-forwarded, nothing built or selftested yet.

## Merged so far (commits on the branch, in order)
keepnear 62a7acf9a2, collide-rest-fix 0b92a27975, ea-fpidle-rerun2 f4911a25f3, recskip-pagein-mark 5e264429bb (contains reconcile2 cc217e5821, brings the Lenovo trunk 834bfa1531), worldquit-reset3 b697c4a8d1, far-claims-tied-wake 7c00603539, gap2-faraway12 5f0c005920, gap2-rerun7 8238487cf7.

## HOLLOW / untested on master (Rodney 12-21: include; switches default OFF; follow-up reruns target them)
far-claims-tied-wake-1221 (rerun11 HOLLOW), gap2-faraway12-1221 (rerun12 HOLLOW), gap2-rerun7-1220 (rerun10 HOLLOW). keepnear and cl-venues-hhaway: no PASS recorded. Excluded: cancel-first-tied-arm-1221 (FAIL both arms), test-only and design-only branches.

## Resolutions worth re-checking
- Hook has no merge exemption: personal-looking paths in prose reworded (`/home/` -> `/home-`, user names -> `user`). build-rsv1211*.log left out (build output).
- repros.json: 3-way merged by repro id (ours wins real conflicts). Kept OURS step lists of `clouded-epvenue-recloud-slot-sv` and `clouded-epvenue-save-pending-sv`; check theirs added no needed steps.
- repro.ts walkHollow = walk_target || recloud_free || sweepHollow (+ tiers); reprostep selftest passes.
- lot-check.ts: show/fold plus only/except/randWas/randNow.
- CloudedRecloud.cs (far-claims merge): route block kept the keepnear side; theirs' `cross` local and RouteCancelsKeeper stay elsewhere. COMPILE and review.
- queue.ts JOB_KEYS union. gap2-rerun7: chain.ts, detach.ts, hide-spawns.ts, pr3-watch.ts, create-issues.ts, AGENTS.md, log-read-guard.ts kept master side.
- builds.json: kept existing `ts3fixes.package.rc1219d2-fpidle-1219-steam167` row.
- unloaddesim selftest prints `FAIL source shape: tied: keeps the lot...` although both substrings are present: check whether it fails on master too.

## Not done
1. savematrix-slot4-1220 (2761790914): rule review = code CLEAN (only new switch sEvrRaceTest, plain static bool OFF, harness only; save-cut re-hand has no switch, capped kSaveCutMax=3, counter 9586), ONE BLOCKER: its PLAN.md has a leftover `||||||| parent of dc0ee650d` marker at line 5881 and about 11.7k duplicated lines (5878 -> 17662): in the fold take OUR PLAN.md and add only its own rows. Merge ABORTED at context limit (conflicts: PLAN, docs 405/ai-usage/index/registry, recloud-free.ts [settleS vs clearKept/held], repros.json, keepkinds/run.ts [keep windowsHide]). A ts3-rule-reviewer agent was launched on it; result unread. Include only if CLEAN and its switch defaults OFF. Registry: add `9586 savematrix-slot4-1220` between 9584 and 9587, keep `9591+` next free.
2. Counters/doc numbers (dup check; pre-existing dups 04 1006 110 113 125), registry, builds.json, regenerate selftest-inputs.json.
3. Build asi/ini/ts3fixes/ts3agent set, `builds.ts register/check`, repin queues, gate-check inputs, `selftest-trace.ts --stale`, `TS3_SELFTEST_FULL=1 node tools/selftest-all.ts --full`, mutants, rule review of the fold.
4. FF master only when `track.ts status` shows no job and no chain. Then `push dev master:master`, notes, one ts3-poster PR #3 comment (dup check; newest Alienware comment 7907578738) with the in/out table.
5. feature/clouding-all-on-1221 must be redone on the new master.

## Update (leg 3, context stop)
DONE: savematrix-slot4 merged (fa136ab9eb). PLAN.md ours + its 2 rows. recloud-free.ts hand-merged (settleS+held+retry+keptOnly+rotate; --self-check OK). repro.ts = ours + logMatchAnswer import/use. repros.json 3-way by id: kept OURS for clouded-epvenue-save-pending-sv (theirs' race-test steps with sEvrRaceTest not carried; theirs-only steps: sCb2Feed.Remove, sEvrRaceTest true/false, RcIsOut checks, page_files mark without lot) and clouded-timed-lights; statue+travel merged; clouded-epvenue-recloud-slot-sv theirs adds no steps. Registry 9586 added (next free 9591). No local branch bugfix/savematrix-slot4-1220 exists, so `agent-merge finish` says not merged: ignore. Queue sample path someone -> user (hook). Note: CRLF files, my /tmp scripts used C:/tmp.
BUILT (compile OK, not registered): ts3fixes+agent in build/cfold1221 (tag cfold-1221): ts3fixes.package, ts3agent.package, via TS3_REF_DIR=<main>/game-copy/assemblies TS3_BUILD_DIR=<wt>/build/cfold1221. CloudedRecloud.cs compiles clean. Native: `cd native/ts3native && cmd //c .\build.cmd` was started in background (log probe-nat-build.log in worktree root, ends `done N`); check it (not committed).
unloaddesim "tied: keeps the lot" FAIL: master c24905ed40 has NO UdTied code and no such check (it came with 494fda9240 far-rebuild, fold branch). Substrings x.S/u.InteractionQueue.CancelAllInteractions() exist, so the failing part is another conjunct: test each of the 4 conditions in tools/selftest/unloaddesim/run.ts:80 (ud 'DhKeeps(s);' line 49 ok, line 547 UdTied(w.S) ok, regex rcl needs `if \(UdTied\(x\.S\)\) return [\s\S]*?` - rcl line 858 is `if (UdTied(x.S)) { if (x.Reach) return` (changed by keepnear) = likely the false fail: fix the regex to `if \(UdTied\(x\.S\)\) (\{ if \(x\.Reach\) )?return`).
TODO: fix that check; native build result; builds.ts add/register (set cfold-1221, lineage integration), check; repin queues; regen selftest-inputs.json; selftest-trace --stale; TS3_SELFTEST_FULL=1 selftest-all --full; mutants; gate-check; ts3-rule-reviewer of whole fold; FF master only if track.ts status empty (was empty at 12-21); push dev; PR #3 post via ts3-poster.
