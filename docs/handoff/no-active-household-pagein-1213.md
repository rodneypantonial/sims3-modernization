# Handoff: lots refused while no household is active (2026-12-13)

WIP, stopped at the context limit. **Not compiled against the game, not run, gate not run.** Base 65eb2c52a. Design: `travel-dead-household-1213.md` (a037752e9).

Only homes with a household and something standing on them (native answers -7, for example a mailbox) are hit.

| State | Before the fix | Player sees |
|---|---|---|
| Edit Town, household active | loads | nothing |
| Edit Town from a save made without a household (`InWorldState` goes there, not to play flow) | every such home refused [verified in code] | empty homes |
| Edit another town | the same; the way back is held by the travel hold, which needs these lots, so it is refused too [inferred from the code path] | empty homes, cannot go back |
| Household switch (play flow) | loads | nothing |
| Play flow, then Edit Town or CAS before play flow finished its page-ins | refused [inferred] | empty homes |
| World still loading | waits, correct | nothing |
| All dead in the home town | refused until the reaper leaves, then play flow loads them | empty homes for a while |
| All dead on a trip | refused for good | trip home never starts |
| Save in these states | about 30 s of retries, then refused; the old file stays [read in code] | save refused |
| First visit without base camp (Edit Town while travelling) | `CbStep` returns early while travelling; **not fixed** | possibly empty homes [inferred] |

1212d has the same code (`CloudedBorn.cs:1270`, 1041, 1743). `release/v035` has no such check and `kCloudedBorn` is off there: not affected.

## Built
- `CbScopeHousehold` (CloudedBorn.cs): active household, on a trip `sOldActiveHousehold`, else known as soon as the world is up, nobody travels and no Sim is about to be selected (`CloudedCore.PageInScopeKnown`). Used at the three places. Gates that let a lot go are unchanged.
- `CbInUse`: without any household every Sim on the lot counts as the player's; a placeholder he uses or is on his way to is not destroyed.
- `ThHomeHold`: no household = one more round every 10 minutes (`HomeWaitMs`), one notice, one log line; ends when a household is active. Each round still logs its own hold lines, `STUCK` included.
- `NEVER_LOG`: `cloudedborn: no-household refused`, logged when the 600 uncounted tries ran out. No switch of its own: on with clouding and `kCloudedTravelHold`.

## Checked
travelhold and saveguard selftests pass, `queue.ts --self-check` ok. **householdexempt FAILS**: the new scope lines must be reviewed and listed in its `sites.json`. **cloudedcensus: no result**, cut off after 80 s (its 32-row table is new and unproven; its text checks at run.ts 268-270 may need the new lines).

## Left
1. Steam compile. 2. `sites.json`, then cloudedcensus with a longer limit. 3. Mutants of `CloudedTravelHoldCore.cs` (3 new lines) and of `PageInScopeKnown`, none run. 4. EA 1.69: no 1.69 scripts were found; `sOldActiveHousehold`, `sNextSimToSelect`, `GetInWorldSubState` unchecked there. 5. docs/51 rows for the [inferred] lines, fix ledger, PLAN, docs/index.md. 6. `selftest-all --changed`, gate-check, build registration. 7. `swap-stack-audit.ts --self-check`: not looked at. 8. The catch-up after such a load is skipped as unknown-scope (`CloudedCatchUp.cs:192`), not studied.

Needs `TS3_REF_DIR=<main checkout>/game-copy/assemblies` and an existing `build/` folder. Fix reaches: needs fold (1212e, 1212d).
