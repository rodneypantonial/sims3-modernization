# Queue snap-p3b 2026-10-20

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/snap-p3b-2026-10-20.jsonl`.

## 2026-10-20T00:38 UTC, build 58aef41, jobs ip-snap-p3b

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| ip-snap-p3b | 00:38 (08:38) | 11.7 | PASS | PASS: profile 10 min, seed 12345 (rng-compare.ts) | 0 | 2236/2017.5/1412.7 -> 2232.9/2056.2/1372.6 | asyncStarted +5068, asyncRefused +85, asyncCollected +5059, asyncDropped +9, asyncUs +55572368, asyncMaxUs +350002, asyncPumpUs +42653425, asyncPumpWaits +4266, asyncRefusedM1Pending +22, asyncBackoffs +82, asyncQueueFull +4, asyncQueueMax +7 | the same on Isla Paradiso (houseboats, water, EP portals, more footprint churn) |
