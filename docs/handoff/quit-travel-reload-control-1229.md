# quit-travel-reload-control-1229 (2026-12-29)
- France cause [verified]: the in-world load_save reload after the trip opened France.world (rerun1 travel ts3native.log line 3384, world load #4, 77 Sims; repro log then "missing":214). Fix: cherry-pick 1a552ed78 from bugfix/reload-world-1229 as 04f9665ea (main-menu reload). 259ccfd35 (route log lines only) not taken.
- Travel: repro `quit-sim-reset-travel-sv` (Sunset Valley check, `game_state` now returns `world`; census unchanged). One arm (on): the off arm only attributed France, and states 9-13 run EA's search in both arms (log rules forbid a skip).
- Save and quit: `quit_game reset_sim` now swaps state 6 for QuitResetState, which resets one non-household Sim in Startup before EA's teardown. NOT compiled. [inferred]: InWorldToQuitState public ctor/Startup are subclassable; CurStateId is 6 inside Startup; mStateList is an IList.
- Queue `quit-sim-reset-ea-safety-rerun3-1229.json` (~45 min: 12 + 12 + 6 + 15). Supersedes rerun2. NOT READY, no dry run.
- Compile (EA 1.69) ok, 0 errors. IL check [verified]: QuitResetState is a subclass of EA's InWorldToQuitState (same ctor, id 6); Startup = reset, then a non-virtual call to EA's Startup; Shutdown and OnEnterNotInWorld inherited; GameStates tests it with isinst and keeps no own reference; StateMachine finds states by list and id and sets mCurState before Startup. So EA's quit path is kept.

## Left
1. Compile the agent for EA, build the package, add the builds.json row, set `agentPackage` in rerun3 (now the OLD package: do not run), dry run, repro selftests.
2. Load job: it only proves the on-arm save loads and saves again. Add a content check (world, household, Sim ids recorded before the quit; quit-cycle.ts `--record` / `--expect`).
3. Gate needs: ledger, design doc note, PLAN line. selftest-all not run.
