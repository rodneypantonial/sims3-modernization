# No interaction object of ours in a save (lane save-own-interactions-1228)

`mods/ts3fixes/src/SaveOwn.cs` + `SaveOwnCore.cs`, around the EA write in `CloudedSaveBarrier.cs`. No switch: it acts only when a clouding feature queued one of our interactions. Evidence, sweep of other objects of ours and open items: `docs/handoff/save-own-interactions-1228.md`. Not run in game.

## Design
- For the write only, a queued `RhHhWaitWork` / `HsHelmHandOff` is swapped for the EA interaction it stands for, or left out when none can be made. Right after, also after a failed write, ours go back where they were; a stand-in that moved or started is left alone (`save-own: not put back=N`).
- The swap wraps the write itself, not `SoOut`..`SoBack` around our `write()`, which waits frames (review of 4e93abecc).
- No `OnReset`; other queued actions are not touched. `FsbDrive` has its own flush.
- Log line: `save-own: out=N lot-out=K running-left=M`.

## Known limits
- A trip already running (or in transition) at the save stays in it. [verified, EA 1.69 IL] Without the mod the unknown object reads as null, the load goes on, only the task holding it is dropped, and `OnLoadFixup` removes the null queue entries. [inferred, not run] The save loads; that Sim is reset, loses the trip and the rest of its queue, and is not left stuck.
- A queued trip whose lot is still out at the write is left out of the file and counted (`lot-out=`); no lot is paged in for a save.

## Pre-mortem
- Our own `write()` waits frames and the sim sees the stand-in. Fixed: the swap is inside the wrap of the EA write. [inferred] EA's `SaveGame` and the calls after it inside that delegate do not give up the frame.
- The write throws and the stand-in stays. [verified, code] put back in `finally`; selftest covers a throwing write.
- A second save starts with leftovers. [verified, code] `SoOut` calls `SoBack` first; selftest covers two saves.
- The stand-in changes state when made. [verified, EA 1.69 IL] `CreateInstance` sets its own fields and the static `sNextId`; the car definitions only store the car.
- A loaded stand-in never had `OnAddedToQueue`. [inferred] it runs anyway; only the destroyed-target notice is missing.

## Static review
- Second code review of 779c11afe: PASS (static only, no game run).
- [verified, code] household and selected Sims are swapped too: the file holds EA's instance or nothing in place of our object, not their exact state (docs/1024 "Own interaction swap", `hh-allow`); Rodney agreed on 2026-12-28: an exception to the household exemption for this fix only, unknown scope included. No teleport, no faked result.
- [verified, code] the helm stand-in comes from EA's definition directly: no helm interaction listing (and no Test) during a save.
- [verified, run] `tools/selftest/saveown`, `directsave`, `savecomplete`, `savebarrier`, `saveguard`, `clearnpc`, `householdexempt` pass. SaveOwnCore mutants run at the fold.

## Live queue (not run)
`tools/harness/queues/save-own-1228-ea.json`: a household waiting work trip behind a sleep, saved at normal speed; b its load with the mod, the Sim goes to work; c the same load without our mods (`ourMods: false`); d save at once with the trip first (running-left); e its load without our mods; control base package; save matrix (release mode, this branch's package). The class check is a manual step, commands in the queue note.
[inferred, not run] the stand-in "sleep" keeps Work waiting; `lot-out=0` (the lot binds before the save, else job a FAILs); the queue shows "Work"; the Sim leaves the home lot within 300 s.
Gap: `HsHelmHandOff` has no job; it needs a houseboat and no existing repro reaches the hand-off.
