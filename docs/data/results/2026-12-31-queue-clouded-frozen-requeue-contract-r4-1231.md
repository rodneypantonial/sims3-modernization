# Queue clouded-frozen-requeue-contract-r4-1231 2026-12-31

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/clouded-frozen-requeue-contract-r4-1231-2026-12-31.jsonl`.

## 2026-12-31T15:27 UTC, build 22e906ad31, jobs clouded-frozen-requeue-bp-rerun2-1230

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| clouded-frozen-requeue-bp-rerun2-1230 | 15:27 (23:27) | 4 | **FAIL** | FAIL: repro step log_match answer does not match /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: recloud out lot=0xF59000345CBEAE40 /: log_match: born-second-pass drop lot=0xF59000345CBEAE40<br>FAIL: events not fired: log /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: recloud out lot=0xF59000345CBEAE40 / 0 lines (want >= 1) [cut: full row in the jsonl] | 1 | 1914.7/1835.1/1702.4 -> 1962.4/1885.7/1697.9 | - | timing: invalid (job FAIL: FAIL: repro step log_match answer does not match /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: reclou; noise high; correctness-only tool ProbeSnap.CallSites); build: asi 040bda343a27 ts3native.asi.frozen-requeue-contract-r2-1230/ts3native.asi.frozen-requeue-asi-commit-1230 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |

Stopped: clouded-frozen-requeue-bp-rerun2-1230 failed (stopQueueOnFail): FAIL: repro step log_match answer does not match /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: recloud out lot=0xF59000345CBEAE40 /: log_match: born-second-pass drop lot=0xF59000345CBEAE40 | FAIL: events not fired: log /born-second-pass recloud lot=0xF59000345CBEAE40 answer recloud: recloud out lot=0xF59000345CBEAE40 / 0 lines (want >= 1) | FAIL: forbidden log lines: log /born-s.
