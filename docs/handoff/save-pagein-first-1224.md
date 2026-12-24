# Page in first, then save (2026-12-24, bugfix/save-pagein-first-1224 from 92eab4e176)

Switch `kCloudedSavePageInFirst` (Instantiator tunable, ON in build-fixes.ts). Not compiled as package, not run in game, not pushed.

## Refusal map (mods/ts3fixes/src)
- `CloudedSaveBarrier.cs` SbRun, another save running: was refused at once (also with the Save As target gone). Now waits up to 30 s (SaveGate.kTravelWaitMs), refuses only if still busy, with a notice. Gone target / travel / town move are never refused (not behind the switch).
- `CloudedSaveLoad.cs` CslSaveRefuse + `CloudedSaveGuard.cs` SgOutRefuse, lot still out: already refused every save. Now: retry ceiling 30 s (was 10 s), then SgLastTry (load beside what stands on it) before the first refusal (was only before the second), then refusal with a notice naming the lots. Completeness: kRcShort / partial keep the lot out, so it stays refused.
- Town move / trip: CloudedTravelHold.cs already pages in first (ThHold, on by default) and cancels only when stuck (SbRun kMove, BoardHook, HomeHook, EditHook). Added: notice naming the lots.
- Unchanged: SgRefuse short lot (rows already gone: refused once, then written after a full copy), SgNoScriptRefuse (same), BuSaveRefuse urns, DsBeforeSave (not this lane), SgKeepWrite unarmed copy (Rodney: once).

## Decide (Rodney)
Short lot and lot without scripts are "refuse once, then save" and do lose objects/scripts. They are not paged-out lots and no page-in can recover them; left as is. Should they refuse every time?

## Tests
- savebarrier: PASS, shape check updated for the new SbRun.
- saveguard: 292/297; the same 5 fail on the base 92eab4e176 (household refusal, test setting, next try writes, another name): base branch never ran them. Fix there first. run.ts stops at them, so its shape checks did not run.

## Open
- No new forced-failure selftests (timeout, incomplete, late success, pressed twice, move during page-in); no mutant lines.
- No game queue. Base it on harness `saveguard-fail` (page-ins refused) then `saveguard-on`, save, reload, compare object counts.
- Not built, no selftest-all, no gate-check, no PLAN.md / docs/index.md row.
- SgLastTry on the first save can double a spawn beside the page.
- A second save that waits overwrites TargetGone / save name (SgTarget) while the first is still running (the old refusal path did too).
- Native refusals (savewrite.cpp, RecordSkip) not mapped.
