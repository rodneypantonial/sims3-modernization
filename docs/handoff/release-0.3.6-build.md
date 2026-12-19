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
