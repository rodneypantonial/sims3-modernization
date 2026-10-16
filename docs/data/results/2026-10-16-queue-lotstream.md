# Queue lotstream 2026-10-16

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/lotstream-2026-10-16.jsonl`.

## 2026-10-16T00:39 UTC, build def4796, jobs bp-lotstream-s3ss-on, bp-lotstream-s3ss-off, ip-lotstream-s3ss-on

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-lotstream-s3ss-on | 00:39 (08:39) | 8.9 | PASS | PASS: profile 6 min, unseeded (rng-compare.ts) | 0 | 2147.8/1852.1/1532.9 -> 2265.5/2038.6/1340.2 | lotAddMaxUs -284, pumpCalls +22519, pumpUs +1762245, pumpMaxUs -53527, lotScoreCalls +5640, lotScoreUs +84927 | G13 / docs/28 §5.5: lot streaming cost during the street-zoom pan, S3SS LotStreamingOptimizations on (installed default) |
