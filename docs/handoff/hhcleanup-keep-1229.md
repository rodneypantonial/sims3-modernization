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

Third agent (2026-12-29): wiring, repros and queue written; nothing run in game.

- Agent compiles against Steam and EA 1.69, no fixes. EA package registered as `ts3agent.package.hhcleanup-keep-1229-ea169`.
- `hh_damage` / `hh_check` / `hh_forget` wired in `repro.ts`; repros `hhcleanup-keep-smoke`, `-recorded`, `-unrecorded`. Self-check ok (mutants not run).
- `hh_check` reads `hhcleanup: at cleanup saveId=yes|no played=known|unknown n=<count>` (pattern only in `hhcleanup-check.ts`; the line comes from `bugfix/hhcleanup-review-1229`, check its text before the run). `first: true` also requires one repair line per damaged household, so damage lost by save and load fails. It does not prove that the stray home pointer survived [inferred gap].
- Queue `tools/harness/queues/hhcleanup-keep-ea-1229.json` (30 min [estimate]). test-audit: no findings but old pending-ledger rows. Dry run: fails only on the placeholder fixes pin.

Left: build and register the reviewed fixes package, put it in place of `game-copy/PLACEHOLDER-...`, dry run, selftest-all, gate, run. Not written: the old-code arm and the undamaged control. `repro.ts list` crashes on an older entry without `save` (not from this branch).

Leftovers not deleted: `C:\\ts3wt\\hhcleanup-keep-1229-wire.cjs`, `-q.cjs`, `-audit.txt`, `C:\ts3wt\hhcleanup-keep-1229-edit.cjs`, `-docs.cjs`, `-loss.json`, and an IL dump in the main checkout's git-ignored `game-copy/hhk-il/` (178 MB, never commit).
