# Queue boatparkgone-1111 2026-11-11

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/boatparkgone-1111-2026-11-11.jsonl`.

## 2026-11-11T02:14 UTC, build 94ba96a0, jobs ip-boatgone-off-1111, ip-boatgone-on-1111

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| ip-boatgone-off-1111 | 02:14 (10:14) | 12.3 | PASS | PASS: profile 10 min, seed 12345 (rng-compare.ts)<br>ts3fixes activity: owchain_alarms 0->6, owspread_types_run 0->120, stuckcheckasync_queued 0->421, stuckcheckasync_run 0->421, etspread_passes 1->1, stuckcheck_noplan 0->310, stuckcheck_notstuck 0->2, stuckcheck_rearmed 0->75, stuckcheck_reset 0->34<br>PASS: repro events fired<br>REPORT: 0 script errors matching BoatOwnable:Park<br>PASS: 0 new sc | 0 | 2175/1910.1/1572.8 -> 2227.6/2047.3/1382.4 | asyncStarted +5739, asyncRefused +95, asyncCollected +5731, asyncDropped +9, asyncUs +187276692, asyncMaxUs +539407, asyncPumpUs +37347503, asyncPumpWaits +13505, asyncRefusedM1Pending +44, asyncSkipped +1, asyncBackoffs +53, asyncQueueMax +7 | timing: invalid (noise medium); build: asi baaa4cfc174c ts3native.asi.rc1111 ts3native 0.36.239 (log ok); ts3fixes tuning 56fd84a8632c not in DB (expected game-copy/ts3fixes.package.boatparkgone); noise: medium (other apps 11.2% of game CPUs); others on game CPUs 11.2%; clock avg/min 4137/4097 MHz; [boatparkgone-1111] [est 15 min] Forced repro ip-boat-gone, boatparkgone OFF: must reproduce the EA  |

Paused after ip-boatgone-off-1111 (AI usage 5h - | 7d 92% (reset 14:00 PHT) | read 5 min ago); resume with `--from ip-boatgone-on-1111`.
