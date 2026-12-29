# hhcleanup-keep-1229: the household cleanup keeps every household with Sims

Branch `bugfix/hhcleanup-keep-1229` (from fedbcae0c), worktree `C:\ts3wt\hhcleanup-keep-1229`. Approved 2026-12-29, all households. No gate, chain, game or fold.

## Behaviour (`hhcleanupdup`, stays default ON; rules in `mods/ts3fixes/src/HhCleanupCore.cs`)
- Duplicate or null member entry: entry removed, household kept.
- No Proxy, has Sims: `Simulator.AddObject(household)`, the call `Household.Create` uses [verified, IL]. Runs before EA's `Household.Startup`. Special households are left to Startup.
- Sim in two households: kept in one: played, then normal over special, then more members, then the one the Sim points to. No whole-household fold any more: unshared members stay where they are.
- Played: `IsActive`, else the played-household sidecar (`played: open` / `ask`), since no Sim is selected yet [inferred]. Store unavailable or new save: nobody counts as played, the other rules decide; no Sim is lost either way.
- Disposed: normal households with no members (a household emptied by the step above moves its heir into its lot if the heir has no home), and the tourist one without World Adventures.
- A household that throws is kept. Log: `hhcleanup: hh=<id> "<name>" members=<n>: <what>`, 40 per load.
- Switch off: EA's own method, which still deletes them.

## Checked
- `node tools/selftest/hhcleanup/run.ts` ok. The old-rule comparison is a model of the earlier code, not the earlier code itself, and covers duplicate and missing Proxy only; the fold case has no old-code arm.
- `build-fixes.ts` with Steam and EA 1.69 (`TS3_REF_DIR`) assemblies ok, 0 unresolved. Builds in `build/ts3fixes-hhkeep-{steam,ea}.package`, NOT registered in builds.json.
- NOT run: `selftest-all.ts`, mutants, `test-audit.ts`, gate, game.

## Not proven
- That a re-added household saves, reloads and shows in the UI like a healthy one; that `Household.Members` and `Simulator.AddObject` behave this early in the load.
- A household left with only children or pets after losing a shared Sim is kept as is; what EA does with it is not traced.
- Sidecar read at cleanup time.

## Still to do
1. Damaged-save repro. Agent step that makes, in a throwaway save: duplicate entry, no Proxy (`Simulator.DestroyObject` may dispose the household, so null the `ScriptObject` proxy field by reflection), one Sim in two households, an empty household. Save, reload, list before and after. Refuse on any save not made by the harness.
2. Reuse `household_snapshot` (`tools/harness/household-diff.ts`, `list_households {include_special:true}` with `sims`) from branch `test/household-loss-1229`.
3. Queue `tools/harness/queues/hhcleanup-keep-ea-1229.json`: smoke first, then damaged arm and a plain undamaged control, new save names (`hhcleanup-keep-damaged-1229`, `hhcleanup-keep-plain-1229`), `scriptErrorsMax: 0` after the load (required before release), log regex on `hhcleanup:` with regexCases. Then `test-audit.ts` and a dry run. About 30 min of game time [estimate].
4. Register builds, selftest-all, gate.

## Damage test, WIP (second agent, 2026-12-29)
Review of decad3ab7 failed: product code is being changed on `bugfix/hhcleanup-review-1229`. Not touched here.

Done (not compiled, not run in game):
- `mods/ts3agent/src/plugin/Handlers/HhDamageHandlers.cs`: `damage_households`, registered in `HouseholdHandlers.cs`. Test package only; refuses saves other than `Baseline-SV` and `Repro-hhcleanup-keep-*`. Makes: shared Sim (played + largest other), played Sim whose home pointer names another household, duplicate entry, null entry, a no-Proxy household (bare `Household(true)` without `Simulator.AddObject` [inferred that it survives save and load]) that also has a duplicate, empty control. Needs a played household of 2+ and 4 other households with Sims.
- `list_households` gives `sims`, `strays`, `home_lot_id`, `kinds` (as `test/household-loss-1229`, plus `strays`; expect a small merge conflict).
- `tools/harness/hhcleanup-check.ts` (self-check ok): steps `hh_damage`, `hh_check {shared: once|both}`, `hh_forget {name}`. Two `// mutant:` lines, not yet run.

Left:
1. `repro.ts` dispatch (`hh_*` to `hhStep(cmd, args, ag, userDir, out)`), the three names in `LOCAL_OPS` (`reach-check.ts`), self-check in the selftest list, build the EA agent package.
2. Repros in `repros.json` (before the sweep block; save names `Repro-hhcleanup-keep-*`, check none exists), pause the clock first:
   - recorded: load Baseline-SV, `hh_damage`, save A, `load_save reload`, `hh_check once`, save B, reload, `hh_check once`.
   - not recorded (first load with the mod): `hh_damage`, save C, `hh_forget C`, reload, `hh_check both` (nothing moved, played household complete), save D, reload, `hh_check once`.
   - both: a `log_match` step on `played: |hhcleanup: ` after each reload.
3. Was the record and save ID there at Household.Cleanup: ts3native logs `played: <key>: N households read`, `... no file yet, empty set`, or `unsaved_<world>` when there was no save ID. `PlayedWorldLoad` logs the same text, so ask the fix agent for one explicit product line (save ID, store ready, households read) and put it in `logRequire`.
4. Queue `tools/harness/queues/hhcleanup-keep-ea-1229.json` (not written): job shape (asi, ini, settings, `scriptErrorsMax: 0`) from `household-loss-ea-1229.json` on `test/household-loss-1229`: smoke, recorded, not recorded, old-code arm (`ts3fixes.package.quit-sim-reset-1228d-ea169`, predates the fix, `expectFail` + `expectFailSeen`), about 45 min [estimate]. `fixesPackage` of the new arms: placeholder `game-copy/PLACEHOLDER-ts3fixes.package.hhcleanup-review-1229-ea169` until the reviewed fix is built and registered. One log regex per change (`removed null member entries`, `removed a duplicate member entry`, `made its missing link object again`, `removed a member also listed`), checked against the new product strings, with `regexCases`.
5. `gameplay-preconditions.csv` row for `damage_households`, `test-audit.ts`, dry run, PLAN.md line, selftest-all, gate. No builds registered.

Leftovers not deleted (hook refuses deletes): `C:\ts3wt\hhcleanup-keep-1229-edit.cjs`, `-docs.cjs`, `-loss.json`, and an IL dump in the main checkout's git-ignored `game-copy/hhk-il/` (178 MB, never commit).
