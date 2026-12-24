# Page in first, then save (2026-12-24, bugfix/save-pagein-first-1224 from 92eab4e176)

Switch `kCloudedSavePageInFirst` (Instantiator tunable, ON in build-fixes.ts). Package compiles (TS3_REF_DIR = main checkout game-copy/assemblies), not registered, not run in game, not pushed.

## Refusal map (mods/ts3fixes/src)
- `CloudedSaveBarrier.cs` SbRun, another save running: was refused at once (also with the Save As target gone). Now waits up to 30 s (SaveGate.kTravelWaitMs), refuses only if still busy, with a notice. In SbRun, gone target / travel / town move are never refused (not behind the switch). The options menu's early refusal (SbOptionsRefused) has no gone-target case on purpose: it runs before EA's name dialog and delete (Round 12).
- `CloudedSaveLoad.cs` CslSaveRefuse + `CloudedSaveGuard.cs` SgOutRefuse, lot still out: already refused every save. Now: retry ceiling 30 s (was 10 s), then refusal (SgLastTry, load beside what stands on it, stays before the second refusal only, as before) with a notice naming the lots. Completeness: kRcShort / partial keep the lot out, so it stays refused.
- Town move / trip: CloudedTravelHold.cs already pages in first (ThHold, on by default) and cancels only when stuck (SbRun kMove, BoardHook, HomeHook, EditHook). Added: notice naming the lots.
- Unchanged: SgRefuse short lot (rows already gone: refused once, then written after a full copy), SgNoScriptRefuse (same), BuSaveRefuse urns, DsBeforeSave (not this lane), SgKeepWrite unarmed copy (Rodney: once).

## Decided (Rodney)
A short lot or a lot without scripts refuses the save once, then it saves with a safety copy. Question closed.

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

## Round 4 (stopped at the context limit)
### Item 1 fixed (overlapped save)
A save gone over (SaveGate.Last != its token) is refused if it can be, with the busy notice; travel / gone-target / town move are
judged with their own name, TargetGone, MoveCancels and sSgMove. A refused one is not redone, writes no rows of its own and does
not roll back a newer good save's keep data. Test: tools/selftest/savebarrier/SaveOverlapTest.cs (real SbRun..SbRunOnce, two
threads). Before the fix 6 checks failed; after: ok, 6/6 mutants; savebarrier 8/8. saveguard 297/297 (31 shape), clearnpc
65/65 + 38/38, travelhold 17/17 (22 shape; three of its/our shape regexes were stale or followed the new signatures).
ts3fixes compiles. NOT run: selftest-all, the `// mutant:` header lines (gate-check --run-mutants), saveguard mutants.

Still open: a never-refused save (travel, town move, gone target) gone over by another one keeps the state above only; the other
save's run has reset sSgT0, carry marks (CarryReset), sCnGo/sCnCopy, sSbPagedIn and the native arm (SgDisarm). No test or fix.

### Item 2 not started (options menu, DisposeSpread.cs:186)
Why the line is there: a refused save must do no pre-work, else its tail (BuSaveDetach, SaveThaw, FarSaveDone) undoes the running
save's. So wait there, before the pre-work: move SbRun's wait loop into `SbWait(kind, t0)`, and replace line 186 with
`if (SbOptionsRefused()) return false;` = busy and not Ignored(false, SgSaveKind()) -> wait if kCloudedSavePageInFirst -> still
busy: SgNotice(kBusyNotice), true. Put both right above SbRun so SaveOverlapTest can use them. Check the savebarrier shape check
'options prefix' and the gate regex, which name the current lines.

### Item 3: no code change proposed (read, not run)
ThWait has two callers, the trip out (BoardHook, returns early for move) and Edit Town (EditHook). No town move goes through it:
the town move is SbRun -> ThTry -> ThHold. A ThWait caller that cannot yield does cancel that trip / edit while a save runs, before
any page-in; both hooks answer at once, so there is no place to hold them (not invented). ThHold for a town move waits for the
running save with Simulator.Sleep; from a caller that cannot yield that would throw and cancel before a page-in (whether EA's
move save can be such a caller: not checked).

