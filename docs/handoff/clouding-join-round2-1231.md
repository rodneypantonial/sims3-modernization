# Clouding join round 2 (12-31): A done and pushed, extra fix committed WIP, B and C open

Worktree C:\ts3wt\clouding-join-1231, branch merge/clouding-join-1231.

## Done
- A (pushed at 07ed02ef22): picks 1d2a086fd8, a2e382a433, e7d9b79304; LF 25669aeee3; recloud pin; C3 repro and queue.
  b51187d267's recloud/run.ts taken for the sCbFinishing line only: the file also dropped JOIN's FarSaveFlush travel-save check.
  ts3fixes EA 1.69 and Steam 1.67 rc 0 at 07ed02ef22 (not rebuilt since the extra fix).
- Extra item: 50457b4786 cherry-picked. Kept JOIN's saveaudit, saveguard and savekept run.ts.
- After the first suite run (all four rc 1), edited and NOT rerun: two stale OsFvFindHook lines out of waiting-hooks.txt,
  sCbFinishing stubs in savekept and saveaudit, two saveguard pins following A's SpiWantLot refactor.

## Item 1 closed (2026-12-31, third agent)
- ts3fixes EA 1.69 and Steam 1.67 rc 0 at 5caa2c27e7; waitinglocals, saveguard, savekept, saveaudit rc 0; protection-line mutant fails saveguard.
- native/ts3native/join-pagein-out/ holds build output only; not deleted (delete hook).

## Item 2 merged, suites NOT run (third agent)
- Merged feature/clouding-steplimit-1231 @ 95e8b9879b. Conflicts: CbFinish line (kept CmbNote, sCbFinishing, step finally), CbRunChecks line (CsBegin around CrsBegin/CrsEnd), SpiRestore line (CsBegin around rt/PcRestore). Both games compile (rc 0).
- Step lines: LeStep, CmbStep, SpiWhole and replay share run inside timed CbStep / CbRunChecks; no line added. Not timed, not looked at further: direct RcOut outside RcStep (FarEndParkForPageOut sits in it); travel-save FarSaveFlush is a save path.
- repros.json: merge driver refused the keyed merge (base reformatted), text merge; it parses.
- Left: recloud (checks and mutants against d5f4f52a4c), recloudtrigger, frozenpageout --mutate, householdexempt, cloudedcensus, cloudedspawngate, hbsail, queue.ts --self-check, cloudedsliced, savebarrier, cloudedmodplaced, cloudeds2, cloudedtimestatue, costlines, modguard, bornreview, waitinglocals, saveguard, savekept, saveaudit.

## Older list (items 1, 2 and 5 are covered above)
1. Run waitinglocals, saveguard, savekept, saveaudit; saveguard mutant: remove `foreach (ulong id in sSgPartial.Keys) SgBackoff(id);`
   in CbWorldLoaded (CloudedBorn.cs), it must fail, restore. Compile both games.
2. B: dev feature/clouding-steplimit-1231 @ 95e8b9879b. merge-tree: conflicts in CloudedBorn.cs, CloudedSliced.cs
   (CloudedBorn: the CbFinish line now carries sCbFinishing and CmbNote; keep both).
3. C: e81a06aa90. merge-tree against pre-B head: conflicts in PLAN.md, docs/index.md, PatchHandlers.cs;
   CloudedRecloud.cs auto-merged (check page-all and page-set slicing still both hold).
4. Suites from the task list; cloudedsliced and savebarrier too. Count recloud checks/mutants against d5f4f52a4c.
5. native/ts3native/join-pagein-out/: not yet inspected or deleted.

## Suite status (2027-01-01, fourth agent)
- 98 suites (the "Left" list, every selftest dir that reads a file changed in 914c329a77..c33131d017, interaction-sweep,
  queue and repro wiring): all PASS. Logs: `C:\ts3wt\_selftest-logs\join-c33131d\` (`results.txt` is the first pass at
  c33131d017; its 9 FAILs were fixed or rerun: `*.rerun.log` or direct reruns).
- Fixed on the way: stale pins in bornreview, cloudedmodplaced, cloudedmodevents, cloudedtwinslot, farevents, unloaddesim;
  repros.json (sweep-* block last again, two string-method key paths in clouded-spiresult-sv).
- cloudeds2 and cloudedtimestatue PASS here (77b9bd2df5 has their regex fix).
- Not run: mutant lanes (`--mutate`, gate-check --run-mutants, recloud mutant count against d5f4f52a4c), selftest-all,
  gate-check, game builds (no mod source changed since c33131d017), any game run.
- Merged a6f84e250c (bornreview stub; conflict with e4b41b61f5, kept the Dictionary type). cloudedcensus, worldquitreset,
  bornreview rc 0 after it. No mods/ or native/ change, no compile.

## Slices merged, suites NOT run (2027-01-01, fifth agent)
- repros.json size question: no reformatting. Line endings, indent and entry bytes at 0ea9e28c81 equal c33131d017 except the two
  clouded-spiresult-sv paths. The diff (1.0 MB; the 17.8 MB is the file itself) is the 15 sweep-* entries and the 38 entries after
  them changing places, which interaction-sweep-report requires. Nothing to rewrite, so no extra commit.
- Merged e81a06aa90. Conflicts: PLAN.md (this branch's short copy plus their two rows), docs/index.md (both), PatchHandlers.cs (this
  branch's switch names plus cloudedrecloudpageslice, cloudedrecloudstaticsslice), repros.json (their two new entries before the
  sweep-* block, text copied as is). RecloudTest.cs: one stray CRLF back to LF. mods/ts3fixes merged without conflict.
- Read, not tested: every F slice asks FpoFCancelWhy first (lot gone, household, save); quit goes through RcSliceQuitCancel, save and
  travel through RcSliceFlushAny; the page set walks an array snapshot and RcPageRecheck runs at the commit with no yield before the
  write; the statics scan reads no lot state; RcStep's CsBegin / CsEnd times each step (one step can hold more than one slice).
- ts3fixes EA 1.69 and Steam 1.67 rc 0 (TS3_REF_DIR must be an absolute path to the main checkout's game-copy/assemblies*).
  interaction-sweep-report and repro-wiring --self-check rc 0. ts3agent not compiled (one string list changed).
- Left: queue-wiring --self-check (no result yet); recloud (alone, limit 1200 s), recloudtrigger, frozenpageout, hbsail,
  cloudedspawngate, cloudedalarmcarry, keepkinds; suites that read PatchHandlers.cs, CloudedIdentity*, Fixes.cs or Instantiator.cs;
  ts3agent compile. Logs: C:\ts3wt\_selftest-logs\join-slices-0101\.
