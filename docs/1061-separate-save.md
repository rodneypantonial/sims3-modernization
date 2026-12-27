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

- `SeparateSaveHook` wraps the function. With `SepFilled`, the third save is tried under its own name, then the player is asked, then the first free name (`<name> - separate`, `2` to `99`) is written. `SgSepRule` refuses that write when the target is there or `SepFilled` is false.
- `SaveExistsHook` wraps `SaveFileNameExists`, which EA calls at 028e, before the question and `DeleteSaveFile` (02b4) [verified in IL; its only caller]. If the name exists and a lot that already made a save refuse is still out, it answers "not there", so EA skips the delete, and marks this save; `SbRun` then always refuses it and `SaveName` is put back.
- The marks are in `SaveRun`, found by the task of the save.
- A real world change is `IsTravelling` or `MovingWorldName`. `HasTravelData` is only `sTravelData != null`, which `IsOnVacation` also needs, so it is true on a vacation world [verified in IL].

Switch: `kCloudedSeparateSave` (Instantiator.cs), default on. Off, or hook not armed: the old rule (one refusal, full copy, same name). The log line `separatesave: on` reads it back.

## 2. Pre-mortem

| Failure | Effect | Guard |
|---|---|---|
| New name already exists | a save is lost | two checks above |
| Separate save fails (disk full, name too long) | game points at a missing save | `SaveName` is put back, player told |
| Player thinks the separate save is complete | old lot found later | the question before the write and the message after it |
| Lot never counts as tried (unknown list) | refused at every save | as before; the earlier save stays whole |
| Hook not armed after a game update | old rule | ERROR line in the log |

## 3. Static review

- Verified in code: no path writes a separate save while `SepFilled` is false; a marked Save As returns 11 before any write; another task's save takes no mark (selftest `saveguard`).
- The false "old file was removed" and "saved with lots" messages are not shown for a separate write [verified in code, no selftest].
- Inferred: `SaveFileNameExists` is not inlined (119 bytes of IL with a loop); `SaveGame` runs in the task of `SaveGameSynchronous`.
- Nothing is stored in the save. No Sim, lot or object is changed. The unreadable page file is not touched.

## 4. Open

- Not compiled against the game assemblies and not run in the game. Test: arm `saveguard-fail`, save three times (all refused), then Save As over the old name: the file must be byte-identical.
- Save As over an existing name when a lot first fails in that same save: EA has deleted the file by then, and the save is written with the lot empty. It needs a page-in before the delete.
- Save As to a new name with a lot out is still written with that lot empty (older rule). `kGoneLots` then wrongly says that an old file was removed.
- The Steam 1.67 IL was not compared.

## 5. Filling the lot

| Way | What exists | Missing |
|---|---|---|
| Shipped lot | `ClSaveRow` (`native/ts3native/clouded.cpp:385`) turns a paged row into a born row by dropping `CL_PAGED` and `gen`; a born row is filled from the world file | a call for a lot whose page cannot be read, only for the separate save's manifest |
| Older copy | page files have a generation (`ClPageName`, `clouded.cpp:374`; `ClNextGen`, `:376`) | proof that an older generation is still on disk, and a row that names it |
| Previous save's lot records | nothing in the code; docs/1060 (another branch) has no GO for the record merge | the whole merge |

Smallest way [inferred]: in the separate save's manifest, point the lot's row to an older readable page, else make it a born row. Limit: the lot is then filled by the mod at load; without the mod the save file itself still has an empty lot. That needs a decision before `SepFilled` is set, because the rule says never an empty lot. Not built.
