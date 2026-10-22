# Queue cellmemo-probe 2026-10-22

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/cellmemo-probe-2026-10-22.jsonl`.

## 2026-10-22T07:19 UTC, build b013bec5, jobs bp-cellmemo-verify, ip-cellmemo-verify

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-cellmemo-verify | 07:20 (15:20) | 2.1 | **CRASH** | FAIL: profile 3 min, seed 12345 (rng-compare.ts)<br>FAIL: game died at 07:22:05 (TS3W.exe process gone) | 1 | 2136/1834.8/1580.9 -> ? | - | noise: high (other apps 31.8% of game CPUs, NOT comparable (load or clock)); others on game CPUs 31.8%; clock avg/min 4125/4066 MHz; Bridgeport, release defaults + [RouteJobPhases] + [CellMemoProbe]. Read would-hit ms/s (decision: >= 5 builds M), repeat share per wrapper, per-plan max and histogram.; 2026-10-22T01:11:05.000Z  ACCESS_VIOLATION reading from address 0x00000010 (Unmappable address)  a |
| ip-cellmemo-verify | 07:22 (15:22) | 2.2 | **CRASH** | FAIL: profile 3 min, seed 12345 (rng-compare.ts)<br>FAIL: game died at 07:24:17 (TS3W.exe process gone) | 1 | 2233.6/1854.6/1476.9 -> ? | - | noise: high (other apps 45.9% of game CPUs, NOT comparable (load or clock)); others on game CPUs 45.9%; clock avg/min 3887/3780 MHz; Isla Paradiso, release defaults + [RouteJobPhases] + [CellMemoProbe]. Read as BP (IP plans are water-bound: fewer in-room legs expected).; 2026-10-22T01:11:05.000Z  ACCESS_VIOLATION reading from address 0x00000010 (Unmappable address)  at 0x0084eac3 in TS3W.exe  stac |

Stopped: two jobs in a row crashed.
