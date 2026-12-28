# Lot repair follow-up 3, lane 6d (stopped on context limit)

## Done
- dc2b10b22's three gates reverted: `SgWriteJudge` sets `sSgWrite` around every check, the only other caller
  (`SgKeepsOld`) has no caller in the mod (dead, can be removed with its tests). `RefuseAllowed` stays for the
  town-move fix in `SgKeepWrite`.
- Tests for the town move and the no-older-copy notice; each fails with its fix removed.
- saveguard 485/485, sepsave 1004, source shape 41.

## Left
1. `SgManifestWrite` rule gap (design, not built). A save without the list still loads: `ClOpenImpl` takes an
   earlier manifest, or reports pages-missing (-2); lots clouded since then may come up empty, pages stay on disk.
   So it must not be refused. Fix in `CloudedSaveManifest.cs`: on `res == -1` (nothing written, old file whole)
   copy the old save (`CloudedIc.KeepFrom(sSgName + ".sims3")`, `Carry(19,0,0)`, best try, sSgName not empty),
   then `Carry(15,0,0)`, `w = ea()` again, `res = Carry(16,0,0)`. The second write returns -2 and `kWarned` is told.
   A failed copy does not stop the write. `kRefused` and the mutant "a normal save is not refused" then go;
   update `ListCases` (SaveGuardTest.cs, about line 749-771) and grep householdexempt for the text.
2. Build ts3fixes 1.67 and EA 1.69 (not built).
3. Run saveaudit, cloudinggates (600 s+, background), householdexempt, travelhold, savekept, singly.
