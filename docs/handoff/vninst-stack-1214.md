# Handoff: VnInst off the saved Sim stacks (docs/1016 option 1)

Branch `bugfix/vninst-stack-1214` from 427ceb565. Source and source checks done. **Not compiled, no game run, no queue written.**

## Done
- The page-in hook left `InteractionInstance.RunInteractionWithoutCleanup`. The first new place, `StartInteraction`, was wrong: it calls `LeaveConversation`, which plays a solo animation, and the call graph runs on to `Simulator.Sleep` [verified, IL of both editions; that the animation call waits is inferred]. A Sim leaving a conversation could be saved with our frame on its stack.
- Now two small methods that `RunInteractionWithoutCleanup` calls before `Run` and that return at once:
  - `InteractionQueue.PushRunningInteraction` (`VnRun`), every interaction that is not immediate. One caller [verified, IL, both editions]. It runs after the conversation is left, so a lot that was clouded again during that animation is paged in too.
  - `InteractionInstance.get_StandardEntryCalled` (`VnImmediate`), the first call of the run, used for immediate interactions only, because those skip the push. Never on a worker thread. The answer is the game's.
  - Neither has a path to a yield in the call graph [verified, `swap-stack-audit`; delegates are not followed, and neither method has one].
- Known limit: `Cleanup` reads the same getter, so an immediate interaction dropped before it ran also pages its lot in. The lot is born again later.
- Installed only with `kCloudedVenues` on (`ApplyVnInst`, from `ApplyTuned`, because `Apply` cannot read the package tuning). The tuning is off in the v0.3.4 and v0.3.5 packages, so there nothing is installed. `savedlanding --dll` checks this in the built DLL: only `ApplyVnInst` names the hook classes, it returns first when the switch is off, and the package tuning says `False`.
- Old names kept in the DLL: class `VnInst`, methods `RunInteractionWithoutCleanup` (the name on saved stacks, same body), `RunHook`, `RunOrig` (source names; `RunOrig` now calls the game's method, it is no longer a swapped stub).

## Saves by v0.3.4 and older
- The IL checksum (`0xD83680`, 1.67) is FNV over the IL without metadata tokens [verified, disassembly and opcode table], so an unchanged body keeps its checksum across builds. `savedlanding --dll <new> --old <v0.3.4 package>` checks that the class, method name, signature and checksum an old save holds are in the new DLL, and that no other method of it has that checksum (the first build failed here: `StartHook` had the same one). Read from the packages earc-v035-1212 and earc-v035-1213b: `0xb74c8414` in both. The 1.69 native function was not read [inferred the same].
- Hook frame: found by class and name, else by checksum. Stub frame: `savedstacks` points it at the game's own `RunInteractionWithoutCleanup` (added to `sStubs`). Expected: no extra reset after the update [inferred, not run].
- A Sim still inside an interaction from the old save keeps the old frame until that interaction ends, so a save made before then still holds our name.

## Open
1. Compile EA 1.69 and Steam 1.67 (after saveload-defer-1214 and test/save-alarms-1214), then `node tools/selftest/savedlanding/run.ts --dll <each built package>`: the checksum must be `0xb74c8414` and unique in the DLL. Then cloudedcensus (its hook names were updated, not yet run), swapinvoke, refs-resolve-check, selftest-all. Register the builds.
2. Queue, EA and Steam: copy the `ss-bp-c-*` jobs of saved-stacks-matrix2.json with the current pair. Arms: old build saves, new build saves, no mod saves (`sim-gone-savemid`); each loaded without the package (`sim-gone-reload`); old save loaded by the new build (`sim-gone-reload-count`). Count reset Sims, household separately. Windows = waits + loads + 2 min, regexCases, gateBranch, no gateWaived, then fix-repro-check. `sim-gone-savemid` always writes `SgMidRoute`: each arm must be loaded before the next arm saves.
3. The other hooks of docs/1016 section 3 were not examined. No minutes are given here, they would be guesses.
4. docs/1016 is on docs/save-stack-1214, not on this branch: fold this file into it at the merge.
