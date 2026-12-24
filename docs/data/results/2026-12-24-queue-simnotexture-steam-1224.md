# Queue simnotexture-steam-1224 2026-12-24

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/simnotexture-steam-1224-2026-12-24.jsonl`.

## 2026-12-24T17:31 UTC, build 01f9c7a239, jobs simnotex-off-crash, simnotex-on-world

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| simnotex-off-crash | 17:31 (01:31) | 0.1 | **VOID** | VOID (harness): agentPackage game-copy/ts3agent.package.v037-1224-steam167 is not ts3agent.package.v037-1224-steam167 of builds.json (sha256 900bf98aabc3, registered 53d8deccf706) (refused before touching the game)<br>FAIL: UNKNOWN: no ts3native.log copy, log rules not checked<br>FAIL: events not fired: log /^OK   ea fix: SimNoTextureRepro \(TEST KEY\)/ 0 lines (want >= 1) | - | ? -> ? | - | timing: invalid (job FAIL: FAIL: UNKNOWN: no ts3native.log copy, log rules not checked; FAIL: events not fired: log /^OK   ea fix: SimNoTextureRepr; noise unknown; correctness-only tool ProbeSnap.CallSites); [est 6 min] Fix off [cut: full row in the jsonl] |

Stopped: harness setup error, job VOID (not a game FAIL): agentPackage game-copy/ts3agent.package.v037-1224-steam167 is not ts3agent.package.v037-1224-steam167 of builds.json (sha256 900bf98aabc3, registered 53d8deccf706) (refused before touching the game).

## 2026-12-24T18:36 UTC, build be367f97a3, jobs simnotex-off-crash, simnotex-on-world

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| simnotex-off-crash | 18:36 (02:36) | 2.5 | PASS | ea-sim-no-texture: PASS: steps done (no watch) (expected: off: AV read 0x14 at 0x5EBE31 at the first Sim build. on: no crash, 'ea fix: SimNoTexture #1' in ts3native.log, Sims drawn without their composite)<br>PASS: repro events fired | 0 | 1895.7/1768.5/1694.6 -> 1895.3/1768/1694.6 | - | timing: invalid (noise high; correctness-only tool ProbeSnap.CallSites); build: asi 20417d70d927 ts3native.asi.simnotexture-steam-1224 ts3native 0.36.373-v037 (log ok); ts3fixes tuning 9432be0cec24 ts3fixes.package.simnotexture-steam-1224 (expected game-copy/ts3fixes.package.simnotexture-steam-1224); noise: high (other apps 47.8% of game CPUs); others on game CPUs 47.8% [cut: full row in the jsonl] |
| simnotex-on-world | 18:39 (02:39) | 2.2 | **FAIL** | ea-sim-no-texture: PASS: steps done (no watch) (expected: off: AV read 0x14 at 0x5EBE31 at the first Sim build. on: no crash, 'ea fix: SimNoTexture #1' in ts3native.log, Sims drawn without their composite)<br>FAIL: events not fired: log /ea fix: SimNoTexture #1: request / 0 lines (want >= 1)<br>PASS: 0 new script errors (max 0) | 0 | 1925.8/1798.4/1689.7 -> 1921/1792.7/1689.7 | - | timing: invalid (job FAIL: FAIL: events not fired: log /ea fix: SimNoTexture #1: request / 0 lines (want >= 1); noise high; correctness-only tool ProbeSnap.CallSites); build: asi 20417d70d927 ts3native.asi.simnotexture-steam-1224 ts3native 0.36.373-v037 (log ok); ts3fixes tuning 9432be0cec24 ts3fixes.package.simnotexture-steam-1224 (expected game-copy/ts3fixes.package.simnotexture-steam-1224) [cut: full row in the jsonl] |
