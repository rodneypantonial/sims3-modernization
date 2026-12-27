# saveas-keep-old-1228 handoff

Design: docs/1071. Base 031b6a10a (copy-first-save-1227).

Done: managed + native op 25, saveguard selftest ok before this session, native op 25 behaviour test (clouded-test.h), 1.67 backup step and load menu checked by disassembly (docs/1071).

Open:
- Native: asi built; `out-saveas\selftest.exe --clouded` exit 0, clouded PASS, with the new test. The full `build.cmd` still exits 1: 1st this session at selftest.cpp:8247 (p1bUs >= 10000, timing), 2nd at monojit-test.h:2243 (`_wfopen_s` of its ini failed; [inferred] another selftest running on the machine), earlier p5b-test.h:432. None in code this branch touches. Helper tools after selftest.exe were not built. Rerun on a quiet machine.
- Managed builds 1.67 and EA 1.69 (TS3_REF_DIR = game-copy\\assemblies-ea169, absolute); selftests saveguard, savebarrier, saveaudit (600 s), compaction, one at a time.
- No builds.json entry, no queue, no gate-check, no selftest-all, no `--record-mutation` (mutants run at the fold).
- copy-first worktree had an uncommitted native op 24 (`SwLost`): expect adjacent-line conflicts in `savewrite.cpp` and `clouded-carry.inl`.
- `game-copy` in this worktree is a junction: remove only with `tools/worktree-clean.ts`.
