# Lane pagewriter-join2-0101: merge of 2b65a396ae into the page writer branch (2027-01-01)

Branch `merge/pagewriter-join2-0101`, worktree `C:/ts3wt/pw-merge-0101`, from 303a684e28. Logs: `C:/ts3wt/_selftest-logs/pw-merge-0101-*`.

## Done
- Merge committed. `node tools/setup/build-fixes.ts`: exit 0, refs-resolve 0 unresolved (log `pw-merge-0101-fx.log`).
- `CloudedRecloud.cs`: RcGenQuiet / RcGen(id, note) kept with join2's sRcOurs block; RcDropFacts call kept (join2 moved AcRunning above);
  OutWrite uses sl.Census, sl.Same and `| failBit`; RcDropRecord / Due / Out kept, RcSliceTimers takes join2's comment.

## Game code repair (second agent, 2027-01-01)
- ts3addr EA 1.69: 1886 to 1910 rows; retail 1.67: 1887 to 1911 (union of both parents by script, no differing values; tools/ts3addr-check.ts ok).
- Merged 3d0f41edbc (two pagewriter test anchors).
- Lost lines in CloudedRecloud, CloudedFrozenPageOut, Fixes, Instantiator: none, apart from the two combined OutWrite lines named above.
- Own-page path: RcOwnRecheck (same-ids census, page recheck, pet settle) and AcRefusal in pl.Release. adapter.ts --mutate: wiring 33/33, mutants 75/75, wires ok.
  Shadow path unchanged: PwShadow.Take runs its whole read in the same sim step as EA's commit tests and drops nothing.
- fx build (default refs): exit 0, refs-resolve 0 unresolved (C:/ts3wt/_selftest-logs/pw-merge2-0101-fx.log).

## Left
1. fx against the other edition's refs (TS3_REF_DIR) with the edition confirmed in the output; native EA, Steam, retail (C++ merge still uncompiled).
2. Suites: pagewriter/run.ts --mutate, recloud, savebarrier, frozenpageout, householdexempt. recloudstampwalk and petsettle read the changed text too.
3. Coordinator addition B (line numbers of 3d0f41edbc), not looked at:
   - CloudedRecloud.cs:2538-2551: RcDropThrew may throw before sRcLots[s.Id] is set: page-in unblocked with objects still on the lot and no entry. Check double create / lost lot; set the entry first or leave a state page-in handles.
   - CloudedSaveGuard.cs:797: half-loaded page-in (rc == -21) calls no PwWhole, so mOut may keep the lot pending for good. Clear without marking whole.
     One commit each, with a case or mutant, or the reason with file:line why not real.
4. Not proven: new checks are pinned in source text only (no behaviour case); cost of the page recheck inside the own-page Release call is unmeasured.