## Round 5 (analysis only: context limit; no code or test changed, nothing run)
Read in code at b700f416f3, not reproduced. "A" = the never-refused save underneath, "B" = the other one.

### The five states
| State | Harm | Fix (not applied) |
|---|---|---|
| sSgT0 (wait start) | B's SgBegin zeroes it: A's next SaveRetry sees `TickCount - 0`, the ceiling is over at once; B's later value can also shorten A's wait. A lot still out is written: LOST | per-save copy, restored after every yield (below) |
| carry marks (sCarry, native) | B's finally runs CarryReset (also when B throws or is refused mid-settle) while A's carried lots are still out and A has not written: LOT LOST. A copy cannot restore native marks | `if (!SaveGate.Shared()) CarryReset();` in SbRunOnce's finally, and `&& !SaveGate.Shared()` in CarryOn(). Marks stay until the last save; a save beside another pages everything in |
| go / copy flags | SbRunOnce holds them in locals, but DsBeforeSave resets sCnCopy/sCnGo/sCnWarn/sHhb*/sRp*/sHhbGame BEFORE its drain yield (DesimSave.cs:529-548, 563) and after it only sets them true. B in the drain leaks `copy` into A: A runs CnCopy and writes NOTHING (trip save lost, move cancelled). `there = !TargetGone` (CloudedSaveBarrier.cs, after DsBeforeSave) reads B's too: gone-target A with copy = true writes nothing, file already deleted | move that reset block to after the drain (check DsHouseholdSave(false) does not fill sHhb*/sRp* first), re-apply own name/gone/move there; capture `var lostNow = sCnLostNow;` next to go/copy for the GoRun lambda |
| sSbPagedIn | only the `save-report:` log line: harmless | own copy through the yield helper |
| native arm (Carry 12/13) | SgKeepWrite / CnCopy arm right before EA's call inside write(), no yield between (check DsWriteLinked, FcL1SaveWrite): B cannot disarm A. But B throwing between its arm and EA's call leaves a stale arm (can be copy-only = A writes nothing) | re-arming not needed (A arms later itself); add SgDisarm() just before `return write();` |

### Two more, same cause, not in the list
- sSgMove: B sets it false; A mid-SgRetry then skips SgLastTry (`travel || sSgMove || sThLast`): town move / gone target written with a lot out, LOT LOST. Restore with the others.
- Round 4 bug: when B is the upper save and A resumes first, A's own() applies A's name/TargetGone/MoveCancels and B's own() returns early (Last == token), so B is judged by A's. Fix: in `own`, mustWrite ALWAYS re-applies (CnApply + MoveCancels), before the Last check. run.ts mutant anchor `if (!mustWrite)\n                {` then needs updating.

### Proposed mechanism for "own copy"
`SbSleep(uint n)` in CloudedSaveBarrier.cs inside the cut-out block: remember sSgT0, sSgMove, sCnName, TargetGone, MoveCancels, the flags, sSbPagedIn; `try { Simulator.Sleep(n); } finally { restore }`. Use it at every yield of a save: CloudedSaveGuard.cs:553 (SgRetry), DesimSave.cs:563 and :101 (DsWait), CloudedBorn.cs:1880 and :2929, CloudedSliced.cs:577, CloudedRecloud.cs:2799, DvRecheck's waits (find them). Works whether B finished, is still running or threw, both directions. Not for carry marks (rule above). saveguard and clearnpc extract these files: they need SbSleep in their stubs or the helper must sit in a file they compile.
Test first: SaveOverlapTest's SbPass stub yields through SbSleep (OnSleep = start B); give the stubs real sSgT0 / sCnCopy / CarryReset effects and check A sees its own after a finished, a running and a throwing B.

### Item 2 (options menu): not started, the change above under "Item 2 not started" stands.
### Item 3 (answered from round 3/4 reading, no new check)
EA town-move save reaches SbRun -> ThTry -> ThHold, not ThWait. Whether its caller cannot yield is still NOT checked. If it cannot, ThHold's Simulator.Sleep wait would throw and cancel before a page-in; it could only be held before EA calls the save (the move's own task, MoveHook).
### Item 4: nothing rerun this round; round 4 numbers stand. selftest-all not run.
### For bugfix/short-lot-repair-1224
Merge the tip of this branch (code = b700f416f3; later commits are docs). It is not final: the fixes above are missing.

