# Page in first, then save (2026-12-24, bugfix/save-pagein-first-1224 from 92eab4e176)

Switch `kCloudedSavePageInFirst` (Instantiator tunable, ON in build-fixes.ts). Package compiles (TS3_REF_DIR = main checkout game-copy/assemblies), not registered, not run in game, not pushed.

## Refusal map (mods/ts3fixes/src)
- `CloudedSaveBarrier.cs` SbRun, another save running: was refused at once (also with the Save As target gone). Now waits up to 30 s (SaveGate.kTravelWaitMs), refuses only if still busy, with a notice. Gone target / travel / town move are never refused (not behind the switch).
- `CloudedSaveLoad.cs` CslSaveRefuse + `CloudedSaveGuard.cs` SgOutRefuse, lot still out: already refused every save. Now: retry ceiling 30 s (was 10 s), then refusal (SgLastTry, load beside what stands on it, stays before the second refusal only, as before) with a notice naming the lots. Completeness: kRcShort / partial keep the lot out, so it stays refused.
- Town move / trip: CloudedTravelHold.cs already pages in first (ThHold, on by default) and cancels only when stuck (SbRun kMove, BoardHook, HomeHook, EditHook). Added: notice naming the lots.
- Unchanged: SgRefuse short lot (rows already gone: refused once, then written after a full copy), SgNoScriptRefuse (same), BuSaveRefuse urns, DsBeforeSave (not this lane), SgKeepWrite unarmed copy (Rodney: once).

## Decide (Rodney)
Short lot and lot without scripts are "refuse once, then save" and do lose objects/scripts. They are not paged-out lots and no page-in can recover them; left as is. Should they refuse every time?

## Round 2 (done)
1. Per save request: CnSave only notes the name; SbRun applies it at its turn, SaveGate hands the save underneath its own back. Left: a save resumed while a second one is still on top (only after the 30 s wait ran out) reads that one's (shortcut comment in SaveGate).
2. Beside-load before the first refusal removed (could not prove no double).
3. saveguard 297/297: all 5 were stale test code, not product (3: notice moved to SgAskTell in 92eab4e176; 2: Reset() turns on kCloudedSaveRefuseShort). clearnpc had 3 stale checks too, fixed. savebarrier 8/8 mutants.

## Still open (next agent)
- Item 4: forced-failure selftests (page-in times out, lot incomplete, late success, pressed twice, move during page-in) + mutant lines. saveguard mutants not run.
- Item 5: game queue, not armed (normal save, forced page-in failure via harness saveguard-fail then saveguard-on, town move; save, reload, lot/object/Sim counts) and the docs/index.md row.
- No selftest-all, gate-check, builds.json or PLAN.md row.

## Can still refuse
Lot still out after 30 s; another save still running after 30 s; short lot / lot without scripts (once); no safety copy (once); urns (BuSaveRefuse); Sim-less NPC (DsBeforeSave); native refusals (not mapped).
