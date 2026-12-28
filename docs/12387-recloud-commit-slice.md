# 12387 Re-cloud commit freeze: sliced catalogue walk

Measured (EA, lot 0x7D6F001A00D62480, 734 objects): one commit step 2023.9 ms = walk 679, seed 284, native write 824, detach 83, rest about 150 [verified, job log].

## Design
| Step | Where | Why |
|---|---|---|
| Catalogue walk (`CiWalk`) | slices of 5 ms, before the commit; switch `cloudedrecloudidsslice`, ON; stepped (frozen) take-outs only | read only; keeps only holder keys; careers and urns are read again at release |
| Census, change stamps, owner test, gates, `CiRelease`, `OutBegin`, seed, native write, detach | one step | the lot and what the row records must not change between them |
| Drop | sliced already (docs/370 sec. 114) | |
| Worker | none | the walk reads managed objects: sim thread only |

Change detection at the commit, lot untouched on abort: object ids (existing census check), `RcGen` (household-scope Sims, Sims on the lot, camera band, objects in use), the set of Sim descriptions. The freeze also ends on a household insert or a save. The trigger retries later; the player waits for nothing.

## Pre-mortem
- A non-household description gains a reference to a lot object between its visit and the commit, with no change in any stamp: not seen, the reference dangles after the drop [inferred, not measured]. Without slices this cannot happen.
- A busy lot changes a stamp in every attempt and never clouds. Watch `ids walk stale` counts.
- About 136 slices for 679 ms: the take-out lasts longer; the 30 s freeze cap counts it.
- One description with a huge graph is no longer a problem (pause after any node); one `GetSimDescriptionsInWorld` plus seed list at the start is unsliced.
- `CiSimStamp` and `RcGen` add a small cost to the commit [inferred, not measured].

## Static review
- `CiRelease` uses `walkHits` only to refuse (`CloudedIdentityCore.Refuse`) [verified, code].
- Unsliced callers run the same `CiWalk` to the end, so order and hits match by construction.
- `RkKeptRef` reads the static `sRkKeep`: captured by the walk and restored around each slice.

## Destroy slice of 1274.7 ms
Tick 14 covers objects 63 to 98 of the drop. The budget is checked after every object, so the first 35 took under 5 ms together and the last (index 98) took about 1.27 s [inferred from `SliceMore` and the log]. Which object, and whether a GC ran, is not in the log. Added: `recloud: slow destroy <id> <type> i= ms= gc=` above 50 ms. No fix yet.

## Next part: seed (284 ms, up to 1242) and native write (824 ms, save 755)
1. Read the `slow destroy` line and add GC counts around seed and write in the same live job.
2. Seed: `ef1c05173` is parked (report only; see handoff).
3. Native write: split the save inside the open cycle: serialise per object in slices while the freeze holds, one native commit at the end. Needs an RE look at whether the page-out cycle may stay open across sim steps; if not, move compression and file write to a worker and keep only serialisation on the sim thread.
