# 1016. Our hook frames on saved Sim stacks: removing and updating the mod

2026-12-14. Static only: no game run, no build. Builds on docs/242 (saved stacks), docs/293 (frame layout) and docs/576 (saved delegates). Ledger: docs/51 §952.

Marks: **[verified]** = read in the game's managed code or our source, or measured in the named run; **[inferred]** = our reading.

## 1. Answer

- A save does hold names of our hook classes, for Sims that sleep inside a hooked method. It holds no object of ours from that [verified for the frame record; locals with our own types were not searched for].
- Removing the mod: the save loads, but each Sim saved inside such a method is reset once. Its stack is thrown away, household Sims included: the load code has no exemption [verified].
- Measured once, on the 2026-11-06 package: 35 refused tasks on BP and 12 on IP, one household Sim on each (docs/242 §7) [verified].
- v0.3.4 and the v0.3.5 branch are expected to be much worse. `VnInst.RunHook` (CloudedVenues.cs) wraps `InteractionInstance.RunInteractionWithoutCleanup`, which the interaction queue calls for each interaction it runs. The hook is installed even with `kCloudedVenues` off [verified]. So nearly every Sim who is doing something when the player saves would be reset after removal [inferred, not measured].
- Delegates are a separate risk: §5.

## 2. What the game writes and reads

`TaskStateCollection`, `SavedTaskContext`, `TaskControl`, `TaskFrame`, `PersistWriter`, `PersistReader`, `ScriptObjectGroup` and the delegate formatters have the same lines in the Steam 1.67 and EA 1.69 ScriptCore (compared class by class, member order ignored) [verified]. Everything in this section holds for both.

- Per frame: an index into a method table, five offsets (instruction, stack, value stack, return value, arguments), `this`, arguments and locals as typed fields, the evaluation stack.
- Per method in the table: declaring type, name, parameter types, and a checksum of the IL.
- `SwapMethod` keeps the target's name but copies our class word, so a hooked method leaves two bad records:

