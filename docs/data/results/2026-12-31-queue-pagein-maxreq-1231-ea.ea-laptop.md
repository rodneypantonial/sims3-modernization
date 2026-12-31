# Queue pagein-maxreq-1231-ea 2026-12-31

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/pagein-maxreq-1231-ea-2026-12-31.jsonl`.

Machine: ea-laptop

## 2026-12-31T13:41 UTC, build 671d18c751, jobs pagein-maxreq-smoke, pagein-maxreq-tour

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note | machine |
|---|---|---|---|---|---|---|---|---|---|
| pagein-maxreq-smoke | 13:48 (21:48) | 9.7 | **FAIL** | FAIL: step failed<br>REPORT: recloud sim-check: lines=1 total-ms max=10.3039999008179 worst-ms max=10.3039999008179<br>HOLLOW: pagein max-req: 0 page-ins, no max-req= read<br>PASS: no forbidden log lines<br>PASS: 0 new script errors (max 0) | 1 | 1582.1/1317.4/2044.7 -> 2162.3/1806.5/1660.8 | - | timing: invalid (job FAIL: FAIL: step failed; noise high; correctness-only tool ProbeSnap.CallSites); build: asi 8d96e7ca9294 ts3native.asi.pagein-maxreq-1231-ea169 ts3native 0.36.381-clfinal1231b (log ok); ts3fixes tuning 03cfdafb4bce ts3fixes.package.pagein-maxreq-1231-ea169 (expected game-copy/ts3fixes.package.pagein-maxreq-1231-ea169); noise: high (other apps 87.2% of game CPUs [cut: full row in the jsonl] | ea-laptop |

Stopped: pagein-maxreq-smoke failed (stopQueueOnFail): FAIL: step failed.

## 2026-12-31T16:20 UTC, build 392de2feed, jobs pagein-maxreq-smoke, pagein-maxreq-tour

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note | machine |
|---|---|---|---|---|---|---|---|---|---|
| pagein-maxreq-smoke | 16:24 (00:24) | 12.1 | **FAIL** | FAIL: step failed<br>REPORT: recloud sim-check: lines=21 total-ms max=12.2720003128052 worst-ms max=12.2720003128052<br>HOLLOW: pagein max-req: 0 page-ins, no max-req= read<br>PASS: no forbidden log lines<br>PASS: 0 new script errors (max 0) | 1 | 1605.5/1330/2044.7 -> 2182.6/1851.3/1639.7 | - | timing: invalid (job FAIL: FAIL: step failed; noise high; correctness-only tool ProbeSnap.CallSites); build: asi 8d96e7ca9294 ts3native.asi.pagein-maxreq-1231-ea169 ts3native 0.36.381-clfinal1231b (log ok); ts3fixes tuning 03cfdafb4bce ts3fixes.package.pagein-maxreq-1231-ea169 (expected game-copy/ts3fixes.package.pagein-maxreq-1231-ea169); noise: high (other apps 84.9% of game CPUs [cut: full row in the jsonl] | ea-laptop |

Stopped: pagein-maxreq-smoke failed (stopQueueOnFail): FAIL: step failed.

## 2026-12-31T18:28 UTC, build cf7ca50824, jobs pagein-maxreq-smoke, pagein-maxreq-tour

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note | machine |
|---|---|---|---|---|---|---|---|---|---|
| pagein-maxreq-smoke | 18:31 (02:31) | 9.2 | PASS | pagein-maxreq-smoke-sv: PASS: steps done (no watch) (expected: sliced-pagein done lines that carry max-req=)<br>REPORT: recloud sim-check: lines=2 total-ms max=14.5920000076294 worst-ms max=14.5920000076294<br>REPORT: pagein max-req: page-ins=7 lot30: n=6 total-ms=116 max-ms=29; create: n=1 total-ms=2 max-ms=2<br>PASS: no forbidden log lines<br>PASS: 0 new script errors (max 0) | 0 | 1572.1/1308.6/2044.7 -> 2192.4/1839.5/1618.9 | - | timing: invalid (noise high; correctness-only tool ProbeSnap.CallSites); build: asi 8d96e7ca9294 ts3native.asi.pagein-maxreq-1231-ea169 ts3native 0.36.381-clfinal1231b (log ok); ts3fixes tuning 03cfdafb4bce ts3fixes.package.pagein-maxreq-1231-ea169 (expected game-copy/ts3fixes.package.pagein-maxreq-1231-ea169); noise: high (other apps 85.8% of game CPUs, NOT comparable (load or clock)) [cut: full row in the jsonl] | ea-laptop |
| pagein-maxreq-tour | 18:41 (02:41) | 18.1 | PASS | pagein-maxreq-tour-sv: PASS: steps done (no watch) (expected: as many sliced-pagein done lines with max-req= as the town gives)<br>REPORT: recloud sim-check: lines=13 total-ms max=13.3120002746582 worst-ms max=13.3120002746582<br>REPORT: pagein max-req: page-ins=9 begin: n=1 total-ms=325 max-ms=325; lot30: n=4 total-ms=80 max-ms=31; create: n=4 total-ms=13 max-ms=8 [cut: full row in the jsonl] | 0 | 1574.5/1324.3/2044.7 -> 2172/1847.6/1622.4 | - | timing: invalid (noise high; correctness-only tool ProbeSnap.CallSites); build: asi 8d96e7ca9294 ts3native.asi.pagein-maxreq-1231-ea169 ts3native 0.36.381-clfinal1231b (log ok); ts3fixes tuning 03cfdafb4bce ts3fixes.package.pagein-maxreq-1231-ea169 (expected game-copy/ts3fixes.package.pagein-maxreq-1231-ea169); noise: high (other apps 85.7% of game CPUs, NOT comparable (load or clock)) [cut: full row in the jsonl] | ea-laptop |
