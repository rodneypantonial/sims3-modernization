# homewake-port-1231 handoff

- Done: re-cloud placeholder retry merged (f2f1b3336a), unloaddesim pin updated for RtStay.
- Not done: port of the rerun24 home wake repro. 14eb3f7ca9 conflicts in CloudedBorn.cs, CloudedOwnedHold.cs, FarTake.cs, recloud-free.ts, householdexempt/sites.json; 7257fc9085 and d7ffd2f63d build on it. Commits: ad4408c809 c454543257 6db2aeee97 3ea8d12bd3 14eb3f7ca9 7257fc9085 d7ffd2f63d, then the far-claims-tied entry of repros.json at d7ffd2f63d.
- Open: homewake-recloud / homewake-arm exist only on dev/bugfix/homewake-force-test-1230, not in the rerun24 repro. Decide which repro gets the two re-cloud steps.
- Gap (not fixed): FarSimT4.cs:453 take not registered with sUhRelease.Taken.
