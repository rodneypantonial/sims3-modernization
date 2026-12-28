# Handoff: saverun-frames-1228 (branch bugfix/saverun-frames-1228, base 9d072bd64)

Stopped at the context limit. Nothing pushed, no game run.

## Done
- 932a38b54: `SaveRun.Yield()`/`Hold()` return an int, `SaveRun.Back(int)` restores. `SaveSleep(ticks)` (CloudedSaveBarrier.cs) does yield, sleep, Back. No `using (SaveRun.` left.
- Next commit: `UfFillAsk` (UnseenFallback.cs) and `HgrCheck` (HouseboatGangwayRescue.cs) take the struct work out of UfLeave and HgrAfterGoHome.
- savebarrier, clearnpc, saveaudit passed on 932a38b54 (exit code 0).

## Open
1. Read `C:\ts3wt\st-all.log` (all selftests that read an edited file, about 100; lines are "FAIL <run.ts>"). It was running when this was written, and the second commit's two files changed during the run: rerun any failure.
2. Compile the fixes package for 1.67 and EA 1.69 and check unresolved references on both (absolute TS3_REF_DIR, TS3_BUILD_DIR). Neither commit is compiled.
3. Run the audit from the other branch against the build: `C:\ts3wt\safespot-asleep-1228\tools\selftest\waitinglocals\run.ts` (do not merge). Expected to drop from known-offenders.txt: line 125 (UfLeave), 139 (HgrAfterGoHome) and the SaveRun sleepers of the task. UfLeave_v035 (line 126) stays. Take the list from the tool, not from this note.
4. savebarrier asserts the new SaveRun shape, so it fails without commit 1. Commit 2 has no offline test except the audit.

## Saved frames (inferred)
`git grep SaveRun v0.3.7` is empty, so SaveRun needs no old-body copy. UfLeave and HgrAfterGoHome exist in v0.3.7, but their bodies already differ from it (a TgRefuse line was added), so commit 2 adds no new loss for released saves. Whether the v0.3.7 bodies need a kept copy (UfLeave_v035 may already match) is a separate question: check with the hookbodies tool.

## Merge notes (other lane: trip-hold-port-1228, CloudedTravelHold*.cs)
CloudedTravelHold.cs only: ThHold and ThOnce use `int held = SaveRun.Hold(); try { ... } finally { SaveRun.Back(held); }`; every `using (SaveRun.Yield()) Simulator.Sleep(0);` there is `SaveSleep(0);`. A new sleep from that lane must use `SaveSleep`.
