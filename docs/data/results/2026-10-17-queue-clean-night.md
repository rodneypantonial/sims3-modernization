# Queue clean-night 2026-10-17

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/clean-night-2026-10-17.jsonl`.

## 2026-10-17T10:16 UTC, build f2cbbe4, jobs bp-clock-minimize-pause

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-clock-minimize-pause | 10:16 (18:16) | 3.1 | PASS | clock-minimize-pause: PASS: steps done (no watch) (expected: PASS when every until holds: bit 2 set and clock frozen while minimized, clear and moving after restore. A FAIL at the minimized step with bit 2 clear refutes H5 (docs/85 §7)) | 0 | 2224.4/1844.9/1516.8 -> 2222.9/1863.1/1516.8 | - | docs/85 §6: does minimizing the game window pause the sim clock (pause bit 2) and restoring resume it? ~90 s of steps |
