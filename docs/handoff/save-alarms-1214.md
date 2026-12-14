# Save alarms: handoff (2026-12-14, third agent)

State: the code for one general rule is written. **Not compiled, no C# self test, nothing run in the game.**

## What is there
- `mods/ts3fixes/src/SaveNamesCore.cs` (no game types): `Record` keeps the game's class, name and parameter types of every method `Patch` is asked to hook, before the first swap (first owner wins). `ForSave` gives the writer a `SavedMethod` (derives from `MethodInfo`), or the method itself on any error. `Resolve(class, name, types)` finds the hooked method by a hook class or by the game's class.
- `mods/ts3fixes/src/SaveNames.cs`: hooks on `Write` and `Precreate` of `DelegateFormatter` and `MulticastDelegateFormatter`. The reader runs the game's own read first and reads again only when a delegate is missing. `SnRetired` keeps six names whose hook was merged or moved after a release.
- `SdClassRefHook` is gone. `Patch` uses the recorded first owner (two hooks on one method).
- `tools/saved-hook-names.ts` and `docs/data/saved-hook-names.txt`: 1418 (hook class, method) names from the sources of tags v0.3.0 to v0.3.4, 0 lost now. Run `--add <tag>` at each release.
- Switch: `swapdelegates` (on), for writing and reading.
- Counts are fields of `SaveNames`, printed by `swapdelegates result`: the maintainer counter blocks are full, `registry.ts reserve` refused 4 slots. They count per session, not per save.

## Verified by reading the IL
- The serializer classes and both formatters are the same in Steam 1.67 and EA 1.69 (method bodies compared).
- The writer takes the wrapper: type code 24 is given to any class assignable to `MethodInfo` that is no enum, array or value type. It reads `DeclaringType`, `Name`, `GetParameters` and `IsGenericMethod`.
- Object entry 24: class reference, name reference, types reference, generic arguments. Entry 26 (a type): compressed class index plus 1.

## Open, in this order
1. Compile EA 1.69 and Steam 1.67: `sal/b-ea.sh` and `sal/b-steam.sh` in the scratchpad, through `capped.ps1` (they wait with `waitfor.ts`; the hook refuses sleep loops).
2. `tools/selftest/savenames/run.ts` (CSC class in `selftest-all.ts`): compile both SaveNames files with small fakes of the stream, `IPersistReader`/`IPersistWriter` and `Fixes`. Cases: write and read back, an old hook name, two hooks on one method, one hook with two owners, different parameter types, an error at the write gives the old result, an unresolved name is counted and logged, the stream position after the read. Mutants for each.
3. Enter `tools/saved-hook-names.ts` (check and `--self-check`) in `selftest-all.ts`; add mutants.
4. Counts per save (the task asks for that): reset or log the difference at each save.
5. `docs/index.md`, `PLAN.md`, README line, then the related suites.

## Can still be lost
- Alarms whose callback is a method of our own code and that are not `NeverPersisted` (EaFixes `later`, EaSpread `change`, EaVacation `f`): without the mod nothing can run them. Not traced further.
- Alarms already dropped by an earlier load and save.
