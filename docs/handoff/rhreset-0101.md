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
