# fold-clear-npc-1222: clear a lost NPC from the save

Status: **decision logic and its selftest only. Not wired: no behaviour changed, no switch, no EA call, no native change.** Stopped at the context limit.
Branch `feature/fold-clear-npc-1222` from 59e4d53e15, with 78c0ea59ac merged in. Rule: "Rodney's decision on a Sim that stays unreadable" in clouding-fold-1221.md. EA's side: `.claude/ea-bodiless-removal-1222.md` in the main checkout (uncommitted).

Done: `mods/ts3fixes/src/ClearNpcCore.cs` and `tools/selftest/clearnpc` (passing error, permanent failure, household and selected as one scope answer, unknown scope, copy failed, pregnant, throw midway, early return). "Selected" is only a scope answer there: the game-side scope test still has to be written and pinned.

## Order of the safety copy (chosen, not built)
Refuse the save, make the copy, clear at the next attempt.
- [read] The path of the old save is known only in native `SaveInfoHook` (savewrite.cpp), and no call makes the copy earlier. A save refused in managed code never gets there, and today's strict arm goes on to write after a good copy. So **either order needs a small native change**: a copy-only arm.
- Not both in one attempt [inferred]: the copy run should come after the settle (ClSavePre logs an error when it finds open work), and the clear belongs before the settle.

## To build, in this order
1. Native, `SwKeep` / `SaveInfoHook`: op 12 with id 2 = copy only. After the copy, whatever its result, return `SW_KEEP_REFUSED`; clear the flag at the end of `SaveGameHook` as the others. **Answer 2 to the arm, not 1**: an older native takes id 2 as not strict and would write the save, so managed goes on only on answer 2. `ClIcCarry` (clouded-carry.inl:401) passes only `id == 1` today. Keep the lines that the `// mutant:` comments quote. Cases in clouded-test.h near line 975.
2. `DsDecide(d, out why)`: scope read throws = kScopeUnreadable; `DsFades` = kFadeStuck; any later throw = kReadThrew; `n.Lost` with kRsYes after `SaveMake` = kMakeFailed. Four callers: SaveMake, `DvBeforeSave`, `DvRecheck`, `DvTick`.
3. `DsBeforeSave`, after `SaveMake`: `Note(attempt, lost)`, `Blocked` per id, `Plan`. The answer kClear: clear, leave the id out of `names`. kCopy: return null with a flag set; `HeldSaveEnd` must NOT run (nothing is written). kRefuse: as today. A household member in `hhLost` counts as blocked. Household half: at "household" in `Blocked`.
4. The attempt number and the save name come from `CbSaveHook.SaveGameHook` (CloudedBorn.cs, `LoadSaveFileInfo info`; the name field was not read). `SbRunRedo` runs `DsBeforeSave` a second time inside one attempt.
5. `SbRunOnce`, the `write` delegate: with the copy flag, after `SgRefuse`: arm (not armed = return 11, never call `ea`), `ea()`, op 13, `Copied`, tell the player that the next save removes the named Sims. Set `carried = 0`, or `SbRunRedo` writes again at once. `Written()` after every write with result 0.
6. `Broken`: checked first in `DsBeforeSave`, refuses every game save, own text ("go back to your last save"). `Reset(GameStates.IsTravelling)` from `DsReset`; `Good(id)` from `DsBuilt`.
7. Scope test for the clear: household if `DsScope(d)`, `PlayerDescRead(d)`, or `PlumbBob.SelectedActor`'s description is d. `PlayerDescRead` also answers household when no household is active; `DsScope` does not.
8. Block list and call order: section 5 of the EA note ("Preconditions", "Refuse instead", "Call order"). Also refuse while `CreatedSim` is not null.
9. Own claims, right before the kill: take the car from `sUdCar` and `sFt4Car` first (`Ft4Ops.Forget` forgets it when there is no body), then `sFt4.Drop`, `sDs`, `sDsResume`. Stashed items already lie in the family inventory of the NPC's household; for its last member they end with it. StashBook has no call that forgets one id.
10. EA's early return for a known Sim: with an urn the damaged description stays in the save, so end the urn; its Dispose may run only in the next tick (as the drain loop in `DsBeforeSave`).
11. Switch: own `[Tunable]` in Instantiator.cs, `ShortcutOn` case in Fixes.cs, list in FarTake.cs `sUhSw`. The feature (`kCloudedDesimStub`) is ON by default, so this one follows. Off = today's refusal.

## Limits found
- [inferred] A Sim whose scope or listed preconditions cannot be read stays refused. The clear helps mostly where the rebuild fails or a read outside that list throws.
- A stuck fade is told apart but never cleared: EA's kill destroys the same body and would probably stop halfway [inferred].
- One Sim that may not be cleared keeps the save refused, so then no other is cleared either.
- `kLimit` = 3 is an assumed value.
- `CbLotHook.MoveOutHook` (CloudedBorn.cs:3374) handles a move-out of a lot that is out; whether it covers the last member's death was not read.

## Checks
Green: selftests clearnpc, saveguard, unloaddesim. Not run: directsave, savebarrier and deadrefs (their run.ts always runs its mutants, and mutation runs are waived; no file with existing code was changed by this commit), the ts3fixes package compile, native selftest, full selftest, gate, game. These also were not run on the merge of 78c0ea59ac. No build, counter or switch registered. Nothing is running.

## Pre-mortem
- Another mod displaces our info hook: a copy-only save is then really written, without the Sim and without a copy. `Copied` answers false, but the file is written.
- The kill is not atomic. A trip after a kill that stopped halfway still writes the working copy, because EA cannot be refused there.
