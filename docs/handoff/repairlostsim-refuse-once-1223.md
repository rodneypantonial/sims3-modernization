# repairlostsim: refuse once, then save with a safety copy (2026-12-23)

Branch `bugfix/repairlostsim-refuse-once-1223` off 2379876a3e. **No code changed yet**: read and design only (context limit).

## Decision (Rodney, 2026-12-23)
NPC that cannot be repaired: refuse the save once with a warning; the next save attempt writes, with a safety copy of the old save. Copy fails = save stays refused. Broken Sims are never removed or cleared. A dead Sim's record without its urn is left alone. Reason: user actions are refused or blocked as little as possible.

## Today (read in source at 2379876a3e)
- Never-played NPC (`NeedsCopy` false), repair fails: `CnPlan` passes `on=false` to `sCn.Plan`, so plain refusal at every save, no copy ever.
- Household, selected, unknown-scope or played Sim (`NeedsCopy` true): first save is copy-only and refused (`sRpWait`); later saves try the repair; a repair that fails leaves the save refused every time. **Do not change this** (the decision names NPCs); report it. "History unreadable" (travelled towns) counts as played, so those stay refused too.
- Travel save and town move: EA ignores a refusal, written and warned (`UD.SaveRefuses`). Unchanged.
- `ClearNpcCore.Sure`: Save As to a new name needs the name missing at two saves before "no old save" counts.

## Design (reuse sCn, no second copy code)
1. `ClearNpcCore`: `HashSet<ulong> mWarned`; `Warn(ids)` after the refusal dialog **or notice** was shown (a disabled dialog must not trap the player); cleared in `Reset` (quit, load, travel; `DsReset` already calls it). A new broken id is not in the set, so it warns again. A repaired Sim is not lost, so normal save.
2. Eligible to go on: every lost id is an NPC with `NeedsCopy` false (same predicate as `DsRepair`), and no lost household Sim, `sRpWait` empty, `sCn.Broken` null.
3. First refusal (some eligible id not warned): copy-only save as today (`sCnCopy = true` when `CnSureNow()`, `CnCopy`/`CopyRun`). Copy failed (`!sCn.CopyIs(sCnName)`) = plain refusal, do not `Warn`.
4. All warned: go on in **one** save. If `sCn.CopyThere(sCnName, carry)` (op 17) or else strict copy on this write: `carry(12, 1, 0) == 1` arms copy-before-write, a failed copy writes nothing (as `SgKeepWrite` / `Recheck`); read `carry(13,0,0)` after (1 copied, 2 no old file). Needed because `Written()` drops the copy, and copy-only would then refuse every second save. Proven "no old save" (`CopyIs && !HasCopy`) may go on: nothing to lose. Armed != 1 = refused. `SbRunOnce` then treats `noSim` like `copy`: not refused by `DsRefuse`, `SgKeepWrite` must not rearm over it (check: both use op 12).
5. `DvRecheck` / directsave: unchanged.
6. Text (same `SimpleMessageDialog` "Save not written" + `SgNotice` fallback), in Core: "<name> could not be put back in the world, so the game was not saved. A safety copy of your previous save was made next to it, in your Saves folder (<save>.sims3.keep-<date>). Save again and the game will save without fixing <name>; nobody is removed." Unreadable name ("?") = "A neighborhood Sim". Copy failed: "No safety copy could be made, so nothing was changed" plus the intact / load-your-last-save ending (`CnFileThere`). Also a notice after the go-on write saying the copy is kept.
7. Tests: cases + `// mutant:` lines in `ClearNpcTest.cs`; shapes and wiring mutants in `tools/selftest/clearnpc/run.ts` (lines with `sCn.Plan(`, "announced only after the dialog", "copy step after the guards").
8. Records: docs/1024 (rows ~136-139 say a failed repair keeps the save refused), CHANGELOG, `docs/handoff/lostsim-repair-1222.md`, PLAN.md lines 1-2 (grep only), docs/index.md, AGENTS.md (37932 bytes, check the size guard) line: "Do not refuse or block user actions unless save data would be lost; refuse once, then go on with a safety copy (Rodney 2026-12-23)."
9. Smoke queue: copy `tools/harness/queues/repairlostsim-smoke-1223.json`. The test fault `RepairLostSimTest` only skips EA's Instantiate, so `DsRepair` still succeeds: add an op (e.g. `arm-norepair`) that also fails `DsRepair` for that one never-played NPC, and `arm-nocopy` for the failed-copy arm (no way to make the native copy fail was looked for). Repros `repairlostsim-smoke-bp` / `-off-bp`. Set `gateWaived`, new `gateBranch`, dry run, do not arm.

## Unverified
Whether two arms of op 12 in one save are safe; native `SwKeepCopy` answers when `EnableModalDialogs` is false. Nothing built or run.
