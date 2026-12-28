# Lot repair follow-up 3 (2026-12-28)

Branch `bugfix/lot-repair-followup3-1228` from 25ef9e380. Pushed to dev for review, not merged, no game run, no gate.

## Done
1. Household mutant matches `RepairGate` again (e990a79b7), run alone: killed.
2. `SgPageInEnd` no longer drops the older-load entry with the half load mark.
3. Every successful repair (rc 0 too) adds an `Older` short entry: the first save makes the full copy and is never refused.
   Its notice reads "came back with objects missing or doubled", also for a whole repair.

## Done later (same day)
4. A partly loaded older page keeps the older switch (also for a save's retry) and adds an older entry: no save refused.
5. An exempt resident keeps the lot, with the notice; an exempt passer-by is waited for.
5b. A wholly repaired lot has its own wording in the save notice.
6. docs/1074 item 2 and docs/index.md lines.
Followup2 (9ba0dfe4f) merged into this branch.

## Known limit
Known limit: the retry still asks the household gate; if urns are held or the lot has become exempt by then, the retry reads the damaged page, which is refused (-4) and loads nothing.

## Checks
`node tools/selftest/saveguard/run.ts` ok at each commit; new mutants run alone, killed.
Not done: selftest-all, full mutants, mod build, game run.
The other selftests that compile the save guard are ok after stub updates (saveaudit, householdexempt), except
`bornensure` "wiring: the refusal names the lots without scripts", already failing before this branch (fixed in the SaveRun lane).
cloudedindex pattern now allows the `g_clSwap` reset between the cost log and the memo drop; cloudedindex, cloudedini, rhcloud run singly.
