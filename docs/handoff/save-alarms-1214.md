# Save alarms: handoff (2026-12-14)

Finding: docs/1016 §5 on branch `docs/save-stack-1214`. A saved alarm on a hooked method is lost when the save is loaded without the mod.

Done: the fix in `SwapDelegates.cs` and `CachedReflection.cs` (`SdClassRefHook`). **Not built, not run, no self test, no counter.**

Open, in this order:
1. Build for EA 1.69 and Steam 1.67; check the applied log for `PersistedClassDB.GetPersistedClassRef: ok` and the cached-reflection probe for `ok`.
2. Run `SwapDelegatesCheck result` and read "left alone". Any class there that holds an alarm from the table needs its own fix. Reserve a counter with `tools/registry.ts`.
3. Offline check: no `B13PtHook`, `SpbSpoilHook` or `BrPregnancyHook` in the class table of a save made with the fix.
4. Repro entry plus queue (EA and a Steam twin), on a copy of a save. Job 1 with the mod: `pregnancy_advance` to birth on a household Sim, cancel the birth interaction, save in the 1-minute window, note the plant alarms. Job 2 with `ourMods: false` (asi "none"): load, advance time, the baby is born and `mDailyEvaluatePlantGrowthAlarm` is live. Arms: release build (must fail), fixed build (must pass), vanilla save (control).
5. Windows = waits plus loads plus 2 minutes, regex cases, gateBranch, no gateWaived, fix-repro-check.
