# Follow-up fold: batch for the failed gate rows (12-26)

Worktree `.claude/worktrees/merge-follow-up-fold-1224`, branch `merge/follow-up-fold-1224`. Not pushed, not landed.
Gate log of 21a48e0c61: `probe-out/gate-1226.log`. No full selftest, gate or mutant run since; no run of this session is alive
(one finished background `ls/find` only).

## Done
- Item 6: 33b5f10aa7 cherry-picked as 47c9e470f9. Self-check of rewind-smoke was started with `--self-check` and printed nothing; verify the right flag.
- recreatelostsim: one line added to PLAN.md (why off; confirm with Rodney that it is not a clouding switch).

## Diagnosed, not yet fixed
- build+queues row: gate-check `checkBuild` wants an added `docs/data/builds.json` line containing the branch slug `follow-up-fold-1224`.
  Precedent: aad5c5e23f (rename set to slug), 362143e7ec (extra row under slug). Do it last, after all C#/native edits:
  build a set `*.follow-up-fold-1224[-ea169]`, `builds.ts register --lineage followfold` (auto repin), `builds.ts check`.
- Six failing queues: the real failure is `V superseded` (pins followfold1224b, lineage has followfold1226), NOT the pending ledger.
  `P pending-ledger` lines are proposals only; gate detail shows just the last two output lines. The repin above fixes them
  (or `node tools/harness/repin.ts <newset> --queues <names>`).
- `feature/farsim-life-1222` was never merged: not an ancestor of HEAD (dev tip 90eb74d536, 20 unmerged patches), `far_due`/`farlifelog`
  absent from the tree. Its ledger row stays `pending`; do not fill a commit. Several other rows are `pending` too (same, harmless).

## Not started
- Item 3: `pet-recreate-rerun7-1224.json` misses `game-copy/ts3fixes.package.lostsim-petregex-1224a`. Check for a verdict or newer rerun,
  else repin to the fold set and list it as owed. Related: recreatelostsim has not been run in game.
- Item 4: CloudedHouseboatsCore.cs, CloudedLeftoversCore.cs, CloudedRetryRefsCore.cs. Their run.ts already hold mutant tables
  (retryrefs `C`, only with `--mutants`; leftovers `mutants`, on unless `--quick`; houseboats `mutants`, always on). Copy the Core entries
  as `// mutant: [..]` lines at the END of each Core file (run.ts anchors take the first match). Run each with
  `TS3_SELFTEST_FULL=1 node tools/harness/run-mutants.ts <file> --check "<cmd>"` where the check does NOT run the in-file tables
  (leftovers: `run.ts --quick`; houseboats needs a quick flag added), else a missing inner anchor counts as a false kill.
- Item 5: household sites (list in the gate log, lines after `WARN household`, 7 truncated). First read: CloudedRecloudTrigger.cs:756-766
  only counts a snapshot (likely no change needed); FarGroup/FarLease/FarScene/CloudedRecSkip exemptions flagged as creep, check each
  against docs/1024 (exempt only teleports, fakes, save changes). `side` rows: 3d17aebc4c selftest-inputs.json; dbe87c2993 clearnpc and
  saveaudit run.ts; 6a5cab2014, a06e6472f3 UnloadDesimTest.cs; 635b684907 registry.md, CloudedSaveGuard(.cs|Core.cs), clouded-carry.inl,
  clouded-test.h, savewrite.cpp, SaveGuardTest.cs (most likely to matter). 16 queues in `queues/lenovo/` not checked.
- Coordinator item 2: past-due rows of "Clouding switched off, to fix", PLAN.md near line 2830 (second list near 5413). Seen: `[Clouded] Offload`
  due 12-15, `[MonoJit] CloudWarm` due 12-14, lot-without-active-household catch-up due 12-15; 12-22 rows not yet located. Check ini defaults
  and the sweep verdicts; invent no dates.
- Mutant run plan (32 files, 651 mutants): records reuse via `tools/harness/mutation-store.ts` (accepted only while inputs hash and
  mutantCount match; `dev/records/mutation` has no merge base, it is a store branch). Not analysed.
