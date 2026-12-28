# Lot repair follow-up 3 (2026-12-28)

Branch `bugfix/lot-repair-followup3-1228` from 25ef9e380. Not pushed, not merged, no game run, no gate.

## Done
1. Household mutant matches `RepairGate` again (e990a79b7), run alone: killed.
2. `SgPageInEnd` no longer drops the older-load entry with the half load mark.
3. Every successful repair (rc 0 too) adds an `Older` short entry: the first save makes the full copy and is never refused.
   Its notice reads "came back with objects missing or doubled", also for a whole repair.

## Not done (context cap), traced but not fixed
4. Confirmed in code. An older load returning -20 / -99: `SgRepairEnd` removes `sSgFromOlder`, `sSgRepair` is already true,
   so the retry is not switched and loads the damaged page (-4); the lot stays in `sSgPartial` and counts as out.
   Proposed fix, in `CloudedSaveGuard.cs`:
   - `SgRepairEnd`, first in the failure branch: `if (sSgPartial.ContainsKey(id) || CloudedSaveGuardCore.Partial(rc,
     CloudedIc.LotCount(Lo(id), Hi(id)))) { if (!CloudedSaveGuardCore.RepairRetry(rc)) SgRepairFailed(id); return; }`
     (keeps `sSgFromOlder`, so retries load the older page again).
   - `SgRepairSwitch`: `if (sSaveBarrier && !sSgFromOlder.ContainsKey(id)) return;` (the save retry too).
   - Native op 26 picks the older page from the row's generation, so a retry gets the same page [inferred].
5. Confirmed in code: `RkExemptSimOn` (CloudedRecloud.cs, not read for line) also matches `s.LotHome == lot`, so an exempt
   resident makes `RepairGate` wait forever with no notice. Proposed: `RkExemptSimOn(Lot lot, bool homeOnly = false)` with
   `if (homeOnly ? s.LotHome != lot : s.LotCurrent != lot && s.LotHome != lot) continue;`, and in `SgRepairGate` pass
   household = `lot == null || RkHouseholdLot(...) || RkExemptSimOn(lot, true)`. Update the test stub at
   SaveGuardTest.cs `RkExemptSimOn` and the shortcut comment in `RepairGate`.
6. docs/1074 item 2 still says "selected Sim on it, unknown lot: notice only"; correct it. Add docs/index.md lines for
   the followup2 and followup3 handoffs.

## Checks
`node tools/selftest/saveguard/run.ts` rc 0 at each commit. Mutants touched were run alone and killed. 17 mutant markers in
CloudedSaveGuard.cs find no text in the four save-guard sources; the same 17 at f20284ea9, not looked at.
Not done: selftest-all, full mutants, mod build, PLAN.md, fix ledger.
