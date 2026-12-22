# fold-hh-bodiless-fix-1222: rule review findings on bugfix/fold-hh-bodiless2-1222

Status 2026-12-22, second session: findings 1 and 3 are done; 2, 4, 5, 6, 7 (NPC text) and 8 are designed, NOT built. Do not fold this branch yet. Finding 1: the new test in `ClearNpcTest.cs` answered `kClear` before the fix and `kCopy` after it; clearnpc selftest green, source shape 22/22. NOT compiled against the game assemblies (`tools/setup/build-fixes.ts`), no build id, no game run, unloaddesim selftest not run.

Notes for the next session (read these instead of the files):
- Finding 1 as built: `Count.Told`, `ClearNpcCore.Tell()`, called in `DsRefuse` only when `AskText` was the text and `ModalDialog.EnableModalDialogs` was on (EA's `SimpleMessageDialog.Show` returns without a window otherwise, read in the decompiled UI). `Reset`, a good read and another failure kind drop the flag with its count. Consequence: with the harness option `nodialogs` a lost NPC is never cleared, so the queue of `clear-npc-gametest-1222` must keep modal dialogs on. Not checked there.
- Finding 2 and 7: both are the text argument of the one `SimpleMessageDialog.Show` in `DsRefuse`; order: Broken, household, over the cap, ask, default. `CnPlan` receives `lost`; `DsBeforeSave` clears its flags on its first lines.
- Finding 5: new `UD` delegate that returns bool; `HouseholdFix(..., SaveAsk copied)`; ask it after `reset == null`. Seven calls in `UnloadDesimTest.cs` (lines 202 to 212) and the pin `bool copied = sHhbGame && ...` in `unloaddesim/run.ts` line 119 change with it.
- Finding 6: the pin `bool hb = HhbOn(), ours = hb ? DsPlayer(d) : d.Household == act;` in `unloaddesim/run.ts` changes with it.
- Finding 8: `UdAway` must stay lazy, with the switch off and no home nothing else is read: `UD.HhSkip(bool hb, bool noHome, SaveAsk gone)` = `(!hb && noHome) || gone()`. `DsHouseholdTick` calls `DsHhSkip` with the switch-off rule, also with the switch on; keep that.
- Finding 4: `CnScope` ORs `PlayerDescRead`, see the design below. Only the comment in `DsHouseholdSave` ("unknown scope is household too") is wrong.
- Seen, not one of the findings: in `SbRunOnce` a copy-only save where EA answers 0 (the game wrote after all, without the Sim) shows the player nothing, only a log line. It needs the native to miss its own copy-only order. Decide if it needs a notice.
- The pr-preflight warning of the previous push was not looked at.

Files: `ClearNpcCore.cs`, `ClearNpc.cs`, `DesimSave.cs`, `UnloadDesimCore.cs` in `mods/ts3fixes/src`; tests in `tools/selftest/clearnpc` and `tools/selftest/unloaddesim`.

## Design per finding
1. DONE. Keep the household copy from arming the clear: `bool Told` on `ClearNpcCore.Count`; `Plan` answers `kCopy` while any count has `N < kLimit || !Told`; a method that sets Told on all counts, called in `DsRefuse` after `SimpleMessageDialog.Show` returned with `AskText`. A dialog that throws leaves Told false. Safer than adding AskText to the household dialog: it also covers an NPC that was blocked, so never named, at the save that copied. Existing tests that expect `kClear` must set Told first.
   Test, to write first because it needs no new API: save 1 `Note`, `Plan` with blocked `{ "household", null }` = refuse, `Copied("A", true, 1, 11)`; save 2 `Note`, `Plan` with `{ null }` must not be `kClear`. By reading, d0a5862cfb answers `kClear`; not run.
2. Confirmed. In `CnPlan` set a flag when `lost.Count > CN.kMaxClear` (cleared at the start of `DsBeforeSave`); `DsRefuse` then shows its own text: more Sims than may be removed, nothing saved, nobody removed, quit without saving and load the previous save. The household dialog keeps precedence.
3. Done. The blob in the base is CRLF (5076 of 5080 lines). `core.autocrlf=true` turns the file into LF again when the version in the index has no CR; it was staged with `git -c core.autocrlf=false add`. Check `git diff --numstat 0a42045cb2 -- mods/ts3fixes/src/Fixes.cs` = 1 0 after any later edit. No other file of the branch changed its line endings.
4. Comment is false, confirmed (`UD.SaveScope`, G2). Proposed: correct the comment, not the code. `PlayerDescRead` in `DsHhClaim` would send every removed NPC through `HhbSave` when no household is active, so none gets into `sDsResume` and `DvBeforeSave` finds them already made. Gap to report: with no active household, a removed Sim that has a household gets the three `SaveMake` tries and then a refusal, but no reset and no household text. `CnScope` still never clears it.
5. Confirmed at `HhbSave`, `bool copied = ...`. Pass `copied` to `UD.HouseholdFix` as a delegate and ask it only after the repair failed and a reset exists. Tests must count the calls.
6. Confirmed by reading: `DsScope` can answer NPC while a later read (`DsHome`, `UdAway`, `IsDead`) throws; `HbClaim` then answers -1 = lost. In `DsHhClaim`, with the switch on, return `kHhNone` right after the scope and selected-Sim test when the Sim is not ours, before those reads. An unreadable scope stays household (`DsPlayer`). `SaveMake` then handles the NPC. Switch off: leave the order of the reads as it is.
7. Household case is not a bug: a failed copy leaves `sCnAsk` false and `HbRefuseText` says to quit and load the last save. NPC case is one: the text says only "Play on for a moment and save again". With `clearnpc` on, add that if this keeps happening the player should quit without saving and load the previous save. Switch off: text unchanged.
8. Move two rules into `UnloadDesimCore` so they can be tested by behaviour: the copy flag over the list of `HouseholdFix` outcomes (some wait, none lost), and the no-home skip (`!hb && no home`, then the rest of `DsHhSkip` in the same order). Update the text pins in both `run.ts` files.

## Still to do besides the code
- Run only the clearnpc and unloaddesim selftests.
- Compile with `tools/setup/build-fixes.ts`. The earlier handoff says no build of this branch was registered; decide on a build id per the ts3-agent-merge skill.
- docs/index.md line, PLAN.md line at the top, `docs/data/fix-ledger.jsonl` row: missing for this branch. Correct `fold-hh-bodiless-1222.md` where the fix changes it.
- Commits end with `Assisted with AI` only. Push only this branch to `dev`.
