# Handoff: containergiveback review fixes and undo trace (2026-12-24)

Branch `bugfix/container-giveback-static-1224`. **DO NOT MERGE** before the open point in B is answered.
No build, selftest or background run is alive.

## A. Review findings on 7737cd11ea: all five fixed

Code `mods/ts3fixes/src/ContainerGiveBack.cs` (`CgbMove`), test `tools/selftest/containergiveback/`, text doc 2185.
Passed: the selftest (36 cases), its 9 mutants (run with a throwaway runner over the `// mutant:` lines; not recorded with
gate-check), Steam compile (`TS3_REF_DIR` = main checkout `game-copy/assemblies`; refs-resolve-check skipped itself),
`waitinglocals` (123 no-sleep proofs not re-verified, no game-copy), `check-docs-code`.

Unproven: nothing ran in the game; **EA 1.69 is not compiled (reference DLLs not on this machine, the Lenovo must)**;
reflection on private `Inventory.RemoveInternal` is verified only in decompiled 1.67; no full selftest, no build registered.

## B. Undo and redo of a sale: one point OPEN

Trace result (other agent, 2026-12-24, reported by the coordinator): undo and redo are safe, the native code re-places or
hides the same object. A sold object is destroyed only when the undo entry is finalized (flush, new command after an undo,
or past 512 entries).

OPEN, being traced by a separate read-only agent: at Dispose the container is already off its lot. If `GetOwnerLot()` and
`LotCurrent` no longer give the home lot, the hook gives nothing back and the items of a kept sale are lost. The forced
repro destroys the container directly, so it does not cover this. No fix until the trace result is in.

Pushing to `dev` needs the personal GitHub token (`GH_TOKEN`); the default account gets "Repository not found".
