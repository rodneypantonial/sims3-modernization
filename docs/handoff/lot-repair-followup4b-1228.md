# lot-repair follow-up 4, second handoff (2026-12-28)

State: WIP, not ready for review.

- Done: drop loop bound in `clouded-stale.inl` (`drop < k - 1`), test block for an all-one-clock `.older` file in `clouded-test.h`. The test does not fail on the old loop by itself (out-of-bounds read only).
- Saveguard clean run: 497/497 ok.
- FAIL, open: clean native `--clouded` asserts at `clouded-test.h` line 713, `ClManifestWrite() == 1 && there(m)`.
  - It is the same assertion (704 + 9 added lines) that the `older-not-carried` undo hit, so that undo result proves nothing until a clean run passes.
  - Not known whether the new test block causes it (leftover `.older` / `g_clTicks` state) or commit 848585ba4 already failed. First step: run without the new block.
- Log: `probe-out/lot-repair-followup4-clean-native.log`; build command `probe-out/lot-repair-followup4-1228-cl.cmd`.
- Then: rerun the 14 undos, `selftest-all`, gate-check.
