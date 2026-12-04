# Dalexlol wave 2 + #837 + #816: static review (2026-12-03)

This is a static review at master 51723b1a7 on branch `review/dalexlol-wave2-1203`. Nothing was run in game.

How the review was done:

- **Managed features:** read the code against the project rules (household untouched, exact caches, no leaks, nothing in saves) and EA's decompiled bodies in `game-copy/decompiled` (local only).
- **Depth128:** checked its two call paths in the Steam 1.67 exe with capstone.
- **Evidence tags:**
  - [verified] means seen in code or in the disassembly.
  - [inferred] means reasoning only.

## Summary

| feature (PR) | switch(es) | default | verdict | blocker / major / minor | key evidence | proposed fix |
|---|---|---|---|---|---|---|
| followveh (#826) | `followveh`, `followvehhh` | ON / ON (Instantiator.cs:589-590) | keep; the household part is a true EA bug fix | 0 / 0 / 3 | FollowVeh.cs:57-76 drops only destroyed or inventory-less followers; vanilla NREs in `GetProperLeader` and ends the whole trip | null `sFvDead` after use (FollowVeh.cs:87); fix the stale "default off" comments (FollowVeh.cs:13, Fixes.cs:565) |
| roundupgone (#829) | `roundupgone` | ON (Instantiator.cs:808) | keep | 0 / 0 / 1 | RoundUpGone.cs:30-36 sends the officer away only when the prankster is gone, the same as EA's no-teen path | add to proven-fixes.txt; the repro tests only the pure decision |
| bridgeguard (#828) | `bridgeguard` | ON (Instantiator.cs:237) | keep (EA bug fix, no household gate needed) | 0 / 0 / 3 | without it EA throws `SacsErrorException` and resets the Sim; with it EA's own no-bridge path runs | BridgeGuard.cs:126: test `HandleEventsAsynchronously` before the reflection read; fix the comment at :120 |
| owresethidden (#806) | `owresethidden` (+ new `owresethiddenhhx`) | ON (Instantiator.cs:129) | keep with fix | 0 / **1** / 2 | OverwatchNotice.cs:118-135 and :165-178 move every Sim, household included | **fixed** 971adfe87: `owresethiddenhhx` (off) exempts `IsPlayerSim`; Rodney to decide whether it goes ON (Q1); clear `sHrOwRetrap` (HiddenRoom.cs:124) at world load |
| rhexitshare (#805) | `rhexitshare` ON, `rhexitsharehh` OFF (+ new `rhexitshareclear`) | Instantiator.cs:627-628 | keep with fix | 0 / **1** / 3 | `sRxsGrant` (RhExitShare.cs:42) is never cleared; stale ObjectId keys after a world switch make `Ready` false | **fixed** 971adfe87: `rhexitshareclear` (off) clears it at world load. Proposed ON; it is a pure leak fix |
| lanewaitspot (#793) | `lanewaitspot` ON, `lanewaitspothh` OFF | Instantiator.cs:457-458 | keep only once a forced repro lands, else OFF | 0 / **1** (process) / 2 | no forced repro on main (fix-repro-check.ts exemption names a missing agent step), yet ON and in proven-fixes | land the stair_trial step + repro, or `kLaneWaitSpot=false`; ShareLanes.cs:268: `if (r) LwsAfterWait(s)`; clear `sLwsStaying` at world load |
| dnpsubjzero (#832) | `dnpsubjzero` ON, `lwishlog` OFF | Instantiator.cs:496 | keep | 0 / 0 / 2 | EA's getter (ActiveNodeBase.cs:158-167) is the only writer of the cache; id 0 is a miss in vanilla too | LifetimeWishCost.cs:60-75: skip the shortcut when the cache is already set; name dnpsubjzero in the "not timed" log line (:51) |
| rhimportcache (#819) | `rhimportcache` ON, `rhimportcacheverify` OFF | Instantiator.cs:718 | keep | 0 / 0 / 2 | used only while EA's import flag is set; cleared outside it and at quit (RhImportCache.cs:37, :49) | rabbit holes added during an import are not detected (:81/:98): run a verify on an EP world with world-start rabbit holes (Q2); stale "off" text at Fixes.cs:323 and docs/692 §7 |
| castfill (#799) | `castfill` | ON (Instantiator.cs:32) | keep | 0 / 0 / 2 | same tiles, order and end steps as EA's `PopulateMaterialsBinGridTimeslicedTask`; the tooltip skip is exact | none needed; the 15 ms/frame fill is an accepted trade-off |
| privacyshoo (#798) | `privacyshoo`, `privacyshoohh`, `privacyshoolog` | OFF (Instantiator.cs:887) | keep OFF | 0 / 0 / 1 | sets the same exit reason as EA's `ShooExited`, only while waiting | PrivacyShoo.cs:102/113: the alarm is removed only in `finally`; have `PvTick` remove itself when the situation is gone; HouseholdToo question (Q3) |
| cartrip (#818) | `cartrip`, `cartriplog` | OFF (Instantiator.cs:604) | keep OFF | 0 / 0 / 2 | `IsPlayerSim` at start and on every pass, unseen at both ends (CarTrip.cs:96, :249-250) | no world-quit clear of `sCtDrives`/`sCtAudit` (CarTrip.cs:58-80); doc vs code on a lost kill (:272; Q4) |
| burnttilefloor (#837) | `burnttilefloor` | ON (Instantiator.cs:354) | keep ON only with an answer to Q5, else OFF | 0 / **1** (inferred) / 0 | BurntTileFloor.cs:84-89: one NoDestination failure hides the tile from every Sim's autonomy on the lot for 168 sim-hours, household included; a temporary blocker would hide a reachable tile | learn on the 2nd failure in separate plans (at least 1 sim-hour apart); count mopped tiles per arm. Not coded: the major is inferred |
| [Interp] Depth128 (#816, native) | `[Interp] Depth128` (+ new `StackGuardKB`) | ON (ts3native.ini) | keep; guard built, OFF | 0 / **1** / 0 | §Depth128 below | **built** 38d8cefb7: `[Interp] StackGuardKB` (default 0) + selftest |

**Totals:**

- 0 blockers.
- 5 majors:
  - verified: owresethidden household exemption, the rhexitshare leak, and Depth128 having no stack guard;
  - process: no forced repro for lanewaitspot;
  - inferred: burnttilefloor.
- 3 of the 5 are fixed behind default-off switches.

None of the 13 features writes mod data into saves [verified for the managed 12; Depth128 keeps EA's 64-frame pause table, docs/873 §1]. No two detours land on one EA method. Each is the only row in swap-stack-audit, or uses a shared hook that is applied whatever the switch says.

## followvehhh (household ON) [verified]

It is a true EA bug fix, and the outcome equals vanilla without the bug:

- A destroyed or inventory-less follower makes EA's `GetProperLeader` throw a NullReferenceException, and the group trip dies.
- The fix removes only such dead entries. Live followers are never dropped or moved.
- The trip then goes ahead with the live followers. With none left, EA's own `followers.Count == 0` path routes the leader alone.
- Scope uses `IsPlayerSim`, so unknown scope counts as household.

Keep it ON.

Minor [inferred]: the drop also runs when the leader has a car, where vanilla would not throw. The only effect is that a dead Sim no longer joins the trip.

## Depth128: C stack headroom (docs/873 §9)

| item | value | tag |
|---|---|---|
| ves_exec C frame per activation | 0x4C74 = 19,572 B vanilla; 0x99A4 = 39,332 B with Depth128 | verified |
| extra cost of 128 records in one activation | 0 (the records sit in the fixed frame) | verified |
| where a new activation starts | only at native->managed calls: `0xE5A489` (invoke_with_state) and `0xD8A956` (n2m); these are the only E8/E9 to `0xE53EB0` | verified |
| cost per nested activation | ~40-44 KB with Depth128 vs ~20-24 KB vanilla (frame + `0xE59FD0` frame + 1-4 KB native glue) | glue inferred |
| sim thread reserve | 1 MB (PE default; `[ThreadStack]` skips `SimulatorThread_Proc`); S3SS OversizedThreadStackFix touches only the file-watcher thread | S3SS part inferred |
| nested activations that fit | ~22 with Depth128 vs ~45 vanilla (1 MB minus ~64 KB base and guard pages) | inferred |
| observed | committed never past 512 KB in 15.7 h of Dalexlol's runs (at most ~12 nested activations); 512 KB is probably EA's initial commit | contributor measurement |

**Guard** `[Interp] StackGuardKB=N` (default 0; 16..512, suggested 128), in `interpdepth.cpp` `IdExecGuard`:

- Both ves_exec calls are retargeted after a byte check.
- A fresh activation (`state+0x140 == -1`) with `esp - TEB.DeallocationStack < frame + N` is refused. It gets EA's own depth error: a new `StackOverflowException` from EA's builder with EA's message, both read from the operands of EA's depth-error block `0xE59414`. The exception goes into the task state's exception out `+0x0C`.
- ves_exec is not entered. Both callers read `+0x0C` after the call (`0xE5A4E9`, `0xD8A95B`) and treat it as an escaped exception. There is no `longjmp`, so no native frame is skipped.
- Resumes pass through.
- Selftest `TestInterpStackGuard` passes in the Steam selftest. The Steam, EA and retail asi compile with /W4 /WX.
- EA 1.69 rows:
  - `0xE59414` -> `0xE59464` [verified via the uniform +0x50 in docs/873 §8].
  - `0xE5A489` -> `0xE5A4D9` and `0xD8A956` -> `0xD8AAB6` [inferred from the function rows]. A wrong row makes the install byte check log SKIP.
- Retail: SKIP.
- Not covered: the [MonoThread] M5 n2m worker, which has its own thread and a depth cap of 32.

## Compared with our designs

- **Routing / stand-wait (docs/686):** rhexitshare and lanewaitspot sit next to crowdport (`CpExitHook`), rhexitunseen (`CanSimSkipExitWait`) and shareLanes. They patch different methods, so there is no stacked detour. Overlap risk: lanewaitspot's waiter stands in the lane exit area while clipwait and simpass are OFF (Q6).
- **Unseen fallback / far-sim:** cartrip is a teleport-class shortcut and follows the unseen-at-both-ends rule. It uses `IsPlayerSim`, not `HouseholdExempt`, so HouseholdToo never lifts it, which is correct. Far-sim (FX-1) will own off-screen drives later; cartrip should then stand down to it, or become its live-world fallback (Q4).
- **Hidden rooms (docs/552):** owresethidden extends our hiddenroomnpc. Our "other mods' bugs" rule asks for an upstream NRaas issue plus a stand-down once NRaas fixes it (Q1).
- **CAS:** castfill keeps EA's content and order, the same exactness bar as casgrid (OFF).
- **Watchdog / Depth128:** our hook trim (19dcf406b) and Depth128 address the same 63-frame limit. The new guard covers the native overflow that Depth128 makes twice as likely per nested activation.

## Forced repro with a counter

| has one | missing or weak |
|---|---|
| followveh, owresethidden, rhexitshare, castfill, cartrip, burnttilefloor (natural plus a check) | lanewaitspot (none; major) |
| | roundupgone and bridgeguard (decision and liveness only, no off/on step) |
| | dnpsubjzero (A/B timing plus a shadow counter, exemption at fix-repro-check.ts:261) |
| | privacyshoo (offline selftest only) |
| | StackGuardKB (selftest only) |

## Questions for Dalexlol

1. **owresethidden:** should household Sims get our re-placement after an Overwatch reset? Our rule is that household Sims are untouched; another mod's bug gets an upstream PR plus a stand-down. Did you open the NRaas issue?
2. **rhimportcache:** do any worlds create rabbit holes during the character import at world start (Into the Future, Monte Vista style)? One verify run on such a world would settle it.
3. **privacyshoo:** is ending the shoo wait early a "realistic" site that HouseholdToo may lift, or a cut that must use `IsPlayerSim`?
4. **cartrip:** after a lost kill, should the car go back, or is staying at the leg end (unseen) intended? The doc says "kept where it stopped".
5. **burnttilefloor:** how many tiles were actually mopped per hour in each arm? Can a temporary blocker (Sim or object) cause the NoDestination result that teaches a tile for 7 sim-days? Would a two-failure rule fit?
6. **lanewaitspot:**
   - Where is the stair_trial agent step for the forced repro?
   - Did the s716 A/B include household Sims coming off a lane against an NPC waiting at its end?
7. **rhexitshare:** does a group exit ever run on another Sim's task? `RxsTaskSim` would then judge the scope by the wrong Sim.
8. **followveh:** does any caller iterate its own `followers` list after DoRouteWithFollowers? The dead Sim is still in that list.

## What needs a game run

- **StackGuardKB smoke** (Depth128=1, StackGuardKB=128): the install OK line on Steam and EA (proves the inferred EA rows), 0 refusals in natural play, and ini read-back.
- **StackGuardKB forced repro:** deep native->managed recursion until refused. Expected: switch off = native stack overflow crash; switch on = ScriptError StackOverflowException.
- **rhexitshareclear:** a world switch (or quit and reload) then a rabbit-hole exit crowd. Expected: `kRxsBackToGame` does not rise after the switch.
- **owresethiddenhhx:** the HiddenSafeSpotCheck repro on a household Sim with the switch on. Expected: Overwatch's own landing, and counters 5140/5124 unchanged for that Sim.
- **burnttilefloor and lanewaitspot:** decisions pending Q5 and Q6.

Selftest note: one unrelated timing flake in `unseenfbc-test.h:503` (`g_ufTestLateQ`) under machine load. The next run passed.
