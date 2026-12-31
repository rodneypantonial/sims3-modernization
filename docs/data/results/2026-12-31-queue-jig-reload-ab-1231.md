# Queue jig-reload-ab-1231 2026-12-31

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/jig-reload-ab-1231-2026-12-31.jsonl`.

## 2026-12-31T09:43 UTC, build 08e07591e0, jobs make-jig-midmop-1231, lookup-born0-1-jig-1231, lookup-born1-1-jig-1231, lookup-born0-2-jig-1231, lookup-born1-2-jig-1231

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| make-jig-midmop-1231 | 09:43 (17:43) | 2.3 | **FAIL** | FAIL: exit 1 with no verdict line (child stopped from outside or died before its summary); last output: Node.js v24.16.0<br>FAIL: UNKNOWN: [RouteAsync] on but /native did not answer: run void<br>PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 1 | 1917.6/1839.9/1686.9 -> ? | - | timing: invalid (job VOID: FAIL: UNKNOWN: [RouteAsync] on but /native did not answer: run void; noise medium; correctness-only tool ProbeSnap.CallSites) [cut: full row in the jsonl] |

Stopped: make-jig-midmop-1231 failed (stopQueueOnFail): child jig-reload exited (code 1) without a result.

## 2026-12-31T10:03 UTC, build 5bbb238da6, jobs make-jig-midmop-1231, lookup-born0-1-jig-1231, lookup-born1-1-jig-1231, lookup-born0-2-jig-1231, lookup-born1-2-jig-1231

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| make-jig-midmop-1231 | 10:03 (18:03) | 2.5 | PASS | PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 0 | 1921.5/1841.5/1655.1 -> 1976.5/1740.3/1623.4 | - | timing: invalid (noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 2f708bc3d565 ts3native.asi.savematrix-join-1230-steam167/ts3native.asi.savematrix-pagein-1230/ts3native.asi.savematrix-camera-1230/ts3native.asi.savematrix-camera-r4-1230/ts3native.asi.jig-reload-ab-1231 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |
| lookup-born0-1-jig-1231 | 10:05 (18:05) | 2.3 | **FAIL** | FAIL: self check: [RouteAsync] on but 0 async route jobs started (invokeHook 0): async off, run void<br>PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 0 | 1839.5/1767.5/1753.4 -> 1830.6/1756.1/1753.4 | - | timing: invalid (job VOID: FAIL: self check: [RouteAsync] on but 0 async route jobs started (invokeHook 0): async off, run void; noise medium; correctness-only tool ProbeSnap.CallSites) [cut: full row in the jsonl] |

Stopped: lookup-born0-1-jig-1231 failed (stopQueueOnFail): FAIL: self check: [RouteAsync] on but 0 async route jobs started (invokeHook 0): async off, run void.

## 2026-12-31T10:32 UTC, build dc713d8a61, jobs make-jig-midmop-1231, lookup-born0-1-jig-1231, lookup-born1-1-jig-1231, lookup-born0-2-jig-1231, lookup-born1-2-jig-1231

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| make-jig-midmop-1231 | 10:32 (18:32) | 2.6 | PASS | PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 0 | 1842.4/1762.6/1753.3 -> 1885.3/1650.7/1721.7 | - | timing: invalid (noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 2f708bc3d565 ts3native.asi.savematrix-join-1230-steam167/ts3native.asi.savematrix-pagein-1230/ts3native.asi.savematrix-camera-1230/ts3native.asi.savematrix-camera-r4-1230/ts3native.asi.jig-reload-ab-1231 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |
| lookup-born0-1-jig-1231 | 10:35 (18:35) | 2.3 | PASS | PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 0 | 1848.3/1771.6/1747.3 -> 1834.1/1756.4/1747.3 | - | timing: invalid (noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 2f708bc3d565 ts3native.asi.savematrix-join-1230-steam167/ts3native.asi.savematrix-pagein-1230/ts3native.asi.savematrix-camera-1230/ts3native.asi.savematrix-camera-r4-1230/ts3native.asi.jig-reload-ab-1231 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |
| lookup-born1-1-jig-1231 | 10:37 (18:37) | 2.3 | PASS | PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 0 | 1842.1/1767.8/1746.3 -> 1828.9/1752.5/1746.3 | - | timing: invalid (noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 2f708bc3d565 ts3native.asi.savematrix-join-1230-steam167/ts3native.asi.savematrix-pagein-1230/ts3native.asi.savematrix-camera-1230/ts3native.asi.savematrix-camera-r4-1230/ts3native.asi.jig-reload-ab-1231 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |
| lookup-born0-2-jig-1231 | 10:39 (18:39) | 2.3 | PASS | PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 0 | 1847.1/1773.5/1760.5 -> 1832.5/1757.4/1760.5 | - | timing: invalid (noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 2f708bc3d565 ts3native.asi.savematrix-join-1230-steam167/ts3native.asi.savematrix-pagein-1230/ts3native.asi.savematrix-camera-1230/ts3native.asi.savematrix-camera-r4-1230/ts3native.asi.jig-reload-ab-1231 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |
| lookup-born1-2-jig-1231 | 10:42 (18:42) | 2.3 | PASS | PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 0 | 1838.4/1762.4/1762.7 -> 1827.3/1750/1762.7 | - | timing: invalid (noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 2f708bc3d565 ts3native.asi.savematrix-join-1230-steam167/ts3native.asi.savematrix-pagein-1230/ts3native.asi.savematrix-camera-1230/ts3native.asi.savematrix-camera-r4-1230/ts3native.asi.jig-reload-ab-1231 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |
