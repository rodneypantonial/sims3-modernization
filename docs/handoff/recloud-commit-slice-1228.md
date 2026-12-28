# Handoff: recloud-commit-slice-1228

Branch `feature/recloud-commit-slice-1228` from fcc0bc3a8, not pushed. Design: docs/12387. Nothing run in game.

Done: sliced catalogue walk (`CiWalk`, `RecloudCore.RootWalk/WalkStep/WalkStale`), switch `cloudedrecloudidsslice` ON, slow-destroy log line.

Added 12-28: walk at the commit for late references (docs/12387), statics scan warm-up step, `statics=` / `scan=` on `recloud-seed`, selftests and both text pins (selftest recloud, cloudedidentity).

Missing:
- `tools/harness/fix-repro-check.ts` row for `cloudedrecloudidsslice`, docs/index.md line, PLAN.md, fix ledger
- package build registration, queue (read the `clouded-ids: walk` steps=1 line for the cost of the commit walk, and `recloud-seed` statics= / scan=), gate, selftest-all
- ea/`ef1c05173`: do not merge
Compile check: build-fixes --tag rcs1228 (build/ts3fixes.package, not registered).