| Frame | Written as | Checksum |
|---|---|---|
| hook body | our class + the game's method name | our IL |
| stub (the game's IL) | our class + our stub name | the game's original IL |

- At load, one frame without a method discards the whole task. The proxy's `PreSimulate` then resets the object. `InteractionQueue` clears its list in its own reset, so the running interaction and the queued ones are lost [inferred: the path from the object reset to the queue reset was not followed].

| Load with | Result |
|---|---|
| the same version | hook frames resolve, or `savedstacks` remaps them; run to run 4-16 tasks refused on BP, no household Sim on the final package (docs/242 §7) [verified 2026-11-06, not repeated since] |
| a newer version, hook body unchanged | as the same version [inferred] |
| a newer version, hook body changed or hook gone | those Sims are reset once (28 on BP, 4 on IP, one household Sim on BP) [verified 2026-11-06] |
| without the mod | every Sim with a frame of ours is reset once; the save loads, no new script errors [verified 2026-11-06; save portability arm D 2026-11-19 loads and plays 10 min, resets not counted] |

## 3. Which hooks

`docs/data/swap-stack-audit.csv`: 918 of 1,518 swaps in v0.3.4 and 950 of 1,570 on `release/v035` are marked "can yield". That is an upper bound: the reach is wide on purpose, and some of these swaps are installed only with a switch. The ones that matter:

| Hook | Target | First release that has it (of those checked) | A Sim asleep inside |
|---|---|---|---|
| `VnInst` | `InteractionInstance.RunInteractionWithoutCleanup` | v0.3.4 | always, while an interaction runs |
| `LoopIdleHook` (earlier `LoopIdleBridgeHook` and others) | `Sim.LoopIdle` | v0.3.0 | often |
| `BuRouteHook` | `SimRoutingComponent.DoRoute` | v0.3.2 (an earlier logging hook sat there up to v0.2.9) | often |
| `FvRouteHook` | `SimRoutingComponent.DoRouteWithFollowers` | v0.3.4 | often |
| `SfHook` | `InteractionInstance.WaitForSyncComplete` | v0.3.0 | often, socials |
| `SyncWaitHook`, `ReceiveHook` | the social sync wait and receive | v0.3.0 | often, socials |
| `SrSetupHook`, `SwStepHook` | `SocialInteraction.SetupTwoPersonSocial` | v0.3.0 / v0.3.2 | rare to often |
| `RwRadialHook` | `Sim.RouteToObjectRadialRange` | v0.3.3 | often |
| the remaining rows | single interactions, tests, cleanups | various | rare |

The likelihood column is [inferred] from the targets. `WpSimHook` (`DoInteraction`, `WaitForExitReason`) and `LsWaitHook` are not in the list: their switches are off by default and then nothing is installed [verified in source]. docs/242 removed the logging hook on `DoRoute` for this very reason; `BuRouteHook` put a hook back there.

NRaas and other script mods: not compared. Their source is not on the machine this was written on. docs/24 only records that no mod was found that keeps a saved frame across a method swap.

## 4. What we promise players

README "Save safety", docs/FAQ.md and docs/PLAYERS.md say three things:

- "Nothing of ours is stored in your saves": not strictly true. Names of our hook classes are stored, in stack frames and in saved delegates [verified]. No data of ours is stored through them.
- "Your saves keep loading": still true by every test so far, but the last test was v0.3.0, before `VnInst`.
- "Remove it any time ... and play on": leaves out that Sims busy at the save start over once.

Suggested text: "Your save keeps loading. Sims who were in the middle of something when you saved may stop and start over once, after you remove the mod and sometimes after an update."

## 5. Saved delegates (docs/576): check this too

A saved alarm whose callback is a hooked method also names our class. `swapdelegates` repairs that at load, but only while the mod is installed. Without it the type is not found, the delegate loads as null and the alarm is dropped for good, not just once [inferred from docs/576 §1, whose steps are verified]. docs/576 calls `Pregnancy.HaveTheBaby` safe through inheritance, and that needs our class to exist. Whether the game sets that alarm again after a load without the mod was not checked. It should be checked before anyone repeats "remove it any time".

### Answer (2026-12-14): proven loss, static plus real saves, not yet run in the game

- **What is stored** [verified, IL, EA 1.69 and Steam 1.67]: `DelegateFormatter.Write` stores target and method; `PersistWriter` stores the method as `DeclaringType`, name and parameter types. `SwapMethod` copies the hook's class word, so the class stored is ours and the name is EA's. The save classes and `Pregnancy` are the same in both versions.
- **Load without our class** [verified, IL]: no type, no method, `Precreate` returns null without an exception, and `AlarmManager.Read` skips a timer with a null callback. Removing the mod, or an update that renames or drops the hook class, ends the same way.
- **Real saves** [verified]: `SaveReload-BP-earc-v035` and `Repro-MbxS-1` hold our class names in the class table, among them `B13PtHook`, `GoToWorkStaleHook`, `SpbSpoilHook` and `W86TimerHook` (the second also `AsHoneyHook`). `Baseline-BP` (vanilla) holds none. The names alone do not say whether a delegate or a frame put them there.

| Hooked alarm | First release | Lost without the mod | Set again by EA |
|---|---|---|---|
| `Plant.EvaluatePlantGrowth` | v0.3.0 | the daily growth check of every plant in the save, household gardens included | no: set only in `Plant.OnCreation`; a load runs `OnLoad` instead [verified] |
| `Pregnancy.HaveTheBaby` | v0.3.0 | the birth, only if saved in the 1-minute retry window | not at load; `Continue` sets it when the Sim is created again |
| `PreparedFood.ForceSpoil` | v0.3.0 | that food does not spoil | not at load |
| `ActiveTimerNode.TimerCallback` | v0.3.0 | the timer of that wish | not at load |
| `Occupation.RegularWorkDayGoToWorkHandle` (through `Career`) | v0.3.0 | one trip to work or school, if saved between the 2-hour notice and the trip | yes, next work day |
| `BeekeepingBox.ProduceHoney` | v0.3.4 | honey of that box | at harvest, char change or reset |
| `Career.SkippingWorkCallback`, medical and police beeper alarms | v0.3.4 | one skipped-work check or beeper event | next work day [inferred] |
| NPC trick-or-treaters, NPC holiday party, `Gig.PrepareVenueForShow`, visitor, picnic, snoop and sandwich-board alarms | v0.3.0 to v0.3.4 | that one event | not checked one by one |

No aging or bill alarm came up in the cross-match of our `Patch` calls with `docs/data/alarm-callback-census.csv`. The match reads literal method names only, so a hook installed from a list could be missed.

**Pregnancy.** The hourly alarm (`HourlyCallback`) and the contraction alarm are not hooked, so they survive. The last hour calls `HaveTheBaby` directly. A `HaveTheBaby` alarm exists only for one sim minute: after a birth interaction ended without a baby (`HaveBabyHospital`, `HaveBabyHome`, `HaveLitter` `Cleanup`), or when `Continue` runs at full term. `HaveTheBaby` has removed the other two alarms by then, so a save in that minute, loaded without the mod, leaves the Sim pregnant until she is created again. `PetPregnancy.HaveTheBaby` is its own method and is not hooked.

**Fix** (branch `test/save-alarms-1214`, written, not built, not run): `PersistedClassDB.GetPersistedClassRef` gets EA's class for every hook class that `swapdelegates` already maps, so the save names EA's method. Saved frames use the same record plus an IL checksum, so a frame in a hook body is still refused without the mod, as today. Hook classes that `swapdelegates` leaves alone stay unfixed; that list still has to be read from a run. Saves made before the fix need one load and save with the fixed build before the mod is removed.

## 6. Options

| # | Option | Price |
|---|---|---|
| 1 | Move `VnInst` off the yielding method: page in from a method that returns before the interaction runs. Candidate: `InteractionInstance.CallCallbackOnStart`, called just before in the queue (its body, inline shape and nested callers must be checked). Or install the hook only while `kCloudedVenues` is on | about 1 h with build and self tests, one ~15 min run. Back to the v0.3.3 level, not clean |
| 2 | The same for the hooks in §3, one by one | hours; some need their after-work and cannot move |
| 3 | Native call patch without a managed frame | per hook and per game version; high risk |
| 4 | Unwind our frames before the write | changes running tasks while the player plays on; not advised |
| 5 | Write the game's own names. Stub frame: write the game class and method name; its checksum is already the original. Hook frame that only calls the stub: leave it out and let the stub frame take its return and argument offsets. Delegates: write the game class | about half a day to a day plus the save matrix. One place, covers every pass-through hook and §5. Hooks that run a changed copy of the game's code cannot be mapped and keep today's reset |

Recommended: 1 now, 5 as the real fix. With 5 the save holds what the game would have written, updates stop resetting Sims, and our own load already handles such frames (`savedstacks` points a game method with the original checksum at the stub).

Open for 5: whether the argument and return offsets are relative to the frame or absolute, and where the arguments live (`TaskControl_GetTaskContext` `0xD83DD0`, `TaskControl_SetTaskContext` `0xD84360` on 1.67; no 1.69 rows yet). If leaving a frame out is not safe, 5 fails for hook frames and only helps delegates.

It would touch `SavedStacks.cs`, `SwapDelegates.cs` and the swap record in `Fixes.cs`, plus a new hook on the save's task writer. The running game must not change: only the written record.

## 7. Proof

1. One save at a busy moment with v0.3.4 (BP and IP), one without the mod at the same point.
2. Load each without the mod. Count refused tasks, and reset Sims split into household and others. The job type exists: `ss-*-c-removed` against `ss-*-c-vanilla` in `saved-stacks-matrix2.json`.
3. Pass for option 1: no more refused than v0.3.3. Pass for option 5: the same count as without the mod, 0 household Sims, and no class name of ours in the method table.
4. A pregnancy and one fading object saved with the mod and loaded without it (§5).

About 4 to 6 short loads, roughly 30 min of game time per world.

## 8. v0.3.5

Not new in v0.3.5: the kind of reset is in every release that hooks a yielding method, and the big step (`VnInst`) is in v0.3.4. `CloudedVenues.cs` and `SavedStacks.cs` are the same in v0.3.4 and `release/v035` [verified], so updating between the two adds no reset from `VnInst`. v0.3.5 does not have to wait for option 5. Recommended before release: option 1, the text in §4, and the pregnancy check in §5. If that check shows a lost birth, it should block.

## 12. savestackmap: who it applies to, and what is skipped (2026-12-14, not run in the game)

**No household exemption, on purpose.** The exemption protects controlled Sims from results that differ from vanilla. Here vanilla is the target for everyone: the map gives the save the stack the unmodded game writes for the same Sim. Leaving household Sims out would keep the fault (the Sim starts over at a load without the mod) for exactly the Sims the player cares about most. The running stacks are not touched, so nothing changes in the session that saves.

**What a load with the mod skips, once per mapped stack.** The Sim wakes up in the game's body and returns to the game's caller. The rest of the hook, after the game's body, does not run that one time. Per allowed class [read in the code]:

| Hook | Skipped once | Meaning |
|---|---|---|
| `VnInst`, `FvRouteHook`, `RwRadialHook` | nothing | none |
| `SfHook` | a log line, only with `synctime` | none |
| `LoopIdleHook` | error fallback, `QwIdleAfter` | one idle round without our queue wake; the next round has it |
| `SrSetupHook` | our second placement after a failed one | that social fails as in vanilla |
| `ReceiveHook` | `ActSync` end mark, `RfReceiveDone` | a failed receive ends as in vanilla |
| `SyncWaitHook` | `ActSync` end mark, a log entry | none; a wait with a callback of ours is not mapped ("object of ours") |
| `BuRouteHook` | the `RouteEnded` fallback | a blocked route ends as in vanilla; not mapped while `Route.DoRouteFail` is false, because the hook must put it back |

`ActSync`: the open marks live in our own memory and `ActDelayWorldLoad` clears them at a world load (`ActDelay.cs`, `UserDiag.cs`); an end mark without a start does nothing (`ActDelayCore.SyncEnd`) [read in the code]. So both hooks are on the list. Every other hook class: "hook not reviewed", the stack is written as before.
