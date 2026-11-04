# Queue v025-slow-diag 2026-11-04

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/v025-slow-diag-2026-11-04.jsonl`.

## 2026-11-04T03:03 UTC, build da7167f7, jobs bp-diag-rel025d, bp-diag-v024

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-diag-rel025d | 03:03 (11:03) | 13.7 | PASS | PASS: profile 12 min, seed 12345 (rng-compare.ts)<br>ts3fixes activity: owchain_alarms 0->5, owspread_types_run 0->100, stuckcheckasync_queued 0->290, stuckcheckasync_run 0->289, etspread_passes 0->1, stuckcheck_noplan 0->231, stuckcheck_notstuck 0->28, stuckcheck_rearmed 0->30, stuckcheck_reset 0->6 | 0 | 2151.5/1834.4/1627.8 -> 2220.1/2071.4/1332.8 | - | timing: invalid (noise medium; heavy tool samplers); build: asi 95f85108e6e2 rel025d-asi ts3native 0.36.168 (log ok); ts3fixes tuning 10b027b92d63 rel025d-fixes (expected game-copy/ts3fixes.package.rel025d); noise: medium (other apps 10.3% of game CPUs); others on game CPUs 10.3%; clock avg/min 4245/4184 MHz; Diagnosis (not timing): managed + native stack samplers on, else same as v025-speed-ab; d |
| bp-diag-v024 | 03:17 (11:17) | 13.7 | PASS | PASS: profile 12 min, seed 12345 (rng-compare.ts)<br>ts3fixes activity: owchain_alarms 0->6, owspread_types_run 0->120, stuckcheckasync_queued 0->294, stuckcheckasync_run 0->294, etspread_passes 0->1, stuckcheck_noplan 0->248, stuckcheck_notstuck 0->27, stuckcheck_rearmed 0->26, stuckcheck_reset 0->6 | 0 | 2146.2/1844.7/1564.9 -> 2224.5/2061.1/1323.3 | - | timing: invalid (noise medium; heavy tool samplers); build: asi 076fd2d4655e ts3native.asi.rel024 ts3native 0.36.105 (log ok); ts3fixes tuning 95963744a24e ts3fixes.0.2.0/ts3fixes.0.2.1/ts3fixes.0.2.2/ts3fixes.0.2.3 (expected game-copy/asi-v024/ts3fixes.package); noise: medium (other apps 10.7% of game CPUs); others on game CPUs 10.7%; clock avg/min 4234/4184 MHz; Diagnosis (not timing): managed + |

### Diagnosis (managed samples, 885 per run, share x 1000 = ms/s of wall)

| | v024 | rel025d |
|---|---|---|
| it/s (samplers on, not timing) | 42.3 | 39.4 |
| TaskObjects ms/s | 72.3 | 141.1 |
| Ts3Fixes ViewerPushLoop / PushViewers (inclusive) | 0 | 60 |
| of it PushHeld -> Queries.GetObjects<Sim> | 0 | 59 |
| Query_GetObjects self (all callers) | 14 | 62 |

Cause: ts3fixes UnseenViewers.cs ViewerPushLoop (a LoopTask, runs in TaskObjects). Before v0.2.5 ts3native refused BEGIN without [UnseenThrottle], so the loop ended at once. Since v0.2.5 [UnseenAnim] / [UnseenTable] accept codes 1-5 (unseen.cpp UtViewerMsg, g_aaOn / g_utbOn), so the loop runs every 5 ticks; its PushHeld scans every Sim with Queries.GetObjects<Sim>() and only then sends BEGIN 12, which ts3native refuses (codes > 5 need g_utOn = [UnseenThrottle], off in the release). The scan is pure waste: ~60 ms/s. Everything else differs by < 20 ms/s (DoRoute vs DoRouteOrig/RflRouteHook is the same route work under a renamed hook). Fix: 3943a9b6 (BEGIN 12 first); confirm A/B v025-slow-ab.
