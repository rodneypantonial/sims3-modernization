# travelhold-minors-1225 (branch bugfix/travelhold-minors-1225, base a7f4148e4b)

Done: three review findings in CloudedTravelHold.cs under kCloudedTravelHold (no new switch or counter).
- Each waiter beats its own fare (`sThFare` removed, `ThBeat(no)`).
- `ThFlagDrop`: a gone waiter or an off trip clears EA's travel flag only with no live fare and no home hold.
- A held trip that is off drops the flag even when `asked` was read from another waiter's set.

Limit [inferred]: a request that has not reached its boarding check is not seen by `ThFlagDrop`; EA greys a new
request out while the flag is set, and a trip past the check is cleared by EA's own finally (decompile).

Checks OK: travelhold, waitinglocals, recskipensure, savebarrier, saveguard, saveaudit, householdexempt.
Not done: selftest-all, gate-check, push, merge, package rebuild, game run.

Open known gap (from reading the code, not reproduced, not fixed): `ThFlagDrop` sees only live fares in `sThFares` and the
trip-home task. A boarded trip is in neither once its `BoardHook` has ended (`ThFareEnd` removes the fare). If two trips
were held together, A boards and finishes `BoardHook`, and B is then refused (`paid && !go`), B's `ThFlagDrop` sets
`TravelUtil.PlayerMadeTravelRequest` to false while A's trip is under way. [inferred] Until EA clears it itself, a new trip
request is not greyed out and a save is not refused for A's trip.