## Round 6 (WIP: code written, tests not updated, do not fold)
Design: `SaveRun` (CloudedSaveGuardCore.cs), one object per save or travel hold, old names are accessors. SbRun / ThHold / ThWait-direct make their own; every `Simulator.Sleep` in the save files sits in `using (SaveRun.Yield())`. Also in code: no carry / CarryReset while `SaveGate.Shared()`, `SgDisarm()` before `write()`, `sThMoveCancel` written by a move only, save numbers from `SaveRun.Saves`.
Run: `savebarrier/run.ts` only: "save overlap FAIL 2" (travel save gone over keeps own state; town move under travel save). Expected cause, not confirmed: SaveOverlapTest.cs still has plain statics for sCnName/sSgMove/... and its SbPass yields without `using (SaveRun.Yield())`. Package compile NOT done. saveguard, clearnpc, travelhold, selftest-all NOT run.
Left:
1. SaveOverlapTest.cs: replace the model statics with accessors onto SaveRun.Cur; yield inside `using (SaveRun.Yield())`; add rows: wait start, carry marks (CarryReset clears sCarry), go/copy with a yield inside DsBeforeSave, sSgMove, stale native arm when B throws, A first, B first, B throws, three stacked.
2. run.ts: mutants "keeps the other name" / "other MoveCancels" / "gone-over" anchors are gone (`CnApply(ownName...` removed, `if (!mustWrite)` now ends `return mustWrite;`). New mutants: drop Shared() in CarryReset, drop SgDisarm, drop `using` in the stub's yield.
3. run.ts check: no new mutable `static` sSg/sCn/sSb/sHhb/sRp/sTh field in CloudedSave*, ClearNpc, DesimSave, CloudedTravelHold, CloudedCarry outside SaveRun (allowlist the process-wide ones), and no `Simulator.Sleep` there without `SaveRun.Yield()`.
4. Other tests may need stubs for SaveRun (compile CloudedSaveGuardCore.cs) and for SaveGate.Shared in CarryOn.
5. Item 2 (options menu, DisposeSpread.cs:186): not started.
6. Item 3 (town-move caller): no code needed, [inferred] it can yield: EA's SaveGameForWorldMove shows a prompt, and SaveGameSynchronous sleeps (docs/51 I-1213-8). Not read in EA's caller itself.
No background runs alive.

## Round 7
Done: ts3fixes compiles (ba91ef5140). Save overlap test rewritten: `savebarrier/run.ts` PASS, shape 19, mutants 8/8 and overlap 18/18. The 2 old failures were the test (plain model statics, yield without `SaveRun.Yield()`); no product change needed for them.
Not covered by a test: `sCnGoRes`, `sCnWarn`, `sSgSaved`, `sCarryRedo` per-save; `if (move) sThMoveCancel` only by the shape check.
Left, in order:
3. Check in savebarrier/run.ts: no new mutable static sSg/sCn/sSb/sHhb/sRp/sTh field in CloudedSave*, ClearNpc, DesimSave, CloudedTravelHold, CloudedCarry outside SaveRun (allowlist the process-wide ones); no `Simulator.Sleep` there without `SaveRun.Yield()`. Also look at `new ScriptCore.NativeYieldingCall` (CloudedCarry.cs:112): a yield without `SaveRun.Yield()`, not checked whether it can hand control to another save.
4. saveguard, clearnpc, travelhold with all mutants (not run since the SaveRun change; anchors or stubs probably stale). Then selftest-all.
5. Options-menu second save (DisposeSpread.cs:186): wait before the pre-work, message if refused. Not started.
Build: `TS3_REF_DIR=<main checkout>/game-copy/assemblies node tools/setup/build-fixes.ts`. No background runs alive. Nothing pushed.

