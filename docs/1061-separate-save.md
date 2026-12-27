# 1061. A lot that cannot load: saves are refused; the separate save is not written yet

Branch `bugfix/clouding-separate-save-1227`, from dev/master 955fc05bd. NOT RUN in the game. docs/1060 is not on dev/master, so this is its own doc.

## 1. Design

Decision (2026-12-26): refuse the save and name the lot. After two refused saves that the player started, the player may choose a separate save under a new name. It holds the lot's last older copy, else the lot as EA shipped it, never an empty lot, and the player is told first that the latest changes are missing.

**State: the separate save is not written.** Nothing can fill the lot yet (section 5), so `CloudedSaveGuardCore.SepFilled` stays false and the third save is refused like the first two, with the lot named.

How a normal save gets its name (EA 1.69 IL, `OptionsModel::SaveGameSynchronous(bool forceUseSaveName, bool forceSaveAs)`, `il-ea169/Sims3GameplaySystems.il` from line 1114291; IL offsets below):

| Step | IL | Meaning |
|---|---|---|
| Dialog | 0160-017f | name dialog only if `SaveName` is empty or `forceSaveAs` |
| Save As | 028e-02b4 | an existing name asks the player, then `DeleteSaveFile` |
| Save As | 02ca-02e8 | adds `.sims3`, then `set_SaveName` |
| Name used | 0487-04a2 | `forceUseSaveName`: `mSaveName`; else the ID of the loaded save, or `mSaveName` when there is none |
| Write | 04c0-04e7 | `CreateLoadSaveFileInfo(name)`, then `LoadSaveManager.SaveGame` |
| Success | 04f2-0521 | `GameStates.LoadFileName` becomes the new name |

So setting `SaveName` and calling with `(true, false)` takes the same steps as EA's Save As, without its dialog and without its delete [verified in IL]. The Steam 1.67 IL was not compared.

| Route | Reaches the function | Result |
|---|---|---|
| Save, Save As, quit and save | yes (docs/353 section 1.3; the menu save through a queued task) | covered |
| Autosave | yes, as a background save | refused, not counted, never makes the separate save |
| Save during a trip | yes | refused with a message; no separate save, see section 4 |
| Travel save | no (`SaveTravel`) | unchanged |

Build (`mods/ts3fixes/src/CloudedSeparateSave.cs`):

