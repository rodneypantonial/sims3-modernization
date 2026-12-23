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

## Old-frame IL compare (branch `bugfix/old-frame-check-1224`, stopped at the context limit)

Tool: `tools/old-frames.ts <base ref> --asm <assemblies dir>` with `TS3_REF_DIR` set. It builds the base and the working tree
with each ref's own build script, finds where a saved frame lands, compares locals, evaluation stack under calls and callee names and
return types, and filters by the call graph (`waiting-hook-sleep.ts`; class `no` = dropped from the list; newobj callees not followed).

Results (build and script, no game load):
- v0.3.5: 3418 same, 22 FAIL (18 `can sleep: yes`, 4 unknown), 456 dropped.
- v0.3.6: 3946 same, 9 FAIL (7 yes, 2 unknown), 351 dropped.
- Case 1 is NOT harmless: v0.3.6 `LsfGhostHook.GhostHook` is `can sleep: yes` by call graph and lands in `BfxSingedHook.AddHook`.
  Not fixed yet. Fix idea: change AddHook's opcodes (no behaviour change), after checking AddHook frames of both releases.
- Case 2: `CbAdvKeysLoad` renamed local, class `unknown` (not proven either way). `CloudedAdvKeysDrop` is not in the FAIL list.
  Why it is absent (class `no`) is not checked separately [inferred].
- `can sleep: yes`, v0.3.5: AgeUpSwapCheck LiveMeta DirectB14 DefCmpObj FlipCheck PickDueSims EnvScopeOf CcPlan FarHubEnsure
  LhEnsureTask OutfitWaitCheck SwFinish UfStuckDefer UfSiteWhy WpWhy RouteBackoffHook.AsyncKindStart MtHooks.WinHook FtaHook.BringHook.
- v0.3.6: AgeUpSwapCheck FarHubEnsure LhEnsureTask OutfitWaitCheck MtHooks.WinHook FtaHook.BringHook LsfGhostHook.GhostHook.
  Most differ only in callee names (same opcodes, another callee); each needs a read: harmless rename, or changed frame.
  `MtHooks.WinHook` contradicts the allow.txt reason "nothing under it yields" (read the witness first).

## Next
1. Read the full lines (`build/of-v0.3.x.txt`, rebuild with the tool) and the witness path for each `yes`; fix or justify. Fix case 1.
2. Wire `compareFrames` into `tools/selftest/hookbodies/run.ts`: key `Class.Method#frame[@ref]` (extend the `parseAllow` regex),
   a known bad pair in the self-check (literal `M` objects are enough), SKIP line without `TS3_REF_DIR` assemblies.
3. Case 4: allow.txt reasons (Mt*Hooks "nothing under it yields"), checked against the call graph.
4. Dropped frames are listed as a count only (`r.dropped`); v0.3.5 and v0.3.6 are treated the same. No decision taken.
5. Run compile, hookbodies (both bases), waitinglocals, householdexempt, rhhousehold: none run on this branch yet.
