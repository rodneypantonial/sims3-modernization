# Handoff: copy-first save (step 3 of "never stop the player")

Branch `bugfix/copy-first-save-1227` (worktree `C:\ts3wt\copy-first-save-1227`), base `773fc1562` (separate-save lane)
plus step 2 cherry-picked (1c1aa2419, 4986b3631, c14912b97, 2012832b3, bfb20b48f).

## Built [verified by offline selftests only]
- `SeparateSaveHook.SaveHook` runs `SgCopyFirst` before EA writes: one settle, lots out / short / no scripts get one
  full copy (`KeepFrom` + op 19). `SaveRun.sSgCopyHeld` stops `SgKeepWrite` from copying again. Short lots first judged
  inside the write (not at the helper's settle) still go through the old arm.
- Copy fails: `SepName` free name, `SaveOrig`, `SgRefusedUnlessNew` lets it write; the name is remembered until world quit.
- Second save: `SbQueue` waits (no ceiling but the gate's 60 s staleness). Travel / town move keep the 30 s ceiling.
  Any number of waiters queue, each writes in turn. Still 11 only when not in a task (the other save cannot go on).
- One notice per lot and session; one for the new name.
- Selftests saveguard (sepsave 378), savebarrier, householdexempt: pass. Mutant lines added, not run.

## Not done
- Lot-source-keep failed review and is being fixed on its own branch: pick up its new commits.
- `.keep` total size log once per session (native `savewrite.cpp`, after `SwKeepCopy` succeeds). No rotation was added.
- Docs/1061, PLAN.md, fix ledger, build, builds.json, queue, full selftest-all, gate. No build or game run.

## Unproven [inferred]
- Autosave and the pause-menu save both reach `OptionsModel.SaveGameSynchronous`.
- EA's `LoadFileName` after `SaveOrig(true,false)` (either value is handled).
- The in-game compile (`Sims3` mono) of the new code; only the offline csc saw it.

## Step 4: sites that still refuse (lines in this commit)
On the copy-ok path these still run after the helper; on the new-name path the first three are bypassed.
- CloudedSaveBarrier.cs 383 (`CslSaveRefuse | SgRefuse | BuSaveRefuse`, incl. CloudedSaveGuard.cs 405 `SgOutRefuse`)
- CloudedSaveGuard.cs 1025, 1036 (`SgKeepWrite`, no copy armed; skipped whenever the helper holds the copy)
- Not through the helper: CloudedSaveBarrier.cs 239 (kept name), 244 (town move), 367/450/456 (`DsRefuse`),
  385 (copy-only write), CloudedSaveGuard.cs 445 (`SgKeepsOld`, save-as over a file), travel and move routes.

## Step 4 (WIP, commit 6c7b95410)

Done:
- `SgWriteJudge` (CloudedSaveBarrier.cs): the save checks refuse nothing at a write (`SaveRun.sSgWrite`), every damaged
  lot goes to `SgKeepWrite`'s copy lists. The travel hold keeps its answer.
- Kept name, no copy armable, copy failed inside EA's write: `sSgKeepOld`, and `SaveHook` writes under a new name.
  The separate-save question is no longer asked.
- `SgBeforeDelete` copies the file (`SgCopyFirst`) and lets EA delete; only a failed copy keeps it.
- Short lot first judged inside the write: marked as copied, no second copy. `SgOutWarn` once per lot and session.

Refusals left:
- CloudedSaveBarrier.cs: another save still running and the caller is not in a task (two writes at once could give an
  unloadable save); town move `ThTry` hold (step 5); `DsRefuse` ×3 (Sims without a body, separate).
- `SaveHook` does not retry while the world changes (step 5). A refusal on a write that does not go through `SaveHook`
  stays a refusal (Passport / new-town save onto a kept name: see item 5).

Not done:
- Selftests: savebarrier, householdexempt, clearnpc pass. saveguard: 14 FAILs that expect the old refusals (rewrite).
  saveaudit: stops on a missing mutant anchor `if (unchecked(now - sSbIdleAt) <= SaveGate.kStaleMs) return;`
  (probably from step 3, not checked). Not re-run after the step 2 cherry-picks.
- Dead code to remove with the saveguard rewrite: `SgAskTell`, `SgSepRule`, `sSgSepAsk`, the refusal notices.
- Item 3 (`.keep` total size log), item 4 (Switch anyway: covered generically by the checks, not traced),
  item 5 (IL proof that autosave, pause menu, save-as, save-and-quit reach `SaveGameSynchronous`), 1.67 / 1.69 compile.
- Step 2 picked: a496af7c7, 413762d58, 475eb259c. Its 11 selftest commits are not picked; third review pending.
- Untracked `.scratch_edit*.py` in the worktree root: delete (a hook blocked it).

## State after step 3 and part of step 4 (2026-12-27, supersedes the lines above where they differ)
Done:
- Step 1: ts3fixes compiles against `game-copy/assemblies` (1.67) and `assemblies-ea169` (1.69) [verified, TS3_BUILD_DIR absolute].
- Step 2 [verified, managed-callgraph]: `LoadSaveManager.SaveGame` has one managed caller, `OptionsModel.SaveGameSynchronous`,
  reached only from `SaveGame(bool,bool,bool)` and `SaveGameTask`. Menu save, save and quit, autosave, passport and town move all
  go through `SaveGame`, so through `SaveHook` (only when `kCloudedSeparateSave`, default True, and its patch installs).
  `SaveTravel` is a separate forwarder (step 5).
- Lot-source-keep fixes 2200c1c63..fd60caf43 picked (conflict in SgKeepWrite resolved: `held` also gates `lateEarly`).
- Step 3 (cd3a8c0fd): async save outside a task over a running one is queued as one task (`SbLater`). Not game-tested [inferred:
  the menu click is such a caller].
- saveguard main part 428/428.

Open:
- saveguard second part (sepsave harness) does not compile: `SgMarkCopied`, `sSgCopyTold` missing from the generated
  sepsave-src.cs (extraction list in `tools/selftest/saveguard/run.ts` or stubs in SepSaveTest.cs).
- saveaudit missing mutant anchor; savebarrier, householdexempt, clearnpc not rerun after the picks and step 3.
- Dead code: `SgAskTell`, `SgSepRule`, `sSgSepAsk`, `sSgTold` (nothing sets it in production now, so urn/thrown-check saves with no
  armable copy always go to a new name), refusal notice strings; `.keep` total size log (native savewrite.cpp).
- Once-per-lot notice: a later damaged-copy warning for an already told lot is no longer shown (test line ~893). Review.
- Mutant lines for the rewritten checks not updated or run. PLAN.md, docs/1061, fix ledger, build registration not done.
- Refusals left: CloudedSaveBarrier.cs ~222 (synchronous caller outside a task over a running save), ~256 (direct forwarder
  caller, not in a task), ~272 (another save went over this one while it waited), ~245 town move `ThTry` (step 5),
  `DsRefuse` x3, world-change writes (step 5).

## Step 4 review pass (2026-12-27, supersedes the lines above where they differ)
Done:
- sepsave harness compiles; 378 pass, saveguard 429/429, source shape 38 (offline only).
- Agreed replace is no longer redirected to the new name (`DeleteHook`).
- Damaged-copy warning is its own notice kind (`sSgLateTold`).
- Held runs are not strict in `SgKeepWrite`; fallback reuses `sSgOurs`. No test or mutant line for this yet
  (wanted: held write, copy not armable, written; autosave after a new name keeps the same file).
- Lot-source-keep 582a1bf82 picked (page-in -5 / -13 mark nothing). Its native `--clouded` run is not confirmed.
  e0f8aec81 not picked. Selftests not rerun after the pick.

Left:
- Step 3: remove `sSgTold` and the `asked` argument of `UnarmedRefuses` (only `SgAskTell` sets it; touches SaveGuardTest,
  saveaudit/run.ts stubs, mutant lines CloudedSaveGuard.cs 183-188).
- Step 4: CloudedSaveBarrier.cs ~272 "another save went over this one while it waited": not looked at.
- Step 5: saveaudit anchor; rerun saveaudit, savebarrier, householdexempt, clearnpc; update mutant lines.
- Step 6: dead code (`SgAskTell`, `SgSepRule`, `sSgSepAsk`, refusal notices incl. whether `SepKeptNotice` should still
  show before the new-name notice); `.keep` total size log.
- Step 7: PLAN.md, docs/1061, fix ledger.
- Seen: Save As over a file whose copy fails writes "<old name> - separate", not "<typed name> - separate".

## Steps after the review pass (2026-12-27, supersedes the lines above where they differ)
Done (offline selftests only; saveguard, sepsave, savebarrier PASS):
- Step 1: a reloaded "<name> - separate" stays ours (loaded save, our suffix, and "<name>" still there; names cut at
  40 characters get one new copy a session). Ten-autosave tests and mutant lines. Held-write test and mutant line.
- Step 2: Save As over a file whose copy fails writes "<typed name> - separate". Tested.
- Step 3: a save gone over is done when the newer save wrote its file, else written once more (`SbOver`). Refused only
  when the newer save is still running and this one is not in a task. savebarrier mutants 8/8, overlap 33/33.
- The saveguard and sepsave mutant lines added here were not run.

Left:
- Step 4: `sSgTold` is dead: only `SgAskTell` sets it and `SgAskTell` has no production caller. Remove it with the
  `asked` argument of `UnarmedRefuses`: CloudedSaveGuard.cs mutants 183-188, lines 258, 286, 298, 1026, 1050, 1060;
  CloudedSaveGuardCore.cs 375; SaveGuardTest "told:" checks (~933-940); saveaudit/run.ts 549, 555.
- Step 5: saveaudit anchor; rerun saveaudit, householdexempt, clearnpc.
- Step 6: compile 1.67 / 1.69 (not done since these changes).
- Step 7: dead code (`SgAskTell` and its tests, `SgSepRule`/`sSgSepAsk` if unreachable, `SepKeptNotice`), `.keep` size log.
- Step 8: PLAN.md, docs/1061, fix ledger.

## Review-prep run (2026-12-27, supersedes the lines above where they differ)
Done (offline only, nothing game-tested):
- ts3fixes compiles for 1.67 and 1.69 (refs `game-copy/assemblies` and `assemblies-ea169`, absolute TS3_REF_DIR / TS3_BUILD_DIR).
- A long save name is recognised after the 40-character cut (`SepBase` / `SepFrom`, `CnAny` over the save list). New and
  `SgOurName` mutants killed.
- Cherry-picked 1ad24c114 (saveaudit SwKeepCopy rule). The `SgCopyDeferred` stub of 55412deb2 is still missing here.

Three surviving mutants (saveguard run), all need work:
- "a held write is strict": hidden by `sSgTold` (asked = true in the test); should die once `asked` is removed.
- "a made copy hides that it is already damaged": add a test: `sSgCopyHeld` true and `kOutCopiedLate` still tells.
- "a kept file refuses the save" (`sSgKeepOld` to `sSgSepAsk`): sepsave never drives `sSgKeepOld`; needs a sepsave case.

Dead code, traced, not removed:
- `SgAskTell` (no caller), `sSgTold`, `sSgAskShort/NoScript/Urn/Threw` (read only by `SgAskTell`; written in
  CloudedSaveGuard.cs, CloudedBornUrn.cs 340-358, CloudedSaveBarrier.cs 494), `AskNotice`, `UnarmedNotice`,
  `NoCopyNotice`, the `asked` argument of `UnarmedRefuses`. saveaudit "bu-told" reads `SgAskTell`: goes with it.
- `SgSepRule`, `sSgSepRefused`, `sSgSepLots`, `sSgSepNow` (SepBegin is only called with false), `sSgSepAsk`, `SepFilled`,
  `kSepRefusals`, `kSepQuestion`, `kSepTrip`. SaveGuardTest ~370-392 and SepSaveTest `SepAsk` / `AskSep` use them.
- Still used: `SepKeptNotice`, `SepOutNotice`, `kBusyNotice`.

Selftests at this head: saveguard 430, sepsave 384, shape 38, savebarrier, householdexempt, clearnpc PASS. saveaudit FAIL:
extracted f1-gate.cs lacks `SbOver` (CS0103, stub or extract it in saveaudit/run.ts); the sSbIdleAt anchor is not reached yet.

Also left: saveaudit, `.keep` size log, PLAN.md, docs/1061, fix ledger.

## Dead code removed (2026-12-27, supersedes the lines above where they differ)
Done (step 1 of the last order):
- Removed `SgAskTell` and its counters, `sSgTold`, the `asked` argument of `UnarmedRefuses`, `AskNotice`,
  `UnarmedNotice`, `NoCopyNotice`, `kOutNoCopy`, `SgSepRule` and its state (`sSgSepNow`, `sSgSepAsk`, `sSgSepRefused`,
  `sSgSepLots`), `SepFilled`, `kSepRefusals`, `kSepQuestion`, `kSepTrip`, and their mutant lines.
- No live behaviour change [verified by grep of callers: nothing in production set or read them to effect].
- ts3fixes compiles for 1.67 and 1.69. saveguard main part PASS, sepsave 384, source shape 38.
- "a kept file refuses the save" mutant line is now `!run.sSgKeepOld` -> `true` (old replacement no longer compiles). Not run.

Not done (next agent):
- Step 2: saveaudit. Besides `SbOver` and the `SgCopyDeferred` stub, `tools/selftest/saveaudit/run.ts` still uses the
  removed code: `bu-told` wiring (~372, reads `SgAskTell`: delete), stubs ~323-364, 527, 549, 555
  (`sSgAskUrn`, `sSgTold`, 4-argument `UnarmedRefuses`).
- Step 3: the three mutants. "a held write is strict" should now die (`asked` is gone), not confirmed. Who tells the
  player on a new-name save: `SaveHook` (`CopyNewNameNotice`); exactly-once not re-checked.
- Step 4: savebarrier, householdexempt, clearnpc not rerun after the removal; no mutants run. Check stubs in
  `cloudedretryrefs` and `savebarrier/SaveOverlapTest.cs` (`sSgAsk*`).

## saveaudit pass (2026-12-27, supersedes the lines above where they differ)
- saveaudit PASS (259 lines PASS, exit 0; c10d0c08e, 4fbcc39e6). No real fault found by it. Changes follow the code: SbOver/SbQueue
  compiled in, upload-grace anchor, SgWriteJudge replaces the refusing write delegates in the `bu-write` / `bu-destroy` rules
  (the old "refused write never destroys urns" rule no longer applies: nothing refuses at the write), keep-travel stubs,
  `sBuAsked` replaces `sSgAskUrn`, two savewrite.cpp mutant markers. `bu-told` removed (tested `SgAskTell` only).
- Notification after `sSgTold` removal (code reading [inferred], partial): `sSgTold` only fed `SgAskTell`, which had no
  production caller, so its removal changes no notice. Copy failed: one `CopyNewNameNotice` (`SgKeepWrite` returns 11 before
  `KeepNotice`). Copy held: `CopyNotice` only for lots not yet told (`sSgCopyTold`), so a repeat save with the same lots shows
  none: once per lot per session, not once per save. Not changed; decide whether that is wanted. Retry/redo double notice after
  a failed `KeepNotice` path not traced. No test added.
- Deleted tests in 99bc7ca19..cc36665ec (diff of tools read, first 6 KB of removed lines): the ones seen go through `SgAskTell`
  or assert its texts; live assertions reappear without the asked/told parts. None restored. Rest of the removed lines not read.
- `build/fix.cjs`, `build/fix2.cjs` scratch files left (delete blocked by hook).

## Notice rule and three mutants (2026-12-27, supersedes the lines above where they differ)
- Rule (c448ccb2b): held/broken lot warning once per lot per session; a save to another name than the player chose, or a
  failed copy, is told at every such save. Fixed: silent repeat saves to our own new file; silent failed copy of the file
  being written; failed copy with only out lots already told. One save shows the same KeepNotice / kKeepFailed once
  (`SgSay`, `sSgSaid`). `sSgSaid` is process wide, so overlapping saves can share it (not tested).
- Mutants (122e70b77): the three are settled. "a held write is strict" was equivalent (held clears all lists before strict is
  read): dead `&& !held` and its mutant removed. "a made copy hides ..." did not compile: rewritten, test added, killed.
  "a kept file refuses the save": killed. The five new notice mutants run: killed.
- Whole-file mutant runs of the files changed since dba6de2b9: NOT run (Guard 245, Core 57, Separate 37, Barrier 30,
  savewrite.cpp 42, ClearNpc 3; saveguard alone is about 12 s a mutant).
- ts3fixes compile for 1.67 and 1.69: exit 0 (tools/setup/build-fixes.ts, TS3_REF_DIR assemblies / assemblies-ea169).
- Results at 122e70b77 plus this commit (test stubs only): saveguard 420/420, sepsave 388, source shape 38,
  savebarrier PASS, householdexempt PASS (136/136), clearnpc PASS (96/96, 70/70), saveaudit PASS (259 lines).
  savebarrier: `sSgSaid` added to PROCESS_WIDE.

## Second-save pass (2026-12-27, supersedes the lines above where they differ)
Done (docs/1061 section 6):
- Gone over twice now writes (loop in `SbOver`, ceiling 10 min); `SbLater` keeps the newest request; notices per save
  (`SaveRun.sSgSaid`); `.keep-*` size log once per session.
- Removed leftover conflict sections in PLAN.md line 1 and docs/370 §247 (each was an exact duplicate).
Results (offline): savebarrier PASS, 25 shape, 8/8 and 33/33 mutants; the new ceiling loop mutant applied by hand: FAIL as
wanted. saveguard 420/420, sepsave 389, shape 39. saveaudit exit 0. ts3fixes builds 1.67 and 1.69. native build.cmd and
selftest ok.
Real fault found: a save gone over a second time was refused.
Left:
- Refusals outside a task stay (unreachable from EA code [inferred], docs/1061 section 6); town move `ThTry`, `DsRefuse` x3,
  world-change writes as before.
- Not run: game, selftest-all, gate-check, whole-file mutants, `--clouded` native run; builds not registered, no queue.
- `SbLater` has a source-shape check only. saveguard main count is 420 here, 429 in an earlier entry (not traced).
- Untracked `.scratch_edit*.py` in the worktree root.

## Review fixes (2026-12-27, stopped at the context cap)

Done: finding 1, commit 89f067e9b. `sSgOursLots` / `SgNothingLost` in CloudedSeparateSave.cs; `SgOurName`, `SgEarlierThere`, `SepFrom` removed; `SepBase` strips " - separate N" so names do not stack. saveguard 420/420 and sepsave 387 ok; three hand-run mutants killed. Not run: savebarrier, saveaudit, ts3fixes 1.67/1.69 compile.

Left:
2. DisposeSpread.cs:191: catch inside the `SbLater` loop (rethrow ResetException), tell "this save did not happen". Quit does not wait [verified, IL 1.69]: "Save and quit" calls `SaveGame(true)` (sync, never queued), but "quit without saving" goes straight to `GameStates.TransitionToLeaveInWorld`, so a queued menu save (or queued Save As) is lost. Plan: forwarder on that method, sleep while `Simulator.GetTask(sSbLater) != null`, `CheckYieldingContext(false)`, ceiling `SaveGate.kUploadMs`; tell if still pending. Behaviour test: none for `SbLater` yet (only source-shape rows in saveguard/run.ts:68-70).
3. CloudedSaveBarrier.cs `SbOver`: drop the `Told(kind)` condition on the notice; loop `while (over && r == 11 && (elapsed < kSbOverMs || !SbBusy() && extra-- > 0))` with `int extra = 1` ("stopped" = `SaveGate.Busy` false, stale 60 s).
4. CloudedSaveGuard.cs `UnarmedRefuses` branch (returns 11, `sSgKeepOld`): with `CloudedSaveGuardCore.Separate` false nothing retries; at least `SgSay` a notice there.
5. Commit 1e3c188d7 lacks the `Assisted with AI` line; local, left as is.

The untracked `.scratch_edit*.py` files at the worktree root were there before this pass.

## Review fixes, second pass (2026-12-27, supersedes the lines above where they differ)
- Finding 2 done (8a405aa16). `DisposeSpread.cs`: catch in the `SbLater` loop plus notice; `QuitSaveHook` on
  `GameStates.TransitionToLeaveInWorld` and `TransitionToGameStateQuitTask` (quit to desktop, not in the old plan) waits.
  Test: savebarrier/run.ts "queued save" (3 mutants killed). 1.67 and 1.69 compiled. Not game-tested.
  [inferred] `QuitToLauncher` needs no hook (its quit path not traced).
- Finding 3 done: `CloudedSaveBarrier.cs` `SbOver` tells every save kind and writes once more after the ceiling. savebarrier PASS (8/8, 33/33, two ceiling checks). saveguard not rerun.
- Finding 4 NOT done: `CloudedSaveGuard.cs` `UnarmedRefuses` branch (returns 11, `sSgKeepOld`), `SgSay` a notice when
  `CloudedSaveGuardCore.Separate` is false, offline test in saveguard/run.ts.
- Not run after these fixes: saveaudit, sepsave, final 1.67 / 1.69 compile (finding 3 compiled only by the selftests).
- Another agent is fixing gate FAILs of the base lane (last good lot source, 5e58dd389): not merged here.

## Quit paths (2026-12-27, supersedes the lines above where they differ)
Done (offline; savebarrier PASS, queued save mutations 7/7):
- `QuitSaveHook` no longer sleeps. While a queued save is pending, the quit request is held (`SbHold`, DisposeSpread.cs) and
  the queued save's task makes it again after writing. No frame of ours is on a sleeping EA task.
- Hooked: `TransitionToLeaveInWorld`, `TransitionToGameStateQuit`, `TransitionToGameStateQuitNoCheck`,
  `InWorldState.ExplorerExitToLauncher` (all start a state change or a task, none yields). `TransitionToGameStateQuitTask` is not hooked any more.
EA IL, 1.69 (`game-copy/il-ea169`; 1.67 has the same callers):
- [verified] `TransitionToLeaveInWorld` = `GotoState(5)` = `StateMachine.SetNextState` (asynchronous). Callers run as
  `OneShotFunctionTask`s (`ExitToMainMenu*`), made with `Simulator.AddObject`; they may yield (dialogs, save).
  `TransitionToGameStateQuitTask` is also such a task and shows dialogs.
- [verified] `QuitToLauncher` -> `ExplorerExitToLauncher` -> task `ExitToLauncher` = `GameUtils.StartLauncher()` + pause. No save wait.
- [verified] A save writes task stacks through `ScriptObjectGroup.PreSave` -> `SaveObjectStack` -> `TaskStateCollection.AddTaskState`
  (also `TestTaskSave`). [inferred] Which of these global tasks a group holds is decided natively: not determined.
- [inferred] A queued save is lost on the launcher path (native quits after `StartLauncher`).
- Open: the waits inside a save (`SbWait` in `SaveHook`, the `sSbLater` LoopTask) do sleep with our frames while another
  save writes. Same question as above; check `SaveStackMap` covers them.
- Open: `TransitionToGameStateReloadWorld` (load another save without saving) is not held.
In-game check that decides: `savestackdump` on, start two saves, then quit while the second is queued (menu, desktop, launcher).
Pass: the second file is written, then the game leaves; no `savestackdump` line with `Ts3Fixes` methods on a `ExitToMainMenu`
or quit task; `QuitSaveHook` in no line.

Not done:
- Finding 4 (`UnarmedRefuses`, CloudedSaveGuard.cs ~995): tried `Separate &&` in front of it (reverted). 7 saveguard checks
  ("told:", "no copy, urn:") run with `Separate` false and expect the kept old file; they need `Separate = true`, plus one
  check for `Separate` false (written and told). The branch above it (out/short, "refused, no full copy could be armed")
  has the same hole without the SaveHook patch.
- Cherry-pick d01677460, saveguard / saveaudit / sepsave rerun, 1.67 and 1.69 compile (the new hook code is NOT compiled by them yet).
- Untracked `.scratch_edit*.py` still in the worktree root.
- d01677460 cherry-pick: conflicts in `native/ts3native/clouded.cpp` (aborted, not applied).

## 2026-12-28: compile, finding 4, quit hold (supersedes the lines above where they differ)
Done:
- ts3fixes compiles for 1.67 and EA 1.69, quit hold and reload hold included.
- Separate false (switch off or patch missing): the unarmed refusals now try an immediate copy (op 19) and write; only a
  failed copy keeps the old file and tells the player (`kNoCopyNoSave`). Four mutant lines in `SgKeepWrite`, proven to fail.
  saveguard 426/426, sepsave 387, saveaudit pass.
- Queued save that returns false is now told (`kSbLaterLost`); the held quit still goes. In-game load of another save
  (`TransitionToGameStateReloadWorld`) is held like a quit.
Open:
- savebarrier rerun after the hold changes: see the newest commit.
- Review: a refusal is left when Separate is false and no copy can be made (writing would delete the only good lot data;
  Save As with a new name is assumed to still work, not traced). The `kSbLaterLost` notice before a quit may not be seen.
  Compaction calls the reload itself, so it is held too.
- `.scratch_edit*.py` still untracked (a hook blocks deletes).
