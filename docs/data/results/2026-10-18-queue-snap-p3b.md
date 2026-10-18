# Queue snap-p3b 2026-10-18

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/snap-p3b-2026-10-18.jsonl`.

## 2026-10-18T14:50 UTC, build 95dc843, jobs bp-snap-p3b

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-p3b | 14:50 (22:50) | 12.1 | PASS | PASS: profile 10 min, seed 12345 (rng-compare.ts) | 0 | 2243.7/1878.6/1446.2 -> 2361.5/2131.2/1209.3 | asyncStarted +11480, asyncRefused +55, asyncCollected +11478, asyncDropped +1, asyncUs +79083949, asyncMaxUs +248465, asyncPumpUs +48483277, asyncPumpWaits +7632, asyncRefusedM1Pending +49, asyncBackoffs +2, asyncQueueFull +6, asyncQueueMax +5 | docs/94 §16 P3-B: [RouteSnap] Enabled=1 Lots=replay, design B replay clone of the lot footprints / quadtrees + lot audit only, no search (0.28.0, counters v49), Prebuild=1 (every lot graph built at load, Rodney 2026-10-18); env-on settings (async + gate + D), BP Spring, seeded; after: node tools/harness/snap-audit-report.ts <row.nativeDump> --log <row ts3native.log>; pass = no crash, rpReady bits  |
