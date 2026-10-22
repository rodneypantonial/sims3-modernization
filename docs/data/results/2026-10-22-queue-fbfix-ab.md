# Queue fbfix-ab 2026-10-22

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/fbfix-ab-2026-10-22.jsonl`.

## 2026-10-22T05:00 UTC, build 48c803c, jobs fbfix-verify

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| fbfix-verify | 05:00 (13:00) | 6.8 | PASS | PASS: profile 5 min, seed 12345 (rng-compare.ts)<br>mono ledger INCOMPLETE: per-item numbers below the table | 0 | 2219.3/1853.4/1492.9 -> 2214.5/2028.1/1348.9 | asyncStarted +7848, asyncRefused +84, asyncCollected +7846, asyncDropped +2, asyncUs +40257431, asyncMaxUs +1982481, asyncPumpUs +22122572, asyncPumpWaits +4239, asyncRefusedM1Pending +20, asyncBackoffs +5, asyncQueueMax +6 | noise: high (other apps 15.2% of game CPUs); others on game CPUs 15.2%; clock avg/min 4125/4073 MHz; Day job, 5 min, noisy machine OK (mechanism only). BP rare-route-bits: fbjobcap-ab 2026-10-22 had a 1,948 ms foreign job here capped only after 1,942 ms (32 world A* nodes). Cap on for the whole run; [RouteEarlyOut] Mode=1 (observe only) adds the world A* share of each slow plan (LogMs 200). PASS ( |

### fbfix-verify: mono ledger probe (docs/51)

    mono ledger: on 0x0 (ledger OFF, ticks NO, scope NO, frames no, task no); 0 meta scopes over 5 min, 0 ms inside (wall), full/unmatched 0, records dropped 0
    I-121-5 RNG: in meta scoring 0 (0.0/min, -/scope), elsewhere 0; caller chains 0, outside the two expected paths 0 (0 calls)
    I-121-7 Query_GetObjects: in meta scoring 0 (0.0/min, -/scope), elsewhere 0; 0 classes: -
    I-121-12 Query_GetObjectsInRange: in meta scoring 0 (0.0/min, -/scope), elsewhere 0; 0 classes: -; not Sim: 0
    I-121-9 Slots_GetPositionOfSlotImpl (slot helper 0x76F0A0): in meta scoring 0 (0.0/min, -/scope), elsewhere 0; 0 distinct objects, 0 caller chains
    I-120-4 [0x11DC18C] at each Simulate: 0 ticks, 0 non-zero -> no data
    I-119-44 Sleep(0) resume ticks 0:0 1:0 2:0 3+:0; Sleep(1) 0:0 1:0 2:0 3+:0 -> no data (probe task did not run)
