# Handoff: review findings on save-pagein-first (from 3c48cfb9a1)

Done: items 1-4 (copy marks per save name, res == 1 only; let-go needs a retry). Tests for them updated;
saveguard 326/326, travelhold, savebarrier, saveaudit, householdexempt pass.
- "always throws" was not a code bug: the harness gave writes no save name.
- Code: sSgTold is cleared only after an armed write (else a machine with no possible copy was refused at every other save).
- KeepNotice says a name with no file yet has nothing to copy.

Left:
- New tests: (a) kHold refusal plus copied write of an out lot, SgShortReset(), sSgOutHeld and sSgOutKept empty;
  (b) Save As (KeepRes == 2) then save over the old name copies (short lot covered by "Save As: nothing to copy is no mark";
  missing for out lots and urns); (c) kMove write with Armed = 0, then a normal save: never silent without a copy;
  (d) lot in flight at the first save, failing at the second: refused; (e) b and c for short lots and urns.
  Helpers in SaveGuardTest.cs: BeginTry() (a save whose retry ran, lot stays out), WriteTried(kind).
- Repair stale `// mutant:` lines in CloudedSaveGuard.cs / CloudedSaveGuardCore.cs / CloudedBornUrn.cs (grep "Kept",
  "SgOutWarn", "SgOutLetGo", "return id != 0", "e.Kept", "sSgKeepNoScript", "sSgTold.Clear", "OutWritten"), add one per
  new behaviour (mark only on res == 1; SgTried gate; told cleared only when armed), then verify by script that each in
  all files changed since 8ec7a39c53 matches exactly once.
