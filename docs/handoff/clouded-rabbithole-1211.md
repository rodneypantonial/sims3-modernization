# Handoff: clouded rabbit-hole PARTIAL re-cloud (2026-12-11, WIP 2, context cap)

Branch `feature/clouded-rabbithole-1211`. Reserved: docs/1003, docs/51 §831. Rodney 2026-12-11: PARTIAL re-cloud (keep the rabbit
hole + door jigs live, page out the rest; NPCs inside stay inside; household / selected / unknown-scope Sim inside keeps the lot).

## Decision taken [verified]
NPCs inside stay inside the kept rabbit hole: no cancel, no far step. `WorkInRabbitHole.cs:277-281` (decompile): `DoLoop` false on a
cancel, `FinishWorking()` still runs (pays the hours worked), then `kWorkCanceled`. No cancel = EA pays the shift once at its end.

## Done (uncommitted build, not compiled yet)
- Native `clouded.cpp`: `[Clouded] RabbitHoleCloud` (needs KeepObjects=1, default 0, read-back in the "born version" log line);
  Mark op 14 = `ClRhKeepArm` (kept id into the §56.5 identity set, only for the lot of the open page-out), op 15 = switch read-back;
  `ClPageRowFlags(keeps)`: page row gets CL_KEEPS -> its page-in runs keep gate 2 (kept record = twin, EA tail destroys it; the rest
  loads around it; `ClKeptOn` lets the before-check pass). OutBegin clears the arm, OutWrite consumes it. CL_IC_VERSION 13.
  `clouded-test.h`: arm/flags asserts. `ts3native.ini`: `RabbitHoleCloud=0`.
- Managed: `CloudedRhCloudCore` rewritten (Decide off/keep/cloud, Trim, Left). `CloudedRabbitHoleLive.cs`: `RkBegin` (keep set by
  type over the native vector via `CloudedCore.KeepPlan`, inside Sims from rh + proxy `ActorsUsingMe`), `RkTrim`, `RkStays`, `RkSims`,
  `RkKeptRef`, `RkArm`; `RhRecloudGate` returns `MtRecloudRefusal` only when armed. `CloudedRecloud.cs` RcOut: RkBegin after the first
  census, RkTrim after each re-census + frozen `now`, `RkSims` in RcFacts, desim-in-flight skips inside NPCs, RkArm before OutWrite
  (OutAbort on refusal), drop `left` via `Left(..., KeptOn)` (`RcSlice.RkKept`). `UnloadDesim.ClearArea` skips inside NPCs.
  `CloudedIdentity.CiStep`: kept objects are no holders. `CloudedBorn.cs` CloudedIc: `RhCloudOn`, `RhKeepArm`.
- `tools/selftest/rhcloud/{run.ts,RhCloudTest.cs}` (11 mutants, 13 shape rows). FIRST RUN FAILED at csc compile: read the csc error
  (`node tools/selftest/rhcloud/run.ts`; likely CloudedCore.cs needs more sources, copy the source list of a selftest that compiles
  CloudedCore.cs, e.g. grep `CloudedCore.cs` in tools/selftest/*/run.ts).

## Next
1. Fix the selftest compile; `--mutate`, record with gate-check; register in tools/selftest-all.ts (CSC map like farrhl1).
2. Compile ts3fixes (tools/setup/build-fixes.ts) and native (`native/ts3native/build.cmd <out>`, low priority), native selftest.
3. Counter slots: reserve a block in 9000+ (`tools/registry.ts reserve`; 9200-9227 taken by liveness; check dev master and
   merge/v034-1211). Optional: counters for rh-keep armed / refused / inside-npc (today: DiagLine `recloud rh-keep` only).
4. Queue `clouded-rabbithole-1211` (SV): household Sim at work keeps the lot; NPC careers unchanged after page-out/in (level, pay,
   hours); rabbit hole survives (same id); no duplicate objects (twin count, census equal); liveness (workers, students appear);
   switch read-back regex `RabbitHoleCloud=1` + regexCases; `gateBranch`; dry-run, no chain.
5. docs/1003 (design, static review, pre-mortem), docs/51 §831, PLAN.md, fix ledger, builds.json, gate-check.

## Pre-mortem / risks [inferred]
- Sims inside a rabbit hole may be in the native lot vector: RcObjectsRefusal "a Sim" then refuses (lot stays, safe).
- FpoEnd (frozen page-out) compares the census set with the dropped set: kept objects may FAIL it (stepped mode only).
- A household Sim commuting to a clouded rabbit-hole lot: routing around clouded lots; check page-in on approach in the queue.
- A partial row that survives a save (pre-save page-in failed): after reload the identity set is empty; RkLive still twins live
  records, but the before-check may return -7. Pre-save page-in retries then refuses the save (existing rule).
