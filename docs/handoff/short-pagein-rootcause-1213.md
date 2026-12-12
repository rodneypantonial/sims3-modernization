# Clouded lots that come back almost empty: root cause (2026-12-13)

Branch `bugfix/short-pagein-rootcause-1213` from `merge/integration-1212d` (b87fec520). Not compiled into ts3fixes, not run in the game.

## Mechanism (Steam 1.67)
1. [verified, disassembly] A script object's destroy takes the world object at once, but its script handle stays: `0xD745A0` only puts the id on the pending list (iface +0xBFC). `ScriptHost_ScriptTick` `0xD80BC0` drains it at the next script tick (V-631-10).
2. [verified, disassembly] A page-in creates the objects with the same ids. At the end of the load the script drain `0x94EF80` calls bind `0xD7EC50`, which returns 0 when the id still has a handle (maps +0x1658, +0x1678; test at `0xD7EC97`). The drain then sets the destroy flag on the fresh object (`0x94F0CB`) and the lot loader destroys it (loop from `0xC71206`, call `0xC7122A`).
3. [verified, log] An object without script is not bound and survives. All four lots had `native-only=1` and native read `objects 1`. The 5 of 5/122 and 5/102 is a later managed count; what added 4 is not known.
4. [inferred] The drop end and the page-in were in the same script tick. The log has no tick number. That a page file's rows reach the drain (its script group is written) is read from comments, not traced.

Houseboats and ports: not part of the cause [inferred]. Houses that waited for a later page-in were complete, and so were the same kind of houseboat units in the same log (127/127, 92/92, 61/61), one port with `native-only=1` too (26/26).

## Fix (in this branch)
`RcSinceFlushUs` answers 0 while a dropped id has a script handle and no world object (`RcDropPending`, `RecloudCore.DropPending`). It is a condition, not a time. A live object never makes it wait. The ids are kept on `RcLot.Dropped` and released once drained.
- Covered, read in code: `CbPageIn` (must-load, visitor, travel, save, houseboat unit, "arrive deferred" through `CbFirst`), the sliced start `SpiStart`, the retry list `AfterFlush.Next`.
- `CbPageIn` skips the gate for a sliced page-in that already ran; `SpiStart` gated that one.
- NOT checked: the native page-in at `CloudedBorn.cs:1317` and the half loaded retry.
- The 1 s wait hides the same race. It is kept for flushed drops until a run proves the condition; then remove it and the stamp on `bugfix/recloud-drop-settle-1213`.

## Save barrier and save guard
A wait by time is wrong here: without a script tick the list never drains, so after 1 s a save could load a nearly empty lot. With the condition such a lot stays out and the existing refusal decides. Open: do the barrier's 4 passes and `SgRetry` (`Sleep(0)`, "not in a task: wall time only") let a script tick run? If not, the save is refused each time, and a travel save has no refusal. Must be settled before merge.

## Forced repro (to build)
Debug op: in the call that ends the drop (after `RcSliceEnd`), call `CbPageIn` for the lot. Once for an NPC house, once for a houseboat unit. Old build: `objects` equals the lot's `native-only` count, rc -21. Fixed build: `pagein-after-flush ... deferred`, then `census=equal`. Same op while paused.

## Left to do
ts3fixes compile, selftest-all, the wiring check for `RcDropPending`, docs/51 entries, EA 1.69 addresses (the fix itself is managed code only), the repro op, the save question above. About 1-2 h plus two game jobs.
