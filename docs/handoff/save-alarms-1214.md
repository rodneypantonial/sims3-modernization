# Save alarms: handoff (2026-12-14, third agent)

State: the code for one general rule is written. **Not compiled against the game, nothing run in the game.**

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

## Done by the fourth agent
- Suite `tools/selftest/savenames/run.ts`: 178 checks pass (fakes of the game's reader and writer; not the real ones).
- 33 mutant lines in the two source files, **not run yet**.
- `tools/saved-hook-names.ts` and the suite are entered in `selftest-all.ts` and `selftest-pure.txt`.
- One log line per save and per load (`SaveNamesLog`), only when something was counted.
- Alarms that call our code: EaFixes `later` and EaVacation `f` were saved, now `NeverPersisted`; `SocialWorkerWorldLoad` and `VacationWorldLoad` set them again. EaSpread `change` calls the game's own Lot.ChangeSeason: no change needed.

## Open, in this order
1. Results of the line `sal/line.sh b-ea.sh b-steam.sh`: `sal/b-ea.log`, `sal/b-steam.log` in the scratchpad. The code has not compiled against the game's assemblies before that.
2. Mutants: `bash sal/line.sh mut.sh`, result in `sal/mut.log`.
3. `selftest-all.ts --only` for the suites of swapped delegates, Patch and saving, then all.
4. `SocialWorkerWorldLoad` has no self test and no game run: it takes an empty interaction queue at world load as the sign of a stuck visit [inferred].
5. `docs/index.md`, `PLAN.md`, README line.

## Can still be lost
- Saved in the minute before a deferred social worker visit, or while a vacation check waits, and then played without the mod: that visit or trip stays stuck. With the switch `vacstoreguard` off, the teen check is not set again at load.
- Alarms already dropped by an earlier load and save.
