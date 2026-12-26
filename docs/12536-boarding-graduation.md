# 12536: graduation from boarding school (`boardgradevent`)

Built 2026-12-26 from decompiled code, NOT RUN in game. One switch, default ON (EA bug), read per call. `BoardGrad.cs`. No tuning value changes.

**Bug.** A Sim who graduates from the town school gets a graduation memory. A Sim who graduates from boarding school as a young adult gets the diploma and the moodlets, but no memory. `School.ApplyGraduation` sends a `GraduationEvent`, `BoardingSchool.RemoveCommon` does not. In the gameplay systems only the memories read this event.

**Fix.** After EA's own code the same event is sent, with grade A as on the diploma and not as valedictorian. The game makes its memory "Graduated With Honors" from it, once. If EA's code fails, no event is sent. Children and teens who finish a stage get no diploma, so they get no event either.

**What it writes into a save.** The game's own memory, as after the town school. Nothing of ours. It stays when the mod is taken out. Sims who graduated before do not get it afterwards.

**Household.** No separate household switch: the played graduate is the main case. Townspeople who come home from boarding school get the memory too, as they get the diploma.

**Other hooks on `RemoveCommon`.** `bsltwguard` (docs/2031) and the boarding school gifts (docs/8702) wrap the same method. All of them call the code below them, so the order does not matter.

## Counters

120476 would (graduates with a diploma, both arms), 120477 fixed (event sent), 120478 errors.

## Test

Repro `boardgradevent-force`, agent command `boardgradevent_force` (op `play`, then `read` some seconds later, which also takes the test Sims away; `undo`). Check: `BoardGradCheck` (`run`, or the switch name for its counters).

| | Off | On |
|---|---|---|
| Boarding school | no event, no memory | 1 event, memory 183816902 (with honors) once |
| Control: town school | 1 event, memory 183816899 (grade C) | the same |

Both graduates are new Sims in a household of townspeople with a home and room for two. `bsltwguard`, off by default, is on in both arms: without it the lifetime wish picker opens and waits for a click. Needs Generations. A failed control gives the events and memories it saw.
