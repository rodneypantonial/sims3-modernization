# cvl-review-fixes-1229 handoff (WIP, stopped at the context cap)
Base `bugfix/cvl-r3-1229` @c467cc5c39. Code changed, NOT compiled (mod or ts3native), NOT built, NOT run.

Findings, all confirmed by reading the code:
1. `UdPlayer` answers household for a Sim without a household, so `RtNpcHold` never asked `VcAsk`. Also a second block the review missed: `VcOwn` passed `!TownieUnseen(s, null)`, and `TownieUnseen` answers "seen" for every `IsPlayerSim`, so `AskNoHh` could never reach `kFade`. Fixed: `RtKeepsLot`, `TownieUnseenCut`.
2. `DsBedSave` sends nothing unless the stored list was read (`sDsBedsWhole`).
3. `VcClearNow` guards `Remove` per Sim.
4. `played.cpp` `bedbegin` resets a half-sent list.

Open:
- Compile; registered build (new ts3native too); queue (natural clouding of a lot held only by a household-less Sim, household untouched after save + reload, `logRequire`); dry run.
- Tests that fail on the old code for 1-4, plus mutants (only the two shape strings in `tools/selftest/visitorclear/run.ts` were updated).
- Re-review of the removal path now reachable: a Sim whose household is only temporarily null (load, move). `OsAsk` (other Sim types, `kHomeless`) also runs before the no-household branch: check what it now does for these Sims. `DsDecide`/`SaveScope` treats a household-less description as household at a save: check a removed one does not refuse the save.
- With the switch on, such a Sim now also gets the NPC route rules (cancel, far rule), not only the fade.
- Census: before this change household-less Sims kept their lots. Do not read `household` or `seen` kept-counts for them as real household or visibility.
