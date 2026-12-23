# Handoff: third-fold hook frame review fixes (2026-12-24)

Branch `bugfix/third-fold-selftests-1224`. Stopped at the context limit.

## Done
- Item 1 and 2: compared the IL of the v0.3.5 and v0.3.6 builds with this head (checksum and local types per method, including where SsRemap lands a dropped frame) [verified by build and script; no game load].
  - 9 RhHh hooks (LocHook, WorklotHook, 2x GradHook, ReqHook, SetupHook, TargetHook, DoneHook, CostHook) had a list local in the release and a long now with equal checksum. `RhHhUnlend(l, 0)` changes the opcodes; the old frame drops.
  - v0.3.5 `CrSwe0.StartHook` frames would have resumed in `HbwHook.WaitHook_v035` (same checksum, other locals). That kept body is removed; both restart once.

## Open
- v0.3.6 `LsfGhostHook.GhostHook` checksum equals head `BfxSingedHook.AddHook` (other signature). Harmless only if `Urnstone.GhostToSim` never sleeps [inferred, not checked].
- `CloudedAdvKeysDrop`, `CbAdvKeysLoad`: local type renamed (SpKeyRec to CloudedSpecialCore.Rec); not checked for sleeping [inferred: they do not].
- Evaluation-stack types are not compared.
- No selftest yet for "same checksum, other locals against a released base". Sketch: build the base and head DLLs as in `tools/selftest/ssremap --old`, use `il-checksum.ts` and `methodLocals`.
- Allow.txt reasons for other locals-only entries and the "nothing under it yields" claims: not reviewed. MtHooks and MtShellHooks reasons unchanged.
- Review items 3 (PlayWait.cs:44), 4 (InstProbe.cs:446), 5 (SaveHold.cs:28), 6 (docs/index.md lines): not started. Add this file to docs/index.md too.
- Checks not run on the final head: maptag, clearnpc, playwait, probe tests, rhhousehold/savehold if not reported.
