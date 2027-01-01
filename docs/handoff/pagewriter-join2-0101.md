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

## Third agent (2027-01-01), stopped at its context limit
- Native compile, /W4 /WX, no C++ fix needed: EA 1.69 (/DTS3A_TABLE) ok, Steam 1.67 asi ok, retail 1.67 ok. Logs `C:/ts3wt/_selftest-logs/pw-merge3-0101-native-*.log`.
- Steam native selftest: NO VERDICT. selftest.exe spun after the "P5 (Mode=2)" line (next expected line: P5b) for over 20 min with CPU rising, log unchanged; killed. Rerun `native/ts3native/build.cmd out-<name>` first; a second hang is a real failure to chase in the P5b test.
- Gap a (245ab59a5e): real only if the resort-staff read in RcDropThrew throws (engine fault or out of memory). The lot entry is now set first.
- Gap b (1827ff4f74): real but narrow, only after a booking that threw (PwBlocks is false then). A short page-in (-21, row gone) now clears the adapter entry through PwInShort; the take core is not told the lot is whole. Source pins only.
- RcOwnRecheck timer: covered, no change. pl.Release runs inside PwStep, driven by `while (PwStep()) yield return true;` in the re-cloud op, which RcStep times (RcStepBegin / RcStepEnd); the max step is printed on "recloud stage=done".
- fx: EA 1.69 refs and Steam 1.67 refs, both exit 0, refs-resolve 0 unresolved (pw-merge3-0101-fx-*.log).
- adapter.ts --mutate: 395 checks, wiring 36/36, mutants 75/75.

### Left
- Steam native selftest verdict.
- pagewriter/run.ts --mutate (148 before), recloud (346), savebarrier, frozenpageout, householdexempt, recloudstampwalk, petsettle, simrows, resortstaff and cloudedspawngate (both pin RcDropThrew).
