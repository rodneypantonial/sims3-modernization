# Mod-removal save test: handoff (2026-12-14)

State: the agent command is written, **not built and not run**. Repros, queues and the verdict script do not exist yet.

Done
- `save_census` (`mods/ts3agent/src/plugin/Handlers/SaveCensusHandlers.cs`), read only. `{clock:true}` returns only `minutes_run` (game minutes since the first call in this game). Fields: `alarms.by` (game class.method -> [count, household]), `alarms.ours_by`, `household_plants`, `household_plants_no_alarm`, `plants_double`, `plants[]` (state_n, progress, evaluated, alarms), `household_food`, `household_food_spoil_alarms`, `pregnant[]`, `household_pregnant_no_alarm`, `reset_household`, `reset_other`. Resets need job key `"agentArm": "sim_gone_load"`.
- `save-names.ts` taken from `test/chain-order-simple-1214`; it accepts VnInst and VnStart, self-check passes. On one old harness save it found no `Ts3Agent` name. That is one save, so the check must be repeated on the unmodded arm's save.
- The released v0.3.4 files are copied to `game-copy/rel034-ea169` and `game-copy/rel034-steam` (asi, ini, ts3fixes). The EA asi and ts3fixes and the Steam asi and ini are not registered in `builds.json`; add them with `tools/builds.ts add`. `rc-v034-*` and `earc-v034-*` are release candidates, not the released EA bytes.

Next
1. Build log: `srm-build.log` in the session scratch folder (script `srm-slot.sh` waits for the build slot, then builds into `build/assemblies-ea169` and `build/assemblies`). Fix compile errors, copy to `game-copy/ts3agent.package.save-removal-1214-ea169` and `-steam167`, register both.
2. Repros, before the first `sweep-*` entry. `repro.ts` has no variables, so one make entry per save name.
   - `save-removal-make-van`, `-v034`, `-fix`: base save `Baseline-BP` (docs/1016: holds none of our names). First step `autopilot {enabled:true, speed:"normal", dialogs:true}`, because `repro.ts` starts at ultra. Then, as in `tendskip-check`: `make_household` (couple, `empty_lot`), `switch_household`, `clock_hour` 11, `autonomy` off, `set_motive` 100. Then `garden_plant` (4 tiles), `add_platter`, `pregnancy_advance {to:"pregnant"}`, an order to tend the garden so a household Sim is busy, `save_census`, `save_game` as `SaveRm-<arm>`. All of it is a setup shortcut: label it so.
   - `save-removal-resave`: loads `SaveRm-v034`, census, saves as `SaveRm-up`.
   - `save-removal-day-lost` (v0.3.4 save without the mod): passes only if the loss shows, `household_plants_no_alarm` >= 1.
   - `save-removal-day` (all other loads): `household_plants_no_alarm` 0, `plants_double` 0, `household_pregnant_no_alarm` 0, `reset_household` 0. Both day repros: census, ultra until `minutes_run` >= 1440, census (log with a large `max`).
   - It is not known whether `add_platter` food has a spoil alarm. If the first census shows 0, food is not covered: report it, do not pass it.
3. Queue 1 (EA, then Steam twin): make-van, day on it, make-v034, removed (day-lost), kept (day, with the mod). Queue 2: resave, removed, make-fix, removed, kept. Jobs without the mod: `"asi": "none"`, `"ourMods": false`, no `iniBase`. Five loads each; a game day at ultra takes about 120 s (measured elsewhere), so about 30 to 35 min per queue [estimate].
4. Small verdict script with a self-check: per arm, names with a count before the save and 0 after the load, minus those also lost in the unmodded arm; growth step per plant against the unmodded arm; `save-names.ts` per save, with 0 `Ts3Agent` names in `SaveRm-van`.
5. `fix-repro-check.ts`, dry run, gateBranch, no gateWaived, regex cases.

Uncertain: the order in which `Sim` resets are counted against the household when the household is not set yet (an unknown one counts as household). Other hook frames than VnInst may still reset Sims in the fixed arm, so `reset_other` is reported, not gated. The birth alarm exists only for one game minute, so this test does not cover its loss.
