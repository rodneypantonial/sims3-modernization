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
