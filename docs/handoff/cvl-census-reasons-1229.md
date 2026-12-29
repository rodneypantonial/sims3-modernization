# cvl-census r4: skip reasons and slow-route callers (handoff 2026-12-29)

## Done (branch bugfix/cvl-census-1229, part 1 bugfix/recloud-frozen-timeout-1229 merged in)
- `CloudedSecondMark.cs`: `cloudedborn: born-second-pass skip lot=0x.. why=<reason>` for every deferred lot the second pass leaves loaded (household ones too).
- `syncphases.cpp`: the caller of a long sync plan is on its own line, `route phases: sync plan caller N ms, managed caller A < B`.
- `tools/harness/census-sync-routes.ts <ts3native log>`: per frozen-timeout, count and ms by caller. Sim id and scope are not available (these plans have route 00000000).
- `lot-census.ts`: a lot the second pass requeued (frozen-timeout, save or stale walk, retry left) counts as waiting; after 3 retries it is final.
- Builds `cvl-census-r4-1229` (asi, ini, ts3fixes package) registered; `clouded-census-rerun4-1229.json` pins them, sets the three route ini switches and requires the SyncPlans OK line and a skip reason line.
- Tested: native build and selftest, savecomplete, householdexempt, recloudtrigger, census-sync-routes and lot-census self-checks, test-audit `--at start`, queue dry run.

## Left
- selftest-all stamp (not run: both heavy slots were taken).
- gate-check on 56820597bb: rc=1, no result rows, only git merge-base warnings and slow dry-run lines (probe-out/gate.json), last warning group includes `fatal: master...dev/records/mutation: no merge base` (link to the exit not checked). Rerun `node tools/harness/gate-check.ts --branch bugfix/cvl-census-1229` and read its rows before starting.
- Start (from C:/ts3wt/cvl-census-1229): `node tools/harness/chain.ts start cvl-census-r4-1229 --stop-on-fail C:/ts3wt/cvl-census-1229:tools/harness/queues/clouded-census-rerun4-1229.json`.
- The two untracked docs/data/results/*rerun2/3*.md stay.
