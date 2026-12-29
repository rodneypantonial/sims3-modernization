# recloud-frozen-timeout-1229: ready for gate (handoff 2026-12-29)

- Duet full selftest on abf8c545aa: no failure from the branch (PR #3 comment 8178129729). No fix needed.
- Merged bugfix/cvl-census-1229 @d8f63093e5 (census queue rerun4, lot-census.ts, builds). One gate covers both; do not run the census from cvl-census-1229.
- ts3agent rebuilt for the `cloudedvisitorclear` switch name: `ts3agent.package.cvl-census-r4-1229` (80e09c8ff069, lineage clouded-lot-visitors), repinned with repin.ts.
- The worktree game-copy is now a junction to the main one (old contents in probe-out/game-copy-local).
- Gate: `node <main checkout>/tools/harness/gate-check.ts --branch bugfix/recloud-frozen-timeout-1229 --json`
- Not run: selftest-all, gate-check, native selftest (no native or mod source change since abf8c545aa), game.
- Background runs left alive: none.

## Save matrix (added 2026-12-29, option (a), no waiver)
- Queue `tools/harness/queues/clouding-savematrix-recloud-frozen-1229.json`: smoke (reload case, est 10 min), then all cases + `--travel` on Baseline-BP-Spring (est 45 min), same r4 pins as the census queue. NOT RUN.
- `test-audit.ts --at gate` on both queues: rc 0 (P flake line only). Dry run rc 0; the four pins match builds.json by hand.
- Harness: save-matrix.ts proofs up to b9c4107903 (without their mods change: the ts3agent here lists no lot residents, so that check is info only) and the extra reload sides in queue.ts. Self-checks ok; selftest-all not run on this head.
- `git diff abf8c545aa HEAD -- mods native` is empty.
- Earlier cvl-census gate rc=1 (cvl-census-1229/probe-out/gate.json): only git warnings and slow dry-run lines, no exception text. Likely killed from outside [inferred].
- Open: gate-check; game runs.

## Save matrix: de-sim check (2026-12-29)
- Full matrix job now requires at least 1 `ts3fixes: desimsave: held N made N refused 0 simless-by-us 0 kind=save ` with N >= 1 (a save that had de-simmed Sims to write). Seen on Baseline-BP-Spring with shipped defaults: bp-savematrix-fevon (far-events-core-live-1227) and bp-savematrix-held-job-port-1226-recloud-first, each `held 1 made 1`. Not added to the smoke (reload case only, no proof there).
- Second-pass requeue (`SaveAllCore.SecondRequeue`): report only. No line of its own; it shows as `cloudedborn: born-second-pass recloud lot=0x... answer ...walk stale|cancelled (save)|cancelled (frozen-timeout)` followed by the same lot again. No job forces a deferred lot in the second pass.
- NOT covered: the visitor clear (`kCloudedVisitorClear` false here, as shipped), incl. the household-less `NoHh` lines in DesimSave.cs. A matrix with the switch on is needed on bugfix/cvl-review-fixes-1229 or the fold. That branch (1e5828144a) has one: job `cvl-savematrix-on-bp-1228` in `clouded-visited-lots-1228b.json` (`--script-on cloudedvisitorclear --visitor-first`); it does not run this branch's frozen-timeout code.

## Forced frozen-timeout job (2026-12-29, test review fixes)
- Census queue clouded-census-rerun4-1229 (both jobs) and repro census-bp-smoke removed here; bugfix/cvl-census-1229 keeps the forced census lane. census-bp-mark stays (older census queues use it). If the merger takes cvl-census first, the queue file is a modify/delete conflict: keep the cvl side.
- Queue clouded-frozen-requeue-1229, repro clouded-frozen-requeue-bp, Baseline-BP-Spring, lot 0xF59000345CBEAE40 (went out in the held-job-port save matrix, 2026-12-27), est 15 min.
- Forcing: harness op recloud-tmo:<lot> puts the lot in the born second pass feed (not through a born load) and backdates that one freeze past kCapUs. Household, selected and unknown scope refused. Cleared by FpoReset.
- Requires, same lot: cancelled (frozen-timeout), recloud-tmo: requeued tries=1, recloud out. No cancel = HOLLOW-PRE.
- Save matrix queue: both jobs now forbid a refused desimsave/directsave and a refused save.
- Reviewer inference, not changed: each retry can redo route cancel and fade on the lot NPCs, up to 4 freezes of 30 s without a pause. The job logs route-cancels and faded per attempt (recloud-tmo: npc). The forced timeout hits at the first freeze step, so that attempt is expected to read 0: the repeat is NOT proven.
- Unproven: save during the freeze (no job), the born-load keep set across the retry, a real 30 s slow walk. NOT RUN.
- Start: node tools/harness/chain.ts start frozen-requeue-1229 --stop-on-fail C:/ts3wt/recloud-frozen-timeout:tools/harness/queues/clouded-frozen-requeue-1229.json C:/ts3wt/recloud-frozen-timeout:tools/harness/queues/clouding-savematrix-recloud-frozen-1229.json

## Built (2026-12-29)
- ts3fixes.package.recloud-frozen-timeout-1229 (same file as frozen-requeue-1229, renamed for the gate, 717749fc15cc, lineage clouded-lot-visitors) compiled clean from f17364f7de and registered; both queues pin it. ts3agent/asi/ini stay cvl-census-r4.
- Read check: op recloud-tmo is off until sent, FpoReset clears it, it only backdates sFpoUs so FpoFCancelWhy, FpoCancel and SecondRequeue run unchanged.
- Lot evidence: held-job-port save matrix (chain-held-job-port-savematrix-1226.log, 03:08) recloud-first out lot=0xF59000345CBEAE40 objects=97 on Baseline-BP-Spring. Step 1 of the repro proves it again, else HOLLOW.
- Queue dry runs rc 0; test-audit --at gate on both together rc 0 (repro wait got sameMaxS 240).
- selftest-all incremental: first run failed 3 checks (source pins, sweep block, unclassified check), fixed; rerun green.
- Open: gate-check, game runs, second review. Unproven: save during the freeze, keep set across the retry, real 30 s walk, route cancel/fade repeat per retry.
- Untracked .merge_file_* in the worktree root: leave.
- Review finding 1: the FpoTmoOp FarLotExempt guard is right (test op refuses exempt lots); site listed in householdexempt/sites.json.
- Review finding 2: repro clouded-frozen-requeue-bp polls for the retry success (until, 300 s) instead of a fixed 120 s wait.
