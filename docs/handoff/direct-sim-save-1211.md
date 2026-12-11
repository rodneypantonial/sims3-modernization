# Handoff: direct-sim-save-1211 (docs/1004 stages 1-2)

Merged: bugfix/desimsave-1211 @a445f804e, feature/desimsave-repro-1211 @0e7adf9dc. Written, NOT compiled (the worktree has no game-copy/assemblies), not tested.
- `DirectSaveCore.cs` (pure rules), `DirectSave.cs` (game side), hooks in DesimSave / CloudedSaveBarrier / UnloadDesim; switch kDirectSimSave off.
- Travel saves and other worlds always use the fallback. The load pass runs only with clouding on; otherwise EA's alarm fires.

Rodney: stage 0's stop rule is dropped (Boundless Atlas needs this against Error 12).

Next:
1. Compile; check that build-fixes.ts still copies every file.
2. Selftest tools/selftest/directsave plus recorded mutants: alarm left, household Sim, duplicate, missed NPC. The unloaddesim and savebarrier source-shape tests may need an update.
3. Register ts3fixes.package.direct-sim-save-1211, `builds.ts check`.
4. Queue: take the repros from desimsave-repro-1211 (its cost job and desim_save op are uncommitted there: merge again once committed). 20+ held NPCs, two arms (switch off and on). Load (a) clouding off, (b) no ts3fixes: ts3agent `npc_records` is a separate package that makes no Sims; check that queue.ts accepts a job without fixesPackage. Zero held = FAIL. Log regexes: `directsave: held N direct D fallback F refused 0 ms M`, `alarms removed N left 0`.
5. Memory: poll the probe's /memory (largestFreeMB, freeMB) every 200 ms before, during and after the save, as save-reload.ts `sampler` does.
6. backlog/28-direct-sim-save.sh.hold (Write tool), after the desimsave fix queue passes.
7. `directsave: why items=` counts the NPCs with stashed items. Not done: the list of what EA grants again (Sim.AddInitialObjects, Sim.cs:52912: GrantSpecialObjects, GrantServiceSpecificRewards, GrantTraitSkillBooks, Diploma, SeedNPCInventory). Accepted risk: without our mod, an NPC who joins the household before the alarm fires is sent home once.
Stage 3: the check at 0xAB1363 (docs/1004 §4), byte owner against [SaveWrite] and Apex. Stage 4: that item list, the car, NRaas, CC, EA 1.69.
