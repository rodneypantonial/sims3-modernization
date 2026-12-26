# far-recover-body-1226 (WIP, local only, not pushed)

Far Sim lost its body: desim-return's recover window refused NRaas Overwatch InstantationCheck, which destroys on false.
Done: rule + log line `recover-allowed-return`, cases and source pins (`node tools/selftest/unloaddesim/run.ts`: pass, 155 shape checks; mutants not completed).
Left: EA 1.69 package, builds.json row, rerun queue (needs the logging commits 689f8ee82, 9c4cc87c4, 39b6ed79f and follow-ups from bugfix/far-claim-gone-log-1226 for the destroy stack), docs/pre-mortem, PLAN.md, fix-ledger row, dry-run, preflight, test-audit, game run.
