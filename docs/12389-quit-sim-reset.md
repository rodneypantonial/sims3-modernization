# World-quit freeze: skip the Sim placement search while the world is discarded (`quitsimreset`)

2026-12-28, branch `bugfix/quit-sim-reset-1228`. Switch default OFF until the game proof. Applies to all Sims (a skip, no save change).

## Fix
`HrResetHook.PutHook` (`HiddenRoomSpawn.cs`, on `Sim.AttemptToPutInSafeLocation`) returns true without searching when `HhAuditCore.QsrSkip` says the state machine is in LeaveInWorld (5), InWorldToQuit (6) or ReloadWorld (7). Anything thrown or unreadable runs EA's search. Travel, moving and Edit Another Town (9 to 13) never skip.

Log: `ts3fixes: quitsimreset: state=<id> sims=<n> skipped=<n> ms=<n>`, ` first` at a run's first call, ` final` with the exact totals at a state change, world quit or load finished.

## Why no save can run after these states (verified in decompiled code)
State requests are deferred (`SetNextState`).
- 5 is requested by: `InWorldState.OnWorldQuit` (engine callback, subscribed only while InWorld); `ExitToMainMenu` and `ExitToMainMenuNoCancelLogout` (either no save, or `SaveGame(synchronous: true)` that returned before the request); `ExitToMainMenuNoCheck` (no caller found); `ServiceSituation` cleanup MainMenu (set by the Grim Reaper's last-Sim-died dialog, no save). `LeaveInWorldState` shuts the world down and goes to MainMenu only.
- 6: the quit tasks and `QuitToWindowsAndSave`; saves are synchronous and before the request.
- 7: only `ReloadLastWorld`; no save.
- Asynchronous `SaveGame` is a queued one-shot task: queued before a quit task, it runs first. `AutoSave` (soak test) stops itself on world quit.
- `TravelDepartureState` (9), `EditOtherWorldState` (11, derives from it) and MoveOtherWorld (12, 13) are requested directly, not through 5, 6 or 7, and save after resetting Sims.

State 5 therefore stays in. Not checked: a save already yielding in one script while the engine quits the world from another.

## Test
`tools/selftest/hhaudit` (exact states, throw = EA, 3 mutant markers). Queue `quit-sim-reset-1228.json`, not run. The freeze is random (2.0 to 73.7 s at equal settings): judge by skipped count and the missing route burst, not by quit time.

## Static review and pre-mortem
- A Sim left unplaced is in a world that is thrown away. Risk: a mod saves from a world-quit handler: it would save unplaced Sims (switch off by default).
- `AttemptToPutInSafeLocation` returning true only skips EA's second `sendHome` try (`Sim` reset, `Urnstone`).
- The state may still be 4 when the resets run: the log shows it, and the fix then does nothing.
