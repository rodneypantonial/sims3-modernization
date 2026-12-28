# quit-sim-reset-1228: skip the Sim placement search while the world is discarded

Branch `bugfix/quit-sim-reset-1228`, worktree `C:/ts3wt/quit-sim-reset-1228`, from master 2aecd31d22, plus cherry-pick of a9636bed9 (closeGame probe guard). No push, no merge, no game run.

## State
WIP: code written, NOT compiled, nothing tested (chain quit-stall-1228 was running, `chain.ts status quit-stall-1228` from C:/ts3wt/quit-stall-1228).

- `mods/ts3fixes/src/HiddenRoomSpawn.cs`: switch `quitsimreset` in `HrResetHook.PutHook`; old body moved to `Place`; `QsrState` (exact types) and `QsrLog`. Fails open.
- `Instantiator.kQuitSimReset = false`, `Fixes.SwDefault` case, `CheckLiveMap` case.
- No counter slot used, so no registry reservation.
- The `Patch` call in `ApplyHiddenRoomSpawn` is unconditional (read in the source), so no install condition to change. With the switch off the hook still logs state and ms.
- Switch is settable through the agent `patches` step (unlisted bool keys pass to ts3fixes), no ts3agent change.

Log: `ts3fixes: quitsimreset: state=<id> sims=<n> skipped=<n> ms=<n>[ first]` (totals of the current burst; a line at the first call, then at most one a second and at each power of two). The `ts3fixes: ` prefix from `DiagLine` is inferred. The last line can lag the true total.

## State analysis (verified in decompiled code)
- 6 InWorldToQuit: entered from TransitionToGameStateQuitNoCheck and TransitionToGameStateQuitTask. Save-and-quit (PromptedQuit, QuitToWindowsAndSave) calls `SaveGame(synchronous: true)` before the transition. Goes to Quit.
- 7 ReloadWorld: only TransitionToGameStateReloadWorld (InWorldState.cs:1069, load). Goes to ToInWorld. No save.
- 5 LeaveInWorld: InWorldState.cs 714 (OnWorldQuit), 991/996, 1017/1033/1038, 1060; ServiceSituation.cs:793. Every save-and-quit path saves synchronously before the transition. Goes to MainMenu. Included.
- 9, 11 and other states derived from LeaveInWorldState: excluded by exact type compare.
- NRaas sources (non-Obsolete): no grep hit for these transitions.
- Callers of AttemptToPutInSafeLocation: returning true makes DoReset (Sim.cs:54768) and Urnstone skip the second `sendHome` try; others only run side effects on true.
- NOT checked: whether CurState already is 5/6/7 when the resets run (the log answers it); resets during InWorldState.Shutdown.

## Left
1. After the chain ends: build ts3fixes, register `ts3fixes.package.quit-sim-reset-1228`.
2. Selftest with `// mutant:` marker (the exact-type decision; move it to a pure helper if the test cannot reach `QsrState`), targeted selftests, `selftest-all.ts`, gate-check.
3. Docs page (number from the registry), `docs/index.md` line, PLAN.md, fix ledger, ini entry per repo rules (ts3-agent-merge skill).
4. Queue (not started), based on `C:/ts3wt/quit-stall-1228/tools/harness/queues/quit-stall-1228.json` and repros `quit-stall-memo-on|off`: first `patches` step sets `quitsimreset` true/false; at least 3 off/on pairs, smoke first. "on" PASS: log line state 6 or 7 with skipped>0, no `sync burst frame` between save end and the load line, normal reload. Plus one travel or Edit Another Town job showing skipped=0.
5. Default ON only after that game proof.

No background runs of mine are alive.
