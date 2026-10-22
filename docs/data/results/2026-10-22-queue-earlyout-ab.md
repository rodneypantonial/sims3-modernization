# Queue earlyout-ab 2026-10-22

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/earlyout-ab-2026-10-22.jsonl`.

## 2026-10-22T05:25 UTC, build 48c803c, jobs bp-earlyout-verify

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-earlyout-verify | 05:25 (13:25) | 6.7 | PASS | PASS: profile 5 min, seed 12345 (rng-compare.ts)<br>mono ledger INCOMPLETE: per-item numbers below the table | 0 | 2218.8/1849.6/1508.9 -> 2332.9/2045.6/1230.3 | asyncStarted +8070, asyncRefused +78, asyncCollected +8069, asyncDropped +1, asyncUs +40820074, asyncMaxUs +4094372, asyncPumpUs +24776236, asyncPumpWaits +4487, asyncRefusedM1Pending +17, asyncBackoffs +3, asyncQueueMax +7 | noise: high (other apps 10.1% of game CPUs); others on game CPUs 10.1%; clock avg/min 4126/4083 MHz; Day job, 5 min, noisy machine OK (mechanism only). BP rare-route-bits: its forced car-only plan to the farthest community lot (step 51, FailedBecauseNoPathToDestination) floods the street graph once per goal-lot entry candidate (docs/142 §1, 4,060 ms in freeze-data 2026-10-20); every mode-2 call th |

### bp-earlyout-verify: mono ledger probe (docs/51)

    mono ledger: on 0x0 (ledger OFF, ticks NO, scope NO, frames no, task no); 0 meta scopes over 5 min, 0 ms inside (wall), full/unmatched 0, records dropped 0
    I-121-5 RNG: in meta scoring 0 (0.0/min, -/scope), elsewhere 0; caller chains 0, outside the two expected paths 0 (0 calls)
    I-121-7 Query_GetObjects: in meta scoring 0 (0.0/min, -/scope), elsewhere 0; 0 classes: -
    I-121-12 Query_GetObjectsInRange: in meta scoring 0 (0.0/min, -/scope), elsewhere 0; 0 classes: -; not Sim: 0
    I-121-9 Slots_GetPositionOfSlotImpl (slot helper 0x76F0A0): in meta scoring 0 (0.0/min, -/scope), elsewhere 0; 0 distinct objects, 0 caller chains
    I-120-4 [0x11DC18C] at each Simulate: 0 ticks, 0 non-zero -> no data
    I-119-44 Sleep(0) resume ticks 0:0 1:0 2:0 3+:0; Sleep(1) 0:0 1:0 2:0 3+:0 -> no data (probe task did not run)
