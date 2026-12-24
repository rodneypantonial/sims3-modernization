# Handoff: review findings on save-pagein-first (from 3c48cfb9a1)

Done: items 1-4 (copy marks per save name, res == 1 only; let-go needs a retry). Tests for them updated;
saveguard 326/326, travelhold, savebarrier, saveaudit, householdexempt pass.
- "always throws" was not a code bug: the harness gave writes no save name.
- Code: sSgTold is cleared only after an armed write (else a machine with no possible copy was refused at every other save).
- KeepNotice says a name with no file yet has nothing to copy.

Done since (7dcd5684dc, 732ad71a8a):
- Cases (a)-(f) added for out lots, short lots, urns (and marks per save name); no code bug found.
- 14 stale mutant lines repaired, new ones added; 317 of 317 in files changed since 8ec7a39c53 match exactly once.
- saveguard 359/359; travelhold, savebarrier, saveaudit, householdexempt pass.

Left: mutant run (at fold, by the merger), selftest-all, lane gate, package build, push.

## Review fixes (on 8adcb03040)

Done: "Saved with lots" only after a write that returned 0; a native without the strict arm (op 14 < 0) refuses an out lot before the write; a displaced save hook is remembered after its first write (`sSgNoRun`) and refuses from then on; a retry counts as a try only when the page-in failed, a lot that only waits counts after `kShortLoads` saves; a copy of a file that was written without one is named as such (`sSgNoCopy`).

Selftests green: saveguard 368/368 (31 shape), savebarrier, saveaudit, travelhold 17/17, householdexempt. Mutant lines of the two changed source files match exactly once; mutants not run.

Left: the first write under a displaced hook has no copy (no native op re-reads the hook bytes; seen only from the result). `sSgNoRun` / `sSgNoCopy` are per process: a game restart forgets them. Not run: selftest-all, gate, build, game run, push.
