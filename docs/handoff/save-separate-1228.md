# save-separate-1228 handoff (2026-12-28, stopped near context cap)

Branch bugfix/save-separate-1228 = f52d3f56a + merge of e99e35d4b + decision 1 (docs/12393, design was 4e965c6a7's 12392).
Doc number: registry reservation doc-12393. Not pushed, no gate-check, no selftest-all, no game.

## Native part (savewrite.cpp, not built or tested)
`g_swMustBeNew` / `g_swTaken` / `SwTargetThere` above `SwKeep`; `SwKeep` op 13 id 3 (arm) and 4 (was taken);
check in `SaveInfoHook` right after `SwNoteNhd`. Nothing near the duplicate g_swAside* lines. The other agent has
uncommitted selftest edits in save-join-1228; merge its commits before building native.

## Open
1. Done: managed tests (SepSaveTest.cs `LockedOld`, SaveGuardTest.cs `BackstopCases`). Ten mutants of the new code, each run
   alone: all fail the tests. The markers stand in CloudedSaveGuard.cs and CloudedSeparateSave.cs.
2. NOT DONE, next: native selftest for op 13 id 3 / 4. The native build compiles now (save-join-1228 f8fb24f9e, its handoff).
   Merge that head, add to `TestSaveKeep` (selftest.cpp): id 3 with the target folder there = refused, id 4 = 1, folder unchanged;
   id 3 with no folder = written, id 4 = 0; the arm holds for one write only. Then build and run `--savekeep`.
3. SaveOverlapTest.cs has a stub `SgNotWritten` (says kSgNotSaved); its cases do not exercise the real one.
4. Closed, nothing built: no player path in EA's game reaches a direct `SaveGame` (a call outside SaveHook).
   - `LoadSaveManager.SaveGame` has one caller, `OptionsModel.SaveGameSynchronous` (the method SaveHook replaces), in 1.67 and 1.69
     [V: IL of ScriptCore, GameplaySystems and GameplayObjects; SimIFace method bodies scanned, it only forwards; UI and StoreObjects do
     not name both the class and the method].
   - `SaveGameSynchronous` is called only by `OptionsModel.SaveGame` and `SaveGameTask` [V, both editions]. The player's ways in all go
     through `OptionsModel.SaveGame` [V, 1.69]: InWorldState PromptedSave / PromptedQuit / ExitToMainMenu(NoCancelLogout),
     QuitToWindowsAndSave, AutoSave, LiveModeState, Passport and PassportModel SaveWhenModalExits, MovingWorldUtil.SaveGameForWorldMove.
   - NRaas Saver and Traveler use `OptionsModel.SaveGame` too [V, source]. Only another mod calling `LoadSaveManager.SaveGame` itself is
     left: told "not saved", the old save untouched (tested).
   - Different case, still open: SaveHook runs but a world change is on (`WorldChange`), so no retry, told only. Whether a player can
     save then with a locked file was not checked.
5. `SaveSwKeep` arm can be consumed by another save's info step if one slips between arm and write (not seen possible on the sim thread).
6. Move: brief said "goes ahead unsaved with the notice", design says new name. Built: new name first, unsaved only if that fails.
   A retry whose write fails for another reason (full disk) also clears the move mark, so the move goes on.
   Fixed 2026-12-28 (3529d08b1): the copy fails and then the first write under the new name fails (full disk): the mark is cleared there too.
   Not changed: a town move whose old save was copied fine and whose normal write fails (full disk) is still stopped, by reading only.
7. Mutation markers added have not been run. Compile 1.67 and 1.69, savebarrier, saveguard, directsave: PASS.
8. saveguard now expects "new name, else told" in NotOver and three cases; SgNotWritten also needs CloudedSaveGuardCore.Separate.
