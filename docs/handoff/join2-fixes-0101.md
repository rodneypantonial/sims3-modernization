# join2 fixes, 2027-01-01 (branch `merge/clouding-join2-fixes-0101`, from 40b970d5d2)

Stopped at the context limit before the NPC trip merge. Not run in game.

## Done
- db933f8995: every edit of the red-suite triage. The late `selftest-lock.ts` failure was missing SCANS entries (5 files); the `selftest-all.ts` one was not: `cloudedmodevents/run.ts` was missing in LOCAL_ONLY.
- 673395c2d9: `OsOfficerStays` holds on a household caller and while `police` is in kCloudedOtherSimsHeldKinds. It also stops the cancel of a stuck fight, which uses the same question.

## Left
1. `git merge --no-ff feature/npc-trip-resume-0101` (25429e5ae5). `git merge-tree` against 40b970d5d2 showed no text conflict; the handoff line in docs/index.md was added after that. Check for doubled members and pins: both sides changed the recloud files.
2. Build ts3fixes for 167 and 169, 0 unresolved refs. Not built since the change in CloudedOtherSimsVisitors.cs (the othersimsbehave harness compiles it against stubs only).
3. Run after the merge: recloud --mutate, savebarrier, householdexempt, simrows, recloudtrigger, proven-fixes, hook-sites --check, and the triage suites again.
4. Not run: cloudedheldkinds --mutate, `selftest-all.ts --self-check` (LOCAL_ONLY fix checked by reading only).
5. Then fast-forward merge/clouding-join2-0101.