## Round 8 (stopped at context limit)

**NOT ready to merge by short-lot-repair-1224:** ts3fixes builds, savebarrier and saveguard pass, but clearnpc and travelhold are red.

Done: item 3, commit f5c7eef273. savebarrier PASS (shape 21, mutants 8/8, overlap 18/18). build-fixes exit 0. saveguard exit 0. No separate mutants added for the two new shape checks.

| Wait in a save run | Another save can run | Verdict |
|---|---|---|
| `Simulator.Sleep` in CloudedSave*, ClearNpc, DesimSave, TravelHold, Born, Recloud, gates (all wrapped) | yes | ok, state in SaveRun; now a shape check for the save files |
| `SimpleMessageDialog.Show` in DsRefuse | yes (dialog open past SaveGate 60 s, or a must-write save) | fixed: wrapped; `sCn.Tell()` and `DvClear()` only if no later save was numbered |
| EA instantiate in DsBuild | [inferred] yes, outfit wait | fixed: wrapped |
| `NativeYieldingCall` (CloudedCarry.cs:112) | no | not a wait: ctor stores the handle, Dispose releases it [verified, decompiled ScriptCore] |
| EA's `SaveGameOrig` native call | no | [inferred] returns a plain uint, no yield handle |

Red now (not compared with aa560ce70e, so which are older is unknown):
- clearnpc: 'going on is not refused and runs through GoRun'; 'announced only after the dialog that says so was shown...' (likely my `saves == SaveRun.Saves` edit: update the anchor); 'no sleep where it aborts the game' (check against the DsBuild/dialog wraps). Wiring mutants 38/38.
- travelhold: 'a refused town move save stops the move'; 'a caller that cannot wait gets one attempt'. Likely SaveRun-era anchors.
- The clearnpc shape fix is probably 7b0bae6d46 (branch bodiless-sim-keep line, "Three selftests red ... follow their code again"), not 6b4057311c: that one touches only unloaddesim. Check and take it.

Left: item 4 (above), item 5 (options-menu second save), tests for `sCnGoRes`, `sCnWarn`, `sSgSaved`, `sCarryRedo`, `sThMoveCancel`, then docs, registration, gate-check. selftest-all not run. No background runs alive. Nothing pushed.

## Round 9

**ready for short-lot-repair-1224 to merge, at dcfb530d12.** clearnpc (shape 65/65, wiring mutants 38/38), travelhold (17/17, shape 22), savebarrier (mutants 8/8, overlap 18/18) and saveguard pass. All five red checks were stale anchors on the SaveRun code; four were red at aa560ce70e, the dialog one since f5c7eef273. travelhold/saveguard `// mutant:` lines not run (fold only).

Done since: item 5 (options-menu second save waits, SbOptionsRefused; 63b044731b), per-save row and move-flag tests (96b499a178, overlap mutants 26/26, savebarrier 8/8). clearnpc, travelhold, saveguard pass on it.

Left (stopped at context limit):
1. tools/harness/queues/save-pagein-first-1224.json is WIP: dry run exit 2. Register game-copy/ts3fixes.package.save-pagein-first-1224 (main checkout, sha256 a7b514142b6d6fc0a0da855a19f494abd4f8e1783d1e1209047f204f552b4f2f; `builds.ts add` for ts3fixes wants `add -`), repin asi/ini to thirdfold1223t-steam167 and fix the logRequire version regex and regexCases with it, dry-run again. Also P pending-ledger rows from other branches block it. Repro text still says "10 s ceiling" (now 30 s).
2. docs/index.md line, PLAN.md row, fix-ledger row, static review and pre-mortem sections, gate-check. selftest-all not run.
3. Read only, not fixed: SbRun computes mustWrite before `MoveCancels = move`, so a town move beside a running move save may read the old flag (very unlikely).
No background runs alive. Nothing pushed.

## Round 10 (2026-12-24, WIP, stopped at the context limit)

