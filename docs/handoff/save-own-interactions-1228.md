# save-own-interactions-1228: our interaction objects never written into a save

Branch `bugfix/save-own-interactions-1228`, base 955fc05bdd. Stopped on context budget.

## Built
`mods/ts3fixes/src/SaveOwn.cs` + `SaveOwnCore.cs`, wrapped around EA's save write `raw` in `CloudedSaveBarrier.cs` (barrier writes, safety copy and redo go through it).
For the write only, a queued `RhHhWaitWork` / `HsHelmHandOff` is swapped for the EA interaction it stands for (left out if
none can be made); put back in a `finally`. No OnReset, other queued actions untouched. No switch (always on).
Household and selected Sims are swapped too: the file holds EA's new instance or nothing in place of our object, so it is not
their exact state (docs/1024 "Own interaction swap"; Rodney has NOT yet confirmed this case).
It is at the write, not in `SbSnapshot`, because `DvRecheck` between the two may wait for frames.
compile: ts3fixes 1.67 and EA 1.69 exit 0 (tools/setup/build-fixes.ts); selftests: see below.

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

## Update 2026-12-28 (second pass, stopped on context budget)
Step 1 done (54a8e33f6). From the EA 1.69 IL (`game-copy/il-ea169`, main checkout):
- [verified] `InteractionDefinition`3.CreateInstance` is Activator + `InteractionInstance.Init`: own fields, plus the static `sNextId++`.
  `Init` has no override in work, school or career classes. `Career.CreateWorkInteractionInstance` only reads getters.
  The `WorkInRabbitHole` definition with a car only stores the car (`GoToSchoolInRabbitHole` / `PlayGame` car ctors not read). Our `Then` is always null at both callers.
- [verified] `OnAddedToQueue` adds the Sim to the target's reference list and a debug stack trace (`WasInUse` when in use).
- [inferred] A loaded stand-in runs without it; only the destroyed-target notice is missing for that one entry.
- Change: the helm stand-in is now `d.Ea.CreateInstance(helm, ...)`; the listing ran every helm interaction's Test at the write.
- ts3fixes built exit 0 with EA 1.69 and Steam 1.67 references.

Step 2 (running instance): no verdict yet, no code change.
- docs/318:17 [verified there]: without a mod EA's loader quietly drops moodlets, timers, object parts and situations of
  missing types. Interactions and task locals are not in that list.
- docs/1016:35: saves with our hook frames load without the mod (Sim reset once). Frames, not objects of our types.
- Next: read `PersistReader` (ScriptCore) for how a missing class is read. No ScriptCore IL dump exists; the allowed `ildasm`
  is under an older session scratchpad (`ildasm-h1`), or fetch it again from nuget.org. Dump into scratchpad only.

Left: step 2 verdict; step 3 (alarm delegates, Task subclasses); step 4 (anchors on `return write();`, SaveOwnCore selftest
and mutants, not written); step 5 (design doc, index, PLAN.md, fix ledger, builds.json, live queue, dry run).

## Step 2 verdict (2026-12-28): known limit, no code change
Running or in-transition entry of our type stays in the save; `save-own: ... running-left=M` logs it.
[verified, EA 1.69 IL] Without the mod the unknown object reads as null, the load goes on, only the task holding it is
dropped (Sim flagged for reset), and `OnLoadFixup` removes the null queue entries.
[inferred, not run] The save loads; that Sim loses the running trip and the rest of its queue, and is not left stuck.
Live queue must cover: running wait at the save, loaded without the mod; expect a successful load and a Sim not stuck.

## Selftest (2026-12-28)
`tools/selftest/saveown` passes; directsave and savecomplete anchors on `return write();` updated, both pass.
Its mutants are NOT run: lanes may not (selftest-scope-guard); the merger runs them at the fold.

## Sweep rest: nothing to fix
| item | in a save | evidence |
|---|---|---|
| reHave (BirthRoute, CompatResolve) | alarm yes, EA method | [verified source] method group `HaveTheBaby`, the hook classes declare none; emitted IL not read |
| EaSpread `change` | yes, EA method | [verified source] Bind(lot, Lot.ChangeSeason) |
| EaSpreadNow `run` | no | [verified source] NeverPersisted |
| ServiceLeave `cb` | yes, EA method | [verified source] Bind(state, method of EA's state type) |
| EpBatch6 alarms | yes, EA methods | [verified source] b.DoGiggleFit, b.Faint |
| our Task subclasses | no | [verified IL] ScriptObjectGroup.PreSave saves stacks only of group objects with ShouldSaveStack; our tasks are added globally. `Task` has no [Persistable], so the class itself is not excluded: [inferred] native saves no global task (its use of the SaveObjectStack handle not read) |

Car constructors `GoToSchoolInRabbitHole.Definition` and `ProSports.PlayGame.Definition`: base ctor and store the car only
[verified, EA 1.69 IL]. No state change when the stand-in is made.

Left: design doc, index, PLAN.md, fix ledger, builds.json, live queue (incl. the step 2 case above), saveown mutants.
No runs left alive.

## Review fix (2026-12-28, third pass, stopped on context budget)
Review of 4e93abecc FAILED: SoOut sat before our write(), which waits frames (SgKeepWrite, BuDestroyAtWrite). Fixed: the swap wraps `raw` in CloudedSaveBarrier.cs (barrier writes, safety copy and redo go through it); SoBack leaves a moved, gone or started stand-in alone and logs `save-own: not put back=N`; the log line is now `save-own: out=N lot-out=K running-left=M`; hh-allow and docs/1024 "Own interaction swap". saveown, directsave, savecomplete, savebarrier, saveguard, clearnpc, householdexempt pass; EA 1.69 build checked. Mutants of the new SaveOwnCore markers are for the fold. [inferred] EA's native SaveGame and the lines after it inside the wrapped delegate (SaveNamesLog, PlayedSeal, HmSave, LsWrite) do not give up the frame (LostSim.cs has one such call in it, not read).

Not done: design doc (next free number after 1069), index line, fix ledger row, docs/51 lines, builds.json (new name, never register 4e93abecc), live queue, inicheck. Queue notes: `"ourMods": false` (queue.ts:577) loads without ts3native/ts3fixes and keeps ts3agent, so the without-mod job can be judged by agent commands (`sim_details` queue) and scriptErrorsMax, with no logRequire there. Queue entries show localized names, not class names. No existing command reads a class name out of a save: a small script over tools/save-objs.ts `openObjs().classes` is the missing tool. A queued wait comes from the `clouded-rhhh-bp` repro steps (own_vehicle, do_interaction Work on @vehicle).
