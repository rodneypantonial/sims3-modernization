# lot list: no refusal (2026-12-28)

Branch `bugfix/lot-list-norefuse-1228` from 684939ce1. Managed only, selftests only, not run in game, not pushed, no gate.

## Done (0767135af, `CloudedSaveManifest.cs`)
- No full copy and no new name to come (no SaveHook, direct `SaveGame`, late owner, world change, town move): written without the list, warned that no full copy could be made.
- With a new name to come (`SgNewNameFollows`): old save kept, SaveHook writes under a new name and reports a failure with `kSepFailed`.
- One full copy per save (`SaveRun.sSgCopied`, also a copy-first copy). `DsRefuse` (`sCnGoRes == -1`) skipped where a new name follows (checked by clearnpc source shape and mutant).
- A failed write is no longer told as "saved". 0 clouded lots: no lot sentence.

## Open
- Retried tries reset `g_clStageN` in native `ClSavePost` (performance only).
- `SgKeepWrite` with no SaveHook retry: fixed. Direct `SaveGame` and a game/background save during a world change were refused with nobody told by us [verified, offline selftest]; now `allowed = SgNewNameFollows(kind)`: full copy tried, written, warned. Late owner: not reachable there (`SbRun` returns 11 on `SbLate()` before `write()`, no yield after it) [verified by reading].
- Not changed: `SbRun` still refuses a kept name (`SepKept.Refuses`) for a direct `SaveGame`; a late owner's 11 shows only EA's own handling.
- At 221cafeb4 plus the clearnpc anchor fix: saveguard 507/507 (includes sepsave), saveaudit, cloudinggates, savekept 29/29, travelhold 17/17, clearnpc, householdexempt exit 0. Package builds 1.67 and EA 1.69 exit 0 (not registered).
- Manifest mutants and the new save-guard one run by hand: 16 killed; 'a good write does not clear it' (older mutant) survives saveguard, not looked into. Gate and game not run.
