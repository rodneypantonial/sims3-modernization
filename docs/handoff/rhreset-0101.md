# rhreset-0101: our NPC fades reset household Sims in the same rabbit hole

Branch `bugfix/rabbithole-reset-household-0101`. Code reviewed once, compiled (EA 1.69 and Steam 1.67) and pure-tested. **No full selftest, gate or game run yet.**

## State
- `UdHoleHeld(Sim)` (UnloadDesim.cs), logic `UnloadDesimCore.HoleHeld`: a hole (member or combo proxy, both lists read when
  either lists the NPC) also lists a living household, selected or unknown-scope Sim. Unreadable = held.
- A held NPC is asked again after 5 s (`kHoleRetryUs`, `HoleRetryDue`); `hole-held` is logged once until released.
- Guarded: UdStart, UdFade, NPC car drop, urn ghost, recloud route-fade, frozen user-fade, FarTake (before any counter),
  FarGroup take, FarScene ScnTake, role leave, role-hours end. Visitor clear goes through UdStart / UdFade / FarTake.
- Review fixes: ClearArea no longer answers "clear" while a held NPC is still there; frozen user-fade and route-fade
  refuse the pass ("a rabbit hole user is held") instead of waiting every step.
- `UdHoleTick` takes a destroyed Sim off the use list.

## Tested (2027-01-01)
- unloaddesim: cases, caller pins with one mutant each, 159/159 core mutants.
- rhcloud 60/60, householdexempt 135/135 (sites.json: HoleHeld site, three City Hall award sites that were stale on the base),
  recloud 347/347 plus wiring, cloudedcensus, farsimt4, farsceneact pass.

## To do
1. PLAN.md row and fix ledger.
2. Full selftest and gate.
3. Untracked leftovers to delete: `.rh-edit.py`, `build/rh-edit.cjs` (also ignored `build/rh*.py`, `build/rh*.mjs`, `build/st-*.log`).

## Not guarded
- EA failsafe stand-ins: stuck, elevator, boat, hidden room, route fixes (RouteFixes.cs watchdog FadeOut),
  `CloudedFrozenPageOut` object resets.
- `.Destroy()` paths other than ScnTake: FarSimT4.cs placeholder take at ClearArea (`Ft4UnloadLot`).

## Game job must prove
Household Sim and an NPC in one rabbit hole (also a combo hole), lot or far path wants the NPC gone:
- `clouded-desim: hole-held sim=<npc> why=household in the hole`; the household Sim stays inside and finishes the shift;
  the lot is not clouded with the NPC on it.
- After the household Sim leaves (within 5 s of the next pass): `clouded-desim: fade sim=<npc>` or `far-take`.
- Combo hole, NPC faded while entering: `clouded-desim: hole-deadref removed=1`, no gone Sim left in the list at save.

## 2027-01-01 second pass (stopped at the context limit)
Done: merged bugfix/rhdoor-review-0101 (theirs for the City Hall lines in sites.json); ae6eab310e guards.
- Watchdog (RouteFixes Act = cases 46-49, and Check fade/send home) and hiddenroomnpc (HrMoveOut) ask UdHoleHeld first; retried, no try or daily reset spent.
- T4 ClearArea placeholder: not needed (Sim.Placeholder extends GameObject, IL EA 1.69; never in ActorsUsingMe). Demote itself needs AtHome and OnHomeLot.
- Left as EA does them: elevator failsafe (Batch582bLogic 331/436, CompatResolve 536), boat GetOut end state.
Reviewed 2027-01-01 (third pass):
- OutfitWait "start dead" (test command, NPC only): guarded.
- CloudedOtherSimsDeath (reaper and dying Sim resets): guarded before the first step; held = retried next pass.
- FarSchoolBus FsbEndRide: no guard, it resets only household riders (FsbHouseholdSim), never an NPC.
- FarSimPark (FpFallback, park timeout, failed unpark): no guard, a park needs no hole posture, an empty queue and no running interaction, and the task sleeps until the wake, so it cannot join a hole's user list [inferred: EA adds users from their own task].
- unloaddesim run.ts --mutate: 159 mutants killed, 3 new hole pins.

To do:
1. Job `rhreset-household-hole` (not started). Base: repros.json `rhcloud-inside-household-sv-0101` up to `clock_hour 10`, then `rh_inside` snap (an NPC line hh=0 gives the hole as target=). Household Sim into that hole: `do_interaction` {target, interaction: visit} (FindTarget in ts3agent ControlHandlers.cs:477; check how Util.FindObject takes an id) or EA's VisitRabbitHole as in ForceRhTryBabyHandlers.cs. Asking the far take for that NPC needs a new test-only op: FarRhEaCheck.cs modes calling FxTakeForUnload(npc, 0, 0, out refuse), refusing IsPlayerSim. Log to match: "clouded-desim: hole-held sim=<name> why=household in the hole". Then chain 17 queue list, chains doc, regexCases, sweep-* last.
2. Compile ts3fixes and ts3agent on EA 1.69 and Steam 1.67 (NOT done since ae6eab310e); suites with mutants rhcloud, householdexempt, farsimt4, farsceneact; fix-repro-check, fixes-require, interaction-sweep-report --self-check, test-audit.
Untracked leftover `.rh-edit.py` in the worktree root (delete was refused by a hook).

## 2027-01-01 verification (13775bf03c)
- ts3fixes compiles, EA 1.69 and Steam 1.67; refs-resolve-check clean.
- With mutants: unloaddesim 159/159 (195 shape checks), rhcloud 60/60, householdexempt 135/135, othersimsdeath 48/48 plus 16 wiring.
- Pass: farsimt4, farsceneact, outfitwait, fix-repro-check, fixes-require, interaction-sweep-report --self-check.
- Still open from "To do" above: item 1 (game job), ts3agent compile, test-audit; full selftest and gate. This replaces item 2's compile and suite list for ts3fixes.

## 2027-01-01 job rhreset-household-hole built (NOT RUN)
- Test op `FarRhEaCheck("hole guard|visit|state|take|kept|leave")` (reflect_call only, ts3agent; nothing saved). `guard off` sets `sUdHoleOff` in memory, used only by the control arm.
- Queue `tools/harness/queues/rhreset-household-hole-0101-ea.json` (EA 1.69): rhreset-hole-on, rhreset-hole-off. Repros `rhreset-household-hole-0101`, `-off-0101`. Est 12 min each, limit 75.
- The control passes only if EA's reset really drops the household interaction [inferred until run].
- Fixes build `ts3fixes.package.rhreset-0101-ea169` (lineage rhreset-0101); ini, asi, agent from pwsmoke0101-ea169.
- Static review: the op asks the far take only for non-household, known-scope Sims; the guard-off flag has no ini key or player path. Pre-mortem: no NPC hole offers a visit, far gate closed, or NPC leaves before the shared-hole state (all HOLLOW); take refused by the far rule after the household Sim leaves (FAIL on the last step).
- Combo hole and `hole-deadref` are not forced by this job.
- `queue.ts --dry-run` made a `game-copy` junction in this worktree: remove the worktree only with `cleanup.ts worktrees`.
- Not run: full incremental selftest, gate, PLAN.md row, fix ledger, farsimt4/farsceneact with mutants, ts3agent (unchanged).
