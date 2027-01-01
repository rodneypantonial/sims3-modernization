# Handoff: pw-review-native-0101 (branch bugfix/pw-review-native-0101, from caa561a5cf)

State: three fixes committed. NOTHING compiled or run yet (token cap).

- 067ac01787 A1: `ClOutName` (clouded.cpp, before `ClOutBeginImpl`) skips a generation whose page a pack slot holds. Asserts in `clouded-pw-pack-test.h` (BUSY cancelled, DONE, released).
- b0a1df3d84 A2: checks after the handle table part (`clouded-pw-native.inl`, `PwNatTail`). Case and mutant in `tools/selftest/pwnative`.
- d9b76a3c75 B5: `PwCheckNative::Statics` row dropped; `ClIcPwStatics` stays for the pwcheck test. Managed comment fixed.

Review findings against the code:
- A1 right, but the window is narrow: a cancelled worker stops at its next chunk check; only one already past the last check (in `MoveHeld`) can rename first. The suggested `return -8` comes before anything irreversible and a DONE slot does not block (its file exists, so the generation moves on), but a worker stuck in a file call would block the lot for as long as it hangs. So the next generation is used instead.
- A2 right (order as described). B5 right.

To do:
1. Native build and selftest, Steam 1.67: `native/ts3native/build.cmd <out>` (runs selftest.exe). EA 1.69 way not looked up.
2. Suites pagewriter, pwnative, pwnatbodies, each plain and `--mutate`, one at a time. Also pwcheck (includes clouded-pw-check.inl) and icguard.
3. A1 mutant (`// mutant:` above `ClOutName`) not run: `tools/harness/run-mutants.ts` with `selftest-only.cmd`.
4. `/W4 /WX`: check that the now row-less `static ClIcPwStatics` does not raise C4505 in the asi build (ts3native.cpp has no /wd4505). If it does, put the row back with a trap row in icguard.inl instead.
5. Known flake: selftest.cpp:2349 (SvLock, error 32), fixed on bugfix/svlock-selftest-0101 (af975e0374): rerun once.
