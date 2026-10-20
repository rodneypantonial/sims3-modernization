# Queue mono-m5-probe 2026-10-20

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/mono-m5-probe-2026-10-20.jsonl`.

## 2026-10-20T04:35 UTC, build 73f0c5c, jobs bp-mt-p1, bp-mt-gates-off, bp-mt-idle-worker

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-mt-p1 | 04:35 (12:35) | 6.6 | PASS | PASS: profile 5 min, seed 12345 (rng-compare.ts) | 0 | 2160.9/1849.1/1532.9 -> 2221.5/1922.1/1484.9 | - | noise: high (other apps 26.6% of game CPUs); others on game CPUs 26.6%; clock avg/min 4134/4062 MHz; Mono M5 probe (docs/30 §14, docs/120). Correctness/smoke only, timing noisy: 5 min profile, no A/B, no perf verdict. Answers I-120-1 (which thread is registered with Boehm today): [MonoThread] Enabled=1 Mode=0 (P1/P2 only, no GcLock, no FrameTls, no worker). Read the v18 counters in -native.json (m |
