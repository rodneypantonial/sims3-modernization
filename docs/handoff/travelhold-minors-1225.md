# travelhold-minors-1225 (branch bugfix/travelhold-minors-1225, base a7f4148e4b)

Done: three review findings in CloudedTravelHold.cs under kCloudedTravelHold (no new switch or counter).
- Each waiter beats its own fare (`sThFare` removed, `ThBeat(no)`).
- `ThFlagDrop`: a gone waiter or an off trip clears EA's travel flag only with no live fare and no home hold.
- A held trip that is off drops the flag even when `asked` was read from another waiter's set.

Limit [inferred]: a request that has not reached its boarding check is not seen by `ThFlagDrop`; EA greys a new
request out while the flag is set, and a trip past the check is cleared by EA's own finally (decompile).

Checks OK: travelhold, waitinglocals, recskipensure, savebarrier, saveguard, saveaudit, householdexempt.
Not done: selftest-all, gate-check, push, merge, package rebuild, game run.
