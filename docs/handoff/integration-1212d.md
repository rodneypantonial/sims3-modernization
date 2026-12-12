# Handoff: merge/integration-1212d (2026-12-12, agent stopped at the context cap)
Base: 1212c @a3c216d4c + feature/clouded-recloud-trigger-1211 (15 conflict files resolved). ts3fixes compiles (0 errors, scratch build only).
Not done: native and agent compile, version 0.36.349-int1212d (free in builds.json; version line still says 348), registration, gate, selftests beyond the two below.

State
- `sRcSaving || sCbSaving` became `sSaveBarrier` in CloudedRecloudTrigger.cs and its selftest pin. Rerun `tools/selftest/recloudtrigger/run.ts --mutate`: last run failed only "save gate" (pin since changed, NOT rerun).
- New rule: RtPreRefusal refuses a lot with any Sim on it or heading to it (no de-sim by the trigger). No mutant yet; sites.json still pins the old `ud` line; docs/416 section 1 still describes the de-sim. An NPC that starts toward the lot during the ~0.7 s job walk can still be cancelled by the job: close it in RcOutIter for RtOurs jobs. An occupied lot waits 10 min; 30 s would fit better.
- selftest recloud: stepped guard count is 10 now; mutation output looked normal, result line not read.

Next
1. Close the points above, then selftests recloudtrigger, recloud, frozenpageout, householdexempt, repro order, queue.ts --self-check (green once after the merge).
2. Compile native and agent, stage and register with `--lineage integration --no-repin`.
3. Test queue, NOT written. Start from queues recloud-trigger-c1/c2/c3-1211 and repros recloud-auto-*-sv (pins are old). Needed: several lots visited and left, out again, visited again, identity check, save and reload, control with the switch off, rewind false, wait guards. Measure lots live, private bytes and free address space before the visit, after it and after the lot is out, plus page-in/out cycles per lot (add `n=` to the trigger's "out" line).
4. Not looked at: bugfix/stone-recloud-shared-1212 @ea45ada9f, feature/generic-catchup-1212, other finished branches since 1 December.

NPC homes (not built): the trigger skips them with `npcHome = lot.Household != null`. The second pass already sends NPC homes to the same `recloud:<id>` job (Cb2HomeGate, ClearArea de-sim), so the page-out path exists. Missing: Cb2HomeGate in scan and pre-check, and a decision on residents at home (de-sim, or only when empty). Read docs/385 section 9 (far-Sim takeover S6, merged, not run) first.
Running processes: none.
