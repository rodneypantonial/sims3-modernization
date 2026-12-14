# Handoff: duet-timers-1214 (eight review findings on the saved timer fixes)

Base f7ea208e5. State: the source fixes are written; nothing is compiled or tested yet, and no case or mutant exists yet.

| # | Judged | Proof | Fix in this branch |
|---|---|---|---|
| 1 | true | both WriteHooks wrote all bytes themselves; `ShortcutOn` ran unguarded | `WriteOrig` when no method is ours; `SnForSave` never throws; a mixed list is written by our loop |
| 2 | true | `SocialWorkerWorldLoad` took any child with `mAlarmHandle` and RepeatLength 1 | child must be `WaitToRoute`. The callback is not checked: the game's `Timer.CallBack` field is called `Call` in the fake |
| 3 | true | `SnNamesFind` asked only `SaveNames.Resolve` | `SnGameFinds`: class by `Persist.GetTypeByUnqualifiedName`, method by `GetMethod(name, 0x1007c, types)` or, for a cut name, `GetMethods(62)`. A hook with other parameter types than EA's hides EA's types from reflection, so there only class and name are proven |
| 4 | true | early return with `vacstoreguard` off | the teen check is armed again when only `vacteendelete` is on. Check: `Teens` may still hold a deleted teen at load, then the `Count == 0` condition is too narrow |
| 5 | partly | `SwDefer` was a static method, not a hook class; its alarm held a compiler-made closure, a name that cannot be declared in C# and changes per build | state repair at load: `SwNeverRan` (RouteToLot, worker on the lot, empty interaction queue, child abuse also `OnlyAllowedSocial` null). It checks again after one minute |
| 6 | false | v0.3.4 asked for `Situation.OnReset(Sim)`, whose swap was refused, so no save names it; also `Resolve` refuses it because the parameter count differs (1 and 0) | none; add a case |
| 7 | confirmed | `PersistReader`, `PersistWriter` and both delegate formatters have the same IL in Steam 1.67 and EA 1.69: object tables of 256, offset -1 only after a forced load, codes 24 and 26, one-based class index, all precreates run before the first create | class index 0 (no class) is now handled; before, it ended the whole reread |
| 8 | true | `SaveNamesLog` ran unguarded before `ScAfterSave`, in both save hooks | guard inside `SaveNamesLog` |

## Other names gone since v0.3.4

Text comparison of class and method names, 13583 in v0.3.4: `W86TimerHook.RemoveHook/RemoveOrig` (listed with `SnRetired`), `SlResetHook.ResetHook/ResetOrig(Sim)` (never installed), and changed parameters of the helpers `NseSim`, `PdPlace`, `RaSlotStep`, `SrStand`, `W86TimerRemoveAtLeave`, `W86TimerLeave`. `tools/saved-hook-names.ts`: 1418 names, 0 lost. Open: whether `W86TimerHook.RemoveHook`, `PdPlace` or `RaSlotStep` can be on a sleeping Sim's stack.

## Open

1. `tools/selftest/savenames/run.ts`: give the two `WriteOrig` stubs the fake game's Write (like `PrecreateOrig`); the fake needs `Persist.GetTypeByUnqualifiedName`. Socialworker fake: `InteractionQueue.Count`, `SocialComponent.OnlyAllowedSocial`.
2. One case and one mutant per fix, also for a mixed list, a throwing switch, a throwing log, class index 0, a later state with a one-minute timer, and finding 6. Update mutants whose marker lines changed.
3. Finding 5: read in the IL whether the pet adoption visit can stand in RouteToLot on the lot with an empty queue after its Init ran (`OnRoute`), and whether the queue is restored when `SocialWorkerWorldLoad` runs.
4. Compile both editions; run savenames, socialworker, vacation, savedlanding at low priority, after the selftest of test/save-removal-1214.
