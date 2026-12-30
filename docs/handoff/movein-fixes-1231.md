# movein-fixes-1231 handoff

Base 0b0fabfad7. Not pushed, not built, not run in game, no gate.

- Item 1 (CmiLetGo, copy failed): refuted by reading. SaveHook calls SgCopyFirst before writing over; a failed copy gives a new name (CloudedSeparateSave.cs). No change.
- Item 2 (early "new save was not written"): fixed, sepsave case.
- Item 3 (read-back with the switch off): fixed, logs "on (save guard)".
- Item 4 (resort staff switch off): fixed, resortstaff wiring cases and mutants. 854b9c3839 does not change the switch-off behaviour.
- Item 5 (DesimSave.cs DsRefuse on the travel hold): NOT done, context budget. Claim: CloudedSaveBarrier.cs:731 calls DsRefuse when `ignored`, which includes kind == kHold (the hold writes nothing, line 532). Suggested: `{ if (kind != CloudedSaveGuardCore.kHold) DsRefuse(noSim); }` on the same `if` branch (do not add it to the `if` condition). Also check DirectSave.cs:135, which calls DsRefuse when ignored. Needs a case and a ledger row.
- householdexempt: FAILs on two CloudedBornUrn.cs sites, a file this branch does not touch.
- Not run: mutants. "Copy fails and no new name" path in SaveHook: not changed.
