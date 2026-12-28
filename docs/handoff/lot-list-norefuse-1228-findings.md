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
  Asserts in clouded-test.h. Native selftest PASSED (exit 0, 2026-12-28)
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

## Selftests after the set-aside step (2026-12-28, stopped at context limit, head 6e07b6644)

- Green: saveguard (all; expectations updated in 6e07b6644), savekept, directsave, clearnpc. Native selftest exit 0 (previous agent).
- Not finished: householdexempt, settle (run stopped by this agent).
- Failing, test harness only (compile errors, extractors miss the moved or new members; inferred no product bug):
  - savebarrier: `saveoverlap.cs` lacks `kSgNotSaved`, `SbKeepOld` (moved to CloudedSaveGuard.cs). Add them to the cut in `savebarrier/run.ts`.
  - saveaudit: `keep-travel` lacks `SbSafeOld`, `SbKeepOld`, `kSgNotSaved`; add `method(...)` lines beside `SgKeepWrite` in `saveaudit/run.ts`.
- Not done: the fail-without-fix check for op 19 rename (mutant line "a set aside only copies", savewrite.cpp), SgKeepWrite, lot list write
  (saveguard `AsideCases` and the town-move lot list cases should fail with each undone; unconfirmed).
- Product gap, not fixed (breaks the rule, inferred from reading): `SgKeepWrite` with no new name to come (`!allowed`: direct SaveGame,
  world change, town move) arms op 12 with strict 0. If that armed copy fails at the write, native writes anyway: the old save is written
  over with no copy. Candidate fix: when `!allowed && !travel`, always make the copy now (`SbSafeOld`), never rely on the armed one.

## Joining with save-keep-old-1228 (@05626b99b, read only, not merged)

- Both lanes define `SwKeepAside` in savewrite.cpp with different signatures and meaning. Keep save-keep-old's: its `SwKeepCopy(nhd, t,
  travel, move=true)` rename plus per-entry fallback (`SwKeepAside(nhd)`) covers more (open file, half-written target). Drop this lane's
  `SwKeepAside(src, t)` and make op 19 `lo = 1` call `SwKeepCopy(nhd, t, false, true)`.
- Names match (`<name>.sims3.keep-<UTC>` with a suffix on collision), so one scheme.
- One copy per save: the managed `sSgCopied` mark must also be set when native's own info-step keep or set-aside already ran for this
  save, else a second copy or rename follows. One notice: this lane's `SbKeepOld` "renamed instead" notice and `KeepNotice` ("A full copy
  of your save is made first") both show after a set aside today; merge them, and make save-keep-old's "kept" notice the only one when
  its path handled the save. Unverified: the order of the two paths at run time.
