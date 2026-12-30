# native-fixes-1231 handoff (from 0b0fabfad7)

1. DONE: `[Clouded] StaleRestore` / `OlderPage`, default 1. selftest-only build ok, "clouded: PASS" (cases in clouded-test.h). Not done: docs/1074 mention.
2. TODO (confirmed). `SbKeepOld` (CloudedSaveGuard.cs:464) answer 4 falls through to `kSgNotSaved` (:461, "it was not changed"), and `CopyNewNameNotice`
   (CloudedSaveGuardCore.cs) says the same. Plan: helper called on answer 4 from `SbKeepOld` and `SgKeepOld` (CloudedSeparateSave.cs, SgReplaceDelete):
   say `OldSaveNotice(Bare(file), 4, folder)` (folder via Carry(27,i)), clear with Carry(26,4), remember the name; then drop the "not changed"
   clause from `kSgNotSaved`, `CopyNewNameNotice`, `kSepFailed`. Harnesses extracting these: tools/selftest/saveguard, savebarrier, saveaudit.
3. REFUTED as stated: `SgCopyFirst` already catches and sets copy=-1 (CloudedSeparateSave.cs:228), so the new-name path runs.
   Edge left (code reading, not tested): at :313 `ours && SgNothingLost(lots)` is true for an empty list after a throw, so our own separate
   save is written over with no copy. Fix: do not take that branch when the catch ran.
4. TODO, not looked at: `FsNoBody` wait in CloudedFamilySwitch.cs.
