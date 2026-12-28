# Handoff: lot-page-copy-tests-1228

- Done: Redemptor's tests brought over; fault 1 (locked-read limit) and fault 2 (copy without .hdr) fixed with tests; `selftest.exe --clouded` PASS (MSVC).
- Full native selftest: stops at p5b-test.h:455 (steering assert, not clouded code); not checked on 2fd85d6f7 alone, not rerun.
- build.cmd does not parse with LF line endings in this worktree; a CRLF copy built it.
- Open: hand mutant checks not run (stopped at the context cap). Run: python %TEMP%/lot-page-copy-tests-1228-out/lot-page-copy-tests-1228-mut.py (mutates a copy, never the worktree; ends with MUTDONE).
- Not pushed.
