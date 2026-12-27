# 1061. A lot that cannot load: two refused saves, then a separate save

Branch `bugfix/clouding-separate-save-1227`, from dev/master 955fc05bd. NOT RUN in the game. docs/1060 is not on dev/master, so this is its own doc.

## 1. Design

Decision (2026-12-26): refuse the save and name the lot. After two refused saves that the player started, write a separate save. The player's own save is never written with the lot empty.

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

Build: `SeparateSaveHook` wraps the function (`mods/ts3fixes/src/CloudedSeparateSave.cs`). The third save is tried under its own name first, so a lot that loads by then is simply saved. If it is refused again, the hook takes the first free name (`<name> - separate`, then `2` to `99`) and saves once more.
An existing name is kept out twice: EA's own `SaveFileNameExists` picks the name, and `SgSepRule` refuses the write when the target is there. No free name: no save.
Later saves of the separate save go through for the lots it already lacks.

Switch: `kCloudedSeparateSave` (Instantiator.cs), default on. Off, or hook not armed: the old rule (one refusal, full copy, same name). The log line `separatesave: on` reads it back.

**Gap to the decision:** the lot is EMPTY in the separate save, and the message says so. Putting the lot's older copy in needs the record merge of docs/1060.

## 2. Pre-mortem

| Failure | Effect | Guard |
|---|---|---|
| New name already exists | a save is lost | two checks above |
| Separate save fails (disk full, name too long) | game points at a missing save | `SaveName` is put back, player told |
| Player thinks the separate save is complete | empty lot found later | the message says EMPTY and that the earlier save still has it |
| Lot never counts as tried (unknown list) | refused at every save | as before; the earlier save stays whole |
| Hook not armed after a game update | old rule | ERROR line in the log |

## 3. Static review

- The separate write passes the guard because its target is not there (`TargetGone`), the rule a Save As to a new name already uses. Native `SwKeepCopy` answers 2 (nothing to copy), which does not refuse.
- Nothing is stored in the save. The counts are cleared with the guard's other lists on a world quit.
- `SgOutRefuse`: the trip and travel branch keeps its rule; `sep` is false there.
- No Sim, lot or object is changed.

## 4. Open

- Game test: arm `saveguard-fail`, save three times; the original must be byte-identical, the new save must load. Then Save, Save As and quit-and-save.
- EA may show its own "save failed" dialog on the third save before the separate save is written. Not checked.
- A save during a trip with a lot that never loads stays refused. Whether Save As is safe there was not checked.
- A Save As onto an existing name deletes that save (EA, after the player confirms) before our guard runs. Not changed here.
