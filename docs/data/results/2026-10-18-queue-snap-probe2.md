# Queue snap-probe2 2026-10-18

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/snap-probe2-2026-10-18.jsonl`.

## 2026-10-18T11:53 UTC, build de44bff, jobs bp-snap-probe2

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-probe2 | 11:53 (19:53) | 2.3 | **FAIL** | FAIL: profile 10 min, seed 12345 (rng-compare.ts) | 1 | 2132.3/1840.6/1548.9 -> 2132.3/1840.6/1548.9 | - | DRAFT, not run (docs/109 §5): [ProbeSnap] pass 2, site table native/ts3native/vcallsites2.h (pass 1 + 70 extra roots, 1534 sites); same settings as snap-probe.json bp-snap-probe; asi built by the docs/109 §4 steps; after: node tools/harness/snap-report.ts <row.nativeLog> and node tools/indirect-live-vs-static.ts <log> --unfired --sites native/ts3native/vcallsites2.h |

## 2026-10-18T12:03 UTC, build 602b7f7, jobs bp-snap2-build

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
