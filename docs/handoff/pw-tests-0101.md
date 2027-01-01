# Lane pw-tests-0101: game tests for our page writer with cloudedownpage on (2027-01-01)

Branch `feature/pw-tests-0101` from 1c2d728a21. Test code only, EA 1.69, pins OPEN. Nothing ran in the game. The agent compiles.

| Queue | Repros | Estimate / limit per job |
|---|---|---|
| `pw-writer-on-0101-ea.json` | `pw-writer-on-sv` | 45 min / 170 min |
| `pw-stuck-0101-ea.json` | `pw-stuck-save-sv`, `pw-stuck-free-sv` | 30 min / 110 min |

- writer-on: four lots out and back twice, out a third time, save, reload, compare. Needs at least 4 `pw-own ... result=written` lines and 8 equal censuses. A pw-own `longest=` of 200 ms or more fails, as do the step paths of the job. The step matching `to EA's writer` records fallbacks and reasons; it does not count them.
- stuck: the agent (`Ts3Agent.PwStuck.Op`, PwStuckHandlers.cs) sets the drop record's `NativeOnly` list to null once the drop of an armed lot runs, so the drop and each booking throw (read in the code, not run). No product switch is needed. Household and unknown lots are refused. `save` saves while stuck, `free` gives the list back first.
- Objects are compared by type and place (0.1), not by id.

## Needs from the product
1. bugfix/pw-on-0101 (9c68d0d946) in the build.
2. `kSealCounted` true (CloudedPwAdapter.cs). While it is false every lot goes to EA's writer and both queues cannot pass. The shadow smoke must give the object count first.
3. Wanted: a counter of fallbacks by reason.

## Gaps
- Unmet `written` count: it is a logRequire, so the verdict may read FAIL, not HOLLOW.
- The drop must still be open when the agent's task looks. If it ends in one step, the stuck job stops as HOLLOW.
- After the reload `recloud-in` covers only lots the mod still lists as out. A lot left out shows as lost objects.
- An object the game itself moves, makes or removes on a lot reads as lost or extra.
- The save while stuck may show a warning; the autopilot accept from the start of the job lasts 900 s only. Check this in the first run.
- The household lot is not compared.

Chain place: after the shadow smoke passes, a chain of its own: writer-on, then stuck. Not in the release chains.