- `SeparateSaveHook` wraps the function. With `SepFilled`, the third save is tried under its own name, then the player is asked, then the first free name (`<name> - separate`, `2` to `99`; tested with `CnThere`, not with EA's hooked test) is written. `SgSepRule` refuses that write when the target is there or `SepFilled` is false.
- `SaveExistsHook` wraps `SaveFileNameExists`, which EA calls at 028e, before the question and `DeleteSaveFile` (02b4) [verified in IL; its only caller]. If the name exists, `SgBeforeDelete` pages every lot in with the save's own settle pass (waits and retries up to 30 s) and asks the save guard. A lot still out, a throw or another save still running: the answer is "not there", so EA skips the delete, `SbRun` refuses this save and `SaveName` is put back. All lots in: page-outs stay frozen until the save returns, then those lots are clouded again.
- Waiting is safe at that point: EA's own name dialog (025f) and question (02ab) yield in the same task just before and after it [verified in IL].
- `LiveExistsHook` (first save in a new town, `LiveModeState` 03b0, delete at 03dc) and `PassportExistsHook` (`PassportWizardModel.SaveAndEnd` 0085 and 0334) do the same, but EA saves later in another task, and neither route has a refusal of its own after "not there" [verified in IL]. So `SepKept` remembers the name and the `SaveName` from before. The head of `SbRun` refuses every write to a kept name while its file exists, before the rules that write anyway (town move, target gone). Two checks free the name again: the player agreed to replace it (`DeleteHook` on `GameUtils.DeleteSaveFile`, which EA calls only after the yes, also when that delete leaves the file), or the file is gone. Asked but not agreed, the name stays kept. A town move refused here is marked first, so `MoveHook` stops the move. `SeparateSaveHook` puts the earlier `SaveName` back, also on a throw; a kept name is never put back, then EA asks for a name.
- Passport: `PassportEndHook` (no upload started) and `PassportErrorHook` (`OnPassportErrorNotify`, every failed upload) end the freeze and cloud the lots again. An upload that never answers is ended by the sweep, which also clouds the lots again. A world quit clears the lots and the kept names.
- Passport and first-town saves are `kForced`: the refusal names the lot, but it does not count as one of the two refusals. Its text does not say that the last save is unchanged, because EA may have deleted the replaced file already.
- A save under a new name is refused like any other and names the lot; it is never written with the lot empty. `kGoneLots` now only shows for a write that goes ahead (old rule, town move) and no longer says that the game removed a file.
- The marks are in `SaveRun`, found by the task of the save.
- A real world change is `IsTravelling` or `MovingWorldName`. `HasTravelData` is only `sTravelData != null`, which `IsOnVacation` also needs, so it is true on a vacation world [verified in IL].

Switch: `kCloudedSeparateSave` (Instantiator.cs), default on. Off, or hook not armed: the old rule (one refusal, full copy, same name). The log line `separatesave: on` reads it back.

## 2. Pre-mortem

| Failure | Effect | Guard |
|---|---|---|
| New name already exists | a save is lost | all three hooks and the head of `SbRun` above |
| Separate save fails (disk full, name too long) | game points at a missing save | `SaveName` is put back, player told |
| Player thinks the separate save is complete | old lot found later | the question before the write and the message after it |
| Lot never counts as tried (unknown list) | refused at every save | as before; the earlier save stays whole |
| Hook not armed after a game update | old rule | ERROR line in the log |

## 3. Static review

- Verified in code: no path writes a separate save while `SepFilled` is false; a marked Save As returns 11 before any write; another task's save takes no mark (selftest `saveguard`).
- The false "old file was removed" and "saved with lots" messages are not shown for a separate write [verified in code, no selftest].
- The new-name refusal, the "no old file" text and the world-change test are covered by selftest `saveguard`. `SgBeforeDelete`, the three routes and the kept names are covered by `SepSaveTest.cs` (run by selftest `saveguard`), with EA's own steps modelled from the IL.
- Inferred: `SaveFileNameExists` is not inlined (119 bytes of IL with a loop); `SaveGame` runs in the task of `SaveGameSynchronous`.
- Nothing is stored in the save. No Sim, lot or object is changed. The unreadable page file is not touched.

## 4. Open

- Compiled against the EA 1.69 assemblies (`ts3fixes.package.separate-save-1227-ea169-r5`, sha256 `629dae4ddcb060f4`, from 4670ab8ec). Not run in the game. Test: arm `saveguard-fail`, save three times (all refused), then Save As over the old name: the file must be byte-identical.
- Same test with the fault armed only before the first Save As over an old name: that first one must keep the file too. Then Save As to a new name: refused, no new file. Then disarm: Save As over the old name works and lots cloud again.
- Left: all lots load before the delete, but one fails in the write right after it (for example the freeze was dropped while the question stayed open). The save is then refused, but the old file, which the player agreed to replace, is already gone.
- Save As over an existing name now loads all clouded lots first, also with carry-save; the cost is not measured.
- Keep data written by a page-in before `RcSaveBegin` is cleared by the save itself; thought harmless because those lots are in [inferred].
- **Waits for Rodney's decision:** a travel save and a town-move save still write such a lot empty, after a copy of the save. EA ignores a refusal there. Not changed here.
- New town saved under the old town's name after "Continue without saving": this is `LiveModeState` 03b0, so `LiveExistsHook` sees it. A lot that is still out keeps the old town's file, before the delete. All lots in and the player agrees: EA's normal replace, and we make no copy.
- EA's own test misses a typed extension: it compares the name with the names without `.sims3`. New town and Passport do not strip the typed name, so "Old.sims3" was "not there"; Save As strips it once, so "Old.sims3.sims3" was "not there" too. Each time EA then wrote `Old.sims3` without asking [verified in IL; whether the dialogs allow a dot is unknown]. All three hooks now take one `.sims3` off (any case) before EA's test. That is the file EA writes on every route, because it adds the extension only when it is missing. Typed on a forced route, "Old.sims3.sims3" is another file, and that one is checked.
- `<name>.sims3.sims3` typed in Save As over an existing save: EA asks, then calls `DeleteSaveFile` with "Old.sims3". That is the same call as in a normal replace: EA's `SimIFace.GameUtils.DeleteSaveFile` adds `.sims3` only when it is missing [verified in IL, EA 1.69].
- The Steam 1.67 IL was not compared.
- **Waits for Rodney's decision:** nothing sets `SepFilled`, so the separate save is never offered (section 5).
- A Passport replace whose upload takes long: while `Passport.mUploadSim` is set the freeze sweep waits 10 min, not 60 s, and the 60 s start again when the upload ends. EA never clears the field after a failed send (EA 1.69 IL), and a later `Passport.Notify` reads it, so the mod keeps its own "upload failed" flag instead, set by `OnPassportErrorNotify` and reset at the next `SaveAndEnd` (selftest `saveguard`). Not run in the game; an upload over 10 min is still swept.
- Sixth review, "a Passport send that fails to start counts as a running upload": not a fault [verified, EA 1.69 IL]. `SaveAndEnd` calls `SetUploadSim(null)` (`ldnull` before IL_016d and IL_0427) and sets the Sim (IL_0242, IL_04b5) only after `CreateHostMySimInvite` / `AcceptSendMeYourSimInvite` returned true, so a failed start leaves `mUploadSim` null. Every return of both send routes after the replace question passes one of the two nulls, and `SetUploadSim` has no other caller, so no stale value from an earlier upload survives (only an exception before the null would leave one; the 10 min ceiling ends that). This corrects "EA never clears the field" above and in the `sSgUpload` comment: only a failed upload after a started one leaves it set. No code change.

## 5. Filling the lot

| Way | What exists | Missing |
|---|---|---|
| Shipped lot | `ClSaveRow` (`native/ts3native/clouded.cpp:385`) turns a paged row into a born row by dropping `CL_PAGED` and `gen`; a born row is filled from the world file | a call for a lot whose page cannot be read, only for the separate save's manifest |
| Older copy | page files have a generation (`ClPageName`, `clouded.cpp:374`; `ClNextGen`, `:376`) | proof that an older generation is still on disk, and a row that names it |
| Previous save's lot records | nothing in the code; docs/1060 (another branch) has no GO for the record merge | the whole merge |

Smallest way [inferred]: in the separate save's manifest, point the lot's row to an older readable page, else make it a born row. Limit: the lot is then filled by the mod at load; without the mod the save file itself still has an empty lot. That needs a decision before `SepFilled` is set, because the rule says never an empty lot. Not built.

## 6. Second save while one writes (2026-12-27, offline only, NOT RUN in game)

- [verified, 1.69 IL] `OptionsModel::SaveGame(bool synchronous, ..)` has no second-save guard of its own. It sets
  `mSaveInProgress`; synchronous returns `SaveGameSynchronous`'s result, asynchronous starts `SaveGameTask` and returns true.
  The 1.67 IL has the same `mSaveInProgress` getter and `SaveGame` calls [body not compared line by line].
- [verified, 1.69 IL] Synchronous callers are UI flows: save, save as, quit, exit to main menu, world move. They act on the
  result, so a save that only got queued must not answer true to them.
- [verified, 1.69 IL] `SaveGameSynchronous` calls `Simulator.Sleep(0)` before the write, so a caller outside a task could
  not finish a save in plain EA either [inferred: `Sleep` throws there]. The two remaining refusals outside a task are
  therefore [inferred] unreachable from EA code; they answer 11 (not saved), so quit stays in the game and nothing is lost.
  No pending save is kept for synchronous callers for that reason.
- A second save in a task waits its turn. One gone over again while it waits is queued again, up to 10 minutes
  (`kSbOverMs`), then "another save is still running" is shown.
- A menu save outside a task over a running one (`SbLater`): one pending save, the newest request wins, also one made while
  the queued one writes.
- Notices are kept per save (`SaveRun.sSgSaid`), no longer in a process-wide string.
- Native: after the first full copy of a session the log says how many MB all `<name>.sims3.keep-*` copies take. No rotation.

Static review: `SbOver` leaves the gate before each wait and re-enters after it; `Covered` still ends a save that the newer
one already wrote. Pre-mortem: a stale gate (60 s) lets a save go over a slow one, the loop then writes again (one extra
write, no loss); world quit during the wait throws `ResetException` as before.

**2026-12-27 review fix:** our own `- separate` file is written over without a copy only when this session wrote it and no further lot is missing; else the next free name is taken and told. Open review findings: docs/handoff/copy-first-save-1227.md.

**2026-12-27 review fix 2:** a queued save that throws is told ("did not happen") and the queue goes on. EA quits without saving (`TransitionToLeaveInWorld`, `TransitionToGameStateQuitTask`) now wait for the queued save, ceiling 10 min. Not game-tested. [inferred] both run in a yielding task, and the queued save may write with the waiting quit frame on a task stack.

**2026-12-27 review fix 3:** a save gone over and given up is told for every kind; past the 10 min ceiling it is still written once more when the other save has stopped.
