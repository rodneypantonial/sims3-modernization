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

## Second pass (2026-12-31, stopped on context)
Run 1: 21 of 29 selftests recorded (cloudedheldkinds .. othersimsdeath); 18 rc=0, 3 red (genie, opportunity, service), all three
fixed in the tests (ported code gates genie and opportunity changes on the switches; OsLeave has a second caller, VcClearNow,
in the same CbTask) and rc=0 now. recloud never returned (no rc line, stopped by hand).
PR additions merged (commit 646152708f); othersims-mover, cloudscope rc=0 after merge. householdexempt/sites.json unchanged:
the PR's two new keys are older texts of sites already listed; adding them fails the exact count.
Red left: othersims "visitors ship on" (kCloudedOsVisitors false: mods/ts3fixes/src/Instantiator.cs:1481,
tools/setup/build-fixes.ts:618; also false in the othersims-port lane). Ships-off vs ships-on is the lane owner's call.
save-matrix.ts: union had declared reloadSwitches twice (SyntaxError); PR's one renamed reloadScriptOn; --self-check rc=0.

Left:
1. Run recloud (find why it does not return), recloudtrigger, reprostep, savebarrier, savekept, simrows, unloaddesim, waitinglocals.
2. verdict.ts self-test (tools/harness/verify-verdicts.ts over fixtures/verdict): not run.
3. --mutate modes and selftest-all: not run. Queue pins not repinned (waits for the final build).

## Third pass (2026-12-31): finished
All rc=0: recloudtrigger, reprostep, savebarrier, savekept, simrows, unloaddesim, waitinglocals, recloud, othersims,
`verify-verdicts.ts --self-check`, `verdict.ts --self-test`.
- recloud did not hang: it compiles and runs 259 mutants on every call (764 s here, other tests running beside it). Give it 20 min.
- savebarrier was red: the merge added the `OsRhBeforeSave` stub twice in SaveOverlapTest.cs; one dropped.
- waitinglocals needs game DLLs; this worktree has no game-copy, so run it with `TS3_REF_DIR=<main checkout>/game-copy/assemblies`.
  68 no-sleep proofs were not re-verified (no callgraph index). No port-lane fix needed.
- othersims "visitors ship" check now pins the shipped off value in both files; it flips when the game proof exists.
Still not run: --mutate modes, selftest-all, queue dry-runs; queue pins not repinned.
