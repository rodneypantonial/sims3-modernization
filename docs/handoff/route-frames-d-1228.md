# Route frames, group D (branch bugfix/route-frames-d-1228, from 73326d37b)

Done, one commit each: BuBegin, BuApproachRest, BuOutPre, SrGraceEnd, UnProbe, UnBegin, UnAfter, UnEnd.
Form: plans stay asynchronous; SaveHold token or primitives across the wait, object read again in a helper that never sleeps.
Strict waitinglocals list extended (old bodies lack BuBeginKey / UnBeginKey / UnAfterKey and hold our types).

Frozen (not changed): RouteUse_v035, RouteStuck_v035 and the other released bodies still hold our case classes.

Left open:
- hookbodies allow.txt lines ("one transient restart at load, accepted by Rodney for all older releases") if hookbodies asks for them.
- Tests not yet run: see the lane report.
- Callers one level up were checked by name only for UseStart, BuApproach, BuSnapOut, SrGrace, UnStart, RouteStuck; frames above RouteStuck (BlockedUse.cs:605, :620) not read.
