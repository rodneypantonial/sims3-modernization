# Handoff: fourth review fixes, bugfix/clouding-separate-save-1227 (stopped on context cap)

Done and committed: queue counts (finding 1), Passport upload sweep ceiling with selftest (2), dead mutant markers (3), docs/1061 (4). `saveguard` and `savebarrier` selftests passed on the sweep commit. No default changed.

To do:
1. Mutants: `node tools/harness/gate-check.ts --run-mutants mods/ts3fixes/src/CloudedSaveGuardCore.cs --check "<check named in that file's header>"`, the same for `CloudedSaveBarrier.cs` (`--check "node tools/selftest/savebarrier/run.ts"`). The new marker in `CloudedSeparateSave.cs` belongs to the `saveguard` check. The sweep's own logic is tested by `saveguard`, not `savebarrier`.
2. Build EA 1.69: `TS3_REF_DIR=<main checkout>/game-copy/assemblies-ea169 node tools/setup/build-fixes.ts --tag separate-save-1227-r4`, copy to `game-copy/ts3fixes.package.separate-save-1227-ea169-r4`, register in docs/data/builds.json as r3 was (lineage `separate-save-1227-ea169`).
3. Repin `-r3` to `-r4` in tools/harness/queues/ea-separate-save-1227.json and save-matrix-separate-save-1227-ea.json (check whether `builds.ts register` did it), docs/1061 section 4 build line.

a3e5d3e6210ac435784d2ccab94cbf2efe3342fe is an ancestor of the head. No push, gate or game run.
