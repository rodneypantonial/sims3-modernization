# Handoff: clouding vs Apex lot streaming (2026-12-12)

Branch `feature/clouding-apex-streaming-1212`, worktree `.claude/worktrees/clouding-apex-1212` (game-copy junction linked). Design: docs/1007.
Done: apex.cpp names (current Apex), LotStream/Verify no lot stand-down, `CloudedNative.LodDist` + `ClLodDistAt`, ring
`CloudedCore.CameraNearM`, read-back line, selftests (native clouded + apex, managed cloudedcensus: 3/3 ring mutants killed).
Native build `out-cloudapex` built + full selftest green before the read-back edit (managed only after).
Open (next agent):
1. Native mutants m1-m4 (scratchpad mut dir, run.cmd; expected all killed) - rerun if result lost; record with gate-check --record-mutation.
2. Version string suffix, stage `game-copy/ts3native.asi.clouding-apex-1212` + ini + `ts3fixes.package.clouding-apex-1212`
   (build-fixes.ts --on the 35 kClouded* from clouded-sweep-1205 smoke job), register in builds.json.
3. Queue `tools/harness/queues/clouding-apex-ls-1212.json` (.hold, gateBranch): smoke + alone + with
   (apexToml patches.LotDetailRange.enabled=true, patches.LotDetailRange.distance=300, patches.LotVisibilityOverride.enabled=true),
   repro lotstream-pan on Baseline-BP + clouded logRequire from clouded-sweep-1205, logRequire `cloudedborn: camera ring lod=300 ring=456` (with) / `lod=70 ring=250` (alone), regexCases; dry-run.
4. selftest-all, gate-check, PLAN.md fix ledger.
Runs alive: none.
