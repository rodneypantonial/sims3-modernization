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

## Set-aside step (2026-12-28, WIP, stopped at context limit)

Code written:
- Native op 19 `lo = 1`: `SwKeepAside` renames the save to `.keep-<stamp>` (no replace, same folder); no save of the name = 2.
  Asserts in clouded-test.h. The native selftest run was NOT confirmed finished or passing
  (`native/ts3native/selftest-only.cmd out-lnr`); the fail-without-fix check was not done (mutant line in savewrite.cpp).
- Managed: `SbKeepOld` moved to CloudedSaveGuard.cs, new `SbSafeOld(aside)` used by `SgKeepWrite` and the lot list write;
  neither copy nor rename: not written (11, `kSgNotSaved`). Trips and the hold never set aside (a trip's info step holds the
  working folder, not Saves: comment in clouded-test.h; where the trip's write ends up is unproven). A write with no save
  name is written as before.

Open:
- `node tools/selftest/saveguard/run.ts` has FAILs. Old cases expect "no copy, written and warned"; with a named save the
  result is now set aside or not written. A `NoName` helper covers 11 lines; left: "out: copied, warned, written",
  "older native ... copy armed", "after a copy-less write", "throwing short check", "no separate save, no copy possible",
  "list d", "list f". Check each: expected change or product bug.
- New cases `AsideCases` and the town-move lot list cases: run them, then show they fail with the fix undone.
- savebarrier, savekept, saveaudit not run (savebarrier/saveaudit compile CloudedSaveGuard.cs or the barrier: `SbKeepOld` moved).
