# Queue clouded-frozen-requeue-contract-r3-1231 2026-12-31

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/clouded-frozen-requeue-contract-r3-1231-2026-12-31.jsonl`.

## 2026-12-31T11:16 UTC, build 4b15a8d4b3, jobs clouded-frozen-requeue-bp-rerun2-1230

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| clouded-frozen-requeue-bp-rerun2-1230 | 11:16 (19:16) | 3.9 | **FAIL** | FAIL: repro step log_match answer does not match /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: recloud out lot=0xF59000345CBEAE40 /: log_match: born-second-pass drop lot=0xF59000345CBEAE40<br>FAIL: events not fired: log /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: recloud out lot=0xF59000345CBEAE40 / 0 lines (want >= 1) [cut: full row in the jsonl] | 1 | 1834.6/1755.3/1741.7 -> 1881/1798.3/1741.3 | - | timing: invalid (job FAIL: FAIL: repro step log_match answer does not match /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: reclou; noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 040bda343a27 ts3native.asi.frozen-requeue-contract-r2-1230/ts3native.asi.frozen-requeue-asi-commit-1230 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |

Stopped: clouded-frozen-requeue-bp-rerun2-1230 failed (stopQueueOnFail): FAIL: repro step log_match answer does not match /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: recloud out lot=0xF59000345CBEAE40 /: log_match: born-second-pass drop lot=0xF59000345CBEAE40 | FAIL: events not fired: log /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: recloud out lot=0xF59000345CBEAE40 / 0 lines (want >= 1) | FAIL: forbidden log lines: log /born-s.
