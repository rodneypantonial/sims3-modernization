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

## Round 3 (stopped early at the context limit; no product code changed)
Baseline rerun at 6827c814b1: savebarrier PASS (8/8 mutants), saveguard 297/297 (mutant lines not run), clearnpc 65/65 (38/38).

### Q: can a resumed save that was gone over write wrong? YES (read in code, not reproduced). Fix first.
Path: save A (normal, file exists) is still in SbRun when save B has waited 30 s and must be written (travel/town move,
or B's target gone) -> B Enters over A (CloudedSaveBarrier.cs SbRun, `SaveGate.Enter`) and CnApply sets sCnName and
CloudedSaveGuardCore.TargetGone to B's. A resumes while B is on top:
- TargetGone=true makes Written() true for A (CloudedSaveGuardCore.cs:122), so A is not refused for a lot that is out
  (CloudedSaveLoad.cs CslSaveRefuse) and overwrites its good file. That can lose a lot or a Sim.
- GoRun / CopyRun take sCnName (CloudedSaveBarrier.cs `if (go) ea = ...`, CnCopy): safety copy of the wrong save.
- EA's write itself uses A's own `info`: the slot is not wrong.
Restoring only the name is not enough: B's run also resets sSgT0, sCnGo/sCnCopy, carry marks (CarryReset), SgDisarm.
Proposed fix (not applied, not compiled): in SaveGate `public static int Last { get { return sSeq; } }`; in SbRun, just
before `int token = SaveGate.Enter(`:

    int mine = SaveGate.Last + 1;
    string ownName = name ?? sCnName; bool ownGone = gone;
    SaveBarrierCore.Write eaWrite = write;
    write = delegate
    {
        if (SaveGate.Last != mine)
        {
            if (!mustWrite) { if (kind == CloudedSaveGuardCore.kGame) SgNotice(CloudedSaveGuardCore.kBusyNotice); return 11; }
            CnApply(ownName, ownGone);
        }
        return eaWrite();
    };

Gaps in that sketch, close them when applying: it wraps the raw write, so CslSaveRefuse/GoRun/CopyRun run before it
(a wrong-name safety copy can still be made, then A is refused); the refused A's rollback (SbRunOnce) puts pre-A re-cloud
keep data back over B's. Better: the same check at the top of the SaveBarrierCore write delegate in SbRunOnce, with the
token passed in, and skip the rollback when a newer save succeeded. Add a test with savebarrier mutant.

### Found while reading for item 1 (not fixed)
- Save pressed twice from the options menu never reaches SbRun's wait: DisposeSpread.cs:186 (DisposeSaveHook.SaveHook)
  refuses at once while another save runs, with only a log line. The player gets no notice from us. Suggest SgNotice(kBusyNotice)
  for kGame there.
- CloudedTravelHold.cs ThWait: a caller that cannot yield cancels a town move at once while a save runs (`!SbBusy() && ThAttempt()`),
  before any page-in failed. ThHold (yielding caller) waits for the save and cancels only when stuck.

### Test plan for item 1
Extend tools/selftest/saveguard (it already runs real SgRetry / SgOutRefuse / SgLastTry on a model world; knobs PageInAfter,
sSgT0): extract CslSaveRefuse + SgLotNames text from CloudedSaveLoad.cs into the compile, or move them into CloudedSaveGuard.cs.
Cases: timeout (notice names lots, 11, next save state), partial (SgHold), in just after the ceiling, second save.
SbRun itself is in no behaviour test (only the regex shape check in savebarrier/run.ts).

Items 3 (mutants), 4 (build, queue) and 5 (index, PLAN, ledger) not started.

### Note
A stale /tmp/fix.js from another session (alarm carry edit) was run in this worktree by mistake and changed
CloudedAlarmCarry.cs, CloudedAlarmCarryCore.cs, AlarmCarryTest.cs. Reverted with git checkout; nothing committed.
