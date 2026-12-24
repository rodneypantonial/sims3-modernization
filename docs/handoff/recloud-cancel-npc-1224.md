# recloud-cancel-npc-1224: the re-cloud trigger cancels NPC routes and actions

Branch `feature/recloud-cancel-npc-1224` (base `merge/follow-up-fold-1224` @4213112333). Refusal row B2.

Switch `cloudedrecloudnpccancel` (`kCloudedRecloudNpcCancel`), ON. Code: `CloudedRecloudNpcCancel.cs`, hook in `RtNpcHold`, rules in `RecloudCore.Npc*`.

## Behaviour
The trigger's Sim check collects NPCs whose route, planned crossing, exit slot, posture container or queued interaction holds the lot. Only when nothing else holds it, each gets `CancelAllInteractions` once. The lot is refused "(retry)" until the Sim no longer holds it. After 10 s it counts as timed out (no new cancel for 10 minutes). No fade, no teleport.

## Still blocked (keeps the old refusal)
- household, selected, unknown scope; seen Sims; a Sim standing on the lot (waits for the lost-Sim list)
- role, service, genie, imaginary friend, carried / riding Sims
- pregnant (births), household guest / party / phone tie (romance alone is cancellable)
- acting with a household Sim (interaction either way, or a shared situation or chat)
- action type names holding Death, Die, Birth, Baby, Marry, Wedding, Funeral, Party, Arrest, Fire, Burgl, Repair, Deliver, Clean, Work, Job, Perform and the like
- every running non-chat situation except `VisitSituation` and `GoHereWithSituation` (parties, weddings, funerals, services, mods)

## Counts
Log line `recloud npc-cancel ...`: blocked / cancelled / timed out per reason (route, use, tied, situation). Max 200 lines per process. Managed array, no counter slots (maintainer blocks full).

## Static review
Cancel only after the full scan; every existing job check still runs after it. `sRtNc` is bounded at 256 and cleared on world reset.

## Pre-mortem
- EA re-pushes the same action: the lot times out and waits.
- The action-name list misses a protected action: the situation and tie guards are the second line. Not proven in game.
- Repro lot has no cancellable NPC: the queue FAILs (intended), pick another repro.

## Left
Queue `tools/harness/queues/recloud-cancel-npc-1224.json` not armed, not run. Not done: full selftest-all, gate-check, fix ledger, push.
