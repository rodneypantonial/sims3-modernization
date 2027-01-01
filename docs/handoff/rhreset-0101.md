# rhreset-0101: our NPC fades reset household Sims in the same rabbit hole

Branch `bugfix/rabbithole-reset-household-0101`. Code written and reviewed once, **still not compiled, not tested**.

## State
- `UdHoleHeld(Sim)` (UnloadDesim.cs), logic `UnloadDesimCore.HoleHeld`: a hole (member or combo proxy, both lists read when
  either lists the NPC) also lists a living household, selected or unknown-scope Sim. Unreadable = held.
- A held NPC is asked again after 5 s (`kHoleRetryUs`, `HoleRetryDue`); `hole-held` is logged once until released.
- Guarded: UdStart, UdFade, NPC car drop, urn ghost, recloud route-fade, frozen user-fade, FarTake (before any counter),
  FarGroup take, FarScene ScnTake, role leave, role-hours end. Visitor clear goes through UdStart / UdFade / FarTake.
- Review fixes: ClearArea no longer answers "clear" while a held NPC is still there; frozen user-fade and route-fade
  refuse the pass ("a rabbit hole user is held") instead of waiting every step.
- `UdHoleTick` takes a destroyed Sim off the use list.

## To do
1. Compile ts3fixes on EA 1.69 and Steam 1.67 (`node tools/setup/build-fixes.ts`, docs/BUILD.md).
2. Selftests in `tools/selftest/unloaddesim` (`HoleHeld`, `HoleRetryDue`, `HoleDeadRef`; cases: household, selected, unknown
   scope hold; NPCs only, destroyed entry, no hole do not; dead ref removed only when destroyed), source pins for the call
   sites and the ClearArea refusal, one mutant per rule.
3. Suites with mutants, one at a time: unloaddesim, rhcloud, householdexempt, farsimt4 / farsceneact if their pins break.
4. PLAN.md row and fix ledger.
5. Untracked leftovers to delete: `.rh-edit.py`, `build/rh-edit.cjs`.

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
