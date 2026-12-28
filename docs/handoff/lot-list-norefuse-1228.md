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

## Rule review 2 rest (2026-12-28)
Done: item 3 (`SaveRun.sSgArmed`, set by `SgKeepWrite` around the write; `SgManifestWrite` takes op 13 == 1 as the one copy, only while armed, op 13 is stale otherwise), item 4 (ledger hash 221cafeb4). saveguard 509/509, sepsave 1004, source shape 41. The two new `// mutant:` lines were not run.

Open, design only (no code yet, `CloudedSaveBarrier.cs` `SbRunOnce` / `SbRun`):
- Shared helper `SbCopyOld(file)`: once per save (`sSgCopied`), `CloudedIc.KeepFrom(file)` + `Carry(19)`; `SbNameFree(kind)` = `SgNewNameFollows(kind) && !SaveRun.Cur.sSgNewName`.
- Item 1 (`SbRun`, kept name / `sSgKeepOld`): return 11 only when `SgNewNameFollows(kind)`. Else wrap `write` (inside the save-off wrapper): copy `asked`, notice with the result, write. A direct `SaveGame` cannot be renamed by the barrier [inferred], so no free name there. SepSaveTest rows 244-277 expect 11 and must change; barrier mutant "a kept name is written over" too.
- Item 2 (`DsRefuse` calls in `SbRunOnce`): game save without copy or go: if `SbNameFree`, set `sSgKeepOld`, notice with the Sim names, return 11 (SaveHook writes a new name); else copy `sSgName + ".sims3"` inside `ea`, write, notice with the names after r == 0 (travel case keeps `DsRefuse(true, ..)`). `go` lambda: when not `SbNameFree`, copy then plain `linked()` instead of the strict `GoRun`; `sCnGoRes == -1` then only means new name follows: set `sSgKeepOld`, no dialog. `DsThrowCleanup` (catch after `DsBeforeSave`) must also run when the save will be written. savebarrier harness: stub `SgNewNameFollows`, `CloudedIc.KeepFrom`, `sSgName`; `sWantRefuse` rows expect 11. clearnpc anchors 25, 26, 152, 153 change.
- `DsRefuse` after a copy-only save (`if (r != 0 && asked)`): not in the items; also refuses when the copy FAILED (`sCnAsk` false), which breaks the rule. Fix or decide.
- Item 5 (EA 1.69 .backup step stops before the replace, as 1.67 at 0xAB134E-0xAB1357): not checked, unverified.
