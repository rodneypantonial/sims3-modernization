# 1057 Lost-Sim list: rebuild a Sim that a save was written without (`lostsimkeep`)

Status 2026-12-24 (`bugfix/bodiless-sim-keep-1224`): built, selftested, queue dry-run only. **NOT RUN in game.** Work history:
`docs/handoff/bodiless-sim-keep-1224.md`.

## Problem and design
A travel, move or hold save is written even when a Sim has no body after the save rounds, because EA ignores a refusal there.
The ids of those Sims are kept in native memory (survives travel and town move) and written beside each game save as
`ts3native\lost\<key>-<mark>.txt` (mark = hash of the written world file, newest 8 per key). Nothing goes into the save. On every
world load, after `UdReinstate`, exactly the listed Sims that have no body are instantiated at their home lot. Switch
`lostsimkeep`, ON. Code: `LostSim.cs`, `LostSimCore.cs`, `native/ts3native/lostsim.cpp`, `played: lost*` lines on op 6.

## Untested
- Nothing ran in game. `LostSim.cs` (the game glue) has no selftest; `LostSimCore.cs` and the native list and file do.
- **The rebuild has no clouded-lot test** (see review 1).
- Town move, the damaged-list notice, clouding native off and retail 1.67 are in no queue.

## Static review (diff against the session 2 design, code read, not run)
1. **Open.** `LsPass` asks neither whether the home lot is clouded (`CbIndex`) nor whether de-sim owns the Sim (`sDs`, `sFt4`,
   the later list). `UdReinstate` holds or defers a resident of a clouded lot; a listed one would be instantiated anyway, into a
   clouded lot and beside that record [inferred]. Proposed fix: such a Sim counts as kept (entry stays).
2. **Open, differs from the design.** The design said: list cannot be written and a household Sim is lost = refuse the save where
   EA allows it. `LsRecord` only shows a notice (`LsTell`), it never refuses.
3. Household, selected and unknown scope: noting changes no save data and moves no Sim. The rebuild does include household Sims,
   on purpose: it gives a listed Sim with no body one at home. A Sim that cannot be read is kept on the list, not built.
4. No duplicate from the pass itself: by description id, `CreatedSim` checked right before the make, one pass per load.
5. No save-format change, no sim-state work outside live mode (`LostSimCore.Ready`), list capped at 1024 ids.

## Pre-mortem
- Rebuild lands on a clouded lot or doubles a held-far Sim (review 1). The census job's `dupes` check is the only net.
- The queue's test NPC is rebuilt by `UdReinstate` first: the pass logs "no longer needed" and `UdRsInstantiate` from the pass is
  never exercised. The queue passes all the same.
- The travel save does not pick the test NPC: nothing is noted. `logRequire` "noted [1-9]" fails the job.
- Quit after a travel save and before a game save: the list was only in memory. That travel is not a save either [inferred].
- Save copied or renamed to another slot, or more than 8 newer saves of one key: the list is not found.
- `DsBeforeSave` throws: only claims are noted, a bodiless household member without a claim is not.
- A traveller lost on the way out is rebuilt only back home.

## Test queue (not armed)
`tools/harness/queues/lostsim-census-smoke-1224.json`: `lostsim-census` (two saves, reload, census), `lostsim-travel` (the same
fault at a travel save, out and back), `lostsim-savematrix` (release mode on the lane builds).
