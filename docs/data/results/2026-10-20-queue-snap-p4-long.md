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
| ip-snap-p4-long | 03:18 (11:18) | 22.1 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2229.3/2017.2/1416.7 -> 2320.3/2135.6/1255.5 | asyncStarted +6957, asyncRefused +216, asyncCollected +6490, asyncDropped +17, asyncUs +100431246, asyncMaxUs +425924, asyncPumpUs +89545074, asyncPumpWaits +7945, asyncRefusedM1Pending +104, asyncSkipped +450, asyncBackoffs +980, asyncQueueFull +4, asyncQueueMax +5 | G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). the same on Isla Paradiso (houseboats, water, EP portals, more footprint churn); ShadowWorld IP. trip shortcuts off so every trip is routed (more and longer plans for P4 coverage). |

## 2026-10-20T03:41 UTC, build d15f472, jobs ip-snap-p4-long

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| ip-snap-p4-long | 03:41 (11:41) | 22 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2242.1/2016.8/1416.5 -> 2361.2/2138.1/1238.4 | asyncStarted +6410, asyncRefused +189, asyncCollected +5983, asyncDropped +6, asyncUs +104020049, asyncMaxUs +525598, asyncPumpUs +99357352, asyncPumpWaits +8168, asyncRefusedM1Pending +70, asyncSkipped +420, asyncBackoffs +966, asyncQueueMax +8 | G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). the same on Isla Paradiso (houseboats, water, EP portals, more footprint churn); ShadowWorld IP. trip shortcuts off so every trip is routed (more and longer plans for P4 coverage). |

## 2026-10-20T04:19 UTC, build 893cadf, jobs bp-snap-p4-long

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-p4-long | 04:19 (12:19) | 3.4 | **CRASH** | FAIL: profile 20 min, seed 12345 (rng-compare.ts)<br>FAIL: game died at 04:22:39 (TS3W.exe process gone) | 1 | 2226.9/2021.8/1406 -> ? | - | noise: high (other apps 37.5% of game CPUs); others on game CPUs 37.5%; clock avg/min 4008/3339 MHz; G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). docs/94 §21 P4 part B, shadow only (0.29.0, counters v51). DO NOT RUN before the private pools build (docs/94 §16.6, pools.cpp by a separate agent) is merged and t |

## 2026-10-20T04:44 UTC, build 6d43355, jobs bp-snap-p4-long

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
| bp-snap-p4-long | 04:44 (12:44) | 14.7 | PASS | PASS: profile 20 min, seed 12345 (rng-compare.ts) | 0 | 2241.3/2003.6/1421.9 -> 2426.2/2337.9/1041.7 | asyncStarted +13633, asyncRefused +256, asyncCollected +13313, asyncDropped +1, asyncUs +87772070, asyncMaxUs +204164, asyncPumpUs +69914092, asyncPumpWaits +14516, asyncRefusedM1Pending +140, asyncSkipped +319, asyncBackoffs +761, asyncQueueFull +3, asyncQueueMax +7 | noise: high (other apps 23.4% of game CPUs); others on game CPUs 23.4%; clock avg/min 4159/4072 MHz; G4 sign-off: snap-p4 with a 20 min profile so one run per world reaches >= 10k compares (BP ~570/min, IP ~250/min: IP may need 2 runs). docs/94 §21 P4 part B, shadow only (0.29.0, counters v51). DO NOT RUN before the private pools build (docs/94 §16.6, pools.cpp by a separate agent) is merged and t |

## 2026-10-20T04:58 UTC, build 31b1587, jobs bp-snap-p4-long

| job | start | min | result | verdict | exit | commit / private / largest free MB (before -> after) | counters changed | note |
|---|---|---|---|---|---|---|---|---|
