# Re-cloud: the parts no lane covers (recloud-rest-1231)

Branch `feature/recloud-rest-1231`, from `feature/recloud-detach-1231` @ e42e022649. Limit: a clouding step in play takes at most
200 ms, target 50 ms. Longest times are all runs since 12-26 / runs since 12-30, from the freeze inventory of 12-31.
Function names, not line numbers: they are in `mods/ts3fixes/src/CloudedRecloud.cs` unless a file is named.
[V] = read in this source, [I] = inferred. No number here was measured with this branch in the game.

## Table

| Part | Longest ms | What makes it long | Fix | State |
|---|---|---|---|---|
| Lot ids, read by census, pose, stamp, stale check, task gate and the commit's own compare | share of census 48, stale 101, task 64 | One native call per object, each with a lot lookup and two VirtualQuery (`ClIcLotObject`, clouded.cpp) [V]. The commit reads the whole list four times: own compare, `RcStale`, `RcGen`, `RcTaskWalk` [V]. An older lane derived about 0.13 ms per object from log stamps, about 190 ms at 726 objects (branch `bugfix/recloud-pageset-slice-1227`) | One native call for the list (`CbLotIds`, there since docs/389) | **Built**, switch `cloudedrecloudlotids`, on |
| House walk in one step | 1238 / 570 | `RcFacts` walked the household itself when no sliced walk was handed to it [V] | Already fixed on the base: `CloudedCore.RecloudSlicedWalk` returns `stepped`, so every stepped op uses the sliced walk [V]. The long runs used older builds [I] | Nothing to build. Not checked: which ops still run with `stepped=false` |
| Page set | 1031 / 824 | `RcPageSet` reads every GameObject of the **world** (item component, inventory, parent), then classifies all of them, in one step [V] | Slice the world list and the inventory check; recheck in the commit. Branch `bugfix/recloud-pageset-slice-1227` (5eb0d165c7, never merged) has this with a recheck: port those commits, do not write it again | Open |
| First statics scan of a session | 898 / 898 | `FieldScan.Get`: `GetTypes` and `GetFields` over every loaded assembly [V]. It has a step of its own and is reused while the assembly count is the same [V] | Make `Get` resumable per type with a budget; keep the old list until the new one is complete. Or run it behind the load screen | Open. The page writer design counts it as its WP8 (row "First take of a session"): agree on one owner first |
| One slice of the walk | 668 / 660 | `RcSlicedWalk` phase 0 reads all Sims, `CldSimRefs`, `CldScriptRefs` and the routing Sims in one step with no budget test [V]. The reach walk tests the time every 64 nodes only [V]; one node with many children is one unit [V] | Three steps for phase 0 (done in 5eb0d165c7) and a budget test inside `CldSimRefs`; test the time per node | Open. Which unit was the 660 ms one is not known |
| Census and capture | 625 / 452 | Census lines, `RkBegin`, task gate, pre-decide and owner test share one step; pose and field references share the next; after a reset all of them run again in one step [V] | Slices of 4 to 16 objects (`RcCensusPart`, `RcPosePart`, `RcRefsPart` in 5eb0d165c7) | Partly: the id reads are one call now. Slices open |
| Drop after the commit | 2661 / 226 | `static=sync`: the static token scan runs in the end tick; the deferred scan exists [V, inventory]. The condition that picks sync was not read | Use the deferred scan in play; sync only for a flush | Open |
| Commit: fingerprint | 197 | `RsStateOut` reads every state field of every object by reflection, then `FpRcTake` builds an identity record per object [V]. Both feed later compares; neither decides whether the lot goes out [V for this function] | Take both in slices before the commit. An object that changes in between would give a false `state=differs`, so the commit needs a stamp that covers these fields, or the line must say when it was taken | Open |
| Commit: stale, walkstale | 101 | `RcStale` reads ids and `RcGen`; walkstale reuses that stamp when there is one [V]. `RcGen` reads every Sim of the world and every lot object's use state [V] | Ids: built. The rest is the last check before the write and stays whole | Ids built |
| Commit: census compare | 48 | Id reads only [V] | One call | Built |
| Commit: task | 64 | Id reads, then a script type and contents walk per object [V] | Ids: built. The walk itself must stay in the commit | Ids built |
| Commit: npchold, owner | 8, under 5 | `RtNpcHold` and `OhRefusal` [V] | None needed | - |

## What the page writer design covers

It plans the statics scan in slices, the gate split and the detach step (WP8), and it wants gates and census in its final step at 10 ms or
less without saying which call costs the time. It does not name the page set, the walk slice, the capture or the fingerprint [V: text
search of the design only]. The id reads above are at least a part of what it calls the unknown 36 to 244 ms [I].

## Built

`RcLotIds` answers from one native call when `cloudedrecloudlotids` is on (tunable `kCloudedRecloudLotIds`, on). At 0 it asks per object,
as before. Same ids, same order, duplicates and unreadable entries (0) included; with an older ts3native it falls back by itself. No
check was dropped or moved, so the stale answers, the holds and the save path are as they were.

Expected longest step [I]: the four id reads of a commit on a 700-object lot go from hundreds of ms at the old lane's rate to a few ms.
The commits logged here (291 and 342 ms) also hold up to 197 ms of fingerprint, so **the commit is still expected over 50 ms and may
still pass 200 ms on a big lot**. Page set, statics scan, walk slice, capture and the sync token scan are unchanged and still over 200 ms.

Test: `tools/selftest/recloud/lotids.ts`, part of the recloud suite. It runs the real `RcLotIds` and `CbLotIds` on a fake lot in both
arms, checks that seven readers use it, and kills 4 mutants.

## Static review and pre-mortem

- The list can only be wrong if the native list call differs from the per-object call. Both read the same vector [V].
- `RcGen` used to ask the lot between objects; now it holds the list while it reads. Nothing runs between on the sim thread [I].
- Not done: `RcDropBorn` and `RcLeftLines` still ask per object (drop end, not commit).

## Next, by gain for effort

1. Page set: port from 5eb0d165c7. 2. Statics scan in slices, after asking the page writer's owner. 3. Sync token scan: read why it is
chosen. 4. Walk phase 0 in three steps, budget per node. 5. Census, pose and references in slices. 6. Fingerprint before the commit.

Missing: a game run comparing `cloudedrecloudlotids` 0 and 1 on the `recloud-commit:` line, builds.json row, PLAN and ledger rows,
gate-check, full incremental selftest.
