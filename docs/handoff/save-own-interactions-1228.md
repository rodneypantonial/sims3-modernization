# save-own-interactions-1228: our interaction objects never written into a save

Branch `bugfix/save-own-interactions-1228`, base 955fc05bdd. Stopped on context budget.

## Built
`mods/ts3fixes/src/SaveOwn.cs` + `SaveOwnCore.cs`, called around `return write();` in `CloudedSaveBarrier.cs`.
For the write only, a queued `RhHhWaitWork` / `HsHelmHandOff` is swapped for the EA interaction it stands for (left out if
none can be made); put back in a `finally`. No OnReset, other queued actions untouched. No switch (always on).
Household and selected Sims keep their exact state: the file changes only by leaving our own objects out (code comment).
It is at the write, not in `SbSnapshot`, because `DvRecheck` between the two may wait for frames.
compile: ts3fixes 1.67 and EA 1.69 exit 0 (tools/setup/build-fixes.ts); no selftest run yet.

## Sweep
| class | reachable from a save | handled |
|---|---|---|
| RhHhWaitWork (+Definition, RhHhCarDef) CloudedRabbitHoleHousehold.cs:575,1284 | yes, Sim queue [inferred] | SaveOwn.cs |
| HsHelmHandOff (+Definition) CloudedHbSail.cs:377 | queued: yes; hull's interaction list: no, GameObject/Posture mInteractions Persistable(false) [verified, IL] | SaveOwn.cs |
| FsbDrive FarSchoolBus.cs:771 | yes | FsbSaveFlush (existing) |
| *Hook classes | no, method donors, no `new` found | - |
| A87 comparers | no, comparer never serialized (Alloc87Comparers.cs:35, verified there) | - |
| alarms kept in saves | delegates seen are EA methods via Bind (BakeSale, FarCareerL1, Batch591, WeddingCancel, EpBatch4b, CatchUpCoop) | - |
| event listeners | EventTracker starts empty each world (docs/571:130, 576:52) | - |

Not checked: BirthRoute/CompatResolve `reHave` and EaSpread `change` delegate targets; ServiceLeave `cb`; EpBatch6 alarms;
our Task subclasses (CbTask, FlKickTask, AdTask, FarHubTask, LoopTask) being persisted [inferred not]; BsSentinel, FpRec,
RcToken (our sidecar machinery, inferred memory/sidecar only); buffs/components (none instantiated found).

## Running instance
Left alone (entry in `mRunningInteractions` or the transition interaction): the Sim's saved task stack holds `this`, which
cannot be removed without unwinding, and a task resumed with the mod needs the entry in the queue. Logged as
`save-own: out=N running-left=M`. A running RhHhWaitWork should end during the barrier's settle once the job binds [inferred].
This gap is open: docs/1016's "frames hold no object of ours" did not search for `this` of our own types.

## After a load (question 3)
`Occupation::OnStartup`/`OnLoadFixup` and `Career::OnStartup`/`OnLoadFixup` only schedule carpool and re-arm day alarms
[verified, IL call lists; the IsAtWork branch was not read]. No push of a work interaction, so plain removal would lose the
trip: hence the swap. That EA's swapped-in interaction runs after load without its `OnAddedToQueue` having run is [inferred].

## To do
1. Selftest + mutants for SaveOwnCore (mutant records are already in the sources): gone at write, back after, back after a
   throwing write, others in order, two saves in a row, running entry left, stand-in swapped and restored. NOT written.
2. Source anchors in other selftests around `return write();` not checked.
3. Papers: design doc number, PLAN.md row, fix ledger entry, live queue (household Sim with a queued wait at save, load with
   and without the mod).
