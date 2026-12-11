# Handoff: desimsave-repro-1211 (2026-12-11)

Live tests for the release blocker in `desimsave-1211.md`. Branch `feature/desimsave-repro-1211`, from `bugfix/desimsave-1211` at b1fab0d03. Another agent is coding the fix in worktree desimsave-1211: do not edit there. Nothing ran in the game. No background runs alive.

## Built
- Agent command `npc_records` (NpcRecordsHandlers.cs): one row per resident with id, household, home, job + level, age, relationships, needs, Sim in the world or not. Read-only. Dead Sims, boarding school and service / special households are left out. Compiles (`TS3_REF_DIR=<main>/game-copy/assemblies node tools/harness/build-agent.ts`). Not registered, not run.
- Repro step `npc_ledger` (tools/harness/npc-ledger.ts): clear / mark / save / list / check. It writes probe-out/npc-ledger/<name>.json, so a second job (a fresh game start) can check it. Held = an NPC seen with a Sim at a mark and without one at the save; fewer than minHeld fails as hollow, and so does a missing ledger file. Self-check passes; no mutant result recorded.
- queue-rewind.ts `rewindBlock`: a repro with a `load_save` step gets no rewind group. feature/fold-tests-by-world-1211 had only a handoff doc and no code for this. Self-check passes.
- repro.ts: the dialog check that fails a load after 60 s now covers `load_save` too.

## Gaps in item 6
- The 60 s check reads `modal` / `modal_title` from the polled answer. `load_save` polls `game_state`: NOT checked whether that answer has those fields. If it has none, poll `pending_dialogs` at the menu and print its text.
- A load that drops to the menu with no dialog still waits for maxS. See save-reload.ts (ad7bfbd6a: 60 s grace, 2 samples 30 s apart).

## Still to do
1. Worktree has no `game-copy` junction; the queue dry-run and builds.ts check need one (remove the worktree only with the cleanup tool).
2. Copy the two repros `clouded-desimfar-save-bp` / `-travel-bp` in repros.json (an array). Steps 0-13 set up; 14 `farnpc` + 15 `recloud-npc` hold one NPC, so repeat them 3 times, with `npc_ledger mark` after each `farnpc` and `npc_ledger save` (minHeld 2 or 3) before `save_game`. Step 16 `farstate` has `held=[1-9]` and must match. Name saves Repro-*, the only names `delete_scratch` removes.
3. Jobs, each a fresh game, `"rewind": false`, queue `desimsave-rerun1-1211` with `"rewind": "off"`: base-make, base-check (1208z pins from clouded-desim-save-1208z.json; must FAIL), fix-make, fix-check, fix-noclouding, fix-noourmods, fix-travel, evidence-load.
   - base-check is meant to FAIL: set stopQueueOnFail false and say so in the note.
   - Placeholder pin for the fix: `ts3fixes.package.desimsave-1211` (name not agreed with the fix agent). A missing pin may fail the dry-run; use the 1208z pin for it and leave the file .hold.
   - Homes: `CloudedBornCheck` `recloud-in:<hex lot id>` then `recloud-poll`, home ids from `npc_ledger list`. Not checked that `recloud-in` works on a lot deferred at load; `saveload-pageone` is the other op, for one lot of its own choice. A generic loop over the held homes needs a new npc_ledger action. `pageinsave` is NOT it (freezes the checks).
   - After the page-in allow a few seconds of play: the fix makes the NPCs at once a second.
   - Clouding off: `"ini": {"Clouded.Born": 0}`; the required-switch lines in logRequire must go. `"ourMods": false` refuses `iniBase`, and steps that need ts3fixes; the save must load by `load_save`.
   - needsTol 40 is a guess: needs decay while the game runs, and a Sim made again may start with other values. If base data shows vanilla moves more, report it rather than widen it silently.
   - age_days is compared exactly: keep the check on the same Sim day as the save.
4. Evidence job: copy `game-copy/evidence-1211/CloudedFar-bp.sims3` (a folder) into Saves under a Repro-* name, refuse if it exists; no staging key was found in queue.ts. No Wayne data from before the save exists, so read back only: record present, home, household, job Culinary level 2, has a Sim after the page-in.
5. Autosave / save-and-quit: the agent has `save_game` and `quit_game`; no autosave command found.
6. Register the agent package, regexCases, dry-run, then `probe-out/queue/backlog/25-desimsave-rerun.sh.hold` in the main checkout (Write tool only), modelled on 26-fargate-rerun.sh.hold there.

## Rules
Do not disturb the 1208z chain; `git -c rerere.enabled=false`; kill only processes whose cmdline has this worktree's path; no full selftest-all or gate-check; stop at 110k tokens.
