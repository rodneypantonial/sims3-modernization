# lot list: no refusal (2026-12-28)

Branch `bugfix/lot-list-norefuse-1228` from 684939ce1. Managed only, selftests only, not run in game, not pushed, no gate.

## Done (0767135af, `CloudedSaveManifest.cs`)
- No full copy and no new name to come (no SaveHook, direct `SaveGame`, late owner, world change, town move): written without the list, warned that no full copy could be made.
- With a new name to come (`SgNewNameFollows`): old save kept, SaveHook writes under a new name and reports a failure with `kSepFailed`.
- One full copy per save (`SaveRun.sSgCopied`, also a copy-first copy). `DsRefuse` (`sCnGoRes == -1`) skipped where a new name follows; that line has no selftest.
- A failed write is no longer told as "saved". 0 clouded lots: no lot sentence.

## Open
- Retried tries reset `g_clStageN` in native `ClSavePost` (performance only).
- `SgKeepWrite` can still refuse for a new name where no SaveHook retry runs (direct `SaveGame`, late owner, world change): nobody told there. Not looked into.
- Package builds 1.67 and EA 1.69 exit 0 (not registered); saveguard 503/503, sepsave 1004, saveaudit exit 0.
- New mutants in the file header not run (the merger runs mutants at the fold).
