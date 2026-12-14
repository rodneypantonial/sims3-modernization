# Handoff: save-stack-map-1214 (docs/1016 §9, step 1 of 2)

State: the pure core (`mods/ts3fixes/src/SaveStackMapCore.cs`) is written and **tested offline**; `SaveStackDump.cs` (log only) compiles in the full package build and is **not called yet**. No hook, no switch `savestackmap`, no registered package. Nothing in the game changes yet. The next agent does points 2 to 7 below; step 2 (harness arms, game test) starts after that.

## Done: test and dump (part 1b)

- `node tools/selftest/savestackmap/run.ts [seeds]`: shapes, all 15 reasons, 20,000 random stacks (default) against a model of the load check. 61 of 61 mutants killed. Result rule: unchanged, or the model takes the stack; without a fault the mapped stack equals the unmodded one field by field. The model uses the same position formula as the core, so it does **not** prove the formula.
- The writer calls `SaveStackMap.Decide(frames, out why)`, not `Plan`: it counts the reason and turns an exception into `Error` (point 3, last line). `null` = write EA's context.
- **Dump**: `Fixes.SaveStackDump(id, ref context)`, switch `savestackdump` (unknown names are off by default). Call it in the `GetTaskContext` hook after EA's body, only with `methodsOnly` false and only while `Write` runs, before any frame is changed. It also works with `savestackmap` off. At most 300 stacks per session, one line per frame of at most 470 characters (`DiagLine`), types only.
- Reading it: `fits` = the save has the position the formula gives, `OFF, wanted ...` = the formula is wrong for this frame, `unknown` = struct layout or method not known. The last `savestackdump: stack` line has the session totals. The formula holds when `off=0` with `fits` above 0 for frames other than #0, which always fit. Run this game job BEFORE `savestackmap` is turned on anywhere.
- `HasOurs` must include the frame's `this` object; the core looks at `This` only to compare hook and body.

## What was checked for this (Steam 1.67 disassembly; docs/1016 §9.1 found the save functions equal in EA 1.69, the interpreter parts below were read in 1.67 only)

- Frame 0 is the outermost, the last frame the innermost [verified, `0xD83F40` loop].
- `mSPOffset` is a depth in cells of 8 bytes. `GetTaskContext` itself compares it with the depth from the code for every frame and fails otherwise (`0xD8416E`) [verified].
- Return and argument offsets are bytes in the memory of the frame above, taken from the running frame (`0xE53675`); 0 and 0 for the outermost frame [verified].
- A call takes the return slot first, then pops the arguments, then `this` (`0xE54801` to `0xE54838`) [verified]. So `ret - args = 8 * parameters` (without `this`), and `args - (this ? 8 : 0) = argument area of the caller + 8 * depth of the caller` [inferred from the two above, never compared with a real save]. A wrong formula only leads to "wrong position" counts, the stack is then written as today.
- Argument area: the parameters (without `this`) laid out by size and alignment, rounded up to 8 (`0xE64A12` to `0xE64A7D`) [verified]. Struct sizes in `SizeOf` assume plain sequential layout [inferred].
- `SetTaskContext` writes the caller's value stack address through the return offset for every frame but the first (`0xD84524`), void calls included, so a wrong offset damages memory [verified].

## Build it like this

1. Done (see above).
2. `Patch` (Fixes.cs, after `StubDirect`): record per target its stubs, level and hook classes. Compare the stub's types with `SaveNames.Target.Types` BEFORE the swap.
3. Hooks, put in right after `ApplySaveNames()` (before anything compiles the serializer), all or none (`SaveStackMap.Refused`):
   - `TaskStateCollection.Write`: holds a dictionary task id -> plan for the length of the call (try/finally), and passes a forwarding `IPersistWriter` whose `WriteReference` turns the stub of a MAPPED task into `SaveNames`' `SavedMethod`. Switch off = straight to EA's body.
   - `TaskControl.GetTaskContext` (`methodsOnly` false only), `GetFieldValue`, `ResolveFieldReference`: act only while that dictionary exists and holds this id; frame numbers written -> real, and the resolved reference real -> written. Keyed by id, so a stack trace made during the save stays consistent.
   - On any exception in the plan: count `Error`, return EA's context unchanged.
4. Facts for `Frame`: `HasOurs` = any field or stack value whose type, generic argument, or delegate target/method is ours (a delegate to a hooked EA method is EA's: `SaveNames.ForSave(m) != m`). `TypesFit` = `IsInstanceOfType` per non-null argument. `Twin` = the stub's checksum is not unique in `sStubBySum` (make the table build of `SsRemap` a shared helper). The yield callback and the yielded method must not be ours either (reason `OurObject`). Deep contents of lists are not searched.
5. Load needs no new code: the name leads to the hooked method, its checksum differs, EA clears the handle, `SsRemap` finds the stub by checksum; twins are never mapped [verified in the IL of `Read`, not run].
6. Switch `savestackmap`, default off, listed in `SwDefault` and the `CheckLiveMap.cs` case; log `SaveStackMap.Line()` after each save.
7. Check that no hook sits on one of the 8 methods with `TaskSaveSafe(false)`.

## What is skipped once after a load with the mod (read in the code)

Use a list of allowed hook classes; every other hook gives "hook not reviewed".

| Hook | After EA's body | Map |
|---|---|---|
| `VnInst`, `FvRouteHook`, `RwRadialHook` | nothing | yes |
| `SfHook` | a log line, only with `synctime` | yes |
| `LoopIdleHook` | error fallback and `QwIdleAfter` | yes |
| `SrSetupHook` | our second placement after a failed one | yes |
| `ReceiveHook` | `ActSync` end mark, `RfReceiveDone` (failed social) | yes, if the open point below holds |
| `SyncWaitHook` | `ActSync` end mark, log | yes, if the open point below holds; never with our callback |
| `BuRouteHook` | `RouteEnded` fallback; in one branch it puts `Route.DoRouteFail` back | yes, but `Held` when the `Route` argument has `DoRouteFail` false |

Open: `ActSync(me, true)` is a mark in our own memory. Check that the table behind it is cleared at world load; if not, leave both hooks out. Helper methods between hook and stub (`WaitFixes`, `RecvFixes`) are left out with the hook.

## Step 2 (game)

The removal queues of `test/save-removal-1214` per edition with the switch on: save with the mod, load without it (no reset Sims among the mapped ones), load with it, and one load of a v0.3.4 save. Pass: `mapped` above 0, `wrong position`, `position not checkable` and `error` read and explained, no new script errors, household Sims go on with their interaction. Runs wait until all v0.3.5 jobs and the save fix are done; one heavy job at a time.
