# Handoff: containergiveback review fixes and undo trace (2026-12-24)

Branch `bugfix/container-giveback-static-1224`. Code is unchanged since 7737cd11ea; 26ac8a8351 changed doc 2185 only.
No build, selftest or background run is alive.

## A. Review findings on 7737cd11ea: NONE fixed yet

Files: `mods/ts3fixes/src/ContainerGiveBack.cs` (`CgbMove`), `tools/selftest/containergiveback/` (`run.ts`,
`ContainerGiveBackTest.cs`).

1. `:188` `obj.Destroy()` is outside the try. A throw ends the loop: EA's dispose destroys the items not moved yet, and the
   saved reset is lost. Handle it per item (count the error, keep a `ResetException` in `reset`).
2. `:173` an item that a listener moved elsewhere is added again and is then in two inventories. Before the remove, skip
   an item the container no longer holds (`CgbHolds(inv, obj)`).
3. `:175` `RemoveByForce` searches through `StacksWith`; EA's `MoveObjectsTo` loop does not. A `StacksWith` that throws or
   returns false can leave an item behind to be destroyed. Read EA's loop and `Inventory.cs` for a safe way to remove.
4. `:186` and `run.ts:3`: when both adds throw, the item is destroyed, so "never destroyed by a throw" claims too much.
   Correct the text; look for the same claim in doc 2185.
5. `ContainerGiveBackTest.cs:47` tests only what=2. A mutant that drops `what == kCgbAll ||` survives, though chest, rack,
   cabinet and sandbox would lose everything. Add: a what=1 case, both adds throw, Destroy throws, stacks of several
   items, and that mutant.

Then run `node tools/selftest/containergiveback/run.ts` and its mutants, and compile for Steam and EA.

## B. Undo and redo of a sale: NOT settled

Doc 2185 "Undo and redo" has the managed facts and the open native steps in order. No native code was read. If the native
trace shows a duplicate or loss that `Bookshelf` does not have, fix the cause with a selftest case.

Pushing to `dev` needs the personal GitHub token (`GH_TOKEN`); the default account gets "Repository not found".
