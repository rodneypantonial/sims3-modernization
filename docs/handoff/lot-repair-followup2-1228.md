# Lot repair follow-up 2 (2026-12-28)

Branch `bugfix/lot-repair-followup2-1228` from f20284ea9 (step 6a, docs/1074). Not pushed, not merged, no game run, no gate.

## Done (review of 0756ea8e0, each confirmed in the code)
1. A save judged the waiting check first and used up the older-page flag. The flag is now `CbCheck.Older`, set at the page-in end.
2. A short older load (native -21 against the older page's count) ended the row unjudged. It now gets a short-lot entry and the damage mark: the next save warns, makes the full copy and writes; never refused.
3. No active household or an exempt Sim on the lot used up the only try. `RepairGate` now returns `kRepairWait`; asked again after 5 s.

Tests: `node tools/selftest/saveguard/run.ts` rc 0; each new case fails with its fix reverted.

## Open
- No repro job step that saves between the repair and its check (case 1 is covered by the unit test only).
- A repaired lot never clouds again: the damage mark stays, page-out returns -7 (clouded.cpp:2676 `ClBad`). Not built.
- A save that fails before its copy still lets the repair run, and the next save makes no copy for that lot. Not built.
- An exempt Sim who lives on a non-household lot makes its repair wait silently, with no "not restored automatically" notice.
- The short entry of case 2 lasts until the world quits; after a reload nothing remembers the loss.

## Merge notes
- C# only (CloudedBorn, CloudedSaveGuard, CloudedSaveGuardCore, SaveGuardTest): no native change, no new switch, no counter.
- Not done: selftest-all, mutants (new `// mutant:` rows are in CloudedSaveGuard.cs), mod build, fix ledger, PLAN.md.
- `C:\ts3wt\clouding-merge-1228` may touch CloudedSaveGuard.cs: watch for conflicts.
