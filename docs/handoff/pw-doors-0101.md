# Lane pw-doors-0101: door identity and late store assembly in our own page writer (2027-01-01)

Branch `bugfix/pw-doors-0101` from `e2f61b2b77`. Closes finding 8 (open half) and R5 of `pw-findings-0101.md`. Not run in the game. Switch `cloudedownpage` stays 0.

- **Finding 8**, `PwAdapter.DoorsAsEa` (`CloudedPwAdapterCore.cs`): each id of the 07CD07EC record must equal what `World.GetLotFrontDoor` gives for its slot, also when it is 0. Byte 8 = lot entry +0x18 = calculated, byte 16 = +0x1C = override [verified: `lotfd.cpp` LtFrontDoor, enum values in SimIFace.dll of both editions].
  - Open: mismatch = `doors-other-door`, refused before the writer opens and before the release step, EA's writer may have the lot.
  - Confirm (after the release step, before the swap): same compare, ends on the path of `doors-changed`.
- **R5**, `PwEaTypes.Fresh` (`CloudedPwKeep.cs`): one count of the loaded assemblies per `Untyped()` pass (two per take); another count clears the kept answers.

Checks: pagewriter `adapter.ts --mutate` (runs `stuck.ts` too): all mutants killed. ts3fixes builds against the 1.69 and 1.67 assemblies.

## Pre-mortem
- EA's getter may wait for the routing lock, our own read never does: up to four short waits per take [inferred].
- The compare proves the slots in memory. The order of the two ids in EA's file was not read again in this lane.
- `Note()` (shadow take, count only) does not call `ProvenPass`: after a late second assembly its `Refused` count can be too low. Left to lane pw-slices-0101.
- Only the game shows that the getter and our read agree on real lots: count `doors-other-door` in the log. Many of them mean a wrong offset.
