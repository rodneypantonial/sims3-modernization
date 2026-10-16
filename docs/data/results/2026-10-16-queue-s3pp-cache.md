# Queue s3pp-cache 2026-10-16

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/s3pp-cache-2026-10-16.jsonl`.

## 2026-10-16T01:14 UTC, build 99f46ec, jobs bp-s3pp-cache-on, bp-s3pp-cache-off

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-s3pp-cache-on | 01:14 (09:14) | 9.5 | **FAIL** | FAIL: profile 10 min, unseeded (rng-compare.ts) | 1 | 2172.9/1836.1/1548.9 -> 2316.6/2106.1/1293.1 | - | S3PP Mono caches on (installed default): stutter profile with simstack sampling, compare with -off |
| bp-s3pp-cache-off | 01:23 (09:23) | 9.1 | **FAIL** | FAIL: profile 10 min, unseeded (rng-compare.ts) | 1 | 2174.2/1853.1/1548.9 -> ? | - | S3PP MonoTypeEHashProbe + MonoIsinstCache off: does mono_metadata_type_equal come back (docs/29 §5)? |

## 2026-10-16T01:43 UTC, build 2b45b85, jobs bp-s3pp-cache-on, bp-s3pp-cache-off

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-s3pp-cache-on | 01:43 (09:43) | 12.1 | PASS | PASS: profile 10 min, unseeded (rng-compare.ts) | 0 | 2185.8/1834.3/1548.9 -> 2280.7/2083.5/1325.1 | - | S3PP Mono caches on (installed default): stutter profile with simstack sampling, compare with -off |
| bp-s3pp-cache-off | 01:55 (09:55) | 12 | PASS | PASS: profile 10 min, unseeded (rng-compare.ts) | 0 | 2179.3/1838.6/1548.9 -> 2266.4/2090.8/1309.1 | - | S3PP MonoTypeEHashProbe + MonoIsinstCache off: does mono_metadata_type_equal come back (docs/29 §5)? |
