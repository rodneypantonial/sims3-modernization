# rhreset-0101: our NPC fades reset household Sims in the same rabbit hole

Branch `bugfix/rabbithole-reset-household-0101` from 5670f7d690. WIP: code written, **not compiled, not tested**.

## Done
- `UdHoleHeld(Sim)` (UnloadDesim.cs): true when a hole listing the NPC also lists a living household, selected or
  unknown-scope Sim (destroyed entries ignored; unreadable = held). Logic in `UnloadDesimCore.HoleHeld`.
- Asked by: UdStart (before the cancel), UdFade, HpNpcCars (before the cars go), urn ghost, recloud route-fade,
  frozen user-fade, FarTake (NotAvailable), FarGroup take, OsRoleLeave, role-hours end fade.
- Dead reference: `deadrefsweep` (default ON) does cover `mActorsUsingMe` (phase 10), but only in the hourly spread
  pass. `DeadRefSavePass` does not include use lists, and the next clouding try can come sooner. So: UdHoleHeld notes
  (Sim, hole) and `UdHoleTick` removes the entry once the Sim is destroyed (`UnloadDesimCore.HoleDeadRef`).

## To do
1. Compile ts3fixes on EA 1.69 and Steam 1.67.
2. Selftest cases in `tools/selftest/unloaddesim` for `HoleHeld` and `HoleDeadRef`, source pins for the call sites,
   one mutant each. Then run unloaddesim, rhcloud, householdexempt with mutants (FarTake, role and HpNpcCars pins may
   need updating).
3. Delete the untracked leftover `.rh-edit.py` in the worktree root.
4. PLAN.md row and fix ledger.

## Not changed
Resets that stand in for EA's own failsafe (stuck, elevator, boat, hidden room, route fixes) and
`CloudedFrozenPageOut` object resets were not checked for a Sim inside a rabbit hole. `ClearArea` does not count a held
NPC: assumed the household Sim in the same hole keeps that lot [inferred].

## Game job must prove
Household Sim and an NPC in one rabbit hole (also a combo hole), lot or far path wants the NPC gone:
- `clouded-desim: hole-held sim=<npc> why=household in the hole`, household Sim stays inside and finishes the shift.
- After the household Sim leaves: `clouded-desim: fade sim=<npc>` or `far-take`.
- Combo hole, NPC faded while entering: `clouded-desim: hole-deadref removed=1`, no gone Sim left in the list at save.
