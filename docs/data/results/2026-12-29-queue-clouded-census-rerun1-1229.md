# Queue clouded-census-rerun1-1229 2026-12-29

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/clouded-census-rerun1-1229-2026-12-29.jsonl`.

## 2026-12-29T00:56 UTC, build 3b11b49fc1, jobs cvl-census-mark-1229, cvl-census-born-1229

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| cvl-census-mark-1229 | 00:57 (08:57) | 3.6 | **FAIL** | FAIL: step failed<br>FAIL: events not fired: log /^ts3fixes: visitor-clear: switch=True/ 0 lines (want >= 1)<br>PASS: no forbidden log lines<br>PASS: 0 new script errors (max 0) | 1 | 1339.4/1255/1897.1 -> 1911.5/1836.9/1737.9 | - | timing: invalid (job FAIL: FAIL: step failed; FAIL: events not fired: log /^ts3fixes: visitor-clear: switch=True/ 0 lines (want >= 1); noise medium; correctness-only tool ProbeSnap.CallSites) [cut: full row in the jsonl] |

Stopped: cvl-census-mark-1229 failed (stopQueueOnFail): FAIL: step failed | FAIL: events not fired: log /^ts3fixes: visitor-clear: switch=True/ 0 lines (want >= 1).
