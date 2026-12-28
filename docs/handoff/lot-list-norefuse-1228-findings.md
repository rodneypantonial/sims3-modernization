# Handoff: lot-list-norefuse review findings (2026-12-28)

Source list: the six findings of the 6a write side review.

Done in this commit:
- 1: `DsTold` helper (DesimSave.cs), called after the Sim notice (`SbNewName`, the "saved anyway" notice). The
  new-name retry (`sSgNewName`) does not count as the next save. `DsRefuse(string)` is notices only.
- 2: `SbCopyOld` falls back to setting the old save aside; neither works: game save / town move not written
  (result 11, notice). A trip is still written: its write is not the Saves file [inferred, comment at
  `SgKeepWrite`].
- 5: held copy counts. 6: hold says nothing was saved; a trip copies `SgTripSave()`.

Open:
- Native part of 2: op 19 with lo = 1 must rename the save to the `.keep-<stamp>` name (savewrite.cpp
  `SwKeepCopy` / `SwKeepNow`, clouded-carry.inl op 19; assert in clouded-test.h). Until then op 19 ignores lo
  and copies again, so a failed copy means "not written" (safe, no overwrite).
- 3: `SgNewNameFollows` (CloudedSaveManifest.cs) needs `&& !SaveRun.Cur.sSgNewName`, with a test.
- 4: CloudedSeparateSave.cs end of the retry: `SbKeepOld(File(from), 0)`, then `(..., 1)`; then
  `SepBegin`, `SepCopy(task, true, true)`, `SbSet(m, File(from))`, `SaveOrig(true, false)`; correct the notice.
  Copy first: the retry's barrier sees no kept name after a failed copy-first and would not copy by itself.
- Steam 1.67 / EA 1.69 builds not run.
- Dead now: `DsRefuseText` (still asserted by tools/selftest/clearnpc/run.ts), `UnloadDesimCore.SaveRefuses`.
- Seen, not in the findings: `SgKeepWrite` with no new name writes over the save when `copy now` fails
  (CloudedSaveGuard.cs), and CloudedSaveManifest.cs does the same (`|| !SgNewNameFollows`).
