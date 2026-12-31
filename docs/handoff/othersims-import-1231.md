# Other-Sims test and doc import from PR #2307 (2026-12-31)

Branch `test/othersims-import-1231` from fd7f8bae7b. Source `refs/review/pr2307-rv1231` against base `refs/review/cc1231-rv1231`.
No game run, gate, push or selftest-all. WIP: the imported selftests have no recorded result yet.

## Done
- tools/selftest: 35 missing + 2 unchanged-here files taken; registered in selftest-all.ts (16), selftest-pure.txt (17), selftest-lock.ts (1).
- tools/harness: 23 new repros appended (no job lost, no duplicate id); 11 queue files taken (1 moved to archive/); two queue READMEs,
  save-matrix.ts, repro.ts, repro-loop.ts, verdict.ts, precheck.ts, proven-fixes.txt merged 3-way. tools/swap-stack-audit.ts merged.
  Queue pins are old packages: repin before any run. No queue was dry-run.
- docs: missing handoffs and results taken; PR additions merged into the differing docs; fix-ledger +11 rows; builds.json +9 rows
  (only packages a lane queue names). docs/51: two lines added to section 885, section 886 added.

## Left for the next agent
1. Run every `tools/selftest/*/run.ts` imported here, then cloudscope, othersims, othersims-mover, recloud, recloudtrigger, reprostep,
   savebarrier, unloaddesim, othersims-off, householdexempt, savekept, waitinglocals. Run it in the background with one
   `rc=` line per test written as it goes (not piped through sort). Red: outdated test (adapt) or real port fault (leave red, file:line).
2. PR additions to 13 existing selftest files are NOT applied: `git merge-file <ours> <base> <pr>`. Clean: RecloudTest.cs,
   reprostep/run.ts, SaveOverlapTest.cs, unloaddesim/run.ts, waiting-hooks.txt. One conflict each: ScopeTest.cs, cloudscope/run.ts,
   householdexempt/sites.json (PR adds about 114 lines; needed for householdexempt), MoverTest.cs, othersims-mover/run.ts,
   OtherTest.cs, othersims/run.ts, recloudtrigger/run.ts.
3. JSON parse, repro-loop selftest and fix-repro-check passed (rc 0). Then: save-matrix and verdict self-tests (save-matrix.ts had 4 conflicts, resolved by union; not run yet).