Stale town-move flag:
- Suspected read of `MoveCancels` before it is set: refuted [verified, code]. `mustWrite` uses `Ignored(travel, kind)`, which reads no flag, and each save has a new `SaveRun`.
- A related race was real in code (not reproduced): the static `sThMoveCancel` was shared by two town-move saves. EA shows its save-failed dialog inside `SaveGameSynchronous` before `TriggerTravelToOtherWorld` [verified, decompiled], so the other save could overwrite a refused save's flag and the move went on unsaved. Needs two town moves at once.
- Fix: `SaveRun.MoveCancel`, found by MoveHook through the game task (`MoveBegin` / `MoveTake`, cleared by `ThReset`).

Results on this WIP: savebarrier PASS (mutants 8/8, overlap 29/29, shape 22); travelhold 17/17, shape 22 (`// mutant:` lines not run, fold only; same for saveguard).

saveaudit: stubs were stale since the SaveRun change (g22-redo did not compile). Updated, NOT yet green: stops at run.ts:158, mutant anchor `SbAlive(); Simulator` is gone from the flush method. Fix the anchor, then check the later cases (f1, f2 stubs were rewritten and have not run).

Left: saveaudit, recloud selftest (cuts SbRun or names it; not run), package build and register, queue dry run, docs/index.md, PLAN and ledger rows, review and pre-mortem, selftest-all (started once, stopped, no result), gate-check.

## Round 11 (2026-12-24)
- saveaudit green, 156 PASS, 0 FAIL (37cbad08cb). For the fold with bugfix/save-trip-hold-1222, which also edits tools/selftest/saveaudit/run.ts: SaveRun stub in g1stubs; no-alive, reset-retry, SB_RUN_ONCE anchors; bu-attach checks sSgAskUrn; new bu-told; keep-travel stubs and the unarmed ordinary save refused once; SwKeep rule follows d1cba62538.
- recloud selftest: 205/205 mutants caught, exit 0.
- Package ts3fixes.package.save-pagein-first-1224 built from 37cbad08cb source, registered (lineage save-pagein). Queue repinned to thirdfold1223t-steam167, dry run exit 0.
- short-lot-repair-1224 merged dcfb530d12, so it lacks the town-move race fix until the fold.
- The `// mutant:` lines of saveguard and travelhold are fold-only and were not run.
- NOT run (context limit): selftest-all, gate-check, game.

## Static review
Delegated read-only review of 92eab4e176..HEAD (mods/ts3fixes/src): result not yet recorded here.

## Pre-mortem
- A lot that cannot page in keeps the player waiting 30 s, then refuses: the notice must name the lot.
- A new static per-save field added later is shared by two overlapping saves (the town-move flag was one).
- A new wait in a save path not wrapped in SaveRun.Yield lets a resumed save read the other's state.
- Two town moves at once: the race fix is checked offline only; the game queue has no town-move or options-menu step.
- An EA save path that ignores the result (trip, town move) writes despite a refusal: those rely on the copy.

## Round 12 (2026-12-24, rule-review minors)
1. Fixed. An overlapped save never clears the shared direct-save list: `!SaveGate.Shared()` at SbRunOnce's refusal and finally, and at DvBeforeSave's first clear (the same fault at arm time). A save that arms nothing (travel) no longer skips Sims a save underneath armed. Matters only with `kDirectSimSave` (OFF).
2. No behaviour change, review premise refuted [verified, decompiled OptionsModel.SaveGameSynchronous]: EA deletes the target (`GameUtils.DeleteSaveFile`) after its name dialog, inside SaveOrig. SbOptionsRefused returns before SaveOrig, so nothing is deleted. Comment added.
3. Fixed. SaveGate is a list of every save inside, not two deep; Shared() holds at any depth.
Checks green: savebarrier (mutants 8/8, overlap 32/32, shape 25), directsave 38/38 (its anchors followed item 1; one was already stale since `SgDisarm()`), saveguard, clearnpc, travelhold, saveaudit 156. ts3fixes compiles.
Build: ts3fixes.package.save-pagein-first-1224b (sha256 f23e2f88cc6cc06a8797d38e1d604e08c9a286481cad0deb51b26401518055f3, commit af83b56e4a), queue repinned. Dry run exit 0: only P pending-ledger rows of other branches.
Not done: the `// mutant:` header lines of saveguard and travelhold (not run, no new lines written). selftest-all, gate-check, game not run. No background runs alive.

