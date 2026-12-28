# Handoff: saverun-frames-1228 (branch bugfix/saverun-frames-1228, base 9d072bd64)

Stopped at the context limit. Nothing pushed, no game run.

## Done
- 932a38b54: `SaveRun.Yield()`/`Hold()` return an int, `SaveRun.Back(int)` restores. `SaveSleep(ticks)` (CloudedSaveBarrier.cs) does yield, sleep, Back. No `using (SaveRun.` left.
- Next commit: `UfFillAsk` (UnseenFallback.cs) and `HgrCheck` (HouseboatGangwayRescue.cs) take the struct work out of UfLeave and HgrAfterGoHome.
- savebarrier, clearnpc, saveaudit passed on 932a38b54 (exit code 0).

## Result (2026-12-28, second agent)
- `ts3fixes` compiles against `game-copy/assemblies` (1.67) and `assemblies-ea169` (1.69); `refs-resolve-check` run with `--game` on both: 0 unresolved. (build-fixes.ts itself skips that check in a worktree without game-copy.) [verified]
- Passed singly: saveaudit, savebarrier, clearnpc, autlocalprobe, autoffload, autshadowlocal, houseboatgangwayrescue, householdtoo, replanlog, savestacka, tpgate, unseenfb, waitinglocals. [verified]
- waitinglocals: 29 methods no longer offend (same list on 1.67 and 1.69); removed from known-offenders.txt (104 to 75). 71 no-sleep proofs were not re-verified (no callgraph index).
- Audit of the safespot-asleep-1228 branch against these builds: no `SaveRun` local left, HgrAfterGoHome gone. [verified]
- bornensure fails on the base too: the regex "the refusal names the lots without scripts" does not allow the `GoneTold` line in CloudedSaveLoad.cs. File and test are identical to 9d072bd64 and the regex does not match the base file. Not this lane, left as is. [verified]

## Open
1. selftest-all was not run on the head; `C:\ts3wt\st-all.log` has no end marker, so whether that run finished is unknown.

## Third agent (2026-12-28)
- UfLeave: `UfLeaveAsk` (UnseenFallback.cs, replaces `UfFillAsk`) holds the `RouteProfile`; the sleeping frame has none. waitinglocals does not list UfLeave. [verified]
- bornensure: the regex now allows the `GoneTold` notice line. It still fails with `left = 1` and with `SgOutRefuse(null, ...)`. [verified]
- Passed singly: saveaudit, waitinglocals, unseenfb, bornensure, savebarrier, hookbodies; 1.67 and 1.69 compile, refs 0 unresolved. [verified]

## Saved frames
The UfLeave source in v0.3.5, v0.3.6 and v0.3.7 is the same, and equals the kept `UfLeave_v035` (comments and name aside) [verified by diff]. So an old frame lands there by IL checksum [inferred: ssremap `--dll --old` not run]. No `UfLeave_v037`: a second copy with the same checksum makes SsRemap refuse both. `git grep SaveRun v0.3.7` is empty. HgrAfterGoHome: not re-checked.

## Merge notes (other lane: trip-hold-port-1228, CloudedTravelHold*.cs)
CloudedTravelHold.cs only: ThHold and ThOnce use `int held = SaveRun.Hold(); try { ... } finally { SaveRun.Back(held); }`; every `using (SaveRun.Yield()) Simulator.Sleep(0);` there is `SaveSleep(0);`. A new sleep from that lane must use `SaveSleep`.
