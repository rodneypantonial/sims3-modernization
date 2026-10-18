# Queue snap-probe 2026-10-18

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/snap-probe-2026-10-18.jsonl`.

## 2026-10-18T09:27 UTC, build 0521901, jobs bp-snap-probe, ip-snap-probe

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-probe | 09:27 (17:27) | 5 | **FAIL** | cycle.ts --save exit 1 | - | ? -> ? | - | docs/94 §7: [ProbeSnap] indirect call/jmp targets of the routing closure (0.23.0, counters v43), env-on settings (async + job queue + D), BP Spring, seeded; after: node tools/harness/snap-report.ts <row.nativeLog>; pass = vcReady 1, vcFaults 0, no crash, vcHits / 600 s within the overhead budget |
