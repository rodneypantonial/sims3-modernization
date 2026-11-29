# Queue jit-release-smoke-1129 2026-11-29

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/jit-release-smoke-1129-2026-11-29.jsonl`.

## 2026-11-29T10:08 UTC, build 075f69973, jobs bp-jit1129b-smoke

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-jit1129b-smoke | 10:08 (18:08) | 9.5 | **FAIL** | PASS: C:\Users\rodne\IdeaProjects\sims-3-modernization\.claude\worktrees\monojit-lazyretvt-1129\probe-out\save-reload\BP-play-2026-11-29T1011Z.json<br>PASS: repro events fired<br>PASS: no forbidden log lines<br>REPORT: 0 script errors matching Attempting to yield in a non-yielding context<br>FAIL: 2 new script errors (max 0 [cut: full row in the jsonl] | 0 | 1738.5/1672.4/1833.9 -> 1958.3/1898.3/1558.3 | - | timing: invalid (job FAIL: FAIL: 2 new script errors (max 0, 2 known EA ignored): ScriptError_LAPTOP-M15__11-29-2026__18-12-06__29F1B9BC.xml, Scrip; noise medium; correctness-only tool ProbeSnap.CallSites); build: asi cce7ad013dbc ts3native.asi.jit-1129b ts3native 0.36.308-jit1129b (log ok) [cut: full row in the jsonl] |

Stopped: bp-jit1129b-smoke failed (stopQueueOnFail): FAIL: 2 new script errors (max 0, 2 known EA ignored): ScriptError_LAPTOP-M15__11-29-2026__18-12-06__29F1B9BC.xml, ScriptError_LAPTOP-M15__11-29-2026__18-17-28__ACCDA795.xml.
