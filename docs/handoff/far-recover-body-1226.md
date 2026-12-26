# far-recover-body-1226 (local only, not pushed, not run in game)

Far Sim lost its body: desim-return's recover window refused NRaas Overwatch InstantationCheck, which destroys on false. docs/386 §13.

Done: rule + `recover-allowed-return`; queue `far-recover-body-1226-ea`; docs, PLAN.md, fix ledger; EA 1.69 package
`ts3fixes.package.far-recover-body-1226-ea169` (95143cebdf76, source 9daea0fc4, after the dev/master 955fc05bdd merge, lineage far-recover-body-1226), copied to the
main checkout's game-copy; refs-resolve-check, dry-run, preflight (ok, 3 "not checkable" WARN), test-audit `--at write` pass.

Left: game run of the queue, gate (selftest-all, mutants at fold), push, fold. No Steam 1.67 package.
The worktree now has a `game-copy` junction (made by queue dry-run preflight): unlink before removing the worktree.
