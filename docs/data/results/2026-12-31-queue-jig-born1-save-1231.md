# Queue jig-born1-save-1231 2026-12-31

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/jig-born1-save-1231-2026-12-31.jsonl`.

## 2026-12-31T11:49 UTC, build 6ca6b5fc31, jobs make-jig-born1-save-1231, lookup-jig-born1-strict-1231

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| make-jig-born1-save-1231 | 11:49 (19:49) | 2.7 | PASS | PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 0 | 1839.3/1764.5/1726.8 -> 1890.3/1658.3/1726.8 | - | timing: invalid (noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 2f708bc3d565 ts3native.asi.savematrix-join-1230-steam167/ts3native.asi.savematrix-pagein-1230/ts3native.asi.savematrix-camera-1230/ts3native.asi.savematrix-camera-r4-1230/ts3native.asi.jig-reload-ab-1231 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |
| lookup-jig-born1-strict-1231 | 11:52 (19:52) | 2.7 | PASS | PASS: repro events fired<br>PASS: 0 new script errors (max 0) | 0 | 1854.1/1777.7/1737 -> 1831.2/1755.8/1737 | - | timing: invalid (noise medium; correctness-only tool ProbeSnap.CallSites); build: asi 2f708bc3d565 ts3native.asi.savematrix-join-1230-steam167/ts3native.asi.savematrix-pagein-1230/ts3native.asi.savematrix-camera-1230/ts3native.asi.savematrix-camera-r4-1230/ts3native.asi.jig-reload-ab-1231 ts3native 0.36.377-v037into (log ok) [cut: full row in the jsonl] |

Note on the Born=1 check: after these runs the check was tightened to the `OK   clouded: born version N Born=1` line. That these runs logged the OK line, so their result does not change, comes from the review; `verdict.ts` (2 PASS) ran the queue's logRequire and `log-lines.ts` returned no lines for it here.
