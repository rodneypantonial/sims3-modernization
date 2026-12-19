# Handoff: bugfix/lotlimit-takeout-1220 (2026-12-20 night, EA 1.69)

Fix 6ef3c2339 (EvrReset at world quit) is pushed. This session: step 1 (audit) done, UNCOMMITTED in the worktree
(a selftest-all/gate-check node process was running, so no commit was made).

## Audit result (per-world job/queue state reset only at a new game's mark or not at all)
- CloudedSecondMark.cs:33 Cb2Reset (sCb2Defer/Feed lot ids, sCb2DueAt/YieldAt): reset only in CbMark (CloudedBorn.cs:568);
  epoch-guarded in its steps, but CloudedHouseboatsLive.cs:112 read sCb2Pending/sCb2Feed unguarded. Added to CbWorldQuit.
- CloudedTwinSlot.cs:28 sTsHeld (lot -> object slot baselines) and CloudedBorn.cs:2095 sCbMsPar (lot -> movie-set parents):
  reset only in CbMark. Added to CbWorldQuit (sCbMsPar needs sCbKept, already cleared at quit).
- CloudedRecloud.cs:2986 sRcHeldSince (take-out wait hold start): never reset at quit; a stale hold gave time back to the
  next world's first job (RcStep 2759). Added `sRcHeldSince = 0` to RcWorldQuit.
- FarSimT4.cs:55/193/194 sFt4Due/sFt4DueCb/sFt4Wakes (SimDescriptions of the quit world): not cleared at quit
  (sFt4.Reset only). Added to the far-shadow quit delegate (FarSimShadow.cs:137).
- Kept as is (by design or covered): mark diag data sCbMarkClasses/Ids/Lv/Out/NoScript, sCbKeepLive, CiMarkClear, FpClear,
  CbSnapClear (reload checks, save/reload snap compare); RtReset/RcWorldLoaded state (reset at load before any step);
  sRtFirst (read only with sRtPending); sVgForceUntil (sVgForceKind reset); sGa2LightsJob, sFscDue (harness probes).
- Selftest: new tools/selftest/worldquitreset/run.ts (7 source checks, ok). tools/selftest/saveguard/run.ts regex fixed:
  6ef3c2339 put EvrReset between ScReset and SgShortReset, which FAILED "the refusals are cleared at world quit" (now ok).

## Not done (next agent)
- docs/405 §10.1 entry + docs/index line + PLAN.md line (code comments already cite docs/405 §10.1).
- Commit (when no selftest-all/gate-check/run-mutants node runs), steps 2-4 of the brief: EA build, builds.ts add
  `ts3fixes.package.lotlimit-takeout-1220-ea169`, refs-resolve-check, repro + queue clouding-worldquit-reset-1220.json,
  fix-ledger, selftest-all, gate-check, push, chain, autoshare, rc4-ea-handoff line, PR #3 note
  (bug not in rc4; check dev/merge/rc1219d-prep-1219 for EvrStep).
