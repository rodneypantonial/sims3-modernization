# Queue snap-p4-long 2026-10-20

Tool: `tools/harness/queue.ts` (docs/TESTING.md). Times UTC (PHT in brackets). Rows: `probe-out/queue/snap-p4-long-2026-10-20.jsonl`.

## 2026-10-20T00:01 UTC, build 58aef41, jobs bp-snap-p4-long, ip-snap-p4-long

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-p4-long | 00:01 (08:01) | 14.7 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2217.9/2022.2/1419.9 -> 2452.4/2366/1019.2 | asyncStarted +12951, asyncRefused +245, asyncCollected +12656, asyncDropped +4, asyncUs +79664752, asyncMaxUs +169770, asyncPumpUs +72025249, asyncPumpWaits +12977, asyncRefusedM1Pending +127, asyncSkipped +289, asyncBackoffs +971, asyncQueueFull +3, asyncQueueMax +5 | G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). docs/94 §21 P4 part B, shadow only (0.29.0, counters v51). DO NOT RUN before the private pools build (docs/94 §16.6, pools.cpp by a separate agent) is merged and this asi rebuilt with it: without it the replay consumer and the clone run share the game's unlocked p |
| ip-snap-p4-long | 00:16 (08:16) | 21.9 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2237.1/2004.8/1429.3 -> 2334.9/2123.5/1283.5 | asyncStarted +7759, asyncRefused +214, asyncCollected +7267, asyncDropped +10, asyncUs +115365955, asyncMaxUs +3185680, asyncPumpUs +119272816, asyncPumpWaits +10087, asyncRefusedM1Pending +98, asyncSkipped +482, asyncBackoffs +1413, asyncQueueFull +7, asyncQueueMax +7 | G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). the same on Isla Paradiso (houseboats, water, EP portals, more footprint churn); ShadowWorld IP. trip shortcuts off so every trip is routed (more and longer plans for P4 coverage). |

## 2026-10-20T01:02 UTC, build f699940, jobs bp-snap-p4-long, ip-snap-p4-long

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-p4-long | 01:02 (09:02) | 21.7 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2240.1/2029.8/1397.4 -> 2460.6/2359/1027.5 | asyncStarted +13682, asyncRefused +248, asyncCollected +13356, asyncDropped +5, asyncUs +84186741, asyncMaxUs +199882, asyncPumpUs +362664113, asyncPumpWaits +19392, asyncRefusedM1Pending +137, asyncSkipped +321, asyncBackoffs +6014, asyncQueueFull +11, asyncQueueMax +7 | G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). docs/94 §21 P4 part B, shadow only (0.29.0, counters v51). DO NOT RUN before the private pools build (docs/94 §16.6, pools.cpp by a separate agent) is merged and this asi rebuilt with it: without it the replay consumer and the clone run share the game's unlocked p |

## 2026-10-20T01:55 UTC, build 36a32f5, jobs bp-snap-p4-long, ip-snap-p4-long

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-p4-long | 01:55 (09:55) | 15.7 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2230.8/2028.9/1390.8 -> 2415.9/2338/1050.6 | asyncStarted +13464, asyncRefused +257, asyncCollected +13130, asyncDropped +2, asyncUs +90791171, asyncMaxUs +171660, asyncPumpUs +73650607, asyncPumpWaits +13678, asyncRefusedM1Pending +138, asyncSkipped +332, asyncBackoffs +848, asyncQueueMax +6 | G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). docs/94 §21 P4 part B, shadow only (0.29.0, counters v51). DO NOT RUN before the private pools build (docs/94 §16.6, pools.cpp by a separate agent) is merged and this asi rebuilt with it: without it the replay consumer and the clone run share the game's unlocked p |
| ip-snap-p4-long | 02:10 (10:10) | 21.9 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2235.1/2016.4/1416.3 -> 2328.5/2122.1/1311.9 | asyncStarted +8183, asyncRefused +232, asyncCollected +7669, asyncDropped +10, asyncUs +111867785, asyncMaxUs +251124, asyncPumpUs +100737834, asyncPumpWaits +10236, asyncRefusedM1Pending +111, asyncSkipped +504, asyncBackoffs +1079, asyncQueueMax +7 | G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). the same on Isla Paradiso (houseboats, water, EP portals, more footprint churn); ShadowWorld IP. trip shortcuts off so every trip is routed (more and longer plans for P4 coverage). |

## 2026-10-20T02:35 UTC, build e83a19f, jobs ip-snap-p4-long

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| ip-snap-p4-long | 02:35 (10:35) | 21.8 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2244.1/2009.1/1413.3 -> 2323/2109.4/1321.2 | asyncStarted +7294, asyncRefused +244, asyncCollected +6824, asyncDropped +14, asyncUs +102728935, asyncMaxUs +563566, asyncPumpUs +94200237, asyncPumpWaits +9025, asyncRefusedM1Pending +104, asyncSkipped +456, asyncBackoffs +899, asyncQueueMax +8 | G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). the same on Isla Paradiso (houseboats, water, EP portals, more footprint churn); ShadowWorld IP. trip shortcuts off so every trip is routed (more and longer plans for P4 coverage). |

## 2026-10-20T03:03 UTC, build 7199a3a, jobs bp-snap-p4-long, ip-snap-p4-long

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-p4-long | 03:03 (11:03) | 15.4 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2232.6/2013.1/1418.4 -> 2434.6/2364.2/996.9 | asyncStarted +12917, asyncRefused +237, asyncCollected +12589, asyncDropped +4, asyncUs +86672463, asyncMaxUs +181550, asyncPumpUs +68573360, asyncPumpWaits +12236, asyncRefusedM1Pending +137, asyncSkipped +324, asyncBackoffs +691, asyncQueueMax +7 | G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). docs/94 §21 P4 part B, shadow only (0.29.0, counters v51). DO NOT RUN before the private pools build (docs/94 §16.6, pools.cpp by a separate agent) is merged and this asi rebuilt with it: without it the replay consumer and the clone run share the game's unlocked p |
