# Queue snap-p5c 2026-10-20

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/snap-p5c-2026-10-20.jsonl`.

## 2026-10-20T06:57 UTC, build 27694f1, jobs bp-snap-p5c, ip-snap-p5c

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-p5c | 06:57 (14:57) | 11.7 | PASS | PASS: profile 10 min, seed 12345 (rng-compare.ts) | 0 | 2227.2/2034/1407.2 -> 2394.4/2300.4/1128.4 | asyncStarted +14306, asyncRefused +225, asyncCollected +14196, asyncDropped +5, asyncUs +86546707, asyncMaxUs +190026, asyncPumpUs +57146731, asyncPumpWaits +13191, asyncRefusedM1Pending +60, asyncSkipped +103, asyncBackoffs +119, asyncQueueFull +7, asyncQueueMax +6 | noise: medium (other apps 8.0% of game CPUs); others on game CPUs 8.0%; clock avg/min 4117/4069 MHz; docs/94 §22.11 / §22.22 P5c step 4 (0.35.19, counters v72): snap-p5b.json plus [RouteSnap] FreeLock=1: during a taken job's clone search every plain sim +0x918 acquire (writers too) gets the lent lock, destroys park one reference and run, an answer with a recorded routing write after the cut is ref |
| ip-snap-p5c | 07:09 (15:09) | 11.7 | PASS | PASS: profile 10 min, seed 12345 (rng-compare.ts) | 0 | 2239.6/2021.3/1414.7 -> 2270.6/2058.8/1364 | asyncStarted +6098, asyncRefused +129, asyncCollected +5967, asyncDropped +11, asyncUs +82656807, asyncMaxUs +443011, asyncPumpUs +61218986, asyncPumpWaits +6226, asyncRefusedM1Pending +48, asyncSkipped +120, asyncBackoffs +61, asyncQueueFull +5, asyncQueueMax +5 | noise: high (other apps 19.7% of game CPUs); others on game CPUs 19.7%; clock avg/min 4132/4066 MHz; the same on Isla Paradiso (houseboats, water, EP portals, more door asks per plan: docs/108 8.78 vs 4.30, so more retakes and a smaller lent share); ShadowWorld IP |
