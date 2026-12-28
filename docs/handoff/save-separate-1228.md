# save-separate-1228 handoff (2026-12-28, stopped near context cap)

Branch bugfix/save-separate-1228 = f52d3f56a + merge of e99e35d4b + decision 1 (docs/12393, design was 4e965c6a7's 12392).
Doc number: registry reservation doc-12393. Not pushed, no gate-check, no selftest-all, no game.

## Native part (savewrite.cpp, not built or tested)
`g_swMustBeNew` / `g_swTaken` / `SwTargetThere` above `SwKeep`; `SwKeep` op 13 id 3 (arm) and 4 (was taken);
check in `SaveInfoHook` right after `SwNoteNhd`. Nothing near the duplicate g_swAside* lines. The other agent has
uncommitted selftest edits in save-join-1228; merge its commits before building native.

## Open
1. No new tests. Needed, failing without the change (tools/selftest/saveguard or savebarrier): locked old save
   (-2 and SbSafeOld -1) ends written under "X - separate"; taken name (Carry(13,4) = 1) goes to the next one, 3 tries;
   town move saves under the new name and MoveHook goes on, also with no free name; locked sSgOurs is not reused.
2. Native selftest for op 13 id 3 / 4.
3. SaveOverlapTest.cs has a stub `SgNotWritten` (says kSgNotSaved); its cases do not exercise the real one.
4. Direct `SaveGame` (other mod) has no retry: design table row 4.
5. `SaveSwKeep` arm can be consumed by another save's info step if one slips between arm and write (not seen possible on the sim thread).
6. Move: brief said "goes ahead unsaved with the notice", design says new name. Built: new name first, unsaved only if that fails.
   A retry whose write fails for another reason (full disk) also clears the move mark, so the move goes on.
7. Mutation markers added have not been run. Compile 1.67 and 1.69, savebarrier, saveguard, directsave: PASS.
8. saveguard now expects "new name, else told" in NotOver and three cases; SgNotWritten also needs CloudedSaveGuardCore.Separate.
