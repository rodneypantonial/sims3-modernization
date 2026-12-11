# Handoff: clouded rabbit-hole PARTIAL re-cloud (2026-12-11, WIP 2, context cap)

Branch `feature/clouded-rabbithole-1211`. Reserved: docs/1003, docs/51 §831. Rodney 2026-12-11: PARTIAL re-cloud (keep the rabbit
hole + door jigs live, page out the rest; NPCs inside stay inside; household / selected / unknown-scope Sim inside keeps the lot).

## Decision taken [verified]
NPCs inside stay inside the kept rabbit hole: no cancel, no far step. `WorkInRabbitHole.cs:277-281` (decompile): `DoLoop` false on a
cancel, `FinishWorking()` still runs (pays the hours worked), then `kWorkCanceled`. No cancel = EA pays the shift once at its end.

## Done (agents 1-2)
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

## Done (agent 3, 2026-12-11)
- rhcloud selftest compiles (needed UnloadDesimCore.cs): shape 14/14, rules 19/19, mutation 11/11 killed (recorded with
  gate-check for CloudedRhCloudCore.cs); registered in tools/selftest-all.ts (CSC).
- Counters 9236-9243 (`fixes-9236`, reserved with the liveness branch's registry.ts, which has the 9200-9999 maintainer block;
  9200-9231 liveness, 9232-9235 nraas): [9236] keep sets armed / [9237] kept whole, household/selected/unknown-scope inside /
  [9238] kept whole, unknown scope / map tag / no keep set / [9239] NPCs left inside / [9240] objects kept live / [9241] native
  keep arm failed / [9242] spare / [9243] errors. `kCounterSlots` 7000 -> 10000 (same value as liveness-g; merger: take one).
  This branch's tools/registry.ts lacks [9200, 9999] in MAINT_FIXES: it comes with world-liveness-g.
- Household commute [verified in source, not run]: no new trigger. `CldSimRefs` (CloudedCensus.cs) pins the lot of every queued
  interaction target; the kept rabbit hole stays live, so a queued work trip pages the lot in before departure. Route-through
  `HpMust` (kCloudedHouseholdPlan, ships True) is the second net. Re-cloud rows are in CbIndex, so CbScan walks them.
- ts3fixes + native compiled (native selftest passed inside build.cmd); logs build/rhc-*.log. `cmd start /low /wait` returns 0 even on
  failure: read the log (`selftest ok`, `built`), never its exit code.

## State at stop (agent 3)
- Builds (code commit bf7d4eba8, `builds.ts check` OK): `ts3fixes.package.clouded-rabbithole-1211`
  3da2136cc3de407a985507083b37147eeaf8597089623c38d87893ea59346498; `ts3native.asi.clouded-rabbithole-1211`
  bc22996faa9dbe97976cd6eda8d5fd4e1a793d795184697c32838ee253c22839 (version string still 0.36.341-cc1208yhb1, shared with
  older builds: pin by sha, not version).
- Slots 9236-9243: no overlap with 9200-9235 (liveness, nraas); `registry.ts check --worktrees` names none of them.
- selftest-all STILL RUNNING at stop: log build/rhc-selftest-all.log, node pid 43824; 382 PASS, 0 FAIL so far. Slow because it
  waits on the shared selftest lock. It started before the last edits (Fixes.cs line endings, builds.json), so its stamp is not
  for the head: use it to classify FAILs, then do a full run on the head. Agent 3's monitor expires by itself in 30 min.

## Next (agent 4)
0. LIKELY DESIGN GAP [inferred], settle before the queue: CbScan passes the unfiltered Sims to `CldFacts`, so an NPC working
   inside gives SimsOn / SimRefers, and a `keeps` row skips `UdLive` (CloudedBorn.cs CbScan). A lot paged out with NPCs inside
   would page in again at the next scan (safe, but flaps and gains nothing). RcOut filters them with RkSims; the live scan does
   not. Any fix must still page in for household, selected and unknown-scope Sims.
1. Queue `clouded-rabbithole-1211` (SV), `gateBranch`, dry-run, no chain: household Sim at work keeps the lot; household commute
   to a partial row pages it in before arrival (log `clouded-household: pagein lot=.. why=route`); NPC careers unchanged after
   page-out/in (level, pay, hours); rabbit hole survives (same id); no duplicate objects; liveness; read-back regex
   `RabbitHoleCloud=1`, counter regexes for 9236 (>0) / 9241 (=0) / 9243 (=0), each with regexCases.
2. docs/1003 (design, static review, pre-mortem, counters), docs/51 §831, PLAN.md, fix ledger, docs/registry.md row text.
3. Classify any selftest FAIL, selftest-all on the head, gate-check `--branch feature/clouded-rabbithole-1211 --json`.

## Pre-mortem / risks [inferred]
- Sims inside a rabbit hole may be in the native lot vector: RcObjectsRefusal "a Sim" then refuses (lot stays, safe).
- FpoEnd (frozen page-out) compares the census set with the dropped set: kept objects may FAIL it (stepped mode only).
- A household Sim commuting to a clouded rabbit-hole lot: routing around clouded lots; check page-in on approach in the queue.
- A partial row that survives a save (pre-save page-in failed): after reload the identity set is empty; RkLive still twins live
  records, but the before-check may return -7. Pre-save page-in retries then refuses the save (existing rule).
