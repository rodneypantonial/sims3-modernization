# saveas-keep-old-1228 handoff

Design: docs/1071. Base 031b6a10a (copy-first-save-1227).

Done: managed + native op 25, saveguard selftest ok (410 + 39 checks), docs.

Open:
- `build.cmd` exited 1: `p5b-test.h` line 432 timing assert (unrelated file, not rerun). Confirm the DLL and main selftest on a quiet machine.
- No managed build of ts3fixes, no builds.json entry, no queue, no gate-check, no selftest-all, no `--record-mutation`.
- Native behaviour test for op 25 (tools: `native/ts3native/selftest.cpp`).
- copy-first worktree had an uncommitted native op 24 (`SwLost`) at write time: expect adjacent-line conflicts in `savewrite.cpp` and `clouded-carry.inl`.
- `game-copy` in this worktree is a junction: remove only with `tools/worktree-clean.ts`.
