# Queue routealloc 2026-10-22

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/routealloc-2026-10-22.jsonl`.

## 2026-10-22T07:34 UTC, build 91ad3f6f, jobs bp-routealloc-probe, ip-routealloc-probe

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-routealloc-probe | 07:34 (15:34) | 1.9 | **CRASH** | FAIL: profile 3 min, seed 12345 (rng-compare.ts)<br>FAIL: game died at 07:36:29 (TS3W.exe process gone) | 1 | 2231.4/1854.9/1462.2 -> ? | - | noise: high (other apps 20.3% of game CPUs); others on game CPUs 20.3%; clock avg/min 4163/4149 MHz; Bridgeport, release defaults + [RouteJobPhases]. Read: allocator ms/s per kind, top rows by self time (site, parent phase call, calls/job, mean bytes), PathNodes_Insert grows by capacity (how many vectors pass 16 / 64 nodes), jobs by allocator calls.; 2026-10-22T01:11:05.000Z  ACCESS_VIOLATION read |
| ip-routealloc-probe | 07:36 (15:36) | 1.8 | **CRASH** | FAIL: profile 3 min, seed 12345 (rng-compare.ts)<br>FAIL: game died at 07:38:19 (TS3W.exe process gone) | 1 | 2231.9/1834.1/1484.9 -> ? | - | noise: high (other apps 20.5% of game CPUs); others on game CPUs 20.5%; clock avg/min 4139/4116 MHz; Isla Paradiso, release defaults + [RouteJobPhases]. Read: as BP, plus the water planner's 16-byte site 0x6DFE2D (via 0x620560, K8's top site on water legs) and foreign jobs.; 2026-10-22T01:11:05.000Z  ACCESS_VIOLATION reading from address 0x00000010 (Unmappable address)  at 0x0084eac3 in TS3W.exe   |

Stopped: two jobs in a row crashed.
