# v0.3.6 build handoff (2026-12-19, merge step done, builds and queues open)

Branch `release/0.3.6`. Nothing pushed, nothing registered in builds.json, no game started.

## Done
- Cherry-picks: 9368a37540 and 5d672d4204 (npcstallend household 12 sim-hours; conflicts PLAN.md, docs/51 only; CHANGELOG text dropped), c32c48d12b and d112413a74 (EIP 0 stubs; conflicts ts3native.cpp, docs/67, PLAN.md, icguard run.ts).
  - ts3native.cpp: kept the `icguard.inl` include, dropped the clouding `treedrop.cpp` include. docs/67: kept section 51 to 51.4, dropped clouding sections 49 and 50.
  - d112413a74 needs the detector commit c1cdeae04e (IcTrap for 9 other externs, docs/67 51.3); it is NOT taken. `tools/selftest/icguard/run.ts` has its trap checks removed (`node tools/selftest/icguard/run.ts` = 0 mismatches). Docs 51.3 text is in docs/67 though and describes IcTrap: trim it or take c1cdeae04e.
- Merge of c7836648c9 (87cf3a8afe). Conflicts: PLAN.md (both lists), hookbodies/allow.txt (kept both), CheckLiveMap.cs (kept his rows).
- ts3native version line 0.36.371-v036rc1 (candidate is at 0.36.370; not in registry, reserve it before merge).
- Steam asi built: `native/ts3native/out-v036/ts3native.asi` (+ ini), native selftest ok, log `native/ts3native/out-v036-build.log`.

## Open (in this order)
1. Reviews running when this was written: PR table (28 PRs, the 2 hook-body allowances "not yet reviewed" in `tools/selftest/hookbodies/allow.txt`) and the defaults audit vs 06fe70f0b (kClouded*, Born, savestackmap). Apply their OFF decisions in `tools/setup/build-fixes.ts` tuning and `native/ts3native/ts3native.ini`, then rebuild.
2. EA asi: `cl /nologo /LD /O2 /MT /W4 /WX /DTS3A_TABLE /Foout-v036-ea\ /Feout-v036-ea\ts3native-ea169.asi ts3native.cpp /link /DLL kernel32.lib` from native/ts3native (vcvars32; BelowNormal priority); EA ini: `node tools/ea-ini.ts --out native/ts3native/out-v036-ea` (rc ini).
3. ts3fixes package: `node tools/setup/build-fixes.ts --tag v036rc1` (Steam + EA as the npcstall handoff did), ts3agent via `node tools/harness/build-agent.ts`. Stage to `game-copy/v036rc1-steam167` and `game-copy/v036rc1-ea169` (`node tools/stage-build.ts`, then `node tools/asi-selfcheck.ts <folder>`).
4. builds.json: `node tools/builds.ts add ... --name ...`, then `check` each. Do NOT run `register --lineage` with repin: use `--no-repin` so rc1219d queues keep their pins.
5. Assert in the PACKAGES: all 37 kClouded* false, `[Clouded] Born=0`.
6. Queues (tools/harness/queues, new files `*-v036rc1.json`, dry-run each with `node tools/harness/queue.ts <f> --dry-run`): Steam = smoke, npcstall household job, household play (model: household-on-1215-ea.json), save/reload/remove-mod (models: save-removal-all-1214-steam.json, save-matrix-v035-saves-1214.json); EA = smoke (v035-final3-smoke-1214-ea.json) + household-on-1215-ea trimmed. Each job: read back `ts3native 0.36.371-v036rc1` and Clouded OFF; add regexCases (match = this version, noMatch = another build).
7. Chain scripts and the Lenovo note with the exact start command (docs/handoff). Do not start.

