# cvl-census r4: skip reasons and slow-route callers (handoff 2026-12-29)

## Done (part 1, branch bugfix/recloud-frozen-timeout-1229)
- `CloudedSecondMark.cs`: `cloudedborn: born-second-pass skip lot=0x.. why=<reason>` for every deferred lot the second pass leaves loaded (household ones too).
- `syncphases.cpp`: the caller of a long sync plan is on its own line, `route phases: sync plan caller N ms, managed caller A < B` (the 512-byte line cut it off before).
- `tools/harness/census-sync-routes.ts <ts3native log>`: per frozen-timeout, count and ms by caller. Sim id and scope are not available (these plans have route 00000000, so no follower).
- Not checked: selftest-all, native selftest. The native build was started (probe-out/census-reasons); read its result before trusting it.

## Left (part 2, worktree C:/ts3wt/cvl-census-1229, free; its commit is 0cb438cd0e)
1. `tools/harness/lot-census.ts`: it waits only on reasons `ready` / `wait`. A `refused:frozen-timeout` or `save` cancel with retries left is still queued (at most 3 retries, df1aa7102c, `SaveAllCore.SecondRequeue`); treat it as waiting, final once the retries are used up. Add a self-check case. The two untracked docs/data/results/*rerun2/3*.md stay.
2. Merge part 1, build ts3native and the ts3fixes package, register both.
3. Repin `clouded-census-rerun4-1229.json` (TS3_PROPAGATE=0): asi, iniBase, fixesPackage, version regex and its regexCases.
4. Same job, add ini `RouteJobPhases.SyncPlans=1`, `RouteJobPhases.SyncLinesPerMin=200`, `RouteAsync.LogFallbackCaller=8`; logRequire (each with regexCases) `^OK   route phases SyncPlans` and `cloudedborn: born-second-pass skip lot=0x[0-9A-F]{16} why=` (>= 1, so the run cannot pass hollow).
5. test-audit.ts, queue dry run, `node tools/harness/gate-check.ts --branch bugfix/cvl-census-1229`. Stop if only the selftest-all stamp is missing. Do not start the chain.
