# Handoff: recloud-commit-slice-1228

Branch `feature/recloud-commit-slice-1228` from fcc0bc3a8, not pushed. Design: docs/12387. Nothing run in game.

Done: sliced catalogue walk (`CiWalk`, `RecloudCore.RootWalk/WalkStep/WalkStale`), switch `cloudedrecloudidsslice` ON, slow-destroy log line.

Missing:
- selftest with mutants (in `tools/selftest/recloud`: sliced = one-call visit order, `WalkStale` change seen, mutants; source-order check "stale returns before `CiOutGate` and `OutBegin`")
- update text pins: `tools/selftest/cloudedidentity/run.ts` line 142 (`ciwalk` cost line), `tools/selftest/recloud/run.ts` line 305 (`why = CiOutGate(lot);` is now `CiOutGate(lot, ci);`)
- `tools/harness/fix-repro-check.ts` row for the new switch, docs/index.md line, PLAN.md, fix ledger
- package build registration, queue, gate, selftest-all
- ea/`ef1c05173` seed slice: PLAN/STATUS only say "parked", reason not found (docs on its branch `recloud-native-design-1227` not read)
Compile check: build-fixes --tag rcs1228 exit 0 (build/ts3fixes.package, not registered).
