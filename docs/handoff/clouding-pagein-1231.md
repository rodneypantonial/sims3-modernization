# Handoff: clouding page-in speedups (feature/clouding-pagein-1231)

Base: merge/clouding-join-1231 @ 9fb9bab60b. Worktree C:\ts3wt\clouding-fold3c-1231 (reused; its old branch is contained in the base).

## Built
1. `kCloudedReplayShare`, default off, tuning row in `tools/setup/build-fixes.ts` (CloudedReplayShareCore.cs, CloudedReplayShare.cs).
   The 17 `Queries.GetObjects<T>` sites of CloudedReplay.cs go through `CrsObjects<T>`. While a `CbRunChecks` pass runs, a type's
   result is shared until ts3native's create ring (`[Clouded] LotJournal=1`, docs/389 N2) shows a create of that type. Destroyed
   objects are left out. At each replay start the lot's objects and the ring are checked for one whose script object came after the
   read. No ring, an overwritten record or no open pass: a query every time.
   - Limit 1 [verified in code]: with the sliced page-in on, a pass stops after `kMaxMs` = 8 ms, so a pass may hold only a few
     replays, or one. The `shared=` counter below shows whether the per-pass scope pays at all. If not, the scope has to become the
     whole time a check waits for its replay; the ring rules already allow that, `End` would then run when no check is unreplayed.
   - Limit 2: `Enter` reads up to 4096 ring records from the second replay of a pass on. Its cost is inside `replay-cost ms=`.
   - Limit 3 [inferred, the premise of N2]: a typed query does not return an object that has no script object yet.
   - The save flush and the replay of a re-cloud's waiting lot are not inside a pass and query as before.
2. Logging, all under `kCloudedPageInCost` (off):
   - `pagein-cost ... restore=`: ms of `SpiRestore`, a part of `finish=`; -1 = not a sliced lot, or restored before the check began.
   - re-clouded lots: `census=` ends after RcFinish's identity diff (reattach included), `catchup=` is the rest. An early return of
     RcFinish counts all as census.
   - `replay-cost lot= ms= queries= shared= drops= share=`, one per replay, with the switch on or off.

## Splitting CbFinish over several steps: design, not built
Verdict from the code: the catch-up is already split (`CxThen` / `CxFail` continue it in later slices, docs/370 §54.10). Splitting
what is left (reveal, EA's post-load step, census, judge) is NOT safe as the code stands. Reasons:
- `CbRunChecks` removes the check before `CbFinish`. `CbNotDone`, `CbFirst`, re-cloud ("page-in check in flight"), the save guard and
  the save flush all ask `sCbChecks`, so between two steps the lot would look finished and could be saved unjudged or go out again.
- `SpiActivate` shows the lot at the start of `CbFinish`; a later step would leave it visible without its post-load work.
- `SgJudge` must run before anything else changes the lot (RcFinish comment). A frame between post-load and judge lets Sims and
  alarms change it, and the census would differ for reasons that are not faults.

A split needs, in this order:
1. `CbCheck.Finishing` (step number). The check stays in `sCbChecks` until the last step, so every reader above still sees it.
2. `CbFinish` cut only at: (a) post-load on the still hidden lot, (b) reveal + census + judge in one tick, (c) catch-up (sliced now).
   Step (a) before the reveal needs proof that `CbEnsure`, `UpdateCachedValues` and `CbVenueReplay` do not read the hidden flags.
3. Save flush, travel, `CbFirst`, a sync reader and the re-cloud's own finish run all remaining steps at once: no new wait or refusal.
4. `CbRunChecks` skips replay and readiness for a check with `Finishing > 0`; a throw goes to `SgFinishThrew` once, not per step.

Do it only if the game run shows (a) or `restore=` as a large part of `finish=`.

## Not done
- Repro and queue for ms before and after (about 20 lots back after a trip), dry-run, test-audit.ts. Arms: the switch off and on, both with
  `kCloudedPageInCost` and `[Clouded] PageInCost=1`; compare the sum of `replay-cost ms=` and require `shared=` above 0 in the on arm.
- Steam 1.67 compile, build registration, PLAN.md and docs/index.md rows, selftest-all, gate-check, review of the diff.
- Choose-lot dialog and MonoJit methods (not in this job).

## Checks
- `node tools/selftest/cloudedreplayshare/run.ts`: ok; `--mutate`: 11 of 11 killed. One more, "overflow ignored", survived as equivalent
  (an overwritten record already clears the results); that condition was removed from the code.
- `cloudedlotjournal`, `cloudedsliced`: rc 0.
- EA 1.69 compile of ts3fixes (build-fixes.ts against assemblies-ea169): rc 0. The package is not registered.
- rc 0: childplaceholder, cloudedidentity, keepkinds, recloudtrigger. saveaudit rc 124.
- cloudedcensus rc 1: "§220.4: movie-set parents do not live with the mark tables across two loads". The same source check, run on
  CloudedBorn.cs of the base 9fb9bab60b, fails too, so this lane did not cause it. The checks after it in that file did not run.
- No result, stopped by the time limit used here: epcensus (60 s), householdexempt (60 s, in its mutants). recloud: stopped at 200 s, a
  second run with 900 s was not read when this was written (probe-out/clouding-pagein-1231-recloud.txt). Rerun all three.
- The build intermediates build/clouding-pagein-1231 (about 18 MB) are still there: the delete was blocked by a hook.

## Queue and suite pass (same day)
- Repros `pagein-share-smoke-sv`, `pagein-share-sv`; queue `tools/harness/queues/clouding-pagein-share-1231-ea.json` (smoke about 10 min, arms about 25 min, both estimates); verdict `node tools/harness/pagein-share.ts <log folder>`. New Sunset Valley game, no save written. Not run.
- ts3fixes pin `clpagein1231-ea169` is the EA 1.69 compile of 452576dd95, copied into game-copy and added to builds.json; repin to the final build.
- Dry run, repro-loop, test-audit --at write: no lane fault left (pending-ledger P rows are not from this lane).
- `recloud` rc 0 and `epcensus` rc 0 on 452576dd95. `cloudedcensus` section 220.4 is the same check 63726617ca updates: left as is.
- `merge-tree` with merge/clouding-join-1231: no conflict (repros.json falls back to a text merge).
- `householdexempt` rc 0 in 120 s, 135/135 mutants: the earlier "not proven" was only the 60 s limit. `saveaudit` rc 1: missing test stubs only: `MuDue` (save-replay) and `sRows`/`RowsOpened` (played-whole-first), both fixed on the join by 8a53e6a85a. Logs: probe-out/clouding-pagein-1231-<suite>.txt.
