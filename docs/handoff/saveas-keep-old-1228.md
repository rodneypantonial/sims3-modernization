# saveas-keep-old-1228 handoff

Design: docs/1071. Base 031b6a10a (copy-first-save-1227).

Done: managed + native op 25, native op 25 behaviour test, 1.67 disassembly and load menu check. Native build.cmd exit 0 (selftest ok); Steam 1.67 and EA 1.69 packages built and registered (EA confirmed: its publicized reference DLL equals publicize() of assemblies-ea169); saveguard, savebarrier, compaction, saveaudit selftests exit 0; asi, two packages, PLAN, ledger rows.

Open:
- Restack on the new copy-first head: expect adjacent-line conflicts with its op 24 in `savewrite.cpp` and `clouded-carry.inl`; rebuild and register new builds after it.
- No selftest-all, no queue, no gate-check, not run in game, no `--record-mutation` (mutants run at the fold).
- Earlier build.cmd failures: monojit-test.h reopened fixed %TEMP% names shared by all worktrees (`_wfopen_s` opens unshared), fixed with a per-process name; [inferred] that a parallel selftest caused that failure. selftest.cpp:8247 (timing, `p1bUs >= 10000`) and p5b-test.h:432 passed on this run, cause [inferred] load. Other fixed %TEMP% names remain in other test headers.
- build.cmd is LF only; started from PowerShell with `&` it failed with "'Builds' is not recognized". Ran a CRLF copy (build/build-crlf.cmd) with exit 0.
- `game-copy` in this worktree is a junction: remove only with `tools/worktree-clean.ts`.
