# far-claims-tied rerun12 handoff (2026-12-21)

Done (WIP commit on bugfix/far-claims-tied-wake-1221): rerun11 HOLLOW root cause and fix, docs/405 §29.
- UnloadDesimCore.VisitorOut + 3 selftest cases; FarTake sUhFrom (take lot) replaces sUhHomeOut at the take; FarSimT4 Ft4Frame sets wasOut once CbIndex(from) >= 0; source pin in tools/selftest/unloaddesim/run.ts.
- `node tools/selftest/unloaddesim/run.ts` pass (124 checks). `--mutate`: 115 killed in the first run; the full run was not read to the end: rerun it and record with gate-check --record-mutation.

Open (next agent):
1. Build ts3fixes for EA 1.69 like 28824759c; register `ts3fixes.package.claims-tied-visitor-1221-ea169` with `builds.ts register --lineage bugfix-far-claims-tied-wake-1221`; stage in game-copy.
2. Queue tools/harness/queues/far-claims-tied-rerun12-1221.json: copy rerun11, repin fixesPackage, gateBranch; dry-run.
3. fix-ledger row; `node tools/selftest-all.ts` 0 FAIL.
4. `node <main>/tools/harness/gate-check.ts --branch bugfix/far-claims-tied-wake-1221 --base 0ccaaf3c5`.
5. Push to dev; chain.ts start far-claims-tied-rerun12-1221 --after <newest probe-out/queue/chain-*.log>; one autoshare (pattern C:\ts3wt\_selftest-logs\start-slot4-1221g.cjs).
6. PR #3 comment (rodneypantonial/sims3-modernization-dev issue 3): cause + fix + rerun12.
