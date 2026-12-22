# fold-hh-bodiless-fix-1222: rule review findings on bugfix/fold-hh-bodiless2-1222

Status 2026-12-22: only finding 3 is fixed (53430ccb17). Findings 1, 2, 4 to 8 are read in the code and designed below, NOT built. The blocker (1) is still open: do not fold this branch. No test, build or game run was done in this session.

Files: `ClearNpcCore.cs`, `ClearNpc.cs`, `DesimSave.cs`, `UnloadDesimCore.cs` in `mods/ts3fixes/src`; tests in `tools/selftest/clearnpc` and `tools/selftest/unloaddesim`.

## Design per finding
1. BLOCKER, confirmed in code. Keep the household copy from arming the clear: `bool Told` on `ClearNpcCore.Count`; `Plan` answers `kCopy` while any count has `N < kLimit || !Told`; a method that sets Told on all counts, called in `DsRefuse` after `SimpleMessageDialog.Show` returned with `AskText`. A dialog that throws leaves Told false. Safer than adding AskText to the household dialog: it also covers an NPC that was blocked, so never named, at the save that copied. Existing tests that expect `kClear` must set Told first.
   Test, to write first because it needs no new API: save 1 `Note`, `Plan` with blocked `{ "household", null }` = refuse, `Copied("A", true, 1, 11)`; save 2 `Note`, `Plan` with `{ null }` must not be `kClear`. By reading, d0a5862cfb answers `kClear`; not run.
2. Confirmed. In `CnPlan` set a flag when `lost.Count > CN.kMaxClear` (cleared at the start of `DsBeforeSave`); `DsRefuse` then shows its own text: more Sims than may be removed, nothing saved, nobody removed, quit without saving and load the previous save. The household dialog keeps precedence.
3. Done. The blob in the base is CRLF (5076 of 5080 lines). `core.autocrlf=true` turns the file into LF again when the version in the index has no CR; it was staged with `git -c core.autocrlf=false add`. Check `git diff --numstat 0a42045cb2 -- mods/ts3fixes/src/Fixes.cs` = 1 0 after any later edit. No other file of the branch changed its line endings.
4. Comment is false, confirmed (`UD.SaveScope`, G2). Proposed: correct the comment, not the code. `PlayerDescRead` in `DsHhClaim` would send every removed NPC through `HhbSave` when no household is active, so none gets into `sDsResume` and `DvBeforeSave` finds them already made. Gap to report: with no active household, a removed Sim that has a household gets the three `SaveMake` tries and then a refusal, but no reset and no household text. `CnScope` still never clears it.
5. Confirmed at `HhbSave`, `bool copied = ...`. Pass `copied` to `UD.HouseholdFix` as a delegate and ask it only after the repair failed and a reset exists. Tests must count the calls.
6. Confirmed by reading: `DsScope` can answer NPC while a later read (`DsHome`, `UdAway`, `IsDead`) throws; `HbClaim` then answers -1 = lost. In `DsHhClaim`, with the switch on, return `kHhNone` right after the scope and selected-Sim test when the Sim is not ours, before those reads. An unreadable scope stays household (`DsPlayer`). `SaveMake` then handles the NPC. Switch off: leave the order of the reads as it is.
7. Household case is not a bug: a failed copy leaves `sCnAsk` false and `HbRefuseText` says to quit and load the last save. NPC case is one: the text says only "Play on for a moment and save again". With `clearnpc` on, add that if this keeps happening the player should quit without saving and load the previous save. Switch off: text unchanged.
8. Move two rules into `UnloadDesimCore` so they can be tested by behaviour: the copy flag over the list of `HouseholdFix` outcomes (some wait, none lost), and the no-home skip (`!hb && no home`, then the rest of `DsHhSkip` in the same order). Update the text pins in both `run.ts` files.

## Still to do besides the code
- Show the finding 1 test failing on d0a5862cfb and passing after the fix. Run only the clearnpc and unloaddesim selftests.
- Compile with `tools/setup/build-fixes.ts`. The earlier handoff says no build of this branch was registered; decide on a build id per the ts3-agent-merge skill.
- docs/index.md line, PLAN.md line at the top, `docs/data/fix-ledger.jsonl` row: missing for this branch. Correct `fold-hh-bodiless-1222.md` where the fix changes it.
- Commits end with `Assisted with AI` only. Push only this branch to `dev`.
