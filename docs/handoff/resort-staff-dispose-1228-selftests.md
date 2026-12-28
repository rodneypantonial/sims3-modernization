# Release selftest prep, handoff (2026-12-29)

Branch bugfix/resort-staff-dispose-1228, fast-forwarded to 6e5dbf01f, plus redemptor/release-precheck-tests-1228 and the lost-Sim list fix (acd7b6f2e).

Test pins updated, product unchanged: cloudedidentity, cloudedmovein, cloudedtwinslot, modguard, farsimshells, tpgate, savestackglue, cloudedcensus, savestacka.
Passing already: cloudinggates, tokenprune, playpick, hookbodies, waitinglocals.

Open:
- savekept: stale stubs. `tools/selftest/savekept/SaveKeptTest.cs` needs `SaveSleep`, `CbCheck.PreStart`, `CbCheck.Replaying`, `sCdOwn`; then rerun.
- cloudedcensus: rerun after the pin edit (two `sRvQuiet` strings; the mutant at `if (c == null)` needs the same new text).
- native `build.cmd`: stopped by a 570 s timeout during the native selftest (exit 124, no FAIL seen). Rerun it in the background without that limit; DLL compile not confirmed.
- full selftest-all: merger only.

Assisted with AI
