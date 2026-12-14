# 1018. Save stack map: the dump and the map

2026-12-14. Branch `feature/save-stack-map-b-1214`, which carries both steps with one package (the dump-only branch `feature/save-stack-map-1214` is not run). Detail and open points: `docs/handoff/save-stack-map-1214.md`; background: docs/1016.

## What ships
- `SaveStackMapCore.cs`: pure core that decides which stack frames a save gets (offline suite `tools/selftest/savestackmap`, 20,000 random stacks, 61 of 61 mutants killed). Called by the task writer hooks below, switch `savestackmap`, default off.
- `SaveStackDump.cs` + `SaveStackHooks.cs`: log-only dump, switch `savestackdump`, default off. Hooks on `TaskStateCollection.Write` (marks that the writer runs) and `TaskControl.GetTaskContext` (calls the dump after EA's body). Both keep EA's method in a stub; rows in `docs/data/swap-stack-audit.csv`. It reads and logs, it changes no frame and no save.
- `SaveStackHooks.cs`, switch `savestackmap`: the save gets the stack the unmodded game would write; the running stacks are not touched. What it skips once and why household Sims are included: docs/1016 section 12.
- It works together with the saved timer names (`SaveNames.cs`, docs/1016 section 9): tested both ways in `tools/selftest/savestackglue`, which also fails when `ApplySaveStacks()` no longer comes right after `ApplySaveNames()` and before the serializer probe.

## Game jobs, in this order (none has run)
1. `save-stack-dump-1214-ea.json` / `-steam.json` (about 8 min): dump on, map off. Pass: `off=0` and at least 20 `fits` lines on frames other than #0. The other jobs wait for this one.
2. `save-stackmap-1214-ea.json` / `-steam.json`: saves with the map, loaded without and with the mod, then `save-stackmap-verdict.ts`. The switch-off pair runs first; without a frame of ours on a household stack the verdict is NOT PROVEN (handoff, part 1d).
3. `save-matrix-stackmap-1214-ea.json`: the full save matrix with the map on (`save-matrix.ts --script-on savestackmap`).

The switch stays off by default until all three have passed.

## Pre-mortem
- The hook swap is refused because the method is already compiled: `SaveStackMap.Refused` counts it and the `applied` list of `patches` names it; the job then shows no dump lines and fails (hollow), it does not corrupt anything.
- The dump throws inside the hook: the hook body has to return EA's context unchanged; an exception is caught and counted. Cap of 300 stacks and 470 characters per line keeps the log small (`UserDiag.LinesPerPrefix` 8000 in the queue).
- A household Sim on the stack: nothing is changed for any Sim, so no exemption is needed; the dump only reads.
- The formula is wrong for a frame: that is what the job measures (`OFF` lines); `savestackmap` stays off until `off=0`.
- Wrong claim risk: the model in the offline suite uses the same position formula as the core, so it does not prove the formula (inferred until the game job).

## Static review
Read in the Steam 1.67 disassembly (EA 1.69 save functions equal per docs/1016 section 9.1): the writer path `TaskStateCollection.Write` and `TaskControl.GetTaskContext`; the swap audit (`tools/swap-stack-audit.ts`) accepts both new rows (stub present, no path to a yield). `saved-hook-names`: 1418 released, 0 lost. Verified: offline suites and audits. Inferred: that both swaps go in on a running game (the job shows it).
