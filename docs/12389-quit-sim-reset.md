# World-quit freeze: skip the Sim placement search while the world is discarded (`quitsimreset`)

2026-12-28, branch `bugfix/quit-sim-reset-1228`. Switch default OFF until the game proof. Applies to all Sims (a skip, no save change).

## Fix
`HrResetHook.PutHook` (`HiddenRoomSpawn.cs`, on `Sim.AttemptToPutInSafeLocation`) returns true without searching when `HhAuditCore.QsrSkip` says the state machine is in LeaveInWorld (5), InWorldToQuit (6) or ReloadWorld (7). Anything thrown or unreadable runs EA's search. Travel, moving and Edit Another Town (9 to 13) never skip.

Log: `ts3fixes: quitsimreset: state=<id> sims=<n> skipped=<n> ms=<n>`, ` first` at a run's first call, ` final` with the exact totals at a state change, world quit, teardown done (`OnEnterNotInWorld`) or load finished. Lines only in states 5 to 13.

## Saves after these states (decompiled code; not a proof that none can run)
State requests are deferred (`SetNextState`).
- 5 is requested by: `InWorldState.OnWorldQuit` (engine callback, subscribed only while InWorld); `ExitToMainMenu` and `ExitToMainMenuNoCancelLogout` (either no save, or `SaveGame(synchronous: true)` that returned before the request); `ExitToMainMenuNoCheck` (no caller found); `ServiceSituation` cleanup MainMenu (set by the Grim Reaper's last-Sim-died dialog, no save). `LeaveInWorldState` shuts the world down and goes to MainMenu only.
- 6: the quit tasks and `QuitToWindowsAndSave`; saves are synchronous and before the request.
- 7: only `ReloadLastWorld`; no save.
- Asynchronous `SaveGame` is a queued one-shot task with `SaveGameInProgress` true from the call on [verified]. `AutoSave` (soak test) stops itself on world quit.
- `LiveModeState.SaveWhenModalExits`, `Passport.SaveWhenModalExits` and `PassportModel.SaveWhenModalExits` requeue themselves as one-shot tasks while a dialog is open, flag still false [verified]. Nothing in states 5 to 7 removes such a task and `SaveGame` checks no state; whether the engine still ticks it during the teardown is unknown, so it is treated as possible [inferred].
- Therefore no skip while `SaveGameInProgress` is true, a forced file name is pending (`LiveModeState.mForcedSaveFilename`, `Passport.mForcedSaveFilename`) or `UIManager.TaskCount` is above 0. Every requeue is a `OneShotFunctionTask` (or `OneShotFunctionWithParams`) that counts there from construction to `Dispose`, and the new one is built before the old one is disposed [verified]. This covers a requeued Passport send-Sim save without a forced name. Before the server answers, an upload has no task, flag or name, yet `Passport.Notify` (result 25/30) saves afterwards: no skip while `Passport.mUploadSim` is set either (an unreadable field also keeps EA's reset) [verified in the decompiled script]. With `skipped=0` the log line ends in `why=<state|off|saveflag|tasks:N|forcedname|upload|error:type>`, the last Sim's reason.
- Cost: any other pending blocking one-shot task (Gameplay timed ones count too) also keeps EA's reset. Whether the count is 0 during the teardown is only shown by the game proof (`skipped=` in the log line) [inferred].

## Test
`tools/selftest/hhaudit` (exact states, throw = EA, 3 mutant markers). Queue `quit-sim-reset-1228.json` (12 jobs: smoke, 3 off/on reload pairs = state 7, main-menu pair = 5, save-and-quit pair = 6, travel). Run 2026-12-28: 6 of the first 8 jobs PASS (smoke, one off/on pair, main-menu pair, save-and-quit off), save-and-quit on was hollow (no line), travel failed on `savefail_ours` (not from `quitsimreset`). Rerun `quit-sim-reset-1228-rerun1-1228.json` (save-and-quit pair, `quit_game reset_sim`) not run. The reload and menu checks need the `final` totals line; the rerun's state-6 checks take any line of that state, since only a later world event writes `final`. The freeze is random (2.0 to 73.7 s at equal settings): judge by skipped count and the missing route burst, not by quit time.

## Static review and pre-mortem
- A Sim left unplaced is in a world that is thrown away. Risk: a mod saves from a world-quit handler: it would save unplaced Sims (switch off by default).
- `AttemptToPutInSafeLocation` returning true only skips EA's second `sendHome` try (`Sim` reset, `Urnstone`).
- The state may still be 4 when the resets run: the log shows it, and the fix then does nothing.

## Open follow-ups
- A failed or unreadable state read keeps EA's reset but is never logged: `state` stays -1 and `QsrLogs` drops the line (`HrResetHook.PutHook` in `HiddenRoomSpawn.cs`).
- `UIManager.TaskCount > 0` also counts EA's own quit tasks, so the skip may never happen on the quit path (`QsrSaving`). Not measured for state 6.
- Known risk kept: a save first requested after a skip (by a mod or a late request) would save unplaced Sims (`PutHook`).
