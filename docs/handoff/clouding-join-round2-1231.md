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

## Left (item 1 below is done)
1. Run waitinglocals, saveguard, savekept, saveaudit; saveguard mutant: remove `foreach (ulong id in sSgPartial.Keys) SgBackoff(id);`
   in CbWorldLoaded (CloudedBorn.cs), it must fail, restore. Compile both games.
2. B: dev feature/clouding-steplimit-1231 @ 95e8b9879b. merge-tree: conflicts in CloudedBorn.cs, CloudedSliced.cs
   (CloudedBorn: the CbFinish line now carries sCbFinishing and CmbNote; keep both).
3. C: e81a06aa90. merge-tree against pre-B head: conflicts in PLAN.md, docs/index.md, PatchHandlers.cs;
   CloudedRecloud.cs auto-merged (check page-all and page-set slicing still both hold).
4. Suites from the task list; cloudedsliced and savebarrier too. Count recloud checks/mutants against d5f4f52a4c.
5. native/ts3native/join-pagein-out/: not yet inspected or deleted.