## Update (defaults pass, 2026-12-19)
- OFF now in Instantiator.cs and build-fixes.ts (117 switches, Hh twins included): all switches of PRs #1102 1106 1109 1110 1111 1112 1117 1123 1125 1126 1127 (taken from the PR commits' diffs), forcedtraitroom(+hh), butlerfridge(+hh), movefinishhh, culinarydiscount(+hh, hook-body allowance for RhHhCostHook.CostHook is only [inferred], no IL read: swap fix-up off), and 3 household snap twins (blockeduse, reachuse, reachuse2: snap = teleport).
- 190 switches ON that are new since 06fe70f0b remain (117 are Hh / Household twins); the list is the effective value (build-fixes.ts TUNING_XML wins over the C# default). Clip twins (stairobjpasshh, rhexitsharehh, socialjigclip, tendclip, unstuck, reachmore) kept ON: clip is a route, not a position jump; Rodney accepted 12-16; household proof still wanted.
- Fixes.cs: "never household Sims" comments reworded (Hh twin covers them); straycap comment fixed.
- NOT done: ts3native.ini / savestackmap default (no hit in native, mods, tools sources: find it), kClouded*/Born check in packages (source: 37 kClouded* false), builds (Steam asi out-v036 is older than this commit: rebuild ts3fixes), builds.json, queues, chain, Lenovo note, PLAYERS.md lines for the changed defaults.

## Build + queues (2026-12-19, build agent)
Sets `v036rc1-steam167` and `v036rc1-ea169`, lineage `release-v036`, registered with `--no-repin` (rc1219d rows untouched). Nothing pushed, no game started.
- savestackmap: ts3fixes managed switch (`Fixes.cs` case "savestackmap": false, no `ts3native.ini` key, no native code), default OFF, no TUNING_XML row. Not in v0.3.5 (06fe70f0b has no SaveStackHooks.cs). No change needed. far-sim: no kFar* tuning ON, no ini section.
- Steam asi `native/ts3native/out-v036` was NOT stale: native/ source and ini are identical to the commit it was built from (40d941bd33), version string present; reused.
- Read-back (`node tools/harness/v036-verify.cjs <set>` run from the worktree): 37 kClouded* False, ini `[Clouded] Born=0`, kMoveFinishHh False, build tag v036rc1, asi version string, both sets OK.
- refs-resolve-check (needs main's game-copy): 0 unresolved.

### Repeatable build steps (rerun after a rebuild; bump the tag or reuse and re-add)
All from this worktree; BelowNormal priority; `TS3_REF_DIR` = main checkout `game-copy/assemblies`.
1. `TS3_REF_DIR=<main>/game-copy/assemblies node tools/setup/build-fixes.ts --tag v036rc1` (one package for both editions), then `node tools/static/refs-resolve-check.ts build/Ts3Fixes.dll --src mods/ts3fixes/src --game <main>/game-copy/assemblies <main>/game-copy/simler90/ref`.
2. `node tools/harness/build-agent.ts` (build/ts3agent.package).
3. Steam asi: `native/ts3native/build.cmd out-v036` (needs vswhere on PATH; the earlier build was run by hand). EA asi: vcvars32, then from native/ts3native `cl /nologo /LD /O2 /MT /W4 /WX /DTS3A_TABLE /Foout-v036-ea\ /Feout-v036-ea\ts3native-ea169.asi ts3native.cpp /link /DLL /MAP:out-v036-ea\ts3native-ea169.map kernel32.lib`; then `node tools/ea-ini.ts --out native/ts3native/out-v036-ea` and use `ts3native-ea169-rc.ini`.
4. Copy flat into `<main>/game-copy` as `ts3native.{asi,ini,map}.v036rc1-{steam167,ea169}`, `ts3fixes.package.*`, `ts3agent.package.*` (same package for both editions).
5. builds.json: `node tools/builds.ts add <file> --name <n> --commit <c> --lineage release-v036` for asi and ts3fixes (add cannot take ini or ts3agent: those four rows were appended to docs/data/builds.json by hand, kind ini / ts3agent, sha256 only), `node tools/builds.ts register <set> --lineage release-v036 --no-repin`, `node tools/builds.ts check <file> --expect <name>` each (all 8 OK).
6. Queues: `node tools/harness/v036-make-queues.cjs 0.36.371-v036rc1 v036rc1` (repins from the models, adds version, Clouded / kMoveFinishHh / kSaveStackMap read-backs as logRequire, logForbid and regexCases), then `node tools/harness/queue.ts <file> --dry-run`.

### Queues (dry-run clean, exit 0)
- `tools/harness/queues/v036-steam-rc1-0306.json`, Steam ~60 min: v036-smoke-steam (11), v036-hh-stairlanding-steam (14, highest risk: household stair/lane twins), v036-npcstall-venue-steam (22, npcloopexit-venue repro), srm3-make-fix-steam (8) + srm3-day-fix-removed-steam (8, mod removed, vanilla job).
- `tools/harness/queues/v036-ea-rc1-0306.json`, EA ~30 min (Lenovo): v036-smoke-ea (11), v036-hh-stairlanding-ea (14), v036-hh-privacyshoo-ea (10 est).
- Start (from this worktree, after TS3W.exe has exited, Bin state apex): `node tools/harness/queue.ts tools/harness/queues/v036-steam-rc1-0306.json` and `... v036-ea-rc1-0306.json`. Lenovo note: docs/handoff/release-0.3.6-lenovo-ea.md.
- Not covered: household 12 h NPC stall cut (no repro exists), butler fridge, forced traits, culinary discount (off), most of the 190 new ON switches (only stair/lane/privacy twins), Steam hh-rhexitsharehh and stairobjpasshh proof jobs, EA save matrix, timing.

## Status after the coordinator message (2026-12-19)
- The sets `v036rc1-steam167` / `-ea169` above are a COMPILE PROOF only, not the release set: reachuse2 and fireclip can snap household Sims (RaScope passes false, ReachAssist.cs:111); the fix is on `bugfix/reach-snap-household-1219`. After it is merged here: run the repeatable build steps above with a new tag (e.g. `v036rc2`; rc2 needs the ts3native version line bumped only if native changes, the tag is in the ts3fixes tuning XML), register with `--no-repin`, rerun `node tools/harness/v036-make-queues.cjs <ver> <tag>` (it writes the file names v036-*-rc1-0306.json; rename or edit the `out` map), dry-run, and verify with `v036-verify.cjs` (its tag check is hard-coded to v036rc1: edit).
- Dalexlol PR defaults (11 PRs) and the other ON switches may still change: rebuild then.
- Rodney approved for v0.3.6: incremental selftest, no mutation records.

## Defaults pass 2026-12-19 (agent "merge + defaults", head after commit f133b5c5fa)
- Merged (no conflicts): master 3b8d09d6b3, reach-snap-household-1219, hh-scope-partner-stage-1219, docs/snap-followup-1219. Defaults commit f133b5c5fa: 99 switches changed in Instantiator.cs + build-fixes.ts (same values), comments in Fixes.cs, a10.cpp log text, 4 offload queue regexes.
- Trial build ok (`build-fixes.ts --tag v036rc2trial`, refs 0 unresolved), not registered.
- NOT done (context): merge bugfix/npcstall-linked-order-1219 @1ac930047e and bugfix/showerpee-household-1219 @b84d7ff659; showerpeehh + showerpeeplanhh must go ON (Rodney 12-19; docs/1024 exception note, docs/686, docs/2030 text; newbornparentltrhh ON in docs/2030); read ShpNote/ShpPush and report when they act and whether Take Shower can displace a player order; give v036-make-queues.cjs / v036-verify.cjs a self-check or NO_SELF_CHECK entry; docs/1024 "UnseenFallback.cs:1216-1233" text not found in this tree (grep empty): check the hh-scope branch/master doc; moveflagkeep left OFF (undecided); then rebuild rc2 and register --no-repin.

## Handoff 2026-12-19 (merger "rc2 merge", stopped at context cap; nothing built, nothing pushed)
Head: see `git log` on release/0.3.6. Merged (own commits): npcstall-linked-order-1219 @1ac930047e (clean), showerpee-household-1219 @b84d7ff659 (PLAN.md only), newborn-mother-only-1219 @2097fc8e49 (conflicts PLAN, docs/2030, Instantiator, build-fixes: kept release ON defaults, newborn text; a conflict-marker commit was fixed by 2161b56deb), hookbodies-v035-1219 @bf2ec9b31b (clean; allows MountHook without a kept body, NOT approved by Rodney, rc2 test only).
Done: showerpeehh + showerpeeplanhh ON (Instantiator.cs, build-fixes.ts, Fixes.cs comments, docs/1024 exception, docs/686); hookbodies --base=v0.3.5 PASS (13 kept, 32 allowed, 0 changed); culinarydiscount allowance verified by call graph (probe-out/yield-q.ts); previous merger's selftest-all (pid 45104) killed. Gate-checks of npcstall and showerpee started (probe-out/gate-*-v036.out, GATE_LOG), may still run.
Open: (4) v036-make-queues.cjs / v036-verify.cjs self-check or NO_SELF_CHECK; (5) docs/1024 has no UnseenFallback.cs:1216-1233 text (grep empty on release, master, hh-scope branch: nothing to correct); docs/2030 line about newbornparentltrhh fixed by the newborn merge; docs/686 newbornparentltr text check; (7) builds tag v036rc2 (Steam + EA, steps above, --no-repin), ini check (AutShadow Enabled=1, Born=0, Kinds=2, DoorMemoX=3, WaterScanTable=1, no clouding/far-Sim), repin queues + dry-run; (8) s3-release-notes-0.3.6/v036-final-switches.md; (9) incremental selftest-all, gate-check; `agent-merge.cjs finish` for the 4 branches refuses until pushed to dev (no push allowed this task).
Note: showerpeeplanhh acts only with showerpeeplan (OFF), so effectively only showerpeehh does anything.
