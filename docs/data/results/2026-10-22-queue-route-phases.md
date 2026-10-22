# Queue route-phases 2026-10-22

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/route-phases-2026-10-22.jsonl`.

## 2026-10-22T07:10 UTC, build 5ce8c377, jobs bp-route-phases-verify, ip-route-phases-verify

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-route-phases-verify | 07:10 (15:10) | 2 | **CRASH** | FAIL: profile 3 min, seed 12345 (rng-compare.ts)<br>FAIL: game died at 07:12:29 (TS3W.exe process gone) | 1 | 2226.4/1835.5/1500.9 -> ? | - | noise: high (other apps 28.3% of game CPUs); others on game CPUs 28.3%; clock avg/min 4145/4125 MHz; Bridgeport, release defaults + [RouteJobPhases]. Read: own START phase split (docs/150 §2 sampler estimate: cell A* ~30%, post pass ~19%, PathNodes_Insert ~13%, world A* ~10%), allocator and host-wait shares, foreign jobs if any.; 2026-10-22T01:11:05.000Z  ACCESS_VIOLATION reading from address 0x00 |
| ip-route-phases-verify | 07:12 (15:12) | 1.8 | **CRASH** | FAIL: profile 3 min, seed 12345 (rng-compare.ts)<br>FAIL: game died at 07:14:20 (TS3W.exe process gone) | 1 | 2237.2/1843.5/1484.9 -> ? | - | noise: high (other apps 26.6% of game CPUs); others on game CPUs 26.6%; clock avg/min 4114/4024 MHz; Isla Paradiso, release defaults + [RouteJobPhases]. Read: water paths and world A* share (IP long plans are water-bound, docs/150 §2), foreign jobs and their host-call waits.; 2026-10-22T01:11:05.000Z  ACCESS_VIOLATION reading from address 0x00000010 (Unmappable address)  at 0x0084eac3 in TS3W.exe  |

Stopped: two jobs in a row crashed.