## For the merger
The review found the travel hold covers the boats risk I-370-78-boats1224 (docs/51) for travel out, trip home and town move when the hold is on. At the fold the row can be narrowed to "hold off or gone target".

## Review fixes (2026-12-24, stopped at the context limit)
Done: 15 stale `// mutant:` anchors rewritten (CloudedSaveBarrier.cs 8, CloudedSaveGuard.cs 6, CloudedTravelHold.cs 1); each new `from` matches exactly once. None deleted. Comment-only change. NOT run: no mutant and no selftest, so "killed" is unproven.

Done 2026-12-24 (items 2 and 3): finding 3 confirmed. A throwing SgOut() was caught without naming the exception and refused every player save (only the generic "did not page in" line); SgRefuse and BuSaveRefuse could throw through to EA. All three now refuse once, then write after a full copy (CloudedSaveGuard.cs SgChecked, SgOutChecked, SgCheckThrew); a good check or a world quit resets it. Switch test for kCloudedSavePageInFirst added. householdexempt wiring anchor updated to the new retry line. Selftests pass: saveguard 308/308 + 31 shape, saveaudit, savebarrier, householdexempt, cloudinggates, travelhold, clearnpc.

Still owed:
1. Run the mutants: the 15 rewritten anchors and the 4 new ones in CloudedSaveGuard.cs. run-mutants.ts refuses without TS3_SELFTEST_FULL=1 (merger only). Checks: savebarrier/run.ts, saveguard/run.ts, travelhold/run.ts.
2. Four older CloudedSaveGuard.cs mutant anchors match twice (same at eae31e200f): retried lot not noted for re-cloud, an older native is asked for saved ids, an unarmed copy is refused at every save, the next save does not disarm. Check against the runner.
3. Compile the mod, selftest-all, gate-check, re-review, game run.
CloudedSaveGuard.cs near 293 was left alone (open question for Rodney).

## Re-review fixes (on top of 22392e22cc)
Done: items 1-6 of the re-review (thrown out list and trips, refusal kept across a throw, warning on every unchecked write, true
notice text, mutant anchors, a hold save no longer counts as a good urn check). Selftests green: saveguard, travelhold,
savebarrier, saveaudit, householdexempt. Not run: mutants (the new `// mutant:` lines are unproven), selftest-all, gate, game.
Limit: a vacation travel save cannot be refused by EA, so a failed safety copy there is written with a warning, as before.
Next: full selftest and merge by the merger.

## Out lot: refuse once, then allow with a copy (Rodney 2026-12-24, replaces 2026-12-13 "refused as long as it is out")
Rule (CloudedSaveGuard.cs SgOutRefuse, SgOutLetGo, SgKeepWrite): the retry and page-in run at every save first. Still out: the
player's save is refused once per lot with a warning naming it; the next one is written after a full copy of the old save and warns
every time. No copy possible or copy failed: refused at every try. A background save is refused until a player save asked. Trips and
town moves have their own permission (sSgOutHeld). Unknown count (lot 0) and a lot half in or half dropped are never let go. A load,
or a quit, forgets it. Trip with no possible copy: goes with a warning, as before (same decision as the urn case).
What the new save holds for such a lot [inferred from code comments and logs, not game-checked]: the lot as it is in memory, so
empty (or the part that loaded); its saved objects, and urns or Sims standing only in the lot's saved content, are not in it. The old
content stays in the safety copy. A re-cloud lot also keeps its page in our sidecar.
Option, not built: kCloudedCarrySave already writes a save-load deferred lot's saved content unpaged (docs/1001); a lot that is
still out here is one the carry did not take. Extending it to this case would keep the content in the new save.
Checks: saveguard 325/325, travelhold 17/17, savebarrier, saveaudit, householdexempt green. Mutants not run. Anchors of the files
changed since 92eab4e176 match once each. selftest-all, gate, package build, game not run. No background runs alive.
