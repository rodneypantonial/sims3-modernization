# Queue atlas-paint-proof-rerun1-1222 2026-12-22

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/atlas-paint-proof-rerun1-1222-2026-12-22.jsonl`.

## 2026-12-22T16:10 UTC, build 1f502bbac4, jobs atlas-tp6-paint-off-strip-8192, atlas-tp6-paint-on-strip-8192

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| atlas-tp6-paint-off-strip-8192 | 16:10 (00:10) | 7.1 | **FAIL** | FAIL: reflect_call_async until [{"path":"sub_state","equals":"EditTown"}]: answer "LiveModeState" unchanged for 184 s (sameMaxS 180)<br>FAIL: events not fired: log /^diag: mem #\d+ mark ev=tp\-\w{8} / 0 lines (want >= 1); log /^diag: mem #\d+ mark ev=tp\-\w{9} / 0 lines (want >= 1); log /^diag: mem #\d+ mark ev=tp\-live / 0 lines (want >= 1) [cut: full row in the jsonl] | 1 | 1341.5/1249.2/1905.6 -> 1773.8/1759.1/1525.6 | - | timing: invalid (job FAIL: FAIL: reflect_call_async until [{"path":"sub_state","equals":"EditTown"}]: answer "LiveModeState" unchanged for 184 s (s; noise high; correctness-only tool ProbeSnap.CallSites); build: asi a2ee78e8685b ts3native.asi.m1126b ts3native 0.36.306-m1126b (log ok); ts3fixes tuning 5f21313c91ab ts3fixes.package.m1126b (expected game-copy/ts3fixes.package.m1126b) [cut: full row in the jsonl] |

Paused after atlas-tp6-paint-off-strip-8192 (AI usage 5h - | 7d 95% (reset 14:00 PHT) | read 1 min ago); resume with `--from atlas-tp6-paint-on-strip-8192`.
